using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes the held staff's gem look alive (Alex, 2026-12-24). Scarlet is its color (it was crimson until 2026-12-25):
/// - a white glint sweeps across the gem now and then (the gem's own pixels, frames made from the staff's sprite);
/// - a halo like the torches' and shots' (GlowHalo) sits behind it and slowly breathes;
/// - motes orbit it on a tilted ring, passing behind it on the far side, each with a tail;
/// - wisps drift off it into the world (world-space particles), so moving and turning leave a trail;
/// - a shot turns the gem a hotter red, flares the halo, and squeezes the motes into the gem (they become the shot); they grow back out.
/// Goes on the staff, next to its Weapon and SpriteRenderer. The gem is found by color (its red pixels), so a
/// redrawn head works as long as it stays red. Writes only its own children and the staff's sprite and sorting
/// order, never the staff's Transform, which the bob and the recoil own.
/// </summary>
public class StaffLife : MonoBehaviour
{
    [Header("Glint")]
    [Tooltip("Untick for no glint. Works during Play.")]
    [SerializeField] private bool glint = true;
    [Tooltip("Seconds between glints, at random between these two.")]
    [SerializeField] private Vector2 glintEvery = new Vector2(1.6f, 3f);
    [Tooltip("How long a glint takes to cross the gem.")]
    [SerializeField] private float glintTime = 0.3f;

    [Header("Halo")]
    [Tooltip("The GlowHalo material (GlowHaloShot). Leave empty for no halo.")]
    [SerializeField] private Material haloMaterial;
    [Tooltip("Untick to hide the halo. Works during Play.")]
    [SerializeField] private bool halo = true;
    [SerializeField] private Color haloColor = new Color32(228, 40, 24, 255);
    [Tooltip("Across, in the staff's pixels.")]
    [SerializeField] private float haloSize = 11f;
    [SerializeField, Range(0f, 1f)] private float haloOpacity = 0.3f;
    [Tooltip("How much it breathes (0 not at all), and seconds for one breath.")]
    [SerializeField, Range(0f, 1f)] private float haloBreath = 0.25f;
    [SerializeField] private float haloBreathTime = 2.4f;
    [Tooltip("How much brighter a shot makes it, fading over Shot Time.")]
    [SerializeField] private float haloFlare = 1.6f;

    [Header("Orbit")]
    [SerializeField, Range(0, 12)] private int orbiters = 3;
    [Tooltip("The ring's half width and half height, in the staff's pixels.")]
    [SerializeField] private Vector2 orbitSize = new Vector2(7f, 2.5f);
    [Tooltip("How far the ring is tilted, in degrees.")]
    [SerializeField] private float orbitTilt = 30f;
    [Tooltip("Turns a second.")]
    [SerializeField] private float orbitSpeed = 0.35f;
    [Tooltip("Pixels of tail behind each mote.")]
    [SerializeField, Range(0, 4)] private int tail = 0;
    [Tooltip("Colors in front of the gem, at its sides, and behind it.")]
    [SerializeField] private Color frontColor = new Color32(255, 190, 160, 255);
    [SerializeField] private Color midColor = new Color32(240, 60, 36, 255);
    [SerializeField] private Color backColor = new Color32(150, 20, 12, 255);
    [Tooltip("A shot spins the ring this many times faster, settling over Shot Time.")]
    [SerializeField] private float shotSpin = 5f;
    [Tooltip("A shot squeezes the motes into the gem (they become the shot), and they grow back out over this many seconds.")]
    [SerializeField] private float squeezeTime = 0.4f;

    [Header("Wisps")]
    [SerializeField] private bool wisps = false;
    [Tooltip("Wisps a second while still, and per meter the gem moves.")]
    [SerializeField] private float wispRate = 2f;
    [SerializeField] private float wispPerMeter = 0f;
    [SerializeField] private Vector2 wispLife = new Vector2(0.35f, 0.8f);
    [Tooltip("Colors over a wisp's life.")]
    [SerializeField] private Color wispStart = new Color32(244, 72, 40, 255);
    [SerializeField] private Color wispEnd = new Color32(110, 14, 8, 255);
    [SerializeField, Range(0, 30)] private int shotWisps = 8;

