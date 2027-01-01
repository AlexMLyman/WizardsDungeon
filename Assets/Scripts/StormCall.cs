using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Skyfall, the storm staff's special: a huge storm cloud rolls out overhead from the player, across the
/// ceilings (drawn by the environment shaders from StormField.hlsl) with puffs of cloud hanging under them, and
/// the floor below goes dim in its shadow. Then lightning comes down on every enemy the player can see under
/// it, nearest first, a fraction of a second apart, with a few more bolts onto empty floor for show. Each bolt
/// does a big hit (enough to kill anything but a boss), throws the enemy up, bursts sparks and arcs, and blows up
/// breakables near it. The first bolt slows the whole game for a second (SlowMotion). Then the cloud rumbles
/// and fades. Purple sparks rain down from it the whole time, and down the screen too (ScreenRain), so it's
/// plain what's happening without looking up.
/// Cast by BombLauncher, which owns the settings.
/// </summary>
public class StormCall : MonoBehaviour
{
    [System.Serializable]
    public class Settings
    {
        [Tooltip("Mana it costs. The bar holds 100.")]
        public float cost = 100f;
        [Tooltip("How far the cloud spreads around the player, m.")]
        public float radius = 20f;
        [Tooltip("Seconds for the cloud to roll out before the first bolt.")]
        public float gather = 0.6f;
        [Tooltip("The bolts all come down within this many seconds, however many enemies there are.")]
        public float strikeTime = 2f;
        [Tooltip("Most seconds between bolts.")]
        public float strikeGap = 0.18f;
        [Tooltip("Damage of each bolt.")]
        public float damage = 100f;
        public float force = 600f;
        [Tooltip("Bolts onto empty floor, for show.")]
        public int extraStrikes = 6;
        [Tooltip("Breakables this close to a bolt explode, m.")]
        public float smashRadius = 1.5f;
        [Tooltip("Height of the cloud above the player's feet where there's no ceiling, m.")]
        public float openHeight = 8f;
        [Tooltip("Puffs of cloud hanging under the ceiling.")]
        public int puffs = 45;
        [Tooltip("Sparks raining down from the cloud each second (fewer as it fades), and how fast they fall, m/s.")]
        public float rainPerSecond = 500f;
        public Vector2 rainSpeed = new Vector2(11f, 16f);
        [Tooltip("They fall within this far of the player, m, where they can be seen.")]
        public float rainRadius = 14f;
        [Tooltip("Streaks falling down the screen each second, and drops hitting the lens. 0 for no rain on the screen.")]
        public float screenRain = 70f;
        public float screenDrops = 6f;
        [Tooltip("Seconds the cloud rumbles on after the last bolt, then seconds to fade.")]
        public float linger = 0.5f;
        public float fadeTime = 1f;
        [Header("Slow motion, from the first bolt")]
        [Tooltip("Game speed while slowed.")]
        [Range(0.05f, 1f)] public float slowScale = 0.3f;
        [Tooltip("Real seconds slowed, then real seconds easing back to full speed.")]
        public float slowHold = 0.6f;
        public float slowEase = 0.4f;
        [Tooltip("Real seconds of hit pause on the first bolt.")]
        public float hitPause = 0.05f;
        [Range(0f, 1f)] public float shake = 1f;
        public LayerMask surfaces = (1 << 0) | (1 << 3);
    }

    private class Bolt
    {
        public Vector3 from, to;
        public float age;
        public int seed;
        public bool landed;
        public System.Action onLand;
        public readonly List<Vector3> points = new();
        public readonly List<(int at, Vector3 way, float length)> forks = new();
        public float nextJag;
    }

    private struct Strike { public float time; public Enemy enemy; public Vector3 at; }
    private struct Puff { public Vector3 at; public float dist; public Vector3[] dots; public float seed; }
    private struct Drop { public Vector3 at; public float speed, floor, splash; public int length; }

    private const float Grow = 0.06f, FlashEnd = 0.11f, BrightEnd = 0.22f, BoltLife = 0.42f, JagTime = 1f / 20f;
    private const float PuffDot = ArcPixels.Dot * 2f;

