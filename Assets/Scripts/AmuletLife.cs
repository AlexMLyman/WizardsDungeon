using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes the held amulet look alive (Alex, 2026-12-28). Teal is its color (the crystal was pale blue, too like the ice
/// potion's):
/// - its cord is drawn fresh each frame, at half the sprite's pixel size: the line of the original sprite's cord, bent.
///   Both ends stay tied to the crystal; the further a point is from the knot the more it lags behind the amulet's bob,
///   steps and kicks (a spring) and floats on its own, so the loop swings while the knot holds. The far (dark) half is
///   drawn behind the crystal, the near (light) half in front. At rest it's exactly the original;
/// - a teal halo behind the crystal at half the sprite's pixel size, breathing, flaring with a shot; it can be turned
///   to dither;
/// - a glint sweeping across the crystal now and then;
/// - sparkles twinkling on its deep teal facets and rim: four-pointed stars that open and close, at half the sprite's pixel size;
/// - readiness (Alex, 2026-12-28): a shot puts the halo out and dims the crystal; the halo grows back as the amulet
///   recharges; when it's ready a ring pops out of the halo, the crystal glints, and motes circle it until the next shot,
///   so a look at it says whether it can fire.
/// Goes on the amulet, next to its Weapon and SpriteRenderer (whose sprite is the teal crystal, amulet_crystal.png).
/// Writes only its own children and the amulet's sprite and sorting order, never the amulet's Transform, which the bob
/// and the recoil own.
/// </summary>
public class AmuletLife : MonoBehaviour
{
    [Header("Cord")]
    [SerializeField] private bool cord = true;
    [SerializeField] private Color cordLight = new Color32(143, 73, 117, 255);
    [SerializeField] private Color cordDark = new Color32(71, 33, 56, 255);
    [Tooltip("How stiffly the cord follows the crystal, and how quickly its swinging dies down.")]
    [SerializeField] private float cordStiffness = 43f;
    [SerializeField] private float cordDamping = 6.2f;
    [Tooltip("The most the loop's far end can lag behind, in the sprite's pixels.")]
    [SerializeField] private float cordMaxLag = 3f;
    [Tooltip("How the lag grows from the knot (0) to the far end (1): above 1 keeps more of the cord near the knot still.")]
    [SerializeField] private float cordBend = 1.4f;
    [Tooltip("Bends the cord in the sprite's own pixels (a clean one-pixel line, like the rest of the art) rather than in half pixels.")]
    [SerializeField] private bool cordWholePixels = true;
    [Tooltip("Its own gentle float and sway at the far end, in the sprite's pixels, and how long one rise and fall takes. It gives way as the bob's lag takes over, so the cord moves about as much standing still as walking.")]
    [SerializeField] private float cordFloat = 1.6f;
    [SerializeField] private float cordFloatTime = 2.6f;

    [Header("Halo")]
    [Tooltip("The GlowHalo material (GlowHaloShot). Leave empty for no halo.")]
    [SerializeField] private Material haloMaterial;
    [SerializeField] private bool halo = true;
    [SerializeField] private Color haloColor = new Color32(40, 200, 170, 255);
    [Tooltip("Across, in the sprite's pixels.")]
    [SerializeField] private float haloSize = 16f;
    [SerializeField, Range(0f, 1f)] private float haloOpacity = 0.3f;
    [SerializeField, Range(0f, 1f)] private float haloBreath = 0.25f;
    [SerializeField] private float haloBreathTime = 2.8f;
    [SerializeField] private float haloFlare = 1.6f;
    [SerializeField] private float flareTime = 0.35f;
    [Tooltip("0 a soft glow, 1 the game's dither.")]
    [SerializeField, Range(0f, 1f)] private float haloDither = 0f;

    [Header("Glint")]
    [SerializeField] private bool glint = true;
    [SerializeField] private Vector2 glintEvery = new Vector2(1.8f, 3.4f);
    [SerializeField] private float glintTime = 0.3f;

    [Header("Sparkles")]
    [SerializeField] private bool sparkles = true;
    [Tooltip("Seconds between sparkles, at random between these two.")]
    [SerializeField] private Vector2 sparkleEvery = new Vector2(0.5f, 1.4f);
    [SerializeField] private float sparkleTime = 0.5f;
    [SerializeField] private Color sparkleColor = new Color32(236, 255, 246, 255);
    [SerializeField] private Color sparkleArmColor = new Color32(150, 230, 210, 255);

    [Header("Readiness")]
    [Tooltip("Shows the shot recharging: the halo goes out with a shot and grows back; when it's ready a ring pops, the crystal glints, and motes circle it until the next shot.")]
    [SerializeField] private bool readiness = true;
    [Tooltip("The halo's size and brightness just after a shot, as a share of full.")]
    [SerializeField, Range(0f, 1f)] private float emptyHalo = 0.15f;
    [Tooltip("How much the crystal darkens just after a shot (0 not at all).")]
    [SerializeField, Range(0f, 1f)] private float emptyDim = 0.45f;
    [SerializeField] private bool readyRing = true;
    [Tooltip("How long the ring takes to spread and fade, and how big it ends, times the halo's size.")]
    [SerializeField] private float ringTime = 0.3f;
    [SerializeField] private float ringGrow = 1.6f;
    [SerializeField] private Color ringColor = new Color32(150, 240, 215, 255);
    [Tooltip("Motes circling the crystal while it's ready. 0 for none.")]
    [SerializeField] private int readyMotes = 3;
    [Tooltip("Their orbit's radius in the sprite's pixels, how flat it is (1 a circle), and how long one turn takes.")]
    [SerializeField] private float moteOrbit = 10f;
    [SerializeField, Range(0.1f, 1f)] private float moteFlat = 0.35f;
    [SerializeField] private float moteTurnTime = 2.6f;

    /// <summary>0 to 1: the special (Constellation) building: the halo swells and brightens.</summary>
    public float Surge { get; set; }

    private SpriteRenderer _own;
    private Weapon _weapon;
    private Sprite _crystal;
    private float _ppu;
    private SpriteRenderer _back, _front;
    private Texture2D _backTex, _frontTex;
    private Color32[] _backPx, _frontPx;
    private Vector2[] _rest;      // the cord's points, in the sprite's pixels from its pivot
    private float[] _weight;      // how much each one moves: 0 at the knot, 1 at the far end
    private bool[] _light;
    private const int CordTex = 96;   // the cord's canvas, in half pixels (48 sprite pixels across)
    private Vector3 _cordAt, _cordVel;   // in the amulet's parent's space
    private bool _cordStarted;
    private MeshRenderer _halo;
    private Material _haloInstance;
    private MaterialPropertyBlock _haloBlock;
    private Vector2 _middlePx;
    private Sprite[] _glintFrames;
    private float _nextGlint, _glintAt = -10f, _shotAt = -10f;
    private readonly List<Vector2> _facets = new List<Vector2>();
    private Sprite[] _sparkleFrames;
    private readonly List<(SpriteRenderer r, float age)> _sparks = new List<(SpriteRenderer, float)>();
    private float _nextSparkle;
    private Sprite[] _ringFrames;
    private SpriteRenderer _ring;
    private readonly List<SpriteRenderer> _motes = new List<SpriteRenderer>();
    private bool _wasReady = true;
    private float _readyAt = -10f;

    private static readonly int OwnColorId = Shader.PropertyToID("_OwnColor");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static readonly int DitherId = Shader.PropertyToID("_Dither");

    private void Awake()
    {
        _own = GetComponent<SpriteRenderer>();
        _weapon = GetComponent<Weapon>();
        if (_own == null || _own.sprite == null) { enabled = false; return; }
        _crystal = _own.sprite;
        _ppu = _crystal.pixelsPerUnit;
        if (_own.sortingOrder > short.MaxValue - 2) _own.sortingOrder = short.MaxValue - 2;
        Build();
        _nextGlint = Time.time + Random.Range(glintEvery.x, glintEvery.y);
        _nextSparkle = Time.time + Random.Range(sparkleEvery.x, sparkleEvery.y);
    }

    private void OnEnable() { if (_weapon != null) _weapon.Fired += OnFired; _cordStarted = false; }
    private void OnDisable()
    {
        if (_weapon != null) _weapon.Fired -= OnFired;
        if (_own != null && _crystal != null) _own.sprite = _crystal;
        if (_own != null) _own.color = Color.white;
    }
    private void OnDestroy()
    {
        if (_haloInstance != null) Destroy(_haloInstance);
        if (_backTex != null) Destroy(_backTex);
        if (_frontTex != null) Destroy(_frontTex);
    }

    private void OnFired() => _shotAt = Time.time;

    private void LateUpdate()
    {
        float now = Time.time, dt = Time.deltaTime;
        bool shown = _own.enabled;
        float shot = Mathf.Clamp01(1f - (now - _shotAt) / Mathf.Max(0.01f, flareTime));

        Cord(dt, shown, now);

        // Readiness: how far the recharge has come, and the moment it arrives.
        float charge = readiness && _weapon != null ? _weapon.CooldownProgress : 1f;
        bool ready = charge >= 1f;
        if (ready && !_wasReady && shown)
        {
            _readyAt = now;
            if (glint) { _glintAt = now; _nextGlint = now + glintTime + Random.Range(glintEvery.x, glintEvery.y); }
        }
        _wasReady = ready;
        float pop = readiness ? Mathf.Clamp01(1f - (now - _readyAt) / Mathf.Max(0.01f, ringTime)) : 0f;
        float fill = Mathf.Lerp(emptyHalo, 1f, charge);
        float dim = 1f - emptyDim * (1f - charge);
        _own.color = new Color(dim, dim, dim, 1f);

        // The glint.
        Sprite sprite = _crystal;
        if (glint && _glintFrames != null)
        {
            if (now >= _nextGlint) { _glintAt = now; _nextGlint = now + glintTime + Random.Range(glintEvery.x, glintEvery.y); }
            float g = (now - _glintAt) / glintTime;
            if (g >= 0f && g < 1f) sprite = _glintFrames[Mathf.Min(_glintFrames.Length - 1, (int)(g * _glintFrames.Length))];
        }
        if (_own.sprite != sprite) _own.sprite = sprite;

        // The halo breathes, and flares with a shot.
        if (_halo != null)
        {
            _halo.enabled = shown && halo;
            float breath = 1f + haloBreath * Mathf.Sin(now / Mathf.Max(0.1f, haloBreathTime) * Mathf.PI * 2f);
            _haloBlock.SetVector(OwnColorId, new Vector4(haloColor.r, haloColor.g, haloColor.b, 1f));
            // With readiness on the shot puts it out instead of flaring it, and it flares as it comes back.
            float flare = readiness ? fill * (1f + haloFlare * pop * pop) : 1f + haloFlare * shot * shot;
            _haloBlock.SetFloat(IntensityId, breath * flare * (1f + 0.6f * Surge));
            _haloBlock.SetFloat(DitherId, haloDither);
            _halo.SetPropertyBlock(_haloBlock);
            Place(_halo.transform, _middlePx);
            float size = haloSize / _ppu * (readiness ? fill : 1f) * (1f + 0.3f * Surge);
            _halo.transform.localScale = new Vector3(size, size, size);
        }

        // The ring: spreading out of the halo the moment it's ready, fading as it goes.
        if (_ring != null)
        {
            bool on = shown && readyRing && pop > 0f;
            _ring.enabled = on;
            if (on) _ring.sprite = _ringFrames[Mathf.Clamp((int)((1f - pop) * _ringFrames.Length), 0, _ringFrames.Length - 1)];
        }

        // Motes circling it while it's ready: they swing out from the crystal as it arrives, pass behind it on the far
        // side of their orbit and in front of it on the near side, and go with the next shot.
        for (int i = 0; i < _motes.Count; i++)
        {
            var m = _motes[i];
            m.enabled = shown && ready;
            if (!m.enabled) continue;
            float grow = 1f - pop * pop;
            float a = now / Mathf.Max(0.1f, moteTurnTime) * Mathf.PI * 2f + i * Mathf.PI * 2f / _motes.Count;
            float r = moteOrbit * Mathf.Lerp(0.3f, 1f, grow);
            Place(m.transform, _middlePx + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * moteFlat));
            m.sortingOrder = Mathf.Sin(a) > 0f ? _own.sortingOrder - 1 : _own.sortingOrder + 2;
            float tw = Mathf.Sin(now * 9f + i * 2.1f);
            m.sprite = _sparkleFrames[tw > 0.4f ? 2 : 1];
        }

        // Sparkles: a star that opens fast and closes slowly, on a deep facet or the rim of the crystal.
        bool glinting = now - _glintAt < glintTime;   // the glint whitens the crystal as it passes: no star then
        if (sparkles && shown && !glinting && _facets.Count > 0 && now >= _nextSparkle)
        {
            _nextSparkle = now + Random.Range(sparkleEvery.x, sparkleEvery.y);
            int free = _sparks.FindIndex(s => !s.r.enabled);
            SpriteRenderer r = free >= 0 ? _sparks[free].r : NewSparkle();
            if (free >= 0) _sparks.RemoveAt(free);
            r.enabled = true;
            Place(r.transform, _facets[Random.Range(0, _facets.Count)]);
            _sparks.Add((r, 0f));
        }
        for (int i = 0; i < _sparks.Count; i++)
        {
            var (r, age) = _sparks[i];
            if (!r.enabled) continue;
            age += dt;
            float k = age / Mathf.Max(0.01f, sparkleTime);
            if (k >= 1f || !shown) { r.enabled = false; _sparks[i] = (r, 0f); continue; }
            float open = k < 0.25f ? k / 0.25f : 1f - (k - 0.25f) / 0.75f;
            r.sprite = _sparkleFrames[Mathf.Clamp(Mathf.FloorToInt(open * _sparkleFrames.Length), 0, _sparkleFrames.Length - 1)];
            _sparks[i] = (r, age);
        }
    }

    // The cord's far end follows the crystal on a spring, in the space the bob moves it in, so it lags behind every
    // bob, step and kick and floats a little on its own; the points between bend part way, the knot not at all.
    private void Cord(float dt, bool shown, float now)
    {
        if (_back == null) return;
        _back.enabled = _front.enabled = shown && cord;
        if (!shown || !cord) return;
        Transform parent = transform.parent;
        Vector3 target = transform.localPosition;
        if (!_cordStarted || dt <= 0f) { _cordAt = target; _cordVel = Vector3.zero; _cordStarted = true; }
        else
        {
            Vector3 acc = (target - _cordAt) * cordStiffness - _cordVel * cordDamping;
            _cordVel += acc * dt;
            _cordAt += _cordVel * dt;
        }
        Vector3 lagWorld = parent != null ? parent.TransformVector(_cordAt - target) : _cordAt - target;
        Vector3 l3 = transform.InverseTransformVector(lagWorld) * _ppu;
        Vector2 lag = new Vector2(l3.x, l3.y);
        if (lag.magnitude > cordMaxLag) lag = lag.normalized * cordMaxLag;
        float t = now / Mathf.Max(0.1f, cordFloatTime) * Mathf.PI * 2f;
        float own = cordFloat * (1f - Mathf.Clamp01(lag.magnitude / Mathf.Max(0.01f, cordMaxLag)));
        Vector2 drift = new Vector2(0.6f * own * Mathf.Sin(t * 0.5f + 1f), own * Mathf.Sin(t));
        DrawCord(lag, drift);
    }

    private void DrawCord(Vector2 lag, Vector2 drift)
    {
        System.Array.Clear(_backPx, 0, _backPx.Length);
        System.Array.Clear(_frontPx, 0, _frontPx.Length);
        if (cordWholePixels) DrawWhole(lag, drift); else DrawHalf(lag, drift);
        _backTex.SetPixels32(_backPx); _backTex.Apply(false);
        _frontTex.SetPixels32(_frontPx); _frontTex.Apply(false);
    }

    // In the sprite's own pixels: each point bent and rounded to a pixel, the gaps joined by a line, and the doubled
    // corners a line makes taken out, so it stays one clean pixel wide however it bends.
    private readonly List<(Vector2Int p, bool light)> _cordPixels = new List<(Vector2Int, bool)>();
    private void DrawWhole(Vector2 lag, Vector2 drift)
    {
        _cordPixels.Clear();
        Vector2Int prev = Snap(Bent(0, lag, drift));
        Add(prev, _light[0]);
        for (int i = 1; i < _rest.Length; i++)
        {
            Vector2Int next = Snap(Bent(i, lag, drift));
            bool l = _light[i - 1] && _light[i];
            int dx = next.x - prev.x, dy = next.y - prev.y, steps = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
            for (int k = 1; k < steps; k++)
                Add(new Vector2Int(prev.x + Mathf.RoundToInt(dx * k / (float)steps), prev.y + Mathf.RoundToInt(dy * k / (float)steps)), l);
            if (steps > 0) Add(next, _light[i]);
            else if (_light[i] && !_light[i - 1]) _cordPixels[_cordPixels.Count - 1] = (next, true);
            prev = next;
        }
        for (int i = 0; i < _cordPixels.Count; i++)
        {
            var (p, light) = _cordPixels[i];
            Color32[] px = light ? _frontPx : _backPx;
            Color32 c = light ? (Color32)cordLight : (Color32)cordDark;
            int x = p.x * 2 + CordTex / 2, y = p.y * 2 + CordTex / 2;
            for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    int xx = x + dx, yy = y + dy;
                    if (xx >= 0 && yy >= 0 && xx < CordTex && yy < CordTex) px[yy * CordTex + xx] = c;
                }
        }
    }

    // A point in the sprite's pixels from its pivot, to the pixel it falls in.
    private static Vector2Int Snap(Vector2 at) => new Vector2Int(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y));

    // Adds a pixel to the cord, skipping repeats, and drops the pixel before it if that one only made an L-shaped
    // corner (its neighbours touch diagonally without it).
    private void Add(Vector2Int p, bool light)
    {
        int n = _cordPixels.Count;
        if (n > 0 && _cordPixels[n - 1].p == p) return;
        if (n >= 2)
        {
            Vector2Int a = _cordPixels[n - 2].p, b = _cordPixels[n - 1].p;
            if (Mathf.Abs(a.x - p.x) == 1 && Mathf.Abs(a.y - p.y) == 1 && (b.x == a.x || b.y == a.y) && (b.x == p.x || b.y == p.y))
                _cordPixels.RemoveAt(n - 1);
        }
        _cordPixels.Add((p, light));
    }

    private void DrawHalf(Vector2 lag, Vector2 drift)
    {
        Color32 light = cordLight, dark = cordDark;
        int n = _rest.Length;
        Vector2 prev = Bent(0, lag, drift);
        Dot(_light[0] ? _frontPx : _backPx, prev, _light[0] ? light : dark);
        for (int i = 1; i < n; i++)
        {
            Vector2 next = Bent(i, lag, drift);
            // Where the bend has pulled two neighbours apart, fill the gap, in the near strand only if both are.
            bool l = _light[i - 1] && _light[i];
            Vector2 d = (next - prev) * 2f;
            int gaps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) / 2f - 0.001f) - 1;
            for (int k = 1; k <= gaps; k++) Dot(l ? _frontPx : _backPx, Vector2.Lerp(prev, next, k / (gaps + 1f)), l ? light : dark);
            Dot(_light[i] ? _frontPx : _backPx, next, _light[i] ? light : dark);
            prev = next;
        }
    }

    private Vector2 Bent(int i, Vector2 lag, Vector2 drift)
    {
        float w = _weight[i];
        return _rest[i] + (lag + drift) * w;
    }

    // One of the cord's pixels at a point, placed to the nearest half pixel, so the cord bends smoothly; unbent,
    // exactly on the sprite's own pixels, so at rest it's the original drawing, diagonals and all.
    private static void Dot(Color32[] px, Vector2 at, Color32 c)
    {
        int x = Mathf.RoundToInt(at.x * 2f + CordTex / 2 - 1f), y = Mathf.RoundToInt(at.y * 2f + CordTex / 2 - 1f);
        for (int dy = 0; dy < 2; dy++)
            for (int dx = 0; dx < 2; dx++)
            {
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && yy >= 0 && xx < CordTex && yy < CordTex) px[yy * CordTex + xx] = c;
            }
    }

    private void Place(Transform child, Vector2 px) => child.localPosition = new Vector3(px.x / _ppu, px.y / _ppu, 0f);

    // ---- Made once ----

    private void Build()
    {
        BuildCord();

        Color32[] px = ReadPixels(_crystal, out int w, out int h);
        if (px == null) return;
        var crystal = new List<Vector2Int>();
        Vector2 sum = Vector2.zero;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[y * w + x].a > 0) { crystal.Add(new Vector2Int(x, y)); sum += new Vector2(x + 0.5f, y + 0.5f); }
        if (crystal.Count == 0) return;
        Vector2 pivot = _crystal.pivot;
        _middlePx = sum / crystal.Count - pivot;
        // Where a white star shows: on the deep teal facets and the outline, or just off the rim, with nothing pale
        // within reach of its arms, or they landed on the pale facets and it vanished (Alex, 2026-12-28). Its arms
        // reach 1.5 pixels; the crystal only has room for 1, falling back to none if that left too few.
        var spots = new List<Vector2Int>(crystal);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (px[y * w + x].a == 0 && ((x > 0 && px[y * w + x - 1].a > 0) || (x < w - 1 && px[y * w + x + 1].a > 0)
                                             || (y > 0 && px[(y - 1) * w + x].a > 0) || (y < h - 1 && px[(y + 1) * w + x].a > 0)))
                    spots.Add(new Vector2Int(x, y));
        for (int reach = 1; reach >= 0 && _facets.Count < 6; reach--)
        {
            _facets.Clear();
            foreach (var p in spots)
            {
                bool clear = true;
                for (int dy = -reach; dy <= reach && clear; dy++)
                    for (int dx = -reach; dx <= reach && clear; dx++)
                    {
                        int x = p.x + dx, y = p.y + dy;
                        if (x < 0 || y < 0 || x >= w || y >= h) continue;
                        Color32 c = px[y * w + x];
                        if (c.a > 0 && c.r + c.g + c.b >= 420) clear = false;
                    }
                // A quarter pixel off the middle, so the star's half-size pixels sit on the half-pixel grid.
                if (clear) _facets.Add(new Vector2(p.x + 0.75f, p.y + 0.75f) - pivot);
            }
        }

        // Glint frames: a bright stripe crossing the crystal from its top to its tip.
        int dMin = int.MaxValue, dMax = int.MinValue;
        foreach (var p in crystal) { int d = p.x + p.y; dMin = Mathf.Min(dMin, d); dMax = Mathf.Max(dMax, d); }
        var frames = new List<Sprite>();
        for (int d = dMax + 1; d >= dMin - 1; d--)
        {
            var f = (Color32[])px.Clone();
            foreach (var p in crystal)
            {
                int k = p.x + p.y;
                if (k == d) f[p.y * w + p.x] = new Color32(244, 255, 250, 255);
                else if (k == d - 1 || k == d + 1) f[p.y * w + p.x] = Mix(f[p.y * w + p.x], Color.white, 0.5f);
            }
            frames.Add(MakeSprite(f, w, h, pivot, _ppu));
        }
        _glintFrames = frames.ToArray();

        // Sparkle frames, at half the sprite's pixel size: a dot, a small star, a star, a long star with diagonal
        // glints, its arms fading to teal at the tips.
        const int S = 9, M = 4;
        Color32 core = sparkleColor, arm = sparkleArmColor, tip = Mix(sparkleArmColor, haloColor, 0.55f);
        int[][] arms = { new int[0], new[] { 1 }, new[] { 1, 2 }, new[] { 1, 2, 3 } };
        _sparkleFrames = new Sprite[4];
        for (int i = 0; i < 4; i++)
        {
            var f = new Color32[S * S];
            f[M * S + M] = i == 0 ? arm : core;
            int len = arms[i].Length;
            foreach (int d in arms[i])
            {
                Color32 c = d == len ? (len > 1 ? tip : arm) : d == 1 ? core : arm;
                f[M * S + M + d] = f[M * S + M - d] = f[(M + d) * S + M] = f[(M - d) * S + M] = c;
            }
            if (i == 3) f[(M + 1) * S + M + 1] = f[(M - 1) * S + M - 1] = f[(M + 1) * S + M - 1] = f[(M - 1) * S + M + 1] = tip;
            _sparkleFrames[i] = MakeSprite(f, S, S, new Vector2(M + 0.5f, M + 0.5f), _ppu * 2f);
        }

        BuildHalo();
        BuildReadiness();
    }

    // The ready ring's frames, at half the sprite's pixel size: a one-dot ring from the halo's edge out to ringGrow
    // times its size, cooling from its pale color to the halo's teal and thinning to every other dot as it goes.
    private void BuildReadiness()
    {
        float r0 = haloSize * 0.5f * 2f * 0.9f, r1 = haloSize * 0.5f * 2f * ringGrow;   // in half pixels
        int m = Mathf.CeilToInt(r1) + 2, size = m * 2 + 1;
        const int n = 6;
        _ringFrames = new Sprite[n];
        for (int i = 0; i < n; i++)
        {
            float k = i / (n - 1f), r = Mathf.Lerp(r0, r1, Mathf.Sqrt(k));
            Color32 c = Color.Lerp(ringColor, haloColor, k);
            var f = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - m) * (x - m) + (y - m) * (y - m));
                    if (Mathf.Abs(d - r) > 0.5f) continue;
                    if (k > 0.6f && ((x + y) & 1) == 1) continue;
                    f[y * size + x] = c;
                }
            _ringFrames[i] = MakeSprite(f, size, size, new Vector2(m + 0.5f, m + 0.5f), _ppu * 2f);
        }
        _ring = Child("ReadyRing", _ringFrames[0], _own.sortingOrder - 1);
        Place(_ring.transform, _middlePx);
        _ring.enabled = false;
        for (int i = 0; i < readyMotes; i++)
        {
            var mote = Child("ReadyMote", _sparkleFrames[1], _own.sortingOrder + 2);
            mote.enabled = false;
            _motes.Add(mote);
        }
    }

    // The original sprite's cord, pixel by pixel from the knot round the loop and back (Alex's amulet, items_96),
    // with the loop made two pixels shorter (Alex, 2026-12-28): two cut from each side, the top brought down to meet them.
    // Image coordinates (y down) in its 32x32 cell; true the light (near) strand, false the dark (far) one. The knot's
    // own pixels are the crystal's, so they're drawn behind it.
    private static readonly (int x, int y, bool light)[] Trace =
    {
        (20,17,false),(21,17,false),(22,17,false),(23,16,false),(23,15,false),(23,14,false),(24,13,false),(24,12,false),
        (25,11,true),(24,10,true),(23,9,true),(22,8,true),(21,8,true),(20,8,true),(19,9,false),(18,9,false),(17,9,false),
        (16,8,false),(15,8,false),(14,7,true),(13,6,true),(12,5,true),(11,5,true),(10,5,true),(9,6,true),(8,7,true),(7,8,true),
        (6,9,true),(6,10,true),(5,11,true),(5,12,false),(5,13,false),(6,14,false),(6,15,false),(7,16,true),(8,17,true),
        (9,17,true),(10,17,true),(11,16,false),(12,15,false),(13,14,false),(14,13,true),(15,13,true),(16,13,true),(17,14,true),
        (18,15,true),(18,16,true),(19,17,false),(20,17,false),
    };

    private void BuildCord()
    {
        int n = Trace.Length;
        _rest = new Vector2[n]; _weight = new float[n]; _light = new bool[n];
        Vector2 pivot = _crystal.pivot;
        Vector2 knot = new Vector2(Trace[0].x + 0.5f, 31 - Trace[0].y + 0.5f) - pivot;
        float far = 0f;
        for (int i = 0; i < n; i++)
        {
            _rest[i] = new Vector2(Trace[i].x + 0.5f, 31 - Trace[i].y + 0.5f) - pivot;
            _light[i] = Trace[i].light;
            far = Mathf.Max(far, (_rest[i] - knot).magnitude);
        }
        for (int i = 0; i < n; i++) _weight[i] = Mathf.Pow((_rest[i] - knot).magnitude / far, cordBend);
        _back = CordChild("CordBack", _own.sortingOrder - 1, out _backTex, out _backPx);
        _front = CordChild("CordFront", _own.sortingOrder + 1, out _frontTex, out _frontPx);
        DrawCord(Vector2.zero, Vector2.zero);
    }

    private SpriteRenderer CordChild(string name, int order, out Texture2D tex, out Color32[] px)
    {
        tex = new Texture2D(CordTex, CordTex, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        px = new Color32[CordTex * CordTex];
        var sprite = Sprite.Create(tex, new Rect(0, 0, CordTex, CordTex), new Vector2(0.5f, 0.5f), _ppu * 2f);
        return Child(name, sprite, order);
    }

    private SpriteRenderer Child(string name, Sprite sprite, int order)
    {
        if (sprite == null) return null;
        var go = new GameObject(name);
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.sharedMaterial = _own.sharedMaterial;
        r.sortingLayerID = _own.sortingLayerID;
        r.sortingOrder = order;
        return r;
    }

    private SpriteRenderer NewSparkle()
    {
        var go = new GameObject("Sparkle");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sharedMaterial = _own.sharedMaterial;
        r.sortingLayerID = _own.sortingLayerID;
        r.sortingOrder = _own.sortingOrder + 2;
        r.sprite = _sparkleFrames[0];
        return r;
    }

    private void BuildHalo()
    {
        if (haloMaterial == null) return;
        var go = new GameObject("Halo", typeof(MeshFilter), typeof(MeshRenderer));
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        go.GetComponent<MeshFilter>().sharedMesh = QuadMesh();
        _haloInstance = new Material(haloMaterial);
        _haloInstance.SetFloat("_Pull", 0.02f);              // it's held, inches from the camera
        _haloInstance.SetFloat("_Pixels", haloSize * 2f);    // its steps half the size of the amulet's pixels
        _haloInstance.SetFloat("_Opacity", haloOpacity);
        _halo = go.GetComponent<MeshRenderer>();
        _halo.sharedMaterial = _haloInstance;
        _halo.sortingLayerID = _own.sortingLayerID;
        _halo.sortingOrder = _own.sortingOrder - 2;
        _halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _halo.receiveShadows = false;
        _haloBlock = new MaterialPropertyBlock();
    }

    private static Mesh _quad;
    private static Mesh QuadMesh()
    {
        if (_quad != null) return _quad;
        _quad = new Mesh { name = "AmuletHaloQuad" };
        _quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        _quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        _quad.RecalculateBounds();
        return _quad;
    }

    private static Sprite MakeSprite(Color32[] px, int w, int h, Vector2 pivot, float ppu)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(pivot.x / w, pivot.y / h), ppu);
    }

    private static Color32 Mix(Color32 a, Color b, float k)
    {
        Color32 b32 = b;
        return new Color32((byte)(a.r + (b32.r - a.r) * k), (byte)(a.g + (b32.g - a.g) * k), (byte)(a.b + (b32.b - a.b) * k), a.a);
    }

    // The sprite's own pixels, copied through the GPU (its texture needn't be readable).
    private static Color32[] ReadPixels(Sprite s, out int w, out int h)
    {
        var tex = s.texture;
        var r = s.packed ? s.textureRect : s.rect;
        w = Mathf.RoundToInt(r.width); h = Mathf.RoundToInt(r.height);
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(tex, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);
        copy.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        var px = copy.GetPixels32();
        Destroy(copy);
        for (int i = 0; i < px.Length; i++) if (px[i].a < 128) px[i] = new Color32(0, 0, 0, 0); else px[i].a = 255;
        return px;
    }
}
