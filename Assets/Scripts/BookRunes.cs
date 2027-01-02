using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The book's charge, shown as a ring of runes around it (Alex, 2026-12-27; mockups
/// ClaudeNotes/mockups/book_charge_runes*.gif). Each rune sits in its own little gold coin. Shots spend
/// them one by one; a spent one leaves a dark empty coin, which fills back in as the book recharges.
/// The ring is a flat halo behind the book (Shape 0), a tilted orbit whose far half passes behind it
/// (Shape 1), or anything between. K cycles halo, halfway and orbit in the Editor.
/// The ring hangs off the book on a rubber band: it follows the book's place on screen through a
/// spring, so it bobs, but not exactly with it. Goes on the book, next to its MachineGun (with
/// Recharges ticked) and SpriteRenderer. It writes only the ring's own objects, never the book's
/// Transform: the ring is a sibling of the book, so the book's lean doesn't tip it either.
/// The spring works in the space above the weapon holder's dash kick (Alex, 2027-01-01: the runes showed no
/// secondary motion on a dash, because the kick moves the holder, which carried ring and book together), so a dash
/// flings the ring behind the book and it swings back.
/// The coins are drawn at twice the book's pixel resolution and move smoothly, not pixel by pixel
/// (Alex, 2026-12-27), like the crimson staff special's finer dither.
/// </summary>
public class BookRunes : MonoBehaviour
{
    [Tooltip("How many runes a full book has.")]
    [SerializeField, Range(1, 16)] private int runes = 10;

    [Header("Ring")]
    [Tooltip("0 a flat halo behind the book, 1 a tilted orbit round it. K cycles 0, 0.5 and 1 during Play in the Editor.")]
    [SerializeField, Range(0f, 1f)] private float shape = 1f;
    [Tooltip("The ring's middle, in the book's pixels from its middle.")]
    [SerializeField] private Vector2 center = new Vector2(0f, 2f);
    [Tooltip("The ring's radius, in the book's pixels.")]
    [SerializeField] private float radius = 17f;
    [Tooltip("How flat the orbit is at Shape 1 (its height over its width).")]
    [SerializeField, Range(0.1f, 1f)] private float orbitFlatness = 0.35f;
    [Tooltip("Turns a second.")]
    [SerializeField] private float spin = 0.12f;
    [Tooltip("How much darker runes are on the far side of the orbit.")]
    [SerializeField, Range(0f, 1f)] private float farDim = 0.45f;

    [Header("Rubber band")]
    [Tooltip("How hard the ring is pulled back to the book. Lower lags more.")]
    [SerializeField] private float stiffness = 45f;
    [Tooltip("How quickly its swinging dies down.")]
    [SerializeField] private float damping = 6f;
    [Tooltip("How much of the lag shows side to side (1 all of it). Up-down and in-out are kept whole (Alex, 2027-01-01: half).")]
    [SerializeField, Range(0f, 1f)] private float sideways = 0.5f;
    [Tooltip("Coin pixels per book pixel: 2 draws them at twice the book's resolution.")]
    [SerializeField, Range(1, 4)] private int resolution = 2;
    [Tooltip("Each rune's own gentle bob, in the book's pixels, and seconds for one.")]
    [SerializeField] private float bob = 0.8f;
    [SerializeField] private float bobTime = 1.6f;

    [Header("Coins")]
    [SerializeField] private Color gold = new Color32(250, 222, 110, 255);
    [SerializeField] private Color rim = new Color32(214, 150, 40, 255);
    [SerializeField] private Color inside = new Color32(40, 22, 6, 230);
    [SerializeField] private Color emptyRim = new Color32(136, 100, 38, 218);
    [Tooltip("An empty coin is only its dull rim, hollow, rather than dark inside like a full one, so it reads as an empty slot at a glance (Alex, 2026-12-28).")]
    [SerializeField] private bool emptyHollow = true;
    [SerializeField] private Color glint = new Color32(255, 255, 240, 255);
    [Tooltip("A rune coming back flashes white for this long.")]
    [SerializeField] private float refillFlash = 0.1f;

    // 5x7 runes, top row first, in coin pixels.
    internal static readonly string[] Glyphs =
    {
        "#..#.|#.#..|##.#.|#.#..|##...|#....|#....",   // fehu
        "###..|#..#.|#...#|#...#|#...#|#...#|#...#",   // ur
        "#....|##...|#.#..|#..#.|#.#..|##...|#....",   // thurisaz
        "#....|##...|#.#..|##...|#.#..|#....|#....",   // ansuz
        "###..|#..#.|#..#.|###..|#.#..|#..#.|#...#",   // raidho
        "...#.|..#..|.#...|#....|.#...|..#..|...#.",   // kenaz
        "#...#|.#.#.|.#.#.|..#..|.#.#.|.#.#.|#...#",   // gebo
        "#.#.#|.###.|..#..|..#..|..#..|..#..|..#..",   // algiz
        "..#..|.###.|#.#.#|..#..|..#..|..#..|..#..",   // tiwaz
        "...#.|..#..|.#...|..#..|...#.|..#..|.#...",   // sowilo
    };

    /// <summary>Set by the special (RuneTorrent), 0 to 1: the orbit spins up and widens, every rune is lit and they flicker white.</summary>
    public float Surge { get; set; }

    private SpriteRenderer _book;
    private MachineGun _gun;
    private float _ppu;
    private Transform _ring;
    private Vector3 _at, _vel;
    private Transform _space;   // steady space for the spring: above the dash kick, else the book's parent
    private bool _snap = true;
    private float _turn;
    private int _lastFull = -1;
    private Sprite _empty, _flash;
    private readonly List<Texture2D> _textures = new();