    [Header("Shot")]
    [Tooltip("The gem's color right after a shot: hot red, then back to its own.")]
    [SerializeField] private Color shotColor = new Color32(255, 88, 40, 255);
    [Tooltip("How long a shot's effects take to settle, in seconds.")]
    [SerializeField] private float shotTime = 0.35f;

    private const int ShotFrames = 4;

    private SpriteRenderer _staff;
    private Weapon _weapon;
    private Sprite _own;
    private float _ppu;
    private Vector2 _gemPx;            // the gem's middle, in the sprite's pixels from its pivot
    private float _gemReach;           // its radius, in pixels
    private readonly List<Vector2Int> _gem = new();
    private Sprite[] _glintFrames;
    private Sprite[] _shotFrames;      // hottest first
    private Sprite _dot;
    private Renderer _halo;
    private MaterialPropertyBlock _haloBlock;
    private ParticleSystem _wisps;
    private Material _wispMaterial, _haloInstance;

    private float _nextGlint, _glintAt = -10f, _shotAt = -10f, _orbitTurn;

    /// <summary>Set by the special (CrimsonBloom), 0 to 1: the halo swells and the motes spin faster as it gathers.</summary>
    public float Surge { get; set; }
    /// <summary>Set by the special while its motes are out marking enemies.</summary>
    public bool HideMotes { get; set; }
    /// <summary>Set by the special, 0 to 1: motes are sucked in from all round into the gem, like the Phantom
    /// charging, faster the higher it is.</summary>
    public float Intake { get; set; }

    private class Inflow { public SpriteRenderer r; public Vector2 from; public float age, life; public int size; }
    private readonly List<Inflow> _inflow = new List<Inflow>();
    private float _inflowDue;

    private class Orbiter { public SpriteRenderer head; public SpriteRenderer[] tail; public float offset, radiusJitter; }
    private readonly List<Orbiter> _orbit = new();

    private static readonly int OwnColorId = Shader.PropertyToID("_OwnColor");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static readonly int DitherId = Shader.PropertyToID("_Dither");

    private void Awake()
    {
        _staff = GetComponent<SpriteRenderer>();
        _weapon = GetComponent<Weapon>();
        if (_staff == null || _staff.sprite == null) { enabled = false; return; }
        _own = _staff.sprite;
        _ppu = _own.pixelsPerUnit;
        // Room on both sides of the staff: things behind it one under it, things in front one over (it was at the top, 32767).
        if (_staff.sortingOrder > short.MaxValue - 1) _staff.sortingOrder = short.MaxValue - 1;
        if (!Build()) { enabled = false; return; }
        _nextGlint = Time.time + Random.Range(glintEvery.x, glintEvery.y);
    }

    private void OnEnable() { if (_weapon != null) _weapon.Fired += OnFired; }
    private void OnDisable()
    {
        if (_weapon != null) _weapon.Fired -= OnFired;
        if (_staff != null && _own != null) _staff.sprite = _own;
        if (_wisps != null) _wisps.Clear();
    }

    private void OnDestroy()
    {
        if (_wispMaterial != null) Destroy(_wispMaterial);
        if (_haloInstance != null) Destroy(_haloInstance);
    }

    private void OnFired()
    {
        _shotAt = Time.time;
        if (_wisps != null && wisps)
        {
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            Vector3 forward = transform.TransformDirection(_gemPx.normalized);
            for (int i = 0; i < shotWisps; i++)
            {
                p.velocity = (forward + Random.insideUnitSphere * 0.8f) * Random.Range(0.4f, 0.9f);
                _wisps.Emit(p, 1);
            }
        }
    }

    // ---- Every frame ----