    private static StormCall _owner;
    private static readonly int AtId = Shader.PropertyToID("_StormAt"), ShapeId = Shader.PropertyToID("_StormShape"),
        HitsId = Shader.PropertyToID("_StormHits"), LightId = Shader.PropertyToID("_StormLight"),
        MidId = Shader.PropertyToID("_StormMid"), DarkId = Shader.PropertyToID("_StormDark");

    private Settings _s;
    private Material _material;
    private ElectricSparks _sparks;
    private ElectricColors _colors;
    private Color _light, _mid, _dark;
    private Transform _eye;
    private Vector3 _centre;   // the player's feet
    private float _top;        // the cloud's height over the player
    private float _age, _endAt = float.MaxValue;
    private bool _targeted, _firstStruck;
    private readonly List<Strike> _strikes = new();
    private readonly List<Bolt> _bolts = new();
    private readonly List<Puff> _puffs = new();
    private readonly List<Drop> _rain = new();
    private float _rainDebt;
    private ScreenRain _screen;
    private readonly Vector4[] _hits = new Vector4[6];
    private readonly float[] _hitTimes = new float[6];
    private int _nextHit;
    private readonly HashSet<Vector3Int> _cells = new();
    private static readonly Collider[] Near = new Collider[64];

    public bool Casting => !_targeted || _age < _s.gather + 0.3f;

    public static StormCall Cast(Settings settings, Transform eye, Material material, ElectricSparks sparksPrefab, ElectricColors colors)
    {
        var storm = new GameObject("Skyfall").AddComponent<StormCall>();
        storm.Begin(settings, eye, material, sparksPrefab, colors);
        return storm;
    }

    private void Begin(Settings settings, Transform eye, Material material, ElectricSparks sparksPrefab, ElectricColors colors)
    {
        _s = settings;
        _eye = eye;
        _material = material;
        _colors = colors;
        _sparks = ElectricSparks.For(sparksPrefab, colors);
        ElectricPalette.Get(colors, out _light, out _mid, out _dark);
        Vector3 e = eye.position;
        _centre = Physics.Raycast(e, Vector3.down, out RaycastHit floor, 6f, _s.surfaces, QueryTriggerInteraction.Ignore) ? floor.point : e + Vector3.down * 1.6f;
        _top = CloudHeight(e);
        for (int i = 0; i < _hitTimes.Length; i++) _hitTimes[i] = -100f;
        _owner = this;
        Shader.SetGlobalColor(LightId, _light);
        Shader.SetGlobalColor(MidId, _mid);
        Shader.SetGlobalColor(DarkId, _dark);
        MakePuffs();
        if (_s.screenRain > 0f || _s.screenDrops > 0f)
        {
            _screen = ScreenRain.Show(_light, _mid, _dark);
            _screen.StreaksPerSecond = _s.screenRain;
            _screen.BeadsPerSecond = _s.screenDrops;
        }

        // A bolt from just past the staff's head up into the sky as it's raised (any nearer and its dots are huge on screen).
        Vector3 ahead = eye.forward;
        ahead.y = 0f;
        Vector3 from = e + (ahead.sqrMagnitude > 0.01f ? ahead.normalized : eye.forward) * 3.5f + Vector3.up * 0.2f;
        AddBolt(from, new Vector3(from.x, CloudHeight(from), from.z), null, 2);
    }

    // The underside of the cloud over a point: just under the ceiling, or high up where there's none.
    private float CloudHeight(Vector3 p)
    {
        float open = _centre.y + _s.openHeight;
        if (Physics.Raycast(p, Vector3.up, out RaycastHit hit, Mathf.Max(0.5f, open - p.y), _s.surfaces, QueryTriggerInteraction.Ignore))
            return hit.point.y - 0.15f;
        return open;
    }

