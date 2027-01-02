using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The book's special, Rune Torrent (Alex, 2026-12-27): its own shot turned up to 11 for a couple of seconds.
/// Mechanically unlike the other two, which find every enemy for you: here you aim. The Heavy action (Q, middle
/// mouse, left trigger) spends a full mana bar. Timed in real seconds while the game is slowed:
///   1. Gather: the level goes dark (the crimson staff's dither, but with gold runes raining down the walls), gold rune marks
///      scorch into the walls around you, the book rises and its orbit spins up, widens and flickers white.
///   2. Torrent: the book fires by itself, a stream of runes twice the size that hit far harder and push far
///      further. They fly in real time, so they tear across the slowed room. All you do is aim. Nothing is spent.
///   3. Release: time snaps back with a big shake and the dark lifts.
/// Goes on the book, next to its MachineGun (and BookRunes). Only works while the book is in hand.
/// </summary>
public class RuneTorrent : MonoBehaviour
{
    [SerializeField] private float cost = 100f;

    [Header("Gather")]
    [SerializeField] private float gatherTime = 0.6f;
    [Tooltip("Gold rune marks scorched into the walls around you as it gathers.")]
    [SerializeField, Range(0, 30)] private int wallMarks = 14;
    [Tooltip("How far away walls can be to get one, in meters.")]
    [SerializeField] private float markReach = 14f;
    [Tooltip("How many times a normal shot's size the wall marks are.")]
    [SerializeField] private float markScale = 3f;
    [Tooltip("The faint rings that sweep in across the dark level.")]
    [SerializeField] private Color ringColor = new Color32(84, 60, 10, 255);
    public enum Ceiling { RuneRings, Twinkle, GoldLines }
    [Tooltip("What the ceiling does in the dark (trying them, 2026-12-27). L cycles them during Play in the Editor.")]
    [SerializeField] private Ceiling ceiling = Ceiling.RuneRings;
    [Tooltip("How far the book is lifted while it plays.")]
    [SerializeField] private Vector3 raise = new Vector3(0f, 0.12f, 0f);

    [Header("Torrent")]
    [Tooltip("Real seconds it fires for.")]
    [SerializeField] private float torrentTime = 4f;
    [Tooltip("Runes a real second.")]
    [SerializeField] private float rate = 20f;
    [SerializeField] private float damage = 25f;
    [SerializeField] private float force = 400f;
    [Tooltip("How much bigger than a normal shot.")]
    [SerializeField] private float scale = 2f;
    [Tooltip("How far a rune strays from the aim, in degrees.")]
    [SerializeField] private float spread = 1.5f;

    [Header("Feel")]
    [SerializeField, Range(0.05f, 1f)] private float slowScale = 0.3f;
    [SerializeField] private float slowEase = 0.35f;
    [SerializeField] private float releaseTime = 0.45f;
    [SerializeField, Range(0f, 1f)] private float castShake = 0.3f;
    [SerializeField, Range(0f, 1f)] private float shotShake = 0.06f;
    [SerializeField, Range(0f, 1f)] private float releaseShake = 1f;
    [SerializeField] private LayerMask walls = 1 << 3;

    private enum Beat { Idle, Gather, Torrent, Release }

    private static readonly int DarkId = Shader.PropertyToID("_CrimsonDark"), AtId = Shader.PropertyToID("_CrimsonAt"),
        RingId = Shader.PropertyToID("_CrimsonRing"), StyleId = Shader.PropertyToID("_DarkStyle"),
        GlyphsId = Shader.PropertyToID("_RuneGlyphs"), CeilId = Shader.PropertyToID("_CeilStyle");
    private static Texture2D _glyphs;

    private Weapon _weapon;
    private MachineGun _gun;
    private BookRunes _runes;
    private InputAction _special;
    private Beat _beat;
    private float _beatAge, _shotDue, _markDue;
    private int _marksMade;

    public bool Busy => _beat != Beat.Idle;

    private void Awake()
    {
        _weapon = GetComponent<Weapon>();
        _gun = GetComponent<MachineGun>();
        _runes = GetComponent<BookRunes>();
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
#if UNITY_EDITOR
        var kb = Keyboard.current;
        if (kb != null && kb.lKey.wasPressedThisFrame) { ceiling = (Ceiling)(((int)ceiling + 1) % 3); Debug.Log("Rune Torrent ceiling: " + ceiling); }
#endif
        Shader.SetGlobalFloat(CeilId, (float)ceiling);
        if (PauseManager.IsPaused) return;
        Step(Time.unscaledDeltaTime);
    }

    /// <summary>Casts it now if there's the mana. Public so tests can call it.</summary>
    public bool TryCast()
    {
        if (Busy || _weapon == null || _weapon.Eye == null) return false;
        if (_weapon._playerStats == null || !_weapon._playerStats.SpendOnSpecial(cost)) return false;
        _weapon.StartCoroutine(_weapon.RaiseRoutine(raise, 0.18f, gatherTime + torrentTime, 0.35f));
        if (_gun != null) _gun.Held = true;
        SpecialCast.ClearShots();
        Shader.SetGlobalColor(RingId, ringColor);
        Shader.SetGlobalFloat(StyleId, 1f);   // rune rain on the walls, not the crimson staff's rings
        Shader.SetGlobalTexture(GlyphsId, Glyphs());
        ScreenShake.Add(castShake);
        SlowMotion.Play(slowScale, 30f, slowEase);   // held until the release lets it go
        _beat = Beat.Gather;
        _beatAge = 0f;
        _marksMade = 0;
        _markDue = 0f;
        return true;
    }

