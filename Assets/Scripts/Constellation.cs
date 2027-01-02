using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The amulet's special, Constellation (Alex, 2026-12-28). The amulet sparkles, so its special fills the room with stars.
/// The Heavy action (Q, middle mouse, left trigger) spends a full mana bar. Timed in real seconds while the game is slowed:
///   1. Gather: the level goes dark (darkening means a special, Alex's rule) and the amulet's sparkles spread out from
///      you over every surface; constellations (familiar ones such as Orion and the Big Dipper, zodiac signs, and made-up
///      wizard figures: a key, an hourglass, a bat) draw themselves star by star across the ceiling and walls (CrimsonDark.hlsl, _DarkStyle 4). The
///      amulet rises and its halo swells.
///   2. Join: every enemy near you that a star can see (behind you too) gets a star of its own, and lines join them
///      into one more constellation.
///   3. Hail: the room's stars fire: teal shards from the ceiling and walls into the enemies, from every side, popping
///      them up. Nobody dies yet: each hit is owed.
///   4. Burn: the enemies' constellation flares, thick and pale, and sparks race along its lines.
///   5. Release: one by one, star by star, each enemy bursts and takes all it's owed; a white flash over the sky, a
///      big shake, and the dark lifts.
/// Goes on the amulet, next to its Shotgun (and AmuletLife). Only works while the amulet is in hand.
/// </summary>
public class Constellation : MonoBehaviour
{
    [SerializeField] private float cost = 100f;

    [Header("Gather")]
    [SerializeField] private float gatherTime = 1.1f;
    [Tooltip("How fast the sparkles spread out over the surfaces, meters a real second.")]
    [SerializeField] private float spreadSpeed = 24f;
    [SerializeField] private Vector3 raise = new Vector3(0f, 0.14f, 0f);
    [Tooltip("How many constellations go up depends on the size of the room (Alex, 2026-12-29): one for each this many square meters of floor around you, measured by looking out all the way round. On the ceiling ahead first, then up the walls you face.")]
    [SerializeField] private float floorPerFigure = 60f;
    [Tooltip("However small the room.")]
    [SerializeField, Range(0, 16)] private int minFigures = 3;
    [Tooltip("However big the room.")]
    [SerializeField, Range(0, 16)] private int maxFigures = 16;
    [Tooltip("How wide a constellation is, in meters along the surface, on the ceiling and on a wall. Laid flat on the surface and folded round corners, so one can run from the ceiling down a wall, or round a column.")]
    [SerializeField] private float skySize = 5f;
    [SerializeField] private float wallSkySize = 3.5f;
    [Tooltip("Real seconds from the cast until every constellation has drawn itself.")]
    [SerializeField] private float drawTime = 0.55f;
    [Tooltip("How strongly the constellations draw: 1 solid, lower only a hint (Alex, 2026-12-28: much fainter, a hint of something).")]
    [SerializeField, Range(0f, 1f)] private float skyStrength = 0.5f;
    [Tooltip("The stars fly out from the amulet to their places first: real seconds in flight.")]
    [SerializeField] private float flyTime = 0.2f;

    [Header("Enemies")]
    [Tooltip("Enemies this close get a star, in view or not, as long as nothing's in the way.")]
    [SerializeField] private float range = 25f;
    [SerializeField] private float joinTime = 0.45f;

    [Header("Attack")]
    [Tooltip("Wave: a front of stars rings out from you, sweeping the room's stars up as it goes, and hits every enemy in sight as it reaches them (Alex, 2026-12-28). Hail: the first try, enemies joined by lines and hailed on from the stars (kept as an option).")]
    [SerializeField] private Attack attack = Attack.Wave;
    [Tooltip("How fast the wave rings out, meters a real second.")]
    [SerializeField] private float waveSpeed = 22f;
    [SerializeField] private float waveDamage = 140f;
    [Tooltip("Anything the wave leaves under this share of its health shatters (Alex: every special clears a room; this one's mildly better against crowds of weaker enemies).")]
    [SerializeField, Range(0f, 1f)] private float shatterBelow = 0.3f;
    [Tooltip("How fast the wave throws enemies outward and upward (m/s), like the push. Thrown in the slow motion.")]
    [SerializeField] private float waveThrow = 14f;
    [SerializeField] private float waveLift = 5f;
    [Tooltip("How tall the ring wall of stars is, in meters from the floor. Partial height, so it runs out across the room rather than covering the view.")]
    [SerializeField] private float waveHeight = 1.6f;
    [SerializeField] private int waveStars = 64;

    [Header("Hail")]
    [SerializeField] private float hailTime = 1.3f;
    [SerializeField] private int hailShots = 60;
    [SerializeField] private float hailSpeed = 40f;
    [SerializeField] private float hailScale = 1.4f;
    [SerializeField] private float hailDamage = 12f;
    [SerializeField, Tooltip("Tints the hail: the pellets' own colours read too blue against the dark.")] private Color hailTint = new Color32(175, 255, 228, 255);
    [SerializeField] private float hailForce = 120f;

    [Header("Burn and release")]
    [SerializeField] private float burnTime = 0.8f;
    [SerializeField] private float burstDamage = 140f;
    [SerializeField] private float releaseForce = 600f;
    [Tooltip("Real seconds between one enemy bursting and the next.")]
    [SerializeField] private float burstGap = 0.08f;
    [SerializeField] private int burstChips = 10;
    [SerializeField] private float releaseTime = 0.6f;

    [Header("Feel")]
    [SerializeField, Range(0.05f, 1f)] private float slowScale = 0.2f;
    [SerializeField] private float slowEase = 0.35f;
    [SerializeField, Range(0f, 1f)] private float castShake = 0.3f;
    [SerializeField, Range(0f, 1f)] private float hitShake = 0.05f;
    [SerializeField, Range(0f, 1f)] private float burstShake = 0.35f;
    [SerializeField, Range(0f, 1f)] private float releaseShake = 1f;
    [SerializeField] private LayerMask walls = 1 << 3;
    [SerializeField] private Color pale = new Color32(236, 255, 246, 255);
    [SerializeField] private Color mid = new Color32(150, 230, 210, 255);
    [SerializeField] private Color teal = new Color32(40, 200, 170, 255);
    [SerializeField] private Color deep = new Color32(18, 100, 88, 255);

    private enum Beat { Idle, Gather, Join, Hail, Burn, Wave, Release }
    private enum Attack { Hail, Wave }

    private static readonly int DarkId = Shader.PropertyToID("_CrimsonDark"), AtId = Shader.PropertyToID("_CrimsonAt"),
        StyleId = Shader.PropertyToID("_DarkStyle"), SpreadId = Shader.PropertyToID("_StarSpread"),
        PtsId = Shader.PropertyToID("_StarPts"), FigsId = Shader.PropertyToID("_StarFigs"), SpansId = Shader.PropertyToID("_StarFigSpans"), MagId = Shader.PropertyToID("_StarMag"),
        LinesId = Shader.PropertyToID("_StarLines"), WaveId = Shader.PropertyToID("_StarWave"), CountsId = Shader.PropertyToID("_StarCounts");
    private const int MaxPts = 256, MaxLines = 256;   // as CrimsonDark.hlsl's _StarPts and _StarLines
    private readonly Vector4[] _pts = new Vector4[MaxPts], _mags = new Vector4[MaxPts / 4], _lines = new Vector4[MaxLines];
    private readonly List<Vector3> _ptNormals = new List<Vector3>();
    private const int MaxFigs = 16;   // as CrimsonDark.hlsl's _StarFigs
    private readonly Vector4[] _figs = new Vector4[MaxFigs], _spans = new Vector4[MaxFigs];
    private int _ptCount, _lineCount, _figCount;
    private Vector3 _flyFrom, _waveAt;
    private readonly HashSet<Enemy> _waveHit = new HashSet<Enemy>();