    // Puffs of cloud under the ceiling, only where the player could see them from here.
    private void MakePuffs()
    {
        Vector3 e = _eye.position;
        int tries = _s.puffs * 4;
        for (int t = 0; t < tries && _puffs.Count < _s.puffs; t++)
        {
            Vector2 r = Random.insideUnitCircle * _s.radius;
            var level = new Vector3(_centre.x + r.x, e.y, _centre.z + r.y);
            if (Physics.Linecast(e, level, _s.surfaces, QueryTriggerInteraction.Ignore)) continue;
            float size = Random.Range(0.9f, 1.8f);
            var at = new Vector3(level.x, CloudHeight(level) - size * 0.25f - Random.Range(0f, 0.4f), level.z);
            int count = Mathf.RoundToInt(22f * size * size);
            var dots = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 u = Random.insideUnitSphere;
                u.y *= 0.35f;
                dots[i] = u * size;
            }
            _puffs.Add(new Puff { at = at, dist = r.magnitude, dots = dots, seed = Random.value * 100f });
        }
    }

    private void Update()
    {
        if (_eye == null) { Destroy(gameObject); return; }
        _age += Time.deltaTime;
        if (!_targeted && _age >= _s.gather) Target();

        for (int i = _strikes.Count - 1; i >= 0; i--)
        {
            if (_age < _strikes[i].time) continue;
            var s = _strikes[i];
            _strikes.RemoveAt(i);
            StrikeAt(s);
        }

        _cells.Clear();
        for (int i = _bolts.Count - 1; i >= 0; i--)
        {
            var b = _bolts[i];
            b.age += Time.deltaTime;
            if (b.age >= BoltLife) { _bolts.RemoveAt(i); continue; }
            if (!b.landed && b.age >= Grow) { b.landed = true; b.onLand?.Invoke(); }
            DrawBolt(b);
        }

        float strength = Strength();
        DrawPuffs(strength);
        Rain(strength);
        if (_screen != null) _screen.Strength = strength * Mathf.Clamp01(Reach() / _s.radius);
        Field(strength);
        if (_age >= _endAt + _s.fadeTime && _bolts.Count == 0 && _rain.Count == 0) Destroy(gameObject);
    }

    private float Reach() => _s.radius * Mathf.Lerp(0.12f, 1f, 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / Mathf.Max(_s.gather, 0.01f)), 3f));

    private float Strength()
    {
        float growIn = Mathf.Clamp01(_age / 0.15f);
        float fade = _age > _endAt ? 1f - Mathf.Clamp01((_age - _endAt) / Mathf.Max(_s.fadeTime, 0.01f)) : 1f;
        return growIn * fade;
    }

    // Every enemy in view under the cloud, nearest first; and a few empty spots.
    private void Target()
    {
        _targeted = true;
        Vector3 e = _eye.position;
        var found = new List<(Enemy enemy, float dist)>();
        foreach (var enemy in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (enemy.IsDead) continue;
            Vector3 at = BodyOf(enemy);
            Vector2 flat = new Vector2(at.x - _centre.x, at.z - _centre.z);
            if (flat.magnitude > _s.radius || Mathf.Abs(at.y - _centre.y) > 6f) continue;
            if (Physics.Linecast(e, at, _s.surfaces, QueryTriggerInteraction.Ignore)) continue;
            found.Add((enemy, Vector3.Distance(e, at)));
        }
        found.Sort((a, b) => a.dist.CompareTo(b.dist));
        float gap = found.Count > 1 ? Mathf.Min(_s.strikeGap, _s.strikeTime / found.Count) : 0f;
        for (int i = 0; i < found.Count; i++)
            _strikes.Add(new Strike { time = _s.gather + i * gap, enemy = found[i].enemy, at = BodyOf(found[i].enemy) });

        float span = Mathf.Max(found.Count * gap, 0.8f);
        for (int i = 0, tries = 0; i < _s.extraStrikes && tries < _s.extraStrikes * 5; tries++)
        {
            Vector2 r = Random.insideUnitCircle * (_s.radius * 0.8f);
            var level = new Vector3(_centre.x + r.x, e.y, _centre.z + r.y);
            if ((level - e).sqrMagnitude < 9f) continue;   // not right on top of the player
            if (Physics.Linecast(e, level, _s.surfaces, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Raycast(level, Vector3.down, out RaycastHit floor, 8f, _s.surfaces, QueryTriggerInteraction.Ignore)) continue;
            _strikes.Add(new Strike { time = _s.gather + Random.Range(0.05f, span), at = floor.point });
            i++;
        }
        float last = _s.gather;
        foreach (var s in _strikes) last = Mathf.Max(last, s.time);
        _endAt = last + BoltLife + _s.linger;
    }

    private static Vector3 BodyOf(Enemy enemy)
    {
        var body = enemy.GetComponentInChildren<Collider>();
        return body != null ? body.bounds.center : enemy.transform.position + Vector3.up;
    }

    private void StrikeAt(Strike s)
    {
        Enemy enemy = s.enemy != null && !s.enemy.IsDead ? s.enemy : null;
        Vector3 at = enemy != null ? BodyOf(enemy) : s.at;
        Vector3 top = at + new Vector3(Random.Range(-0.7f, 0.7f), 0f, Random.Range(-0.7f, 0.7f));
        top.y = CloudHeight(at);
        if (top.y < at.y + 1f) top.y = at.y + 1f;
        AddBolt(top, at, () => Land(at, enemy), 3);
    }

    private void Land(Vector3 at, Enemy enemy)
    {
        Vector3 e = _eye.position;
        if (!_firstStruck)
        {
            _firstStruck = true;
            SlowMotion.Play(_s.slowScale, _s.slowHold, _s.slowEase);
            HitPause.Play(_s.hitPause);
            ScreenShake.Add(_s.shake);
        }
        else ScreenShake.Add(_s.shake * 0.45f);

        Vector3 floor = Physics.Raycast(at + Vector3.up * 0.1f, Vector3.down, out RaycastHit f, 5f, _s.surfaces, QueryTriggerInteraction.Ignore) ? f.point : at;
        Lightable.LightWithin(at, 3f);   // a bolt lights any unlit torch near where it lands (Alex, 2026-12-31)
        _hits[_nextHit] = new Vector4(floor.x, floor.y, floor.z, 0f);
        _hitTimes[_nextHit] = _age;
        _nextHit = (_nextHit + 1) % _hits.Length;

        if (enemy != null && !enemy.IsDead)
        {
            Vector3 away = at - e;
            away.y = 0f;
            Vector3 dir = (away.sqrMagnitude > 0.0001f ? away.normalized * 0.4f : Vector3.zero) + Vector3.up;
            enemy.TakeDamage(_s.damage, at, dir.normalized, _s.force);
        }
        if (_sparks != null) _sparks.Burst(at, Vector3.up, 26, 8f, 0.95f, 3f);

        // Arcs out from where it landed to the surfaces round it.
        for (int i = 0; i < 5; i++)
        {
            Vector3 way = Random.onUnitSphere;
            if (way.y > 0f) way.y = -way.y;
            if (Physics.Raycast(at, way, out RaycastHit hit, 2.6f, _s.surfaces, QueryTriggerInteraction.Ignore))
                ElectricArc.Strike(at, hit.point + hit.normal * 0.02f, hit.normal, Random.Range(0f, 0.05f), _material, _colors, 0.12f, _sparks, 4);
        }

        int n = Physics.OverlapSphereNonAlloc(floor + Vector3.up * 0.5f, _s.smashRadius, Near, _s.surfaces, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var b = Near[i].GetComponentInParent<Breakable>();
            if (b == null || !b.enabled) continue;
            Vector3 out_ = Near[i].bounds.center - floor;
            out_.y = 0f;
            b.Break(out_.sqrMagnitude > 0.0001f ? out_.normalized : Vector3.forward);
        }
    }

    private void AddBolt(Vector3 from, Vector3 to, System.Action onLand, int forks)
    {
        var b = new Bolt { from = from, to = to, onLand = onLand, seed = Random.Range(0, 100000) };
        for (int i = 0; i < forks; i++)
        {
            Vector3 way = Random.onUnitSphere;
            way.y = -Mathf.Abs(way.y) - 0.6f;
            b.forks.Add((0, way.normalized, Random.Range(0.8f, 2.2f)));
        }
        _bolts.Add(b);
    }

    // A new jagged path: a wandering walk from top to bottom, pulled back towards the straight line.
    private void Jag(Bolt b)
    {
        b.points.Clear();
        Vector3 along = b.to - b.from;
        float length = along.magnitude;
        int count = Mathf.Clamp(Mathf.RoundToInt(length / 0.4f) + 1, 5, 40);
        Vector3 dir = along / Mathf.Max(length, 0.001f);
        Vector3 side1 = Vector3.Cross(dir, Vector3.right).sqrMagnitude > 0.01f ? Vector3.Cross(dir, Vector3.right).normalized : Vector3.forward;
        Vector3 side2 = Vector3.Cross(dir, side1);
        Vector2 off = Vector2.zero;
        for (int i = 0; i < count; i++)
        {
            float t = i / (count - 1f);
            off = off * 0.6f + Random.insideUnitCircle * 0.35f;
            float pin = Mathf.Sin(Mathf.PI * t);   // both ends stay put
            b.points.Add(b.from + along * t + (side1 * off.x + side2 * off.y) * pin);
        }
        for (int i = 0; i < b.forks.Count; i++)
        {
            var f = b.forks[i];
            f.at = Random.Range(1, Mathf.Max(2, count - 2));
            b.forks[i] = f;
        }
    }

    private void DrawBolt(Bolt b)
    {
        if (_material == null) return;
        if (Time.time >= b.nextJag || b.points.Count == 0) { b.nextJag = Time.time + JagTime; Jag(b); }
        int count = b.points.Count;
        int shown = b.age < Grow ? Mathf.Max(2, Mathf.CeilToInt(count * b.age / Grow)) : count;

        Color core, glow;
        float thin = 0f;
        if (b.age < FlashEnd) { core = Color.white; glow = _light; }
        else if (b.age < BrightEnd) { core = _light; glow = _mid; }
        else { core = _mid; glow = _dark; thin = (b.age - BrightEnd) / (BoltLife - BrightEnd); }
        float coreSize = ArcPixels.Dot * (b.age < FlashEnd ? 2.5f : 2f), glowSize = ArcPixels.Dot * (thin > 0f ? 3f : 4.5f);

        for (int i = 1; i < shown; i++) Line(b.points[i - 1], b.points[i], core, glow, coreSize, glowSize, thin, b.seed);
        if (b.age < Grow) return;
        foreach (var f in b.forks)
        {
            if (f.at >= count) continue;
            Vector3 a = b.points[f.at];
            Vector3 prev = a;
            int steps = 4;
            for (int k = 1; k <= steps; k++)
            {
                Vector3 p = a + f.way * (f.length * k / steps) + Random.insideUnitSphere * 0.15f;
                Line(prev, p, core, glow, ArcPixels.Dot, glowSize * 0.6f, Mathf.Max(thin, 0.15f * k), b.seed + k);
                prev = p;
            }
        }
    }

    // World pixels along a segment, each cell once a frame. Thin leaves out more of them as a bolt dies.
    private void Line(Vector3 a, Vector3 b, Color core, Color glow, float coreSize, float glowSize, float thin, int seed)
    {
        float length = Vector3.Distance(a, b);
        int steps = Mathf.Max(1, Mathf.CeilToInt(length / ArcPixels.Dot));
        for (int i = 0; i <= steps; i++)
        {
            var c = ArcPixels.Cell(Vector3.Lerp(a, b, i / (float)steps));
            if (!_cells.Add(c)) continue;
            if (thin > 0f && Hash(c, seed) < thin) continue;
            Vector3 at = ArcPixels.Centre(c);
            ArcPixels.Add(at, core, coreSize, false, _material);
            if (glowSize > 0f) ArcPixels.Add(at, glow, glowSize, true, _material);
        }
    }

    // The puffs churn: each dot comes and goes, mostly dark, lit up near a fresh bolt.
    private void DrawPuffs(float strength)
    {
        if (_material == null || strength <= 0f) return;
        float reach = Reach();
        int frame = Mathf.FloorToInt(Time.time * 8f);
        foreach (var p in _puffs)
        {
            if (p.dist > reach) continue;
            float lit = 0f;
            for (int h = 0; h < _hits.Length; h++)
            {
                float age = _age - _hitTimes[h];
                if (age < 0f || age > 0.3f) continue;
                Vector2 flat = new Vector2(_hits[h].x - p.at.x, _hits[h].z - p.at.z);
                if (flat.sqrMagnitude < 16f) lit = Mathf.Max(lit, 1f - age / 0.3f);
            }
            for (int i = 0; i < p.dots.Length; i++)
            {
                float h = Hash(new Vector3Int(i, frame, (int)p.seed), 7);
                if (h > 0.55f * strength) continue;
                Vector3 at = p.at + p.dots[i];
                at = new Vector3(Mathf.Floor(at.x / PuffDot) + 0.5f, Mathf.Floor(at.y / PuffDot) + 0.5f, Mathf.Floor(at.z / PuffDot) + 0.5f) * PuffDot;
                bool under = p.dots[i].y < -0.1f;
                Color c = lit > 0.5f ? (h < 0.2f ? Color.white : _light) : lit > 0f ? _mid : (h < 0.04f ? _mid : _dark);
                if (!under && lit <= 0f && h < 0.25f) c = Color.Lerp(_dark, Color.black, 0.4f);
                ArcPixels.Add(at, c, PuffDot, true, _material);
            }
        }
    }

    // Sparks falling from the cloud: short streaks, bright at the head, that splash into a couple of dots on the floor.
    private void Rain(float strength)
    {
        Vector3 e = _eye.position;
        float reach = Mathf.Min(Reach(), _s.rainRadius);
        _rainDebt += _s.rainPerSecond * strength * Time.deltaTime;
        for (int guard = 0; _rainDebt >= 1f && guard < 64; guard++)
        {
            _rainDebt -= 1f;
            Vector2 r = Random.insideUnitCircle * reach;
            var level = new Vector3(_centre.x + r.x, e.y, _centre.z + r.y);
            if ((level - e).sqrMagnitude < 9f) continue;   // right by the camera its dots are big blocks
            if (Physics.Linecast(e, level, _s.surfaces, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Raycast(level, Vector3.down, out RaycastHit floor, 8f, _s.surfaces, QueryTriggerInteraction.Ignore)) continue;
            float top = CloudHeight(level) - 0.2f;
            _rain.Add(new Drop
            {
                at = new Vector3(level.x, Random.Range(Mathf.Lerp(floor.point.y, top, 0.6f), top), level.z),
                speed = Random.Range(_s.rainSpeed.x, _s.rainSpeed.y),
                floor = floor.point.y,
                length = Random.value < 0.3f ? 2 : 4
            });
        }
        if (_rainDebt > 1f) _rainDebt = 0f;
        if (_material == null) { _rain.Clear(); return; }

        float dot = ArcPixels.Dot;
        for (int i = _rain.Count - 1; i >= 0; i--)
        {
            var d = _rain[i];
            if (d.splash > 0f)
            {
                d.splash += Time.deltaTime;
                if (d.splash > 0.12f) { _rain.RemoveAt(i); continue; }
                _rain[i] = d;
                float spread = (1f + d.splash / 0.12f * 2f) * dot;
                Vector3 side = _eye.right * spread;
                Vector3 low = new Vector3(d.at.x, d.floor + dot * (d.splash < 0.06f ? 1.5f : 0.5f), d.at.z);
                ArcPixels.Add(low + side, _mid, dot, false, _material);
                ArcPixels.Add(low - side, _mid, dot, false, _material);
                continue;
            }
            d.at.y -= d.speed * Time.deltaTime;
            if (d.at.y <= d.floor) { d.splash = 0.0001f; _rain[i] = d; continue; }
            _rain[i] = d;
            for (int k = 0; k < d.length; k++)
            {
                Vector3 p = d.at + Vector3.up * (k * dot);
                if (p.y < d.floor) continue;
                ArcPixels.Add(ArcPixels.Centre(ArcPixels.Cell(p)), k == 0 ? _light : k == 1 ? _mid : _dark, dot, false, _material);
            }
        }
    }

    private void Field(float strength)
    {
        if (_owner != this) return;
        float reach = Reach();
        bool spreading = _age < _s.gather;
        Shader.SetGlobalVector(AtId, new Vector4(_centre.x, _centre.y, _centre.z, strength > 0f ? reach : 0f));
        Shader.SetGlobalVector(ShapeId, new Vector4(strength, _top, Time.time % 1000f, spreading ? 1f : 0f));
        for (int i = 0; i < _hits.Length; i++) _hits[i].w = _hitTimes[i] < -50f ? -1f : _age - _hitTimes[i];
        Shader.SetGlobalVectorArray(HitsId, _hits);
    }

    private void OnDestroy()
    {
        if (_screen != null) Destroy(_screen.gameObject);
        if (_owner != this) return;
        _owner = null;
        Shader.SetGlobalVector(AtId, Vector4.zero);
    }

    private static float Hash(Vector3Int c, int seed)
    {
        uint h = (uint)(c.x * 73856093) ^ (uint)(c.y * 19349663) ^ (uint)(c.z * 83492791) ^ (uint)(seed * 2654435761u);
        h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
        return (h & 0xffff) / 65536f;
    }
}