    private void LateUpdate()
    {
        float now = Time.time, dt = Time.deltaTime;
        float shot = Mathf.Clamp01(1f - (now - _shotAt) / Mathf.Max(0.01f, shotTime));   // 1 right after a shot, to 0
        bool shown = _staff.enabled;

        // The gem: hot red after a shot, else a glint if one is crossing it.
        Sprite sprite = _own;
        if (shot > 0f) sprite = _shotFrames[Mathf.Clamp(ShotFrames - 1 - (int)(shot * ShotFrames), 0, ShotFrames - 1)];
        else
        {
            if (glint && now >= _nextGlint) { _glintAt = now; _nextGlint = now + glintTime + Random.Range(glintEvery.x, glintEvery.y); }
            float g = (now - _glintAt) / glintTime;
            if (g >= 0f && g < 1f) sprite = _glintFrames[Mathf.Min(_glintFrames.Length - 1, (int)(g * _glintFrames.Length))];
        }
        if (_staff.sprite != sprite) _staff.sprite = sprite;

        // The halo breathes, and flares with a shot.
        if (_halo != null)
        {
            _halo.enabled = shown && halo;
            float breath = 1f + haloBreath * Mathf.Sin(now / Mathf.Max(0.1f, haloBreathTime) * Mathf.PI * 2f);
            _haloBlock.SetVector(OwnColorId, new Vector4(haloColor.r, haloColor.g, haloColor.b, 1f));
            _haloBlock.SetFloat(IntensityId, breath * (1f + haloFlare * shot * shot) * (1f + Surge * 0.5f));
            _haloBlock.SetFloat(DitherId, Surge);   // as the special builds, the glow turns to dither
            _halo.SetPropertyBlock(_haloBlock);
            Place(_halo.transform, _gemPx);
            float swell = haloSize / _ppu * (1f + Surge * 0.35f);
            _halo.transform.localScale = new Vector3(swell, swell, swell);
        }

        // The orbit: a tilted ring around the gem. The far half passes behind the staff.
        float spin = (1f + (shotSpin - 1f) * shot * shot) * (1f + Surge * 5f);
        _orbitTurn += orbitSpeed * spin * dt;
        // Squeezed into the gem by a shot, then easing back out.
        float back = Mathf.Clamp01((now - _shotAt) / Mathf.Max(0.01f, squeezeTime));
        float widen = 1f - (1f - back) * (1f - back);
        foreach (var o in _orbit)
        {
            for (int k = 0; k <= o.tail.Length; k++)
            {
                var r = k == 0 ? o.head : o.tail[k - 1];
                r.enabled = shown && widen > 0.2f && !HideMotes;
                // Each tail pixel trails a little further back along the ring.
                float a = (_orbitTurn + o.offset) * Mathf.PI * 2f - k * 0.32f;
                float depth = Mathf.Sin(a);   // 1 nearest the camera, -1 farthest
                Vector2 ring = new Vector2(Mathf.Cos(a) * orbitSize.x, depth * orbitSize.y) * widen * o.radiusJitter;
                Vector2 at = _gemPx + Rotate(ring, orbitTilt);
                at = new Vector2(Mathf.Floor(at.x) + 0.5f, Mathf.Floor(at.y) + 0.5f);   // on the staff's pixel grid
                bool behind = depth < -0.15f;
                r.sortingOrder = behind ? _staff.sortingOrder - 1 : _staff.sortingOrder + 1;
                // Hidden where it's behind the gem itself.
                if (behind && (at - _gemPx).magnitude < _gemReach) r.enabled = false;
                Color c = depth > 0.4f ? frontColor : depth > -0.15f ? midColor : backColor;
                if (k > 0) c = k == 1 ? Color.Lerp(c, backColor, 0.5f) : backColor;
                r.color = c;
                Place(r.transform, at);
            }
        }

        // Sucked in: pixels appear around the gem and rush into it, faster and faster.
        float rdt = Time.unscaledDeltaTime;   // real time, so it keeps going in the special's slow motion
        if (Intake > 0f && shown)
        {
            _inflowDue += rdt * Intake * 240f;
            while (_inflowDue >= 1f)
            {
                _inflowDue -= 1f;
                float ang = Random.Range(0f, Mathf.PI * 2f);
                var f = _inflow.Find(x => !x.r.enabled) ?? AddInflow();
                f.from = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(10f, 34f) * (0.6f + 0.4f * Intake);
                f.size = Random.value < 0.4f ? 3 : 2;
                f.r.transform.localScale = new Vector3(f.size, f.size, 1f);
                f.age = 0f;
                f.life = Random.Range(0.18f, 0.35f);
                f.r.enabled = true;
                // Half pass behind the staff, so they read as coming from the room, not from between you and it.
                f.r.sortingOrder = Random.value < 0.5f ? _staff.sortingOrder - 1 : _staff.sortingOrder + 1;
                float roll = Random.value;
                f.r.color = roll < 0.35f ? frontColor : roll < 0.8f ? midColor : backColor;
            }
        }
        foreach (var f in _inflow)
        {
            if (!f.r.enabled) continue;
            f.age += rdt;
            float k = f.age / f.life;
            if (k >= 1f || !shown) { f.r.enabled = false; continue; }
            Vector2 at = _gemPx + f.from * (1f - k) * (1f - k);
            float half = f.size % 2 == 1 ? 0.5f : 0f;   // on the staff's pixel grid, whatever its size
            Place(f.r.transform, new Vector2(Mathf.Floor(at.x) + half, Mathf.Floor(at.y) + half));
        }

        // Wisps: let go at the gem, left behind in the world.
        if (_wisps != null)
        {
            _wisps.transform.position = transform.TransformPoint(new Vector3(_gemPx.x / _ppu, _gemPx.y / _ppu, 0f));
            var em = _wisps.emission;
            em.enabled = wisps && shown;
            em.rateOverTime = wispRate;          // live, so they can be tuned during Play
            em.rateOverDistance = wispPerMeter;
        }
    }

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    // Places one of its children at a point given in the sprite's pixels from its pivot, in the staff's plane.
    private void Place(Transform child, Vector2 px) => child.localPosition = new Vector3(px.x / _ppu, px.y / _ppu, 0f);