    // ---- The sky (Alex's set, 2026-12-28): familiar constellations (real positions, as charted, east to the left),
    // zodiac signs as a few stars each, and made-up wizard figures. Flat positions (x right, y up), how bright (0
    // faint to 2), then the lines between them. Generated from ClaudeNotes/mockups/urania/sky_set.py, which draws the
    // review sheet ClaudeNotes/mockups/constellation_sky_set.png: change them there and paste its sky_set_cs.txt here.
    private struct Sky { public string name; public Vector3[] stars; public int[] lines; }
    private static readonly Sky[] Skies =
    {
        new Sky { name = "Orion", stars = new[] { new Vector3(3.9f, -4.4f, 2), new Vector3(7.1f, -5.0f, 2), new Vector3(6.0f, -3.2f, 0), new Vector3(6.4f, -7.6f, 0), new Vector3(5.8f, -8.2f, 2), new Vector3(5.5f, -8.4f, 1), new Vector3(4.5f, -11.8f, 1), new Vector3(8.2f, -11.1f, 2), new Vector3(3.2f, -3.4f, 0), new Vector3(2.1f, -1.4f, 0), new Vector3(2.5f, -1.1f, 0), new Vector3(10.9f, -4.6f, 1), new Vector3(10.7f, -3.6f, 0), new Vector3(10.2f, -3.1f, 0), new Vector3(10.7f, -5.2f, 0), new Vector3(10.5f, -6.6f, 0) },
            lines = new[] { 2, 0, 2, 1, 0, 5, 1, 3, 3, 4, 4, 5, 5, 6, 3, 7, 0, 8, 8, 9, 9, 10, 1, 11, 11, 12, 12, 13, 11, 14, 14, 15 } },
        new Sky { name = "Cassiopeia", stars = new[] { new Vector3(1.0f, -3.1f, 0), new Vector3(3.5f, -6.7f, 1), new Vector3(6.8f, -6.4f, 1), new Vector3(8.6f, -9.7f, 1), new Vector3(11.9f, -7.2f, 1) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4 } },
        new Sky { name = "Big Dipper", stars = new[] { new Vector3(11.1f, -3.9f, 2), new Vector3(12.0f, -6.2f, 1), new Vector3(9.0f, -8.0f, 1), new Vector3(7.5f, -6.5f, 0), new Vector3(5.1f, -6.9f, 2), new Vector3(3.4f, -7.2f, 1), new Vector3(1.2f, -9.2f, 1) },
            lines = new[] { 6, 5, 5, 4, 4, 3, 3, 0, 0, 1, 1, 2, 2, 3 } },
        new Sky { name = "Cygnus", stars = new[] { new Vector3(2.7f, -1.1f, 2), new Vector3(4.7f, -4.5f, 1), new Vector3(7.7f, -7.7f, 0), new Vector3(11.5f, -11.8f, 1), new Vector3(8.9f, -1.4f, 1), new Vector3(1.5f, -8.0f, 1) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 4, 1, 1, 5 } },
        new Sky { name = "Leo", stars = new[] { new Vector3(11.8f, -4.7f, 1), new Vector3(11.3f, -4.0f, 0), new Vector3(9.4f, -5.0f, 0), new Vector3(9.2f, -6.4f, 1), new Vector3(10.3f, -7.2f, 0), new Vector3(10.2f, -9.0f, 2), new Vector3(4.3f, -7.9f, 0), new Vector3(4.5f, -6.0f, 1), new Vector3(1.1f, -8.0f, 1) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 8, 8, 7, 7, 3 } },
        new Sky { name = "Scorpius", stars = new[] { new Vector3(11.8f, -2.6f, 1), new Vector3(11.6f, -4.2f, 1), new Vector3(11.2f, -1.1f, 1), new Vector3(9.4f, -3.6f, 1), new Vector3(8.3f, -4.0f, 2), new Vector3(7.6f, -4.8f, 1), new Vector3(6.3f, -7.7f, 1), new Vector3(6.3f, -9.2f, 1), new Vector3(5.9f, -11.2f, 0), new Vector3(4.6f, -11.7f, 0), new Vector3(2.5f, -12.0f, 1), new Vector3(1.5f, -10.8f, 1), new Vector3(1.6f, -10.1f, 1), new Vector3(2.5f, -9.3f, 2) },
            lines = new[] { 1, 0, 0, 2, 0, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13 } },
        new Sky { name = "Aries (sign)", stars = new[] { new Vector3(3.0f, -6.4f, 1), new Vector3(2.7f, -4.1f, 0), new Vector3(4.6f, -2.7f, 1), new Vector3(6.0f, -4.8f, 1), new Vector3(7.9f, -2.3f, 1), new Vector3(9.6f, -3.9f, 0), new Vector3(9.7f, -6.3f, 0), new Vector3(6.3f, -4.9f, 1), new Vector3(6.7f, -7.9f, 0), new Vector3(6.9f, -11.3f, 1) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 7, 8, 8, 9 } },
        new Sky { name = "Taurus (sign)", stars = new[] { new Vector3(2.1f, -1.7f, 1), new Vector3(4.5f, -4.4f, 0), new Vector3(6.8f, -5.8f, 1), new Vector3(6.8f, -5.9f, 1), new Vector3(8.5f, -5.2f, 0), new Vector3(10.1f, -2.8f, 1), new Vector3(6.9f, -6.5f, 1), new Vector3(4.5f, -7.8f, 0), new Vector3(5.3f, -10.5f, 1), new Vector3(8.3f, -11.0f, 0), new Vector3(9.4f, -8.5f, 0) },
            lines = new[] { 0, 1, 1, 2, 3, 4, 4, 5, 6, 7, 7, 8, 8, 9, 9, 10, 10, 6 } },
        new Sky { name = "Leo (sign)", stars = new[] { new Vector3(4.8f, -9.3f, 1), new Vector3(4.3f, -6.3f, 0), new Vector3(5.0f, -3.4f, 1), new Vector3(7.1f, -2.3f, 1), new Vector3(9.1f, -3.8f, 0), new Vector3(9.0f, -7.3f, 0), new Vector3(9.7f, -10.0f, 1), new Vector3(11.4f, -9.6f, 0), new Vector3(4.8f, -9.7f, 1), new Vector3(3.6f, -9.0f, 0), new Vector3(2.2f, -10.1f, 1), new Vector3(3.5f, -11.4f, 0) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 8, 9, 9, 10, 10, 11, 11, 8 } },
        new Sky { name = "Scorpio (sign)", stars = new[] { new Vector3(2.1f, -11.0f, 0), new Vector3(1.8f, -4.2f, 1), new Vector3(3.0f, -2.6f, 0), new Vector3(4.3f, -4.0f, 1), new Vector3(4.5f, -10.7f, 0), new Vector3(4.3f, -4.0f, 1), new Vector3(5.1f, -2.8f, 0), new Vector3(6.3f, -4.3f, 1), new Vector3(6.8f, -10.3f, 0), new Vector3(8.3f, -12.0f, 0), new Vector3(10.7f, -10.4f, 1), new Vector3(9.4f, -10.3f, 0), new Vector3(10.6f, -10.3f, 1), new Vector3(10.3f, -11.5f, 0) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 11, 12, 12, 13 } },
        new Sky { name = "Pisces (sign)", stars = new[] { new Vector3(3.0f, -1.8f, 1), new Vector3(4.7f, -4.6f, 0), new Vector3(4.7f, -7.0f, 1), new Vector3(4.0f, -9.1f, 0), new Vector3(2.5f, -11.2f, 1), new Vector3(10.8f, -1.9f, 0), new Vector3(8.6f, -4.5f, 0), new Vector3(7.9f, -7.0f, 1), new Vector3(8.2f, -9.2f, 0), new Vector3(10.3f, -11.0f, 1), new Vector3(4.8f, -7.0f, 1), new Vector3(7.7f, -6.8f, 1) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 5, 6, 6, 7, 7, 8, 8, 9, 10, 11 } },
        new Sky { name = "Cancer (sign)", stars = new[] { new Vector3(4.4f, -3.7f, 0), new Vector3(3.5f, -5.4f, 0), new Vector3(5.1f, -5.1f, 0), new Vector3(5.3f, -3.9f, 1), new Vector3(8.0f, -2.4f, 1), new Vector3(10.9f, -4.3f, 0), new Vector3(9.0f, -9.1f, 0), new Vector3(10.1f, -7.8f, 0), new Vector3(8.3f, -7.7f, 0), new Vector3(8.1f, -8.6f, 1), new Vector3(4.8f, -10.4f, 1), new Vector3(2.5f, -9.0f, 0) },
            lines = new[] { 0, 1, 1, 2, 2, 0, 3, 4, 4, 5, 6, 7, 7, 8, 8, 6, 9, 10, 10, 11 } },
        new Sky { name = "Key", stars = new[] { new Vector3(3.3f, -1.8f, 1), new Vector3(1.6f, -3.4f, 0), new Vector3(2.8f, -5.5f, 1), new Vector3(5.0f, -5.1f, 0), new Vector3(5.5f, -2.6f, 0), new Vector3(5.2f, -5.1f, 1), new Vector3(7.8f, -7.7f, 0), new Vector3(10.6f, -10.7f, 1), new Vector3(11.4f, -9.3f, 0), new Vector3(10.5f, -8.7f, 0), new Vector3(9.3f, -9.1f, 0), new Vector3(9.8f, -8.0f, 0) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 0, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 6, 10, 10, 11 } },
        new Sky { name = "Owl", stars = new[] { new Vector3(4.3f, -1.5f, 0), new Vector3(5.3f, -4.0f, 2), new Vector3(6.6f, -5.3f, 0), new Vector3(7.8f, -4.0f, 2), new Vector3(8.7f, -1.7f, 0), new Vector3(3.7f, -7.8f, 1), new Vector3(9.1f, -7.9f, 1), new Vector3(5.3f, -11.2f, 0), new Vector3(7.7f, -11.1f, 0) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 1, 5, 5, 7, 7, 8, 8, 6, 6, 3 } },
        new Sky { name = "Hourglass", stars = new[] { new Vector3(3.1f, -1.4f, 1), new Vector3(10.1f, -1.5f, 0), new Vector3(6.5f, -6.4f, 1), new Vector3(3.1f, -11.5f, 0), new Vector3(9.9f, -11.7f, 1), new Vector3(6.5f, -10.0f, 2) },
            lines = new[] { 0, 1, 0, 2, 1, 2, 2, 3, 2, 4, 3, 4 } },
        new Sky { name = "Wizard's Hat", stars = new[] { new Vector3(9.7f, -1.1f, 1), new Vector3(7.5f, -2.9f, 0), new Vector3(5.6f, -5.7f, 0), new Vector3(8.3f, -6.3f, 0), new Vector3(4.7f, -9.2f, 1), new Vector3(9.3f, -9.4f, 1), new Vector3(1.4f, -10.3f, 0), new Vector3(11.8f, -10.7f, 0), new Vector3(6.5f, -9.6f, 2) },
            lines = new[] { 0, 1, 1, 2, 2, 4, 4, 6, 1, 3, 3, 5, 5, 7, 4, 8, 8, 5 } },
        new Sky { name = "Sword", stars = new[] { new Vector3(1.6f, -11.4f, 0), new Vector3(2.8f, -10.3f, 0), new Vector3(2.3f, -8.5f, 0), new Vector3(4.6f, -10.5f, 0), new Vector3(3.9f, -9.3f, 1), new Vector3(6.1f, -6.8f, 0), new Vector3(8.6f, -4.5f, 0), new Vector3(11.3f, -1.7f, 1) },
            lines = new[] { 0, 1, 1, 4, 4, 5, 5, 6, 6, 7, 2, 4, 4, 3 } },
        new Sky { name = "Eye", stars = new[] { new Vector3(1.2f, -6.6f, 1), new Vector3(3.7f, -4.4f, 0), new Vector3(6.4f, -3.8f, 1), new Vector3(9.2f, -4.3f, 0), new Vector3(11.8f, -6.6f, 1), new Vector3(9.1f, -8.5f, 0), new Vector3(6.4f, -9.1f, 0), new Vector3(3.7f, -8.6f, 0), new Vector3(6.4f, -6.4f, 2) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 0 } },
        new Sky { name = "Crescent Moon", stars = new[] { new Vector3(7.1f, -1.0f, 1), new Vector3(3.9f, -2.3f, 0), new Vector3(2.0f, -5.1f, 1), new Vector3(2.3f, -8.4f, 0), new Vector3(4.4f, -11.0f, 0), new Vector3(7.7f, -12.0f, 1), new Vector3(5.8f, -9.1f, 0), new Vector3(4.9f, -6.4f, 0), new Vector3(5.7f, -3.6f, 0) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 0 } },
        new Sky { name = "Flask", stars = new[] { new Vector3(5.6f, -0.9f, 0), new Vector3(7.3f, -0.9f, 0), new Vector3(5.8f, -4.1f, 0), new Vector3(7.3f, -4.1f, 0), new Vector3(3.3f, -6.7f, 1), new Vector3(9.8f, -6.6f, 0), new Vector3(2.6f, -10.1f, 0), new Vector3(10.3f, -9.9f, 1), new Vector3(5.1f, -11.9f, 0), new Vector3(8.1f, -12.1f, 0) },
            lines = new[] { 0, 2, 2, 4, 4, 6, 6, 8, 8, 9, 9, 7, 7, 5, 5, 3, 3, 1, 0, 1 } },
        new Sky { name = "Serpent", stars = new[] { new Vector3(1.1f, -9.3f, 0), new Vector3(2.7f, -6.9f, 0), new Vector3(4.3f, -8.3f, 0), new Vector3(5.6f, -10.5f, 1), new Vector3(7.4f, -9.2f, 0), new Vector3(8.5f, -6.5f, 1), new Vector3(9.5f, -4.3f, 0), new Vector3(11.2f, -2.9f, 1), new Vector3(12.3f, -3.9f, 0), new Vector3(11.3f, -1.8f, 0) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 7, 9 } },
        new Sky { name = "Bat", stars = new[] { new Vector3(5.7f, -3.7f, 0), new Vector3(7.2f, -3.6f, 0), new Vector3(6.5f, -5.1f, 2), new Vector3(4.7f, -4.9f, 0), new Vector3(8.2f, -5.0f, 0), new Vector3(0.9f, -3.5f, 1), new Vector3(12.2f, -4.1f, 1), new Vector3(2.3f, -7.1f, 0), new Vector3(3.7f, -6.3f, 0), new Vector3(5.3f, -7.7f, 0), new Vector3(10.9f, -7.2f, 0), new Vector3(9.3f, -6.2f, 0), new Vector3(7.8f, -7.5f, 0), new Vector3(6.5f, -8.6f, 0) },
            lines = new[] { 0, 2, 1, 2, 2, 3, 2, 4, 3, 5, 4, 6, 5, 7, 7, 8, 8, 9, 9, 13, 6, 10, 10, 11, 11, 12, 12, 13, 2, 13 } },
        new Sky { name = "Raven", stars = new[] { new Vector3(6.5f, -2.4f, 0), new Vector3(6.4f, -3.6f, 1), new Vector3(6.5f, -6.1f, 1), new Vector3(6.4f, -8.8f, 0), new Vector3(5.6f, -10.4f, 0), new Vector3(7.6f, -10.2f, 0), new Vector3(3.9f, -4.5f, 1), new Vector3(0.8f, -3.0f, 1), new Vector3(3.5f, -6.5f, 0), new Vector3(9.2f, -4.4f, 0), new Vector3(12.2f, -2.2f, 1), new Vector3(9.7f, -6.4f, 0) },
            lines = new[] { 0, 1, 1, 2, 2, 3, 3, 4, 3, 5, 1, 6, 6, 7, 7, 8, 8, 2, 1, 9, 9, 10, 10, 11, 11, 2 } },
    };