    private class Rune { public SpriteRenderer r; public Sprite full; public float refilledAt = -10f; }
    private readonly List<Rune> _runes = new();

    private void Awake()
    {
        _book = GetComponent<SpriteRenderer>();
        _gun = GetComponent<MachineGun>();
        if (_book == null || _book.sprite == null || _gun == null || transform.parent == null) { enabled = false; return; }
        _ppu = _book.sprite.pixelsPerUnit;
        _ring = new GameObject("BookRunes").transform;
        _ring.SetParent(transform.parent, false);
        var kick = GetComponentInParent<WeaponDashKick>();
        _space = kick != null && kick.transform.parent != null ? kick.transform.parent : transform.parent;
        _ring.gameObject.layer = gameObject.layer;
        _empty = Coin(null, true);
        _flash = Coin(null, false, true);
        for (int i = 0; i < runes; i++)
        {
            var go = new GameObject("Rune" + i);
            go.layer = gameObject.layer;
            go.transform.SetParent(_ring, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sharedMaterial = _book.sharedMaterial;
            r.sortingLayerID = _book.sortingLayerID;
            _runes.Add(new Rune { r = r, full = Coin(Glyphs[i % Glyphs.Length], false) });
        }
    }

    private void OnEnable() { _snap = true; _lastFull = -1; if (_ring != null) _ring.gameObject.SetActive(true); }
    private void OnDisable() { if (_ring != null) _ring.gameObject.SetActive(false); }

    private void OnDestroy()
    {
        if (_ring != null) Destroy(_ring.gameObject);
        foreach (var t in _textures) if (t != null) Destroy(t);
    }

    private void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime, now = Time.time;   // real time, so the spring and spin keep going in slow motion
#if UNITY_EDITOR
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.kKey.wasPressedThisFrame) shape = shape < 0.25f ? 0.5f : shape < 0.75f ? 1f : 0f;
#endif
        bool shown = _book.enabled;
        _ring.gameObject.SetActive(shown);
        if (!shown) { _snap = true; return; }

        // The rubber band: the ring chases the book's place, not its tilt, in the steady space.
        Vector3 target = _space.InverseTransformPoint(transform.position);
        if (_snap || dt <= 0f) { _at = target; _vel = Vector3.zero; _snap = false; }
        else
        {
            float step = Mathf.Min(dt, 0.05f);
            _vel += ((target - _at) * stiffness - _vel * damping) * step;
            _at += _vel * step;
        }
        Vector3 ringAt = _at;
        ringAt.x = target.x + (_at.x - target.x) * sideways;
        _ring.position = _space.TransformPoint(ringAt);
        _ring.localRotation = Quaternion.identity;
        _ring.localScale = transform.localScale;

        // How many are full: the last one goes when the book is empty.
        int full = Mathf.Clamp(Mathf.CeilToInt(_gun.Charge / Mathf.Max(1, _gun.MaxCharge) * runes - 0.001f), 0, runes);
        if (_lastFull >= 0 && full > _lastFull)
            for (int i = _lastFull; i < full; i++) _runes[i].refilledAt = now;
        _lastFull = full;

        if (Surge > 0f) full = runes;
        _turn += spin * (1f + 8f * Surge) * dt;
        float flat = Mathf.Lerp(1f, orbitFlatness, shape);
        float sx = 1f / _ppu;
        for (int i = 0; i < _runes.Count; i++)
        {
            var u = _runes[i];
            // Spent from the end of the ring backwards, so the full ones stay together.
            bool isFull = i < full;
            float a = (_turn + i / (float)runes) * Mathf.PI * 2f - Mathf.PI / 2f;
            float depth = -Mathf.Sin(a);   // the orbit's near side is at the bottom
            float r = radius * (1f + 0.25f * Surge);
            Vector2 p = center + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * flat);
            p.y += Mathf.Sin((now / Mathf.Max(0.1f, bobTime) + i * 0.37f) * Mathf.PI * 2f) * bob;
            u.r.transform.localPosition = new Vector3(p.x * sx, p.y * sx, 0f);

            // Behind the book, unless it's on the near side of a tilted ring.
            bool front = shape > 0.25f && depth > 0f;
            u.r.sortingOrder = front ? _book.sortingOrder + 1 : _book.sortingOrder - 1;
            u.r.sprite = !isFull ? _empty : now - u.refilledAt < refillFlash || Random.value < 0.06f * Surge ? _flash : u.full;
            float dim = depth < 0f ? farDim * shape * -depth : 0f;
            u.r.color = Color.Lerp(Color.white, Color.black, dim);
        }
    }

    // An 11x11 coin: dark middle, gold rim, the rune in gold with a glint. Empty: no rune, a dull rim, hollow.
    // White: the coin lit up, gold inside a white rim, for the flash as a rune comes back.
    private Sprite Coin(string glyph, bool empty, bool white = false)
    {
        const int S = 11;
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float r = Mathf.Sqrt((x - 5) * (x - 5) + (y - 5) * (y - 5));
                if (r > 5.3f) continue;
                if (empty && emptyHollow && r < 4.2f) continue;
                Color c = r < 4.2f ? inside : empty ? emptyRim : rim;
                if (white) c = r < 4.2f ? gold : glint;
                px[y * S + x] = c;
            }
        if (glyph != null)
        {
            string[] rows = glyph.Split('|');
            for (int gy = 0; gy < rows.Length; gy++)
                for (int gx = 0; gx < rows[gy].Length; gx++)
                    if (rows[gy][gx] == '#') px[(8 - gy) * S + 3 + gx] = gold;
            px[9 * S + 2] = glint;
        }
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply();
        _textures.Add(tex);
        return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), _ppu * resolution);
    }
}