    // ---- Made once ----

    private bool Build()
    {
        Color32[] px = ReadPixels(_own, out int w, out int h);
        if (px == null) return false;
        // The gem: its red and pink pixels.
        Vector2 sum = Vector2.zero;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 c = px[y * w + x];
                if (c.a == 0 || c.r < c.g * 1.6f || c.r < c.b * 1.6f || c.r < 120) continue;
                _gem.Add(new Vector2Int(x, y));
                sum += new Vector2(x + 0.5f, y + 0.5f);
            }
        if (_gem.Count == 0) return false;
        Vector2 pivot = _own.pivot;
        Vector2 middle = sum / _gem.Count;
        _gemPx = middle - pivot;
        foreach (var p in _gem) _gemReach = Mathf.Max(_gemReach, (new Vector2(p.x + 0.5f, p.y + 0.5f) - middle).magnitude);

        // Glint frames: a bright stripe crossing the gem from its top left to its bottom right.
        int dMin = int.MaxValue, dMax = int.MinValue;
        foreach (var p in _gem) { int d = p.x - p.y; dMin = Mathf.Min(dMin, d); dMax = Mathf.Max(dMax, d); }
        var frames = new List<Sprite>();
        for (int d = dMin - 1; d <= dMax + 1; d++)
        {
            var f = (Color32[])px.Clone();
            foreach (var p in _gem)
            {
                int k = p.x - p.y;
                if (k == d) f[p.y * w + p.x] = new Color32(255, 248, 244, 255);
                else if (k == d - 1 || k == d + 1) f[p.y * w + p.x] = Mix(f[p.y * w + p.x], Color.white, 0.5f);
            }
            frames.Add(MakeSprite(f, w, h, pivot));
        }
        _glintFrames = frames.ToArray();

        // Shot frames: the gem's own shading kept, pushed towards a hot red, then easing back.
        _shotFrames = new Sprite[ShotFrames];
        for (int i = 0; i < ShotFrames; i++)
        {
            float k = 1f - i / (float)ShotFrames;
            var f = (Color32[])px.Clone();
            foreach (var p in _gem)
            {
                Color32 c = f[p.y * w + p.x];
                bool highlight = c.g > 90;   // the pink shine stays lighter than the rest
                Color hot = highlight ? Color.Lerp(shotColor, Color.white, 0.45f) : shotColor;
                f[p.y * w + p.x] = Mix(c, hot, k * 0.9f);
            }
            _shotFrames[i] = MakeSprite(f, w, h, pivot);
        }