    private class Spark { public Transform t; public SpriteRenderer r; public float age, life, size; public Vector3 v; public Enemy enemy; public int line; public float along, speed; public bool bolt;
        public bool fly, glide; public Vector3 from, via, to; public float t0, t1;
        public bool pin; public float wait; public Color tint; }

    private Weapon _weapon;
    private AmuletLife _life;
    private InputAction _special;
    private Beat _beat;
    private float _beatAge, _castAge, _shotDue;
    private int _shotsFired, _burstNext;
    private float _burstDue;
    private readonly List<Enemy> _targets = new List<Enemy>();
    private readonly List<(int a, int b)> _links = new List<(int, int)>();
    private readonly Dictionary<Enemy, (float damage, Vector3 way)> _owed = new Dictionary<Enemy, (float, Vector3)>();
    private readonly List<(Vector3 at, Vector3 normal)> _sources = new List<(Vector3, Vector3)>();
    private readonly List<SpriteRenderer> _enemyStars = new List<SpriteRenderer>();
    private readonly List<(SpriteRenderer edge, SpriteRenderer core)> _linkLines = new List<(SpriteRenderer, SpriteRenderer)>();
    private readonly List<Spark> _sparks = new List<Spark>();
    private Material _material;
    private Sprite[] _starFrames;
    private static Sprite _pixel;
    private float _flashUntil;
    private bool _letGo;   // the slow motion released (once the last enemy has burst, or at once if there were none)
    private int _sortLayer, _sortBase;

    public bool Busy => _beat != Beat.Idle;

    private void Awake()
    {
        _weapon = GetComponent<Weapon>();
        _life = GetComponent<AmuletLife>();
    }

    private void OnDisable() => Finish(true);

    private void Update()
    {
        if (_special == null)
        {
            var input = FindFirstObjectByType<PlayerInput>();
            _special = input != null ? input.actions.FindAction("Heavy") : null;
        }
        if (_special != null && !PauseManager.IsPaused && Time.timeScale > 0f && _special.WasPressedThisFrame()) TryCast();
        if (PauseManager.IsPaused) return;
        float dt = Time.unscaledDeltaTime;
        Step(dt);
        StepSparks(dt);
        StepDomes(dt);
        DrawLinks();
    }

    /// <summary>Casts it now if there's the mana. Public so tests can call it.</summary>
    public bool TryCast()
    {
        if (Busy || _weapon == null || _weapon.Eye == null) return false;
        if (_weapon._playerStats == null || !_weapon._playerStats.SpendOnSpecial(cost)) return false;
        if (_material == null)
        {
            // The shard's own material: it draws over the enemies, where the amulet's (made for the weapon camera) didn't.
            var shot = _weapon.ShotPrefab != null ? _weapon.ShotPrefab.GetComponentInChildren<SpriteRenderer>() : null;
            var own = GetComponent<SpriteRenderer>();
            _material = shot != null ? shot.sharedMaterial : own != null ? own.sharedMaterial : null;
            _sortLayer = shot != null ? shot.sortingLayerID : 0;
            _sortBase = shot != null ? shot.sortingOrder + 5 : 0;
        }
        if (_starFrames == null) BuildStars();
        _weapon.StartCoroutine(_weapon.RaiseRoutine(raise, 0.2f, gatherTime + joinTime + hailTime + burnTime, 0.4f));
        SpecialCast.ClearShots();
        Shader.SetGlobalVector(WaveId, Vector4.zero);
        Shader.SetGlobalFloat(StyleId, 4f);
        PlaceSky();
        _castAge = 0f;
        _flashUntil = -1f;
        ScreenShake.Add(castShake);
        SlowMotion.Play(slowScale, 30f, slowEase);   // held until the release lets it go
        Next(Beat.Gather);
        return true;
    }

    private void Next(Beat beat) { _beat = beat; _beatAge = 0f; }

