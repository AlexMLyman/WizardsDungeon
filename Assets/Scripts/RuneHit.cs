using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where a book rune lands (2026-12-27, being tried; RuneShot spawns it). Two looks:
/// Shatter: a one-frame white flash of the rune, then it comes apart into its own strokes, which fly outward,
///   tumble, fall and burn out (gold, amber, dark), with a few embers.
/// Pop: the rune swells to 1.5x, flashes white, then bursts into embers.
/// Stamp (walls only; on anything else it pops): the rune presses flat onto the wall, white for two frames,
///   then amber, then a dithered dark imprint, then gone, while two of its strokes peel off and drop.
/// PopStamp (walls only; on anything else it pops): Pop's swell, white flash and burst of embers, flat on the
///   wall, and then the stamp's imprint fades where it was.
/// Spark (Alex, 2026-12-27): Pop's burst of embers with no swell and no white, and a small, toned-down shatter:
///   one or two of the rune's pieces, small, that don't fly far. Kept sparse: it's rapid fire, and too much
///   around the runes hides them. On a wall it leaves a mark: the rune's flat silhouette in amber (not the shot's
///   own colors), which dithers out.
/// A stamp is cut to the wall: pixels that would hang past a corner or edge into the air aren't drawn.
/// Everything faces the camera and is sized in the rune's own pixels.
/// </summary>
public class RuneHit : MonoBehaviour
{
    public enum Look { Shatter, Pop, Stamp, PopStamp, Spark }

    /// <summary>How it fades, being tried (Alex, 2026-12-27). Gold: stays gold (the stamp dithers out in gold).
    /// Lightens: pales towards white, never quite reaching it. Darkens: amber, then brown.
    /// J cycles them in Play mode (editor only, RuneShot).</summary>
    public enum Fade { Gold, Lightens, Darkens }
    public static Fade FadeLook = Fade.Lightens;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetFade() => FadeLook = Fade.Lightens;

    // Lightens: how far towards white each step goes. The last stays short of white.
    private static readonly float[] Pale = { 0f, 0.15f, 0.3f, 0.45f };
    private const float ShatterPieceScale = 0.6f;
    // Spark's toned-down shatter.
    private const int SparkPiecesMin = 1, SparkPiecesMax = 2, SparkEmbers = 6;
    private const float MarkSolid = 0.35f, MarkEnd = 0.8f;   // the mark: flat amber, then dithered, then gone
    private const float SparkPieceScale = 0.5f, SparkSpeedMin = 2.5f, SparkSpeedMax = 4.5f, SparkLifeMin = 0.45f, SparkLifeMax = 0.65f;   // Shatter's flying pieces, smaller than the rune they came from
    private static readonly Dictionary<(Sprite, int), Sprite> Lightened = new Dictionary<(Sprite, int), Sprite>();
    private static readonly Color[] EmberPale = { new Color32(250, 222, 110, 255), new Color32(252, 234, 168, 255), new Color32(253, 243, 208, 255) };

    // The light the rune leaves where it lands, so it doesn't vanish with the shot.
    private static readonly Color LightColor = new Color(1f, 0.8f, 0.2f);
    /// <summary>How bright a hit's light is: dimmer than it was (1) for the book's ordinary rapid fire (Alex, 2026-12-27).</summary>
    public const float NormalLight = 0.55f;
    private const float LightReach = 4f, LightLift = 0.25f, LightOnEnemy = 0.2f, LightAfterBurst = 0.4f;

    private class Bit
    {
        public SpriteRenderer r;
        public Vector3 pos, vel;
        public float angle, spin, age, life, scale = 1f;
        public bool ember;
        public Sprite baseSprite;
    }

    private const float Gravity = 12f;   // heavy, so fast pieces still drop
    private static readonly Color Gold = Color.white;                       // the sprites are drawn gold already
    private static readonly Color Amber = new Color(0.86f, 0.68f, 0.36f);
    private static readonly Color Dark = new Color(0.48f, 0.32f, 0.15f);
    private static readonly Color EmberGold = new Color32(250, 222, 110, 255);
    private static readonly Color EmberAmber = new Color32(214, 150, 40, 255);
    private static readonly Color EmberDark = new Color32(120, 70, 16, 255);
    private static Sprite _dot;