    private void Step(float dt)
    {
        if (_beat == Beat.Idle) return;
        _beatAge += dt;
        SpecialCast.Guard(0.4f);   // no enemy shot gets through while it plays, nor just after
        Vector3 me = _weapon.Eye.position;
        Shader.SetGlobalVector(AtId, new Vector4(me.x, me.y, me.z, Time.unscaledTime));
        switch (_beat)
        {
            case Beat.Gather:
            {
                float k = Mathf.Clamp01(_beatAge / gatherTime);
                Shader.SetGlobalFloat(DarkId, k);
                if (_runes != null) _runes.Surge = k;
                // The wall marks, spread over the gather.
                _markDue += dt * wallMarks / Mathf.Max(0.05f, gatherTime * 0.8f);
                while (_markDue >= 1f && _marksMade < wallMarks) { _markDue -= 1f; _marksMade++; ScorchWall(); }
                if (k >= 1f) { ScreenShake.Add(castShake); _shotDue = 1f; Next(Beat.Torrent); }
                break;
            }
            case Beat.Torrent:
            {
                _shotDue += dt * rate;
                while (_shotDue >= 1f) { _shotDue -= 1f; Shoot(); }
                if (_beatAge >= torrentTime) Release();
                break;
            }
            case Beat.Release:
            {
                float k = Mathf.Clamp01(_beatAge / releaseTime);
                Shader.SetGlobalFloat(DarkId, 1f - k);
                if (_runes != null) _runes.Surge = 1f - k;
                if (k >= 1f) Finish(false);
                break;
            }
        }
    }

    // The orbit's runes (BookRunes), 5x7 each, side by side, for the rune rain on the walls.
    private static Texture2D Glyphs()
    {
        if (_glyphs != null) return _glyphs;
        var g = BookRunes.Glyphs;
        _glyphs = new Texture2D(5 * g.Length, 7, TextureFormat.R8, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[5 * g.Length * 7];
        for (int i = 0; i < g.Length; i++)
        {
            string[] rows = g[i].Split('|');
            for (int y = 0; y < 7; y++)
                for (int x = 0; x < 5; x++)
                    px[(6 - y) * 5 * g.Length + i * 5 + x] = rows[y][x] == '#' ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
        }
        _glyphs.SetPixels32(px);
        _glyphs.Apply();
        return _glyphs;
    }

    private void Next(Beat beat) { _beat = beat; _beatAge = 0f; }

    private void Shoot()
    {
        Transform eye = _weapon.Eye;
        Vector3 dir = Quaternion.AngleAxis(Random.Range(-spread, spread), eye.up) *
                      Quaternion.AngleAxis(Random.Range(-spread, spread), eye.right) * eye.forward;
        _weapon.FireBonus(dir, damage, force, scale);
        ScreenShake.Add(shotShake);
    }

    // A rune mark scorched into a wall somewhere around you: the book's own shot, landing from just in front of it.
    private void ScorchWall()
    {
        GameObject prefab = _weapon.ShotPrefab;
        if (prefab == null) return;
        Vector3 eye = _weapon.Eye.position;
        for (int tries = 0; tries < 6; tries++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Cos(a), Random.Range(-0.25f, 0.35f), Mathf.Sin(a)).normalized;
            if (!Physics.Raycast(eye, dir, out RaycastHit hit, markReach, walls, QueryTriggerInteraction.Ignore)) continue;
            if (Mathf.Abs(hit.normal.y) > 0.5f || hit.distance < 2f) continue;   // walls only, not right in your face
            Vector3 from = hit.point + hit.normal * 0.4f;
            var shot = Instantiate(prefab, from, Quaternion.LookRotation(hit.point - from));
            var proj = shot.GetComponent<Projectile>();
            if (proj == null) { Destroy(shot); return; }
            shot.transform.localScale *= markScale;   // the mark is drawn at the shot's size
            proj.Initialize(from, hit.point, 20f);
            proj.RealTime = true;
            return;
        }
    }

    private void Release()
    {
        ScreenShake.Add(releaseShake);
        SlowMotion.Play(slowScale, 0f, slowEase);   // let go: ease back to full speed
        if (_gun != null) _gun.Held = false;
        Next(Beat.Release);
    }

    private void Finish(bool cut)
    {
        Shader.SetGlobalFloat(DarkId, 0f);
        Shader.SetGlobalFloat(StyleId, 0f);
        if (_runes != null) _runes.Surge = 0f;
        if (_gun != null) _gun.Held = false;
        if (cut && _beat != Beat.Idle) SlowMotion.Play(slowScale, 0f, 0.05f);
        _beat = Beat.Idle;
    }
}