    private void Step(float dt)
    {
        if (_beat == Beat.Idle) return;
        _beatAge += dt;
        _castAge += dt;
        SpecialCast.Guard(0.4f);   // no enemy shot gets through while it plays, nor just after
        Vector3 me = _weapon.Eye.position;
        float now = Time.unscaledTime;
        Shader.SetGlobalVector(AtId, new Vector4(me.x, me.y, me.z, now));
        Shader.SetGlobalVector(SpreadId, new Vector4(_castAge * spreadSpeed, now < _flashUntil ? 1f : 0f, skyStrength, 0f));
        switch (_beat)
        {
            case Beat.Gather:
            {
                float k = Mathf.Clamp01(_beatAge / gatherTime);
                Shader.SetGlobalFloat(DarkId, k);
                if (_life != null) _life.Surge = k;
                if (k >= 1f)
                {
                    if (attack == Attack.Wave) { StartWave(); Next(Beat.Wave); }
                    else { PickTargets(); Next(Beat.Join); }
                }
                break;
            }
            case Beat.Join:
                if (_beatAge >= joinTime)
                {
                    ScreenShake.Add(castShake);
                    _weapon.PlayCastEffectsNoKick();
                    _shotDue = 0f; _shotsFired = 0;
                    Next(_targets.Count > 0 ? Beat.Hail : Beat.Burn);
                }
                break;
            case Beat.Hail:
            {
                _shotDue += dt * hailShots / Mathf.Max(0.05f, hailTime * 0.85f);
                while (_shotDue >= 1f && _shotsFired < hailShots) { _shotDue -= 1f; _shotsFired++; FireHail(); }
                if (_beatAge >= hailTime) { StartBurn(); Next(Beat.Burn); }
                break;
            }
            case Beat.Wave:
            {
                float r = _beatAge * waveSpeed;
                Shader.SetGlobalVector(WaveId, new Vector4(_waveAt.x, _waveAt.y, _waveAt.z, Mathf.Max(0.01f, r)));
                foreach (var e in _targets)
                    if (e != null && !_waveHit.Contains(e) && Vector3.Distance(_waveAt, BodyOf(e)) <= r) { _waveHit.Add(e); WaveHit(e); }
                if (r >= range + 3f)
                {
                    _targets.Clear();
                    _burstNext = 0; _burstDue = 0f; _letGo = false;
                    Next(Beat.Release);
                }
                break;
            }
            case Beat.Burn:
                if (_beatAge >= burnTime) { _burstNext = 0; _burstDue = 0f; _letGo = false; _flashUntil = now + 0.1f; ScreenShake.Add(releaseShake * 0.6f); Next(Beat.Release); }
                break;
            case Beat.Release:
            {
                // One by one, each enemy bursts.
                _burstDue -= dt;
                while (_burstDue <= 0f && _burstNext < _targets.Count) { Burst(_burstNext++); _burstDue += burstGap; }
                float start = _targets.Count * burstGap;
                if (!_letGo && _burstNext >= _targets.Count && _beatAge >= start)
                {
                    _letGo = true;
                    _flashUntil = now + 0.12f;
                    ScreenShake.Add(releaseShake);
                    SlowMotion.Play(slowScale, 0f, slowEase);   // let go: ease back to full speed
                }
                float k = Mathf.Clamp01((_beatAge - start) / releaseTime);
                Shader.SetGlobalFloat(DarkId, 1f - k);
                if (_life != null) _life.Surge = 1f - k;
                if (k >= 1f) Finish(false);
                break;
            }
        }
    }

    // ---- The sky ----

    // Constellations on the ceiling ahead of you, then high on the walls you face. Each is laid flat on its surface
    // and folded round corners (Alex, 2026-12-28): off the ceiling's edge and down the wall, round the outside of a
    // column. Never through the air, never on the floor. Every star must be in sight from where you stand.
    // Each figure also gets a bounding sphere, so the shader only looks at the figures near a pixel.
    private void PlaceSky()
    {
        _ptCount = 0; _lineCount = 0; _figCount = 0;
        _ptNormals.Clear();
        _sources.Clear();
        for (int i = 0; i < MaxPts; i++) _pts[i] = new Vector4(0f, -1000f, 0f, 1e6f);
        for (int i = 0; i < _mags.Length; i++) _mags[i] = Vector4.zero;
        for (int i = 0; i < MaxLines; i++) _lines[i] = new Vector4(0f, 0f, 1e6f, 0f);
        for (int i = 0; i < MaxFigs; i++) { _figs[i] = new Vector4(0f, -1000f, 0f, 0f); _spans[i] = Vector4.zero; }
        Transform eye = _weapon.Eye;
        Vector3 me = eye.position;
        Vector3 fwd = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(eye.up, Vector3.up);
        fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd);

        var order = new List<int>();
        for (int i = 0; i < Skies.Length; i++) order.Insert(Random.Range(0, order.Count + 1), i);
        int next = 0;
        float start = Time.unscaledTime + 0.12f + flyTime;   // after the stars' flight out from the amulet
        _flyFrom = AmuletInWorld(me, eye);
        int figures = FiguresFor(me);
        float When() => start + drawTime * 0.75f * _figCount / Mathf.Max(1, figures - 1);
        bool Place(Vector3 centre, Vector3 normal, Vector3 a, Vector3 b, float size)
        {
            for (int tries = 0; tries < 3 && next + tries < order.Count; tries++)
            {
                if (!Lay(Skies[order[next + tries]], centre, normal, a, b, size, me, When())) continue;
                (order[next], order[next + tries]) = (order[next + tries], order[next]);
                next++;
                return true;
            }
            return false;
        }