    private readonly List<Bit> _bits = new List<Bit>();
    private Look _look;
    private Sprite[] _strokes;
    private Sprite _flash, _rune;
    private float _px;          // one rune pixel, in meters
    private Material _material;
    private Vector3 _dir;
    private float _age;
    private bool _broken;
    private SpriteRenderer _whole;
    private Vector3 _normal;    // Stamp: the wall's, pointing out of it
    private static readonly Dictionary<Sprite, Sprite> Dithered = new Dictionary<Sprite, Sprite>();
    private bool[] _keep;       // a stamp's pixels that sit on the wall; null when all of them do
    private readonly Dictionary<Sprite, Sprite> _masked = new Dictionary<Sprite, Sprite>();
    private readonly List<Texture2D> _maskTextures = new List<Texture2D>();
    private int _wallMask;
    private bool IsStamp => _look == Look.Stamp || _look == Look.PopStamp;
    private const float PopSwell = 0.066f, PopBurst = 0.1f;

    // Stamp timings, in seconds.
    private const float StampWhite = 2f / 30f, StampAmber = 0.6f, StampEnd = 1.6f, StampLift = 0.03f;

    /// <param name="wallNormal">For Stamp: the wall's normal; zero when it didn't land on a still wall (it pops instead).</param>
    /// <param name="wallMask">For stamps: the layers it presses onto, to cut it to the wall's edges.</param>
    public static void Spawn(Look look, Vector3 at, Vector3 dir, Sprite rune, Sprite flash, Sprite[] strokes, float pixel, Material material, int layer, Vector3 wallNormal = default, int wallMask = 1 << 3, float light = NormalLight)
    {
        if ((look == Look.Stamp || look == Look.PopStamp) && wallNormal == Vector3.zero) look = Look.Pop;
        var go = new GameObject("RuneHit");
        go.layer = layer;
        go.transform.position = at;
        var hit = go.AddComponent<RuneHit>();
        hit._normal = wallNormal;
        hit._wallMask = wallMask;
        hit._look = look; hit._rune = rune; hit._flash = flash; hit._strokes = strokes;
        hit._px = pixel; hit._material = material; hit._dir = dir.sqrMagnitude > 0f ? dir.normalized : Vector3.forward;
        hit.Begin();
        hit.Light(wallNormal, light);
    }

    private void Light(Vector3 wallNormal, float strength)
    {
        var go = new GameObject("Light");
        go.transform.SetParent(transform, false);
        bool onWall = wallNormal != Vector3.zero;
        go.transform.position = transform.position + (onWall ? wallNormal * LightLift : Vector3.zero);
        var glow = go.AddComponent<GlowSource>();
        glow.Configure(LightColor, LightReach, Mathf.Clamp01(strength));
        // On a stamp it dims from the moment it lands, with the stamp; elsewhere it dies out quickly.
        if (IsStamp) glow.FadeOver(StampEnd, 2f);
        else if (_look == Look.Spark && onWall) glow.FadeOver(MarkEnd, 2f);
        else glow.FadeOver(onWall ? LightAfterBurst : LightOnEnemy, 2f);
    }