        var dotTex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        dotTex.SetPixel(0, 0, Color.white); dotTex.Apply();
        _dot = Sprite.Create(dotTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), _ppu);

        BuildHalo();
        BuildOrbit();
        BuildWisps(dotTex);
        return true;
    }

    private void BuildHalo()
    {
        if (haloMaterial == null) return;
        var go = new GameObject("Halo", typeof(MeshFilter), typeof(MeshRenderer));
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        go.GetComponent<MeshFilter>().sharedMesh = QuadMesh();
        float size = haloSize / _ppu;
        go.transform.localScale = new Vector3(size, size, size);
        _haloInstance = new Material(haloMaterial);
        _haloInstance.SetFloat("_Pull", 0.02f);              // it's held, inches from the camera
        _haloInstance.SetFloat("_Pixels", haloSize);         // its steps the size of the staff's pixels
        _haloInstance.SetFloat("_Opacity", haloOpacity);
        _halo = go.GetComponent<MeshRenderer>();
        _halo.sharedMaterial = _haloInstance;
        _halo.sortingLayerID = _staff.sortingLayerID;
        _halo.sortingOrder = _staff.sortingOrder - 1;
        _halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _halo.receiveShadows = false;
        _haloBlock = new MaterialPropertyBlock();
    }

    private static Mesh _quad;
    private static Mesh QuadMesh()
    {
        if (_quad != null) return _quad;
        _quad = new Mesh { name = "StaffHaloQuad" };
        _quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        _quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        _quad.RecalculateBounds();
        return _quad;
    }

    private void BuildOrbit()
    {
        for (int i = 0; i < orbiters; i++)
        {
            var o = new Orbiter
            {
                head = Dot("Mote"),
                tail = new SpriteRenderer[tail],
                offset = i / (float)Mathf.Max(1, orbiters) + Random.Range(-0.04f, 0.04f),
                radiusJitter = Random.Range(0.85f, 1.1f),
            };
            for (int k = 0; k < tail; k++) o.tail[k] = Dot("Tail");
            _orbit.Add(o);
        }
    }

    private Inflow AddInflow()
    {
        var f = new Inflow { r = Dot("Inflow") };
        _inflow.Add(f);
        return f;
    }

    private SpriteRenderer Dot(string name)
    {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        var r = go.GetComponent<SpriteRenderer>();
        r.sprite = _dot;
        r.sharedMaterial = _staff.sharedMaterial;
        r.sortingLayerID = _staff.sortingLayerID;
        r.sortingOrder = _staff.sortingOrder + 1;
        return r;
    }

    // World-space particles: left where they were let go, so they stream off as the staff moves.
    private void BuildWisps(Texture2D white)
    {
        var go = new GameObject("Wisps");
        go.layer = gameObject.layer;   // drawn by the weapon camera, like the staff
        go.transform.SetParent(transform, false);
        _wisps = go.AddComponent<ParticleSystem>();
        _wisps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        float pixel = transform.lossyScale.x / _ppu;   // one of the staff's pixels, in meters

        var main = _wisps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(wispLife.x, wispLife.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(pixel * 0.8f, pixel * 1.3f);
        main.startColor = wispStart;
        main.gravityModifier = -0.02f;   // drifts up a little
        main.maxParticles = 120;
        main.playOnAwake = true;
        main.scalingMode = ParticleSystemScalingMode.Shape;

        var em = _wisps.emission;
        em.rateOverTime = wispRate;
        em.rateOverDistance = wispPerMeter;

        var shape = _wisps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = Mathf.Max(0.001f, _gemReach * pixel);

        var col = _wisps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(wispStart, 0f), new GradientColorKey(wispEnd, 1f) },
                     new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var size = _wisps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        _wispMaterial = new Material(_staff.sharedMaterial) { mainTexture = white };
        r.sharedMaterial = _wispMaterial;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sortingLayerID = _staff.sortingLayerID;
        r.sortingOrder = _staff.sortingOrder + 1;
        _wisps.Play();
    }

    private Sprite MakeSprite(Color32[] px, int w, int h, Vector2 pivot)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(pivot.x / w, pivot.y / h), _ppu);
    }

    private static Color32 Mix(Color32 a, Color b, float k)
    {
        Color32 b32 = b;
        return new Color32((byte)(a.r + (b32.r - a.r) * k), (byte)(a.g + (b32.g - a.g) * k), (byte)(a.b + (b32.b - a.b) * k), a.a);
    }

    // The sprite's own pixels. Its texture isn't readable, so it's copied through the GPU once.
    private static Color32[] ReadPixels(Sprite s, out int w, out int h)
    {
        var tex = s.texture;
        // Its whole rect, not textureRect: that's trimmed to what's drawn, at a fractional offset, and frames cut
        // from it sat a pixel off from the sprite itself.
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
        // Keep the art crisp: no half-see-through edges.
        for (int i = 0; i < px.Length; i++) if (px[i].a < 128) px[i] = new Color32(0, 0, 0, 0); else px[i].a = 255;
        return px;
    }
}