        // The ceiling: ahead of you, then to each side, then further out. Far enough ahead to be in view while you aim.
        Vector2[] spots = { new Vector2(0f, 9f), new Vector2(-7f, 8f), new Vector2(7f, 8f), new Vector2(0f, 16f), new Vector2(-8f, 15f), new Vector2(8f, 15f),
            new Vector2(-14f, 12f), new Vector2(14f, 12f), new Vector2(0f, 23f), new Vector2(-12f, 21f), new Vector2(12f, 21f), new Vector2(0f, 4f) };
        int onCeiling = 0, wanted = Mathf.CeilToInt(figures * 0.6f);
        for (int s = 0; s < spots.Length && onCeiling < wanted && _figCount < figures && next < order.Count; s++)
        {
            Vector3 below = me + right * spots[s].x + fwd * spots[s].y;
            if (Physics.Linecast(me, below, walls, QueryTriggerInteraction.Ignore)) continue;   // that spot's beyond a wall
            if (!Physics.Raycast(below, Vector3.up, out RaycastHit up, 12f, walls, QueryTriggerInteraction.Ignore) || up.normal.y > -0.5f) continue;
            if (Place(up.point, up.normal, right, fwd, skySize)) onCeiling++;
        }
        // Walls: straight ahead, then off to each side; high up, so they can fold over onto the ceiling.
        float[] angles = { 0f, -35f, 35f, -65f, 65f, -95f, 95f, -130f, 130f, 180f };
        for (int s = 0; s < angles.Length && _figCount < figures && next < order.Count; s++)
        {
            Vector3 dir = Quaternion.AngleAxis(angles[s], Vector3.up) * fwd;
            if (!Physics.Raycast(me + Vector3.up * 0.8f, dir, out RaycastHit hit, 30f, walls, QueryTriggerInteraction.Ignore)) continue;
            if (Mathf.Abs(hit.normal.y) > 0.3f || hit.distance < 5f) continue;
            Vector3 across = Vector3.Cross(hit.normal, Vector3.up).normalized;   // left to right as you face the wall
            Place(hit.point + Vector3.up * 1.2f, hit.normal, across, Vector3.up, wallSkySize);
        }
        // Somewhere for the hail to come from besides the constellations: the sparkles around you.
        for (int i = 0; i < 40; i++)
        {
            Vector3 dir = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.2f, 1f), Random.Range(-1f, 1f)).normalized;
            if (Physics.Raycast(me, dir, out RaycastHit hit, 25f, walls, QueryTriggerInteraction.Ignore) && hit.distance > 6f)
                _sources.Add((hit.point, hit.normal));
        }

        Shader.SetGlobalVectorArray(PtsId, _pts);
        Shader.SetGlobalVectorArray(MagId, _mags);
        Shader.SetGlobalVectorArray(LinesId, _lines);
        Shader.SetGlobalVectorArray(FigsId, _figs);
        Shader.SetGlobalVectorArray(SpansId, _spans);
        Shader.SetGlobalVector(CountsId, new Vector4(_ptCount, _lineCount, _figCount, 0f));
    }

    // How many constellations this room gets: the floor around you, from how far you can see each way at eye height
    // (out to 30 meters), shared out at floorPerFigure each.
    private int FiguresFor(Vector3 me)
    {
        const int Rays = 24;
        float area = 0f, first = 0f, last = 0f;
        float wedge = 0.5f * Mathf.Sin(2f * Mathf.PI / Rays);
        for (int i = 0; i < Rays; i++)
        {
            Vector3 dir = Quaternion.AngleAxis(i * 360f / Rays, Vector3.up) * Vector3.forward;
            float r = Physics.Raycast(me, dir, out RaycastHit hit, 30f, walls, QueryTriggerInteraction.Ignore) ? hit.distance : 30f;
            if (i == 0) first = r; else area += wedge * last * r;
            last = r;
        }
        area += wedge * last * first;
        int n = Mathf.Clamp(Mathf.RoundToInt(area / Mathf.Max(1f, floorPerFigure)), minFigures, Mathf.Min(maxFigures, MaxFigs));
        _lastFloor = area;
        return n;
    }
    private float _lastFloor;

    // Turns a heading on one surface into the heading on the next, across the edge between them: the part along the
    // edge stays, the rest turns with the fold (into the old surface's normal at an inside corner, out of it at an
    // outside one).
    private static Vector3 Fold(Vector3 dir, Vector3 n0, Vector3 n1, bool inside)
    {
        Vector3 e = Vector3.Cross(n0, n1);
        if (e.sqrMagnitude < 1e-4f) return dir;
        e.Normalize();
        Vector3 along = e * Vector3.Dot(dir, e);
        float m = (dir - along).magnitude;
        return (along + (inside ? n0 : -n0) * m).normalized;
    }

    // Walks dist meters from p over the surface (normal n) heading dir, folding round corners. False if it walks off
    // into the air, folds more than twice, or ends on the floor.
    private bool Walk(Vector3 p, Vector3 n, Vector3 dir, float dist, out Vector3 at, out Vector3 normal)
    {
        at = p; normal = n;
        const float Step = 0.3f;
        int folds = 0;
        while (dist > 0.001f)
        {
            float s = Mathf.Min(Step, dist);
            // An inside corner: something stands up off the surface in the way.
            if (Physics.Raycast(p + n * 0.05f, dir, out RaycastHit w, s, walls, QueryTriggerInteraction.Ignore))
            {
                if (++folds > 2 || Vector3.Dot(w.normal, n) > 0.9f) return false;
                dir = Fold(dir, n, w.normal, true);
                n = w.normal; p = w.point; dist -= w.distance;
                continue;
            }
            Vector3 q = p + dir * s;
            if (Physics.Raycast(q + n * 0.3f, -n, out RaycastHit g, 0.6f, walls, QueryTriggerInteraction.Ignore)
                && Vector3.Dot(g.normal, n) > 0.95f && Mathf.Abs(Vector3.Dot(n, g.point - p)) < 0.05f)
            {
                p = g.point; dist -= s;
                continue;
            }
            // An outside corner: the surface ends; look for the face round the edge.
            if (++folds > 2) return false;
            if (!Physics.Raycast(q - n * 0.15f + dir * 0.2f, -dir, out RaycastHit c, 0.5f, walls, QueryTriggerInteraction.Ignore)
                || Vector3.Dot(c.normal, dir) < 0.7f) return false;
            dir = Fold(dir, n, c.normal, false);
            n = c.normal; p = c.point; dist -= s * 0.5f;
        }
        if (n.y > 0.5f) return false;
        at = p; normal = n;
        return true;
    }

    private static bool SameSurface(Vector3 pa, Vector3 na, Vector3 pb, Vector3 nb)
        => Vector3.Dot(na, nb) > 0.95f && Mathf.Abs(Vector3.Dot(na, pb - pa)) < 0.05f;

    // Lays one constellation flat round centre on its surface (normal, with a and b its across and up), size meters
    // across. False (and nothing added) if too few of its stars land in sight, or it wouldn't fit in the arrays.
    private bool Lay(Sky sky, Vector3 centre, Vector3 normal, Vector3 a, Vector3 b, float size, Vector3 eye, float when)
    {
        if (_figCount >= MaxFigs) return false;
        int n = sky.stars.Length;
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (var st in sky.stars) { min = Vector2.Min(min, st); max = Vector2.Max(max, st); }
        Vector2 mid = (min + max) * 0.5f;
        float scale = size / Mathf.Max(0.01f, Mathf.Max(max.x - min.x, max.y - min.y));
        bool At(Vector2 f, out Vector3 at, out Vector3 nAt)
        {
            Vector2 v = (f - mid) * scale;
            at = centre; nAt = normal;
            if (v.sqrMagnitude < 1e-6f) return true;
            return Walk(centre, normal, (a * v.x + b * v.y).normalized, v.magnitude, out at, out nAt);
        }

        var pos = new Vector3[n]; var nor = new Vector3[n]; var landed = new bool[n];
        int good = 0;
        for (int i = 0; i < n; i++)
        {
            landed[i] = At(sky.stars[i], out pos[i], out nor[i])
                && !Physics.Linecast(eye, pos[i] + nor[i] * 0.05f, walls, QueryTriggerInteraction.Ignore);
            if (landed[i]) good++;
        }
        if (good < Mathf.CeilToInt(n * 0.75f)) return false;

        // The lines, cut where they fold onto another surface: each piece runs between points on one surface.
        var pieces = new List<(Vector3 a, Vector3 na, int ia, Vector3 b, Vector3 nb, int ib)>();   // ia/ib: star index, or -1 for an unseen point
        for (int j = 0; j + 1 < sky.lines.Length; j += 2)
        {
            int i0 = sky.lines[j], i1 = sky.lines[j + 1];
            if (!landed[i0] || !landed[i1]) continue;
            Vector2 f0 = sky.stars[i0], f1 = sky.stars[i1];
            const int Steps = 8;
            var mine = new List<(Vector3, Vector3, int, Vector3, Vector3, int)>();
            Vector3 pPrev = pos[i0], nPrev = nor[i0], runStart = pos[i0], runN = nor[i0];
            float tPrev = 0f;
            int runI = i0;
            bool dropped = false;
            for (int k = 1; k <= Steps; k++)
            {
                float t = (float)k / Steps;
                Vector3 ph, nh;
                if (k == Steps) { ph = pos[i1]; nh = nor[i1]; }
                else if (!At(Vector2.Lerp(f0, f1, t), out ph, out nh)) { dropped = true; break; }
                if (SameSurface(pPrev, nPrev, ph, nh)) { pPrev = ph; nPrev = nh; tPrev = t; continue; }
                // It folds between tPrev and t: close in on the edge, then go on from the far side of it.
                Vector3 loP = pPrev, loN = nPrev, hiP = ph, hiN = nh;
                float ta = tPrev, tb = t;
                for (int it = 0; it < 7; it++)
                {
                    float m = (ta + tb) * 0.5f;
                    if (!At(Vector2.Lerp(f0, f1, m), out Vector3 pm, out Vector3 nm)) { tb = m; continue; }
                    if (SameSurface(loP, loN, pm, nm)) { loP = pm; loN = nm; ta = m; } else { hiP = pm; hiN = nm; tb = m; }
                }
                mine.Add((runStart, runN, runI, loP, loN, -1));
                runStart = hiP; runN = hiN; runI = -1;
                pPrev = ph; nPrev = nh; tPrev = t;
            }
            if (dropped) continue;
            mine.Add((runStart, runN, runI, pos[i1], nor[i1], i1));
            foreach (var piece in mine) pieces.Add(piece);
        }
        int unseen = 0;
        foreach (var pc in pieces) { if (pc.ia < 0) unseen++; if (pc.ib < 0) unseen++; }
        if (_ptCount + good + unseen > MaxPts || _lineCount + pieces.Count > MaxLines) return false;

        int ptStart = _ptCount, lineStart = _lineCount;
        var index = new int[n];
        for (int i = 0; i < n; i++)
        {
            index[i] = -1;
            if (!landed[i]) continue;
            float lands = when + i * 0.018f;
            index[i] = Add(pos[i], nor[i], sky.stars[i].z, lands);
            _sources.Add((pos[i], nor[i]));
            Fly(pos[i] + nor[i] * 0.1f, lands);
        }
        foreach (var pc in pieces)
        {
            int p = pc.ia >= 0 ? index[pc.ia] : Add(pc.a, pc.na, -1f, when);
            int q = pc.ib >= 0 ? index[pc.ib] : Add(pc.b, pc.nb, -1f, when);
            _lines[_lineCount++] = new Vector4(p, q, when + n * 0.018f * 0.5f, 0f);
        }
        // Its bounding sphere, with room for the stars' glow.
        Vector3 sum = Vector3.zero;
        for (int i = ptStart; i < _ptCount; i++) sum += (Vector3)_pts[i];
        Vector3 cen = sum / Mathf.Max(1, _ptCount - ptStart);
        float r = 0f;
        for (int i = ptStart; i < _ptCount; i++) r = Mathf.Max(r, Vector3.Distance(cen, _pts[i]));
        _figs[_figCount] = new Vector4(cen.x, cen.y, cen.z, r + 1.5f);
        _spans[_figCount] = new Vector4(ptStart, _ptCount, lineStart, _lineCount);
        _figCount++;
        return true;
    }

    // One point for the shader: a star (brightness 0-2), or -1 for an unseen point a line bends through.
    private int Add(Vector3 at, Vector3 normal, float mag, float when)
    {
        _pts[_ptCount] = new Vector4(at.x, at.y, at.z, when);
        _mags[_ptCount >> 2][_ptCount & 3] = mag;
        _ptNormals.Add(normal);
        return _ptCount++;
    }

    // ---- The enemies ----

    // Everyone within range that nothing hides from you, nearest first; then each joined to its nearest neighbour
    // already in the constellation (a tree, so it reads as one figure).
    private void PickTargets()
    {
        _targets.Clear();
        _owed.Clear();
        _links.Clear();
        Vector3 me = _weapon.Eye.position;
        foreach (var e in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (e.IsDead) continue;
            Vector3 body = BodyOf(e);
            bool far = Vector3.Distance(me, body) > range;
            bool hidden = !far && Physics.Linecast(me, body, walls, QueryTriggerInteraction.Ignore);
            if (far || hidden) continue;
            _targets.Add(e);
        }
        _targets.Sort((x, y) => Vector3.Distance(me, BodyOf(x)).CompareTo(Vector3.Distance(me, BodyOf(y))));
        for (int i = 1; i < _targets.Count; i++)
        {
            int best = 0; float bd = float.MaxValue;
            for (int j = 0; j < i; j++)
            {
                float d = (BodyOf(_targets[i]) - BodyOf(_targets[j])).sqrMagnitude;
                if (d < bd) { bd = d; best = j; }
            }
            _links.Add((best, i));
        }
        foreach (var e in _targets)
        {
            var r = NewSprite("EnemyStar", _starFrames[_starFrames.Length - 1]);
            r.sortingOrder = _sortBase + 3;
            _enemyStars.Add(r);
        }
        foreach (var l in _links)
        {
            var edge = NewSprite("StarLinkEdge", Pixel());
            edge.color = teal; edge.sortingOrder = _sortBase;
            var core = NewSprite("StarLink", Pixel());
            core.color = mid; core.sortingOrder = _sortBase + 1;
            _linkLines.Add((edge, core));
        }
    }

    private void FireHail()
    {
        if (_targets.Count == 0 || _sources.Count == 0 || _weapon.ShotPrefab == null) return;
        int ti = Random.Range(0, _targets.Count);
        Enemy target = _targets[ti];
        if (target == null) return;
        Vector3 body = BodyOf(target) + Random.insideUnitSphere * 0.25f;
        // From a star that can see it.
        for (int tries = 0; tries < 6; tries++)
        {
            var (at, normal) = _sources[Random.Range(0, _sources.Count)];
            Vector3 from = at + normal * 0.15f;
            if (Physics.Linecast(from, body, walls, QueryTriggerInteraction.Ignore)) continue;
            // Not past your face: a shard close to the camera fills the screen.
            Vector3 cam = Camera.main != null ? Camera.main.transform.position : _weapon.Eye.position;
            Vector3 seg = body - from;
            float along = Mathf.Clamp01(Vector3.Dot(cam - from, seg) / Mathf.Max(0.001f, seg.sqrMagnitude));
            if (Vector3.Distance(cam, from + seg * along) < 2.5f) continue;
            var shot = Instantiate(_weapon.ShotPrefab, from, Quaternion.LookRotation(body - from));
            var proj = shot.GetComponent<Projectile>();
            if (proj == null) { Destroy(shot); return; }
            shot.transform.localScale *= hailScale;
            foreach (var r in shot.GetComponentsInChildren<SpriteRenderer>()) r.color = hailTint;
            // No halo on the hail: dozens of them together were big teal blobs over everything.
            var haloChild = shot.transform.Find("Halo");
            if (haloChild != null) haloChild.gameObject.SetActive(false);
            Vector3 way = (body - from).normalized;
            Enemy e = target;
            proj.Initialize(from, body, hailSpeed, () => Hit(e, body, way));
            proj.RealTime = true;
            return;
        }
    }

    private void Hit(Enemy enemy, Vector3 at, Vector3 way)
    {
        if (enemy == null || enemy.IsDead) return;
        _owed.TryGetValue(enemy, out var owed);
        _owed[enemy] = (owed.damage + hailDamage, way);
        enemy.TakeDamage(0f, at, way, hailForce);   // staggered and pushed, not yet hurt
        enemy.Wince(1.5f);
        enemy.HitPop(0.3f, (Random.value < 0.5f ? -1f : 1f) * Random.Range(6f, 14f), 0.3f);
        ScreenShake.Add(hitShake);
    }

    // ---- The wave (Alex, 2026-12-28) ----

    // Rings out from where you stand (Alex, 2026-12-29: in addition to the sky, which stays up): a dithered dome of
    // stars blasting out, a shell of star sprites flying with it (each stopping at the first wall), and the enemies in
    // sight, each hit hard as the dome reaches it.
    private void StartWave()
    {
        _targets.Clear();
        _waveHit.Clear();
        _waveAt = _weapon.Eye.position;
        foreach (var e in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (e.IsDead) continue;
            Vector3 body = BodyOf(e);
            if (Vector3.Distance(_waveAt, body) > range || Physics.Linecast(_waveAt, body, walls, QueryTriggerInteraction.Ignore)) continue;
            _targets.Add(e);
        }
        ScreenShake.Add(castShake);
        _weapon.PlayCastEffectsNoKick();
        _flashUntil = Time.unscaledTime + 0.06f;
        for (int k = 0; k < waveStars; k++)
        {
            float turn = (k + Random.value) / waveStars * 360f;
            Vector3 dir = Quaternion.AngleAxis(turn, Vector3.up) * Vector3.forward;
            dir = (dir + Vector3.up * Random.Range(-0.35f, 0.5f)).normalized;
            Vector3 from = _waveAt + Vector3.down * Random.Range(-0.2f, 0.6f);
            float reach = Physics.Raycast(from, dir, out RaycastHit hit, range, walls, QueryTriggerInteraction.Ignore) ? hit.distance : range;
            var s = AddSpark(from + dir * 0.6f, Random.Range(1, 4));
            s.v = dir * waveSpeed; s.glide = true;
            s.life = Mathf.Max(0.05f, (reach - 0.6f) / waveSpeed);
        }
        // The dome itself, and a fainter one trailing it.
        // The ring wall itself, front edge level with the hits, and a lower, fainter one trailing it.
        float time = (range + 3f) / waveSpeed;
        _domes.Add(NewDome(_waveAt, 1.2f, range + 3f, waveHeight, time, 1f, true));
        _domes.Add(NewDome(_waveAt, 1f, range, waveHeight * 0.5f, time + 0.2f, 0.5f, true));
    }

    // The front reaches an enemy: a heavy hit and a push away from you, and anything left weak shatters.
    private void WaveHit(Enemy e)
    {
        if (e.IsDead) return;
        Vector3 body = BodyOf(e);
        Vector3 way = (Vector3.ProjectOnPlane(body - _waveAt, Vector3.up).normalized + Vector3.up * 0.25f).normalized;
        float damage = waveDamage;
        if (e.Health - damage < e.MaxHealth * shatterBelow) damage = Mathf.Max(damage, e.Health + 1f);
        // Thrown by it like the push (Alex, 2026-12-29: one big star on the front didn't read as a hit), with a pop and
        // a tip in real time so it shows straight away in the slow motion.
        var sprite = e.GetComponentInChildren<SpriteRenderer>();
        Bounds look = sprite != null ? sprite.bounds : new Bounds(body, Vector3.one);
        Vector3 flat = Vector3.ProjectOnPlane(way, Vector3.up).normalized;
        e.Throw(flat * waveThrow + Vector3.up * waveLift, damage);
        if (!e.IsDead) { e.Wince(2f); e.HitPop(0.5f, (Random.value < 0.5f ? -1f : 1f) * Random.Range(14f, 24f), 0.4f); }
        ScreenShake.Add(burstShake);
        _flashUntil = Time.unscaledTime + 0.05f;
        // Hit by a swarm of sparkles (Alex, 2026-12-29: one colour of big stars didn't read): they streak in off the
        // wave from your side and pepper its whole body, each flickering where it lands, then a spray of every colour
        // bursts off it and on outward, with a ring popping off its feet.
        Vector3 toMe = Vector3.ProjectOnPlane(_waveAt - body, Vector3.up).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, toMe);
        Vector3 Somewhere() => new Vector3(Random.Range(look.min.x, look.max.x), Random.Range(look.min.y, look.max.y), Random.Range(look.min.z, look.max.z));
        float now = Time.unscaledTime;
        for (int k = 0; k < 18; k++)
        {
            Vector3 to = Somewhere();
            to += CameraSide(to) * 0.4f;
            var s = AddSpark(to, Random.Range(0, 3));
            s.fly = true; s.glide = true;
            s.from = to + toMe * Random.Range(2f, 4f) + side * Random.Range(-2f, 2f) + Vector3.up * Random.Range(-0.6f, 1.2f);
            s.via = Vector3.Lerp(s.from, to, 0.5f) + Random.onUnitSphere * 0.6f;
            s.to = to;
            s.t0 = now + Random.Range(0f, 0.08f);
            s.t1 = s.t0 + Random.Range(0.07f, 0.12f);
            s.tint = HitColour();
            s.life = s.t1 - now + 0.01f;
        }
        for (int k = 0; k < 16; k++)
        {
            Vector3 at = Somewhere();
            var s = AddSpark(at + CameraSide(at) * 0.45f, Random.Range(0, 3));
            s.pin = true;
            s.wait = Random.Range(0.06f, 0.16f);
            s.r.enabled = false;
            s.life = Random.Range(0.15f, 0.35f);
            s.tint = HitColour();
        }
        _domes.Add(NewDome(body, 0.2f, 2.6f * Mathf.Max(1f, e.Size), 1.4f * Mathf.Max(1f, e.Size), 0.32f, 1f, false));
        for (int k = 0; k < 40; k++)
        {
            Vector3 at = Somewhere();
            var s = AddSpark(at + CameraSide(at) * 0.4f, Random.Range(0, 3));
            s.wait = Random.Range(0.08f, 0.14f);
            s.r.enabled = false;
            s.v = way * Random.Range(4f, 13f) + Random.onUnitSphere * 6f + Vector3.up * 3f;
            s.life = Random.Range(0.35f, 0.9f);
            s.tint = HitColour();
        }
        var sr = _weapon.ShotPrefab != null ? _weapon.ShotPrefab.GetComponentInChildren<SpriteRenderer>() : null;
        if (sr != null) ShardHit.Spawn(body, way, Vector3.zero, sr.sharedMaterial, 0, sr.sortingLayerID, 16f, _starFrames, burstChips * 2, 0f);
    }

    private void StartBurn()
    {
        // Sparks racing back and forth along the enemies' lines.
        for (int l = 0; l < _links.Count; l++)
            for (int k = 0; k < 3; k++)
            {
                var s = AddSpark(Vector3.zero, 2);
                s.bolt = true; s.line = l; s.along = k / 3f; s.speed = Random.Range(1.6f, 2.6f) * (k % 2 == 0 ? 1f : -1f);
                s.life = burnTime + 0.1f;
            }
    }

    private void Burst(int i)
    {
        Enemy e = _targets[i];
        if (i < _enemyStars.Count && _enemyStars[i] != null) _enemyStars[i].enabled = false;
        if (e == null) return;
        Vector3 body = BodyOf(e);
        Vector3 way = _owed.TryGetValue(e, out var owed) ? owed.way : (body - _weapon.Eye.position).normalized;
        if (!e.IsDead) e.TakeDamage(owed.damage + burstDamage, body, way, releaseForce);
        ScreenShake.Add(burstShake);
        // A star bursting open on it, and shards flung off.
        var big = AddSpark(body + CameraSide(body) * 0.5f, 0);
        big.life = 0.3f; big.size = 1f;
        for (int k = 0; k < 14; k++)
        {
            var s = AddSpark(body + CameraSide(body) * 0.4f, Random.Range(0, 3));
            s.v = Random.onUnitSphere * Random.Range(3f, 8f) + Vector3.up * 2f;
            s.life = Random.Range(0.35f, 0.7f);
        }
        var sr = _weapon.ShotPrefab != null ? _weapon.ShotPrefab.GetComponentInChildren<SpriteRenderer>() : null;
        if (sr != null) ShardHit.Spawn(body, way, Vector3.zero, sr.sharedMaterial, 0, sr.sortingLayerID, 13f, _starFrames, burstChips, 0f);
    }

    // ---- Drawing ----

    private void DrawLinks()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        bool burning = _beat == Beat.Burn || (_beat == Beat.Release && Time.unscaledTime < _flashUntil + 0.2f);
        for (int i = 0; i < _enemyStars.Count; i++)
        {
            var r = _enemyStars[i];
            if (r == null || !r.enabled) continue;
            Enemy e = i < _targets.Count ? _targets[i] : null;
            if (e == null) { r.enabled = false; continue; }
            Vector3 body = BodyOf(e);
            float near = Vector3.Distance(cam.transform.position, body);
            r.transform.position = body + CameraSide(body) * Mathf.Min(0.5f, near * 0.15f);
            if (near < 2f) { r.enabled = false; continue; }   // right beside you: in your face
            r.transform.rotation = cam.transform.rotation;
            // Opens over the join, then twinkles; bigger while burning.
            float open = _beat == Beat.Join ? Mathf.Clamp01(_beatAge / (joinTime * 0.6f)) : 1f;
            int frame = Mathf.Clamp(Mathf.FloorToInt(open * (_starFrames.Length - 1)), 0, _starFrames.Length - 1);
            if (open >= 1f && Mathf.Sin(Time.unscaledTime * 9f + i) < -0.3f) frame = _starFrames.Length - 2;
            r.sprite = _starFrames[frame];
            float dist = Vector3.Distance(cam.transform.position, r.transform.position);
            r.transform.localScale = Vector3.one * Mathf.Max(1.5f, dist * 0.17f) * (burning ? 1.3f : 1f);
        }
        for (int l = 0; l < _links.Count && l < _linkLines.Count; l++)
        {
            var (edge, core) = _linkLines[l];
            Enemy a = _targets[_links[l].a], b = _targets[_links[l].b];
            bool on = a != null && b != null && _beat != Beat.Idle && (_beat != Beat.Join || _beatAge > joinTime * 0.4f)
                      && !(_beat == Beat.Release && (_burstNext > _links[l].a || _burstNext > _links[l].b));
            edge.enabled = core.enabled = on;
            if (!on) continue;
            Vector3 pa = BodyOf(a), pb = BodyOf(b);
            float drawn = _beat == Beat.Join ? Mathf.Clamp01((_beatAge - joinTime * 0.4f) / (joinTime * 0.5f)) : 1f;
            pb = Vector3.Lerp(pa, pb, drawn);
            float px = Vector3.Distance(cam.transform.position, (pa + pb) * 0.5f) * 0.0045f;   // about one game pixel
            Line(edge, pa, pb, px * (burning ? 5f : 3f), cam);
            Line(core, pa, pb, px * (burning ? 2.5f : 1f), cam);
            core.color = burning ? pale : mid;
        }
    }

    private static void Line(SpriteRenderer r, Vector3 a, Vector3 b, float width, Camera cam)
    {
        Vector3 mid = (a + b) * 0.5f, along = b - a;
        Vector3 fwd = (mid - cam.transform.position).normalized;
        Vector3 up = Vector3.ProjectOnPlane(along, fwd);
        if (up.sqrMagnitude < 1e-6f) up = cam.transform.up;
        r.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(fwd, up.normalized));
        r.transform.localScale = new Vector3(width, along.magnitude, 1f);
    }

    // Where the amulet's gem looks to be, as a point in the world: it's drawn by the weapon camera (its own field of
    // view), so find it on screen there, then put that screen spot a little way out in front of the main camera.
    private Vector3 AmuletInWorld(Vector3 me, Transform eye)
    {
        Camera main = Camera.main;
        var sr = GetComponent<SpriteRenderer>();
        if (main != null && sr != null)
        {
            Camera wc = null;
            foreach (var cam in Camera.allCameras)
                if (cam != main && (cam.cullingMask & (1 << gameObject.layer)) != 0) { wc = cam; break; }
            if (wc != null)
            {
                Vector3 v = wc.WorldToViewportPoint(sr.bounds.center);   // the crystal: the cord is drawn by children
                if (v.z > 0f) return main.ViewportToWorldPoint(new Vector3(v.x, v.y, 1.2f));
            }
        }
        return me + eye.forward * 0.6f + eye.right * 0.22f - eye.up * 0.25f;
    }

    // A star flying out from the amulet, arriving at its place on the wall at `lands` (when the shader opens it there).
    private void Fly(Vector3 to, float lands)
    {
        if (_starFrames == null) return;
        var s = AddSpark(_flyFrom, Random.Range(1, 3));
        s.fly = true; s.from = _flyFrom; s.to = to;
        s.t1 = lands; s.t0 = lands - flyTime * Random.Range(0.8f, 1.15f);
        // Curving out a little on the way, each its own way.
        s.via = Vector3.Lerp(_flyFrom, to, 0.35f) + Random.onUnitSphere * Vector3.Distance(_flyFrom, to) * 0.2f;
        s.life = s.t1 - Time.unscaledTime + 0.02f;
        s.r.enabled = false;
    }

    // A ring wall of stars (StarDome.shader on an open cylinder; Alex, 2026-12-29: partial height, running out across
    // the floor like the push, rather than a dome over you). Grows from r0 to r1 meters over life real seconds, at an
    // even speed (to meet the enemies as they're hit) or fastest at the start, thinning out as it goes.
    private class Dome { public Transform t; public MeshRenderer r; public Vector3 feet; public float r0, r1, height, life, age, strength, spin, count; public bool even; }
    private readonly List<Dome> _domes = new List<Dome>();
    private static Material _domeMat;
    private static Mesh _ringMesh;
    private static MaterialPropertyBlock _domeBlock;
    private static readonly int RingId = Shader.PropertyToID("_Ring"), ShapeId = Shader.PropertyToID("_Shape");

    private static Mesh RingMesh()
    {
        if (_ringMesh != null) return _ringMesh;
        const int N = 96;
        var v = new Vector3[(N + 1) * 2];
        var t = new int[N * 6];
        for (int i = 0; i <= N; i++)
        {
            float a = i * Mathf.PI * 2f / N;
            v[i * 2] = new Vector3(Mathf.Cos(a), -10f, Mathf.Sin(a));   // well below: it carries on down off ledges
            v[i * 2 + 1] = new Vector3(Mathf.Cos(a), 1f, Mathf.Sin(a));
        }
        for (int i = 0; i < N; i++)
        {
            int k = i * 2;
            t[i * 6] = k; t[i * 6 + 1] = k + 1; t[i * 6 + 2] = k + 2;
            t[i * 6 + 3] = k + 1; t[i * 6 + 4] = k + 3; t[i * 6 + 5] = k + 2;
        }
        _ringMesh = new Mesh { name = "StarRing", vertices = v, triangles = t };
        _ringMesh.bounds = new Bounds(new Vector3(0f, -4.5f, 0f), new Vector3(2f, 11f, 2f));
        return _ringMesh;
    }

    // The floor under a point (or the point itself, lowered a little, if there's none close).
    private Vector3 FeetUnder(Vector3 at)
    {
        if (Physics.Raycast(at + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 6f, walls, QueryTriggerInteraction.Ignore)) return hit.point;
        return at - Vector3.up * 1.5f;
    }

    private Dome NewDome(Vector3 at, float r0, float r1, float height, float life, float strength, bool even)
    {
        if (_domeMat == null) _domeMat = Resources.Load<Material>("StarDome");
        var go = new GameObject("StarRing");
        go.AddComponent<MeshFilter>().sharedMesh = RingMesh();
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = _domeMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (_domeMat == null) r.enabled = false;
        Vector3 feet = FeetUnder(at);
        go.transform.position = feet - Vector3.up * 0.05f;
        go.transform.localScale = new Vector3(r0, height, r0);
        // Star cells round the ring, about a meter apart once it's grown halfway; the two layers turn at about a
        // meter a second there, opposite ways.
        float count = Mathf.Max(6f, Mathf.Round(Mathf.PI * Mathf.Max(r0, r1) / 1.1f));
        float spin = 1.2f / Mathf.Max(0.5f, Mathf.Max(r0, r1) * 0.5f);
        return new Dome { t = go.transform, r = r, feet = feet, r0 = r0, r1 = r1, height = height, life = life, strength = strength, even = even, spin = spin, count = count };
    }

    private void StepDomes(float dt)
    {
        if (_domeBlock == null) _domeBlock = new MaterialPropertyBlock();
        for (int i = _domes.Count - 1; i >= 0; i--)
        {
            var d = _domes[i];
            d.age += dt;
            if (d.t == null || d.age >= d.life)
            {
                if (d.t != null) Destroy(d.t.gameObject);
                _domes.RemoveAt(i);
                continue;
            }
            float k = d.age / d.life;
            float grow = d.even ? k : 1f - (1f - k) * (1f - k);
            float radius = Mathf.Lerp(d.r0, d.r1, grow);
            float strength = d.strength * (d.even ? 1f - k * k : (1f - k) * (1f - k));
            float height = d.height * (d.even ? 1f - 0.35f * k : 1f);
            d.t.localScale = new Vector3(radius, height, radius);
            _domeBlock.SetVector(RingId, new Vector4(d.feet.x, d.feet.y, d.feet.z, radius));
            _domeBlock.SetVector(ShapeId, new Vector4(height, strength, d.age * d.spin, d.count));
            d.r.SetPropertyBlock(_domeBlock);
        }
    }

    // The colours a hit throws: the amulet's teals from white to deep, with ice blue and a pale gold glint.
    private Color HitColour()
    {
        float r = Random.value;
        if (r < 0.18f) return Color.white;
        if (r < 0.36f) return pale;
        if (r < 0.54f) return mid;
        if (r < 0.70f) return teal;
        if (r < 0.80f) return deep;
        if (r < 0.92f) return new Color32(150, 215, 255, 255);
        return new Color32(255, 236, 160, 255);
    }

    private Spark AddSpark(Vector3 at, int frame)
    {
        var r = NewSprite("Starlet", _starFrames[Mathf.Clamp(frame, 0, _starFrames.Length - 1)]);
        r.sortingOrder = _sortBase + 4;
        r.transform.position = at;
        var s = new Spark { t = r.transform, r = r, life = 1f, size = 0f };
        _sparks.Add(s);
        return s;
    }

    private void StepSparks(float dt)
    {
        Camera cam = Camera.main;
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var s = _sparks[i];
            s.age += dt;
            if (s.age >= s.life || s.t == null)
            {
                if (s.t != null) Destroy(s.t.gameObject);
                _sparks.RemoveAt(i);
                continue;
            }
            if (s.wait > 0f)
            {
                s.wait -= dt;
                s.r.enabled = s.wait <= 0f;
                if (s.wait > 0f) { s.age -= dt; continue; }
            }
            if (s.pin)
            {
                // Peppered on: flickering where it landed, then gone.
                s.r.sprite = _starFrames[Mathf.Clamp((int)(s.age * 30f) % 3, 0, _starFrames.Length - 1)];
                s.r.color = s.tint;
            }
            else if (s.fly)
            {
                float now = Time.unscaledTime;
                if (now < s.t0) { s.r.enabled = false; continue; }
                s.r.enabled = true;
                float k = Mathf.Clamp01((now - s.t0) / Mathf.Max(0.01f, s.t1 - s.t0));
                k = 1f - (1f - k) * (1f - k);   // fast off the amulet, easing in to land
                s.t.position = Vector3.Lerp(Vector3.Lerp(s.from, s.via, k), Vector3.Lerp(s.via, s.to, k), k);
                s.r.color = s.tint.a > 0f ? s.tint : k < 0.7f ? pale : mid;
            }
            else if (s.bolt)
            {
                if (s.line >= _links.Count) continue;
                Enemy a = _targets[_links[s.line].a], b = _targets[_links[s.line].b];
                if (a == null || b == null) { s.r.enabled = false; continue; }
                s.along += s.speed * dt;
                if (s.along > 1f) { s.along = 2f - s.along; s.speed = -s.speed; }
                if (s.along < 0f) { s.along = -s.along; s.speed = -s.speed; }
                Vector3 p = Vector3.Lerp(BodyOf(a), BodyOf(b), s.along);
                s.t.position = p + CameraSide(p) * 0.6f;
                s.r.sprite = _starFrames[2 + (int)(s.age * 12f) % 2];
            }
            else if (s.size > 0f)
            {
                // The burst: a star opening huge, then gone.
                float k = s.age / s.life;
                s.r.sprite = _starFrames[_starFrames.Length - 1];
                s.size = 1f + k * 3f;
                s.r.color = Color.Lerp(pale, teal, k);
            }
            else
            {
                if (!s.glide) s.v += Vector3.down * 9f * dt;
                s.t.position += s.v * dt;
                float k = s.age / s.life;
                s.r.color = s.tint.a > 0f ? (k < 0.6f ? s.tint : Color.Lerp(s.tint, deep, (k - 0.6f) / 0.4f)) : k < 0.4f ? pale : k < 0.75f ? mid : teal;
            }
            if (cam != null)
            {
                s.t.rotation = cam.transform.rotation;
                float dist = Vector3.Distance(cam.transform.position, s.t.position);
                s.t.localScale = Vector3.one * Mathf.Max(0.8f, dist * (s.bolt ? 0.12f : 0.09f)) * (s.size > 0f ? s.size : 1f);
            }
        }
    }

    private SpriteRenderer NewSprite(string name, Sprite sprite)
    {
        var go = new GameObject(name);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        if (_material != null) r.sharedMaterial = _material;
        r.sortingLayerID = _sortLayer;
        return r;
    }

    private static Sprite Pixel()
    {
        if (_pixel != null) return _pixel;
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        tex.SetPixel(0, 0, Color.white); tex.Apply();
        _pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        return _pixel;
    }

    // Four-pointed stars, as the amulet's sparkles: a dot, then arms of 1 to 5, the longest with diagonal glints.
    // 13x13 at 16 pixels a meter: the largest is 0.8 m across before it's scaled with distance.
    private void BuildStars()
    {
        const int S = 13, M = 6;
        Color32 core = pale, arm = mid, tip = teal, glint = deep;
        _starFrames = new Sprite[6];
        for (int i = 0; i < 6; i++)
        {
            var f = new Color32[S * S];
            f[M * S + M] = i == 0 ? arm : core;
            for (int d = 1; d <= i; d++)
            {
                Color32 c = d == i ? tip : d == 1 ? core : arm;
                f[M * S + M + d] = f[M * S + M - d] = f[(M + d) * S + M] = f[(M - d) * S + M] = c;
            }
            if (i >= 3) f[(M + 1) * S + M + 1] = f[(M - 1) * S + M - 1] = f[(M + 1) * S + M - 1] = f[(M - 1) * S + M + 1] = i >= 5 ? tip : glint;
            // The big ones sit in a dithered glow, so they read over an enemy.
            if (i >= 4)
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float r = Mathf.Sqrt((x - M) * (x - M) + (y - M) * (y - M));
                        if (f[y * S + x].a == 0 && r < 6.2f && ((x + y) & 1) == 0) f[y * S + x] = r < 3.5f ? tip : glint;
                    }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(f); tex.Apply();
            _starFrames[i] = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect);
        }
    }

    private static Vector3 CameraSide(Vector3 at)
    {
        Camera cam = Camera.main;
        Vector3 toCam = cam != null ? cam.transform.position - at : Vector3.back;
        return toCam.sqrMagnitude > 0.0001f ? toCam.normalized : Vector3.back;
    }

    private static Vector3 BodyOf(Enemy enemy)
    {
        var body = enemy.GetComponentInChildren<Collider>();
        return body != null ? body.bounds.center : enemy.transform.position + Vector3.up;
    }

    private void Finish(bool cut)
    {
        Shader.SetGlobalFloat(DarkId, 0f);
        Shader.SetGlobalFloat(StyleId, 0f);
        Shader.SetGlobalVector(CountsId, Vector4.zero);
        Shader.SetGlobalVector(SpreadId, Vector4.zero);
        Shader.SetGlobalVector(WaveId, Vector4.zero);
        if (_life != null) _life.Surge = 0f;
        foreach (var r in _enemyStars) if (r != null) Destroy(r.gameObject);
        _enemyStars.Clear();
        foreach (var (edge, core) in _linkLines) { if (edge != null) Destroy(edge.gameObject); if (core != null) Destroy(core.gameObject); }
        _linkLines.Clear();
        foreach (var s in _sparks) if (s.t != null) Destroy(s.t.gameObject);
        _sparks.Clear();
        foreach (var d in _domes) if (d.t != null) Destroy(d.t.gameObject);
        _domes.Clear();
        // Anything still owed (cut short) is paid now, so a special that's interrupted still counts.
        foreach (var o in new List<KeyValuePair<Enemy, (float damage, Vector3 way)>>(_owed))
            if (o.Key != null && !o.Key.IsDead && cut && o.Value.damage > 0f) o.Key.TakeDamage(o.Value.damage, BodyOf(o.Key), o.Value.way, 0f);
        _owed.Clear();
        if (cut && _beat != Beat.Idle) SlowMotion.Play(slowScale, 0f, 0.05f);
        _beat = Beat.Idle;
    }
}