    private void Begin()
    {
        // The whole rune: white for one frame (Shatter), or swelling (Pop).
        if (_look == Look.Spark && _normal == Vector3.zero) return;   // in the air: it just bursts
        _whole = NewRenderer(_look == Look.Pop || _look == Look.PopStamp ? _rune : _flash);
        _whole.transform.localScale = Vector3.one * (_px * 16f);
        if (_look == Look.Spark) _whole.color = Amber;   // the mark: the flash sprite is a plain white silhouette
        if (IsStamp || _look == Look.Spark)
        {
            // Flat on the wall, facing out of it, with the rune upright.
            _whole.transform.position = transform.position + _normal * StampLift;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, _normal);
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(Camera.main != null ? Camera.main.transform.up : Vector3.forward, _normal);
            _whole.transform.rotation = Quaternion.LookRotation(-_normal, up);
            FindWall();
            _whole.sprite = Masked(_whole.sprite);
        }
    }

    /// <summary>Which of the stamp's pixels sit on the wall: a short ray from just in front of each pixel must meet
    /// the same flat surface. Past a column's corner or a wall's end it meets nothing (or something further back).</summary>
    private void FindWall()
    {
        Sprite s = _rune != null ? _rune : _flash;
        if (s == null) return;
        Rect r = s.textureRect;
        int w = (int)r.width, h = (int)r.height;
        Color[] a = Pixels(s), b = _flash != null && _flash != s ? Pixels(_flash) : null;
        if (a == null) return;
        Transform t = _whole.transform;
        var keep = new bool[w * h];
        bool all = true;
        const float Front = 0.1f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                bool used = a[i].a > 0f || (b != null && b.Length == a.Length && b[i].a > 0f);
                if (!used) { keep[i] = true; continue; }
                Vector3 p = t.position + t.right * ((x + 0.5f - s.pivot.x) * _px) + t.up * ((y + 0.5f - s.pivot.y) * _px);
                bool on = Physics.Raycast(p + _normal * Front, -_normal, out RaycastHit hit, Front + 0.2f, _wallMask, QueryTriggerInteraction.Ignore)
                          && Mathf.Abs(hit.distance - (Front + StampLift)) < 0.06f && Vector3.Dot(hit.normal, _normal) > 0.9f
                          && SurfaceMarks.Allowed(hit.collider);
                keep[i] = on;
                if (!on) all = false;
            }
        _keep = all ? null : keep;
    }

    private static Color[] Pixels(Sprite s)
    {
        Rect r = s.textureRect;
        try { return s.texture.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height); }
        catch { return null; }
    }

    /// <summary>The sprite with the pixels off the wall taken out (this stamp only).</summary>
    private Sprite Masked(Sprite s)
    {
        if (_keep == null || s == null) return s;
        if (_masked.TryGetValue(s, out var m)) return m;
        Color[] px = Pixels(s);
        Rect r = s.textureRect;
        int w = (int)r.width, h = (int)r.height;
        if (px == null || px.Length != _keep.Length) { _masked[s] = s; return s; }
        for (int i = 0; i < px.Length; i++) if (!_keep[i]) px[i] = Color.clear;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels(px); tex.Apply();
        _maskTextures.Add(tex);
        m = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(s.pivot.x / w, s.pivot.y / h), s.pixelsPerUnit);
        _masked[s] = m;
        return m;
    }

    private void OnDestroy()
    {
        foreach (var m in _masked.Values) if (m != null && _maskTextures.Contains(m.texture)) Destroy(m);
        foreach (var t in _maskTextures) Destroy(t);
    }

    private void Stamp(Vector3 right, Vector3 up)
    {
        bool pop = _look == Look.PopStamp;
        float t0 = pop ? PopBurst : StampWhite;   // when the imprint starts
        if (pop && !_broken && _whole != null)
        {
            // Pop, flat on the wall: swell, one white frame, then burst into embers and settle into the imprint.
            Transform w = _whole.transform;
            if (_age < PopSwell)
            {
                _whole.sprite = Masked(_rune != null ? _rune : _flash);
                w.localScale = Vector3.one * (_px * 16f * Mathf.Lerp(1f, 1.5f, _age / PopSwell));
                return;
            }
            if (_age < PopBurst)
            {
                _whole.sprite = Masked(_flash);
                w.localScale = Vector3.one * (_px * 16f * 1.5f);
                return;
            }
            _broken = true;
            w.localScale = Vector3.one * (_px * 16f);
            Embers(w.position + _normal * 0.05f, w.right, w.up, _normal, 14);
        }
        if (!pop && _age >= StampWhite && _strokes != null && _strokes.Length > 0 && !_broken)
        {
            _broken = true;   // peel two strokes off, once
            Transform w = _whole.transform;
            var order = new List<Sprite>(_strokes);
            for (int i = 0; i < 2 && order.Count > 0; i++)
            {
                int k = Random.Range(0, order.Count);
                Sprite s = order[k]; order.RemoveAt(k);
                if (s == null) continue;
                Vector2 off = (s.pivot - new Vector2(10f, 10f)) * _px;
                Vector3 start = w.position + w.right * off.x + w.up * off.y + _normal * 0.02f;
                Vector3 vel = _normal * Random.Range(1f, 2f) + w.right * Random.Range(-1.5f, 1.5f) + Vector3.up * Random.Range(0.5f, 1.5f);
                Add(s, start, vel, Random.Range(0.8f, 1.1f), Random.Range(350f, 650f) * (Random.value < 0.5f ? -1f : 1f), false);
            }
        }
        if (_whole == null) return;
        if (_age >= StampEnd) { Destroy(_whole.gameObject); _whole = null; return; }
        if (_age < t0) return;
        Sprite rune = _rune != null ? _rune : _flash;
        if (FadeLook == Fade.Lightens)
        {
            // Gold, then paler in steps, then dithered and palest (never pure white).
            _whole.color = Color.white;
            float k = (_age - t0) / (StampEnd - t0);
            int step = k < 0.4f ? 0 : k < 0.65f ? 1 : k < 0.85f ? 2 : 3;   // holds gold a while first
            _whole.sprite = Masked(step < 3 ? LighterOf(rune, step) : DitherOf(LighterOf(rune, 3)));
            return;
        }
        if (FadeLook == Fade.Gold)
        {
            // Gold the whole time, then dithered gold.
            _whole.color = Color.white;
            _whole.sprite = Masked(_age < StampAmber ? rune : DitherOf(rune));
            return;
        }
        if (_age < StampAmber) { _whole.sprite = Masked(rune); _whole.color = Amber; return; }
        _whole.sprite = Masked(DitherOf(_flash));
        _whole.color = Dark;
    }

    /// <summary>A copy of the sprite with every pixel moved part way to white (Pale[step]), made once each.</summary>
    private static Sprite LighterOf(Sprite s, int step)
    {
        if (s == null || step <= 0) return s;
        if (Lightened.TryGetValue((s, step), out var d)) return d;
        Rect r = s.textureRect;
        int w = (int)r.width, h = (int)r.height;
        Color[] px;
        try { px = s.texture.GetPixels((int)r.x, (int)r.y, w, h); }
        catch { Lightened[(s, step)] = s; return s; }   // not readable: stays as it is
        float t = Pale[step];
        for (int i = 0; i < px.Length; i++)
        {
            Color c = px[i];
            px[i] = new Color(Mathf.Lerp(c.r, 1f, t), Mathf.Lerp(c.g, 1f, t), Mathf.Lerp(c.b, 1f, t), c.a);
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels(px); tex.Apply();
        d = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(s.pivot.x / w, s.pivot.y / h), s.pixelsPerUnit);
        Lightened[(s, step)] = d;
        return d;
    }

    /// <summary>The rune's white silhouette with every other pixel taken out, made once per rune.</summary>
    private static Sprite DitherOf(Sprite s)
    {
        if (s == null) return null;
        if (Dithered.TryGetValue(s, out var d)) return d;
        Rect r = s.textureRect;
        int w = (int)r.width, h = (int)r.height;
        Color[] px;
        try { px = s.texture.GetPixels((int)r.x, (int)r.y, w, h); }
        catch { Dithered[s] = s; return s; }   // not readable: no dither, just the dark silhouette
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (((x + y) & 1) == 1) px[y * w + x] = Color.clear;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels(px); tex.Apply();
        d = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(s.pivot.x / w, s.pivot.y / h), s.pixelsPerUnit);
        Dithered[s] = d;
        return d;
    }

    private SpriteRenderer NewRenderer(Sprite s)
    {
        var go = new GameObject("Bit");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = s;
        if (_material != null) r.sharedMaterial = _material;
        return r;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        _age += dt;
        Camera cam = Camera.main;
        Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
        Vector3 right = face * Vector3.right, up = face * Vector3.up;

        Mark();
        if (IsStamp) Stamp(right, up);
        else if (!_broken)
        {
            if (_look == Look.Spark) BreakKeepingMark(right, up);   // at once: nothing white first
            else if (_look == Look.Shatter)
            {
                if (_age >= 1f / 30f) Break(right, up);
            }
            else
            {
                // Swell over two frames, then one white frame at full size, then burst.
                float k = _age / 0.066f;
                if (_whole != null)
                {
                    _whole.sprite = k < 1f ? _rune : _flash;
                    _whole.transform.localScale = Vector3.one * (_px * 16f * Mathf.Lerp(1f, 1.5f, Mathf.Clamp01(k)));
                }
                if (_age >= 0.1f) Break(right, up);
            }
            if (_whole != null) _whole.transform.rotation = face;
        }

        for (int i = _bits.Count - 1; i >= 0; i--)
        {
            var b = _bits[i];
            b.age += dt;
            if (b.age >= b.life) { Destroy(b.r.gameObject); _bits.RemoveAt(i); continue; }
            b.vel += Vector3.down * Gravity * dt;
            b.pos += b.vel * dt;
            b.angle += b.spin * dt;
            var t = b.r.transform;
            t.position = b.pos;
            t.rotation = face * Quaternion.Euler(0f, 0f, b.angle);
            float k = b.age / b.life;   // in steps, not smooth, to suit the pixel art
            if (FadeLook == Fade.Lightens)
            {
                int step = Mathf.Min(2, (int)(k * 3f));
                if (b.ember) b.r.color = k < 0.15f ? Color.white : EmberPale[step];
                else b.r.color = Gold;   // the rune's pieces stay gold (Alex)
            }
            else if (FadeLook == Fade.Gold) b.r.color = b.ember ? (k < 0.15f ? Color.white : EmberGold) : Gold;
            else if (b.ember) b.r.color = k < 0.15f ? Color.white : k < 0.45f ? EmberGold : k < 0.75f ? EmberAmber : EmberDark;
            else b.r.color = k < 0.35f ? Gold : k < 0.7f ? Amber : Dark;
        }
        if (_broken && _bits.Count == 0 && _whole == null && _mark == null && (!IsStamp || _age > StampEnd)) Destroy(gameObject);
        else if (IsStamp && _age > StampEnd + 1f) Destroy(gameObject);
    }

    private SpriteRenderer _mark;

    private void BreakKeepingMark(Vector3 right, Vector3 up)
    {
        _mark = _whole;
        _whole = null;   // so Break leaves it
        Break(right, up);
    }

    private void Mark()
    {
        if (_mark == null) return;
        if (_age >= MarkEnd) { Destroy(_mark.gameObject); _mark = null; return; }
        if (_age >= MarkSolid) _mark.sprite = Masked(DitherOf(_flash));
    }

    private void Break(Vector3 right, Vector3 up)
    {
        _broken = true;
        if (_whole != null) Destroy(_whole.gameObject);
        Vector3 at = transform.position;
        Vector3 back = -_dir;   // towards where the shot came from
        if (_look == Look.Shatter && _strokes != null)
        {
            foreach (var s in _strokes)
            {
                if (s == null) continue;
                // Each piece is pivoted at its own centre, which sits this far from the rune's centre.
                Vector2 off = (s.pivot - new Vector2(10f, 10f)) * _px;
                Vector3 start = at + right * off.x + up * off.y;
                Vector2 out2 = off.sqrMagnitude > 0.0001f ? off.normalized : Random.insideUnitCircle.normalized;
                Vector3 vel = (right * out2.x + up * out2.y) * Random.Range(5f, 9f) + up * Random.Range(1.5f, 3f) + back * Random.Range(0.5f, 2f);
                var piece = Add(s, start, vel, Random.Range(0.8f, 1.2f), Random.Range(500f, 1000f) * (Random.value < 0.5f ? -1f : 1f), false);
                piece.r.transform.localScale = Vector3.one * (_px * 16f * ShatterPieceScale);
            }
            Embers(at, right, up, back, 5);
        }
        else if (_look == Look.Spark && _strokes != null)
        {
            // A few small pieces that don't go far.
            var order = new List<Sprite>(_strokes);
            order.RemoveAll(x => x == null);
            int count = Mathf.Min(order.Count, Random.Range(SparkPiecesMin, SparkPiecesMax + 1));
            for (int i = 0; i < count; i++)
            {
                int k = Random.Range(0, order.Count);
                Sprite s = order[k]; order.RemoveAt(k);
                Vector2 off = (s.pivot - new Vector2(10f, 10f)) * _px;
                Vector3 start = at + right * off.x + up * off.y;
                Vector2 out2 = off.sqrMagnitude > 0.0001f ? off.normalized : Random.insideUnitCircle.normalized;
                Vector3 vel = (right * out2.x + up * out2.y) * Random.Range(SparkSpeedMin, SparkSpeedMax) + up * Random.Range(1f, 2f) + back * Random.Range(0.3f, 1f);
                var piece = Add(s, start, vel, Random.Range(SparkLifeMin, SparkLifeMax), Random.Range(400f, 800f) * (Random.value < 0.5f ? -1f : 1f), false);
                piece.r.transform.localScale = Vector3.one * (_px * 16f * SparkPieceScale);
            }
            Embers(at, right, up, back, SparkEmbers);
        }
        else Embers(at, right, up, back, 14);
    }

    private void Embers(Vector3 at, Vector3 right, Vector3 up, Vector3 back, int count)
    {
        if (_dot == null)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white); tex.Apply();
            _dot = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }
        for (int i = 0; i < count; i++)
        {
            Vector2 d = Random.insideUnitCircle.normalized;
            Vector3 vel = (right * d.x + up * d.y) * Random.Range(3f, 7f) + up * 1.5f + back * Random.Range(0.5f, 1.5f);
            var b = Add(_dot, at + (right * d.x + up * d.y) * _px * 4f, vel, Random.Range(0.5f, 0.9f), 0f, true);
            b.r.transform.localScale = Vector3.one * _px;
        }
    }

    private Bit Add(Sprite s, Vector3 pos, Vector3 vel, float life, float spin, bool ember)
    {
        var r = NewRenderer(s);
        r.transform.position = pos;
        if (!ember) r.transform.localScale = Vector3.one * (_px * 16f);
        var b = new Bit { r = r, pos = pos, vel = vel, life = life, spin = spin, ember = ember, baseSprite = s };
        _bits.Add(b);
        return b;
    }
}
