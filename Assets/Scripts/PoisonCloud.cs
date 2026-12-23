using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// A poison potion's burst: low and slow, the opposite of fire. Green globs splash out and splat where they land;
/// a thick cloud sinks to the floor (heavier than air, so one that breaks high on a wall still pools below) and
/// creeps out, rolling, for several seconds, then thins away. The floor and the bottom of the walls under it get
/// a drifting haze with bubbles welling up and popping (PoisonField.hlsl). Every enemy inside is poisoned
/// (Poisoned), slowed, and stays poisoned for a while after it leaves, bubbles floating up off it. No big hit: the
/// damage comes slowly. It doesn't hurt the player, but one that breaks close by pushes them back a little.
/// The globs and the cloud are world pixels drawn by ArcPixels.
/// </summary>
public class PoisonCloud : PotionBurst
{
    // The game's poison colors (ScreenFeedback's).
    [SerializeField] private Color light = new Color32(172, 236, 144, 255);
    [SerializeField] private Color mid = new Color32(88, 190, 52, 255);
    [SerializeField] private Color dark = new Color32(20, 88, 38, 255);
    [Tooltip("For the globs, cloud and bubbles, drawn as world pixels by ArcPixels (Electric.mat).")]
    [SerializeField] private Material dotMaterial;

    [Header("Cloud")]
    [SerializeField] private float radius = 3.5f;
    [Tooltip("Seconds for the cloud to creep out to full size, from a third of it.")]
    [SerializeField] private float creepTime = 1.2f;
    [Tooltip("Seconds it hangs there at full strength, then how long it takes to thin away.")]
    [SerializeField] private float lingerTime = 5f;
    [SerializeField] private float fadeTime = 1.2f;
    [Tooltip("How high the cloud reaches off the floor, meters.")]
    [SerializeField] private float height = 0.8f;
    [Tooltip("Puffs of gas making up the cloud, and their radius in meters.")]
    [SerializeField] private int puffs = 18;
    [SerializeField] private Vector2 puffSize = new Vector2(0.35f, 0.7f);
    [Tooltip("Share of a puff's dots that are drawn at its middle (fewer towards the edge), so you can see through it.")]
    [SerializeField, Range(0f, 1f)] private float density = 0.4f;
    [Tooltip("Frames a second the gas churns at.")]
    [SerializeField] private float churnRate = 8f;

    [Header("Splash")]
    [Tooltip("Globs splashed out as it breaks. Up to 8 leave a splat where they land.")]
    [SerializeField] private int globs = 10;
    [SerializeField] private Vector2 globSpeed = new Vector2(2.5f, 5.5f);
    [SerializeField] private float globGravity = 14f;
    [Tooltip("Radius of a splat, meters.")]
    [SerializeField] private Vector2 splatSize = new Vector2(0.3f, 0.55f);

    [Header("Poison")]
    [SerializeField] private float tick = 0.5f;
    [Tooltip("Damage each tick to a poisoned enemy that's still in the cloud.")]
    [FormerlySerializedAs("damage")]
    [SerializeField] private float cloudDamage = 4.5f;
    [Tooltip("Damage each tick to a poisoned enemy once it's out of the cloud.")]
    [SerializeField] private float afterDamage = 2.25f;
    [Tooltip("The share of its speed a poisoned enemy goes at (1 for no slow).")]
    [SerializeField, Range(0.05f, 1f)] private float slow = 0.7f;
    [Tooltip("Seconds an enemy stays poisoned after it was last in the cloud.")]
    [SerializeField] private float afterPoison = 3f;
    [SerializeField] private float bubblesPerSecond = 7f;
    [Tooltip("Multiplied into a poisoned enemy's sprite (half of it, and all of it as it stings).")]
    [SerializeField] private Color poisonedTint = new Color32(150, 235, 110, 255);

    [Header("Player")]
    [Tooltip("It doesn't hurt the player, but pushes them back up to this far (m) and up at this speed (m/s) at the middle, nothing at the edge.")]
    [SerializeField] private float playerPush = 1.5f;
    [SerializeField] private float playerLift = 1.5f;

    [SerializeField] private LayerMask surfaces = (1 << 0) | (1 << 3);
    [SerializeField] private LayerMask enemies = 1 << 6;

    private struct Puff { public Vector2 home; public float y, size, seed, drift; }
    private struct Glob { public Vector3 at, velocity; public bool landed; }

    private Vector3 _base;   // the middle of the cloud, on the floor
    private float _age, _nextTick, _end;
    private bool _started;
    private Camera _cam;
    private readonly List<Puff> _puffs = new();
    private readonly List<Glob> _globs = new();
    private readonly Vector4[] _splats = new Vector4[8];
    private int _splatCount;
    private readonly HashSet<IDamageable> _seen = new();
    private static readonly Collider[] Near = new Collider[48];

    private static PoisonCloud _owner;
    private static readonly int AtId = Shader.PropertyToID("_PoisonAt"), ShapeId = Shader.PropertyToID("_PoisonShape"),
        LightId = Shader.PropertyToID("_PoisonLight"), MidId = Shader.PropertyToID("_PoisonMid"), DarkId = Shader.PropertyToID("_PoisonDark"),
        SplatsId = Shader.PropertyToID("_PoisonSplats");

    public override void Begin(Vector3 point, Vector3 normal)
    {
        if (normal.sqrMagnitude < 0.0001f) normal = Vector3.up;
        Vector3 off = point + normal.normalized * 0.3f;
        // Heavier than air: it pools on the floor below.
        _base = Physics.Raycast(off, Vector3.down, out RaycastHit floor, 6f, surfaces, QueryTriggerInteraction.Ignore) ? floor.point : point;
        _end = creepTime + lingerTime + fadeTime;
        _cam = Camera.main;
        _owner = this;
        Shader.SetGlobalVector(LightId, ForShader(light));
        Shader.SetGlobalVector(MidId, ForShader(mid));
        Shader.SetGlobalVector(DarkId, ForShader(dark));
        PushPlayer(_base + Vector3.up * 0.5f, radius * 0.6f, playerPush, playerLift, surfaces);

        for (int i = 0; i < puffs; i++)
            _puffs.Add(new Puff
            {
                home = Random.insideUnitCircle * 0.85f,
                y = Random.Range(0.15f, 0.65f),
                size = Random.Range(puffSize.x, puffSize.y),
                seed = Random.value * 100f,
                drift = Random.Range(0.15f, 0.35f) * (Random.value < 0.5f ? -1f : 1f)
            });
        Vector3 from = point + normal.normalized * 0.15f;
        for (int i = 0; i < globs; i++)
        {
            Vector2 way = Random.insideUnitCircle.normalized;
            Vector3 v = new Vector3(way.x, 0f, way.y) * Random.Range(globSpeed.x, globSpeed.y) + Vector3.up * Random.Range(1.5f, 3.5f);
            if (Vector3.Dot(v, normal) < 0f) v = Vector3.Reflect(v, normal);
            _globs.Add(new Glob { at = from, velocity = v });
        }
        _started = true;
        _nextTick = 0.1f;
        Field();
    }

    private void Update()
    {
        if (!_started) return;
        _age += Time.deltaTime;
        if (_cam == null) _cam = Camera.main;
        Globs();
        Field();
        if (_age >= _nextTick && _age < creepTime + lingerTime) { PoisonInside(); _nextTick += tick; }
        Cloud();
        if (_age >= _end) Destroy(gameObject);
    }

    private float Radius()
    {
        float t = Mathf.Clamp01(_age / creepTime);
        return radius * Mathf.Lerp(0.33f, 1f, 1f - (1f - t) * (1f - t));
    }

    // How thick it is: thickening as it creeps out, thinning away at the end.
    private float Strength()
    {
        float s = Mathf.Clamp01(_age / 0.25f);
        float fade = creepTime + lingerTime;
        if (_age > fade) s *= 1f - Mathf.Clamp01((_age - fade) / Mathf.Max(fadeTime, 0.01f));
        return s;
    }

    private void Field()
    {
        if (_owner != this) return;
        float strength = Strength();
        Shader.SetGlobalVector(AtId, new Vector4(_base.x, _base.y, _base.z, strength > 0f ? Radius() : 0f));
        Shader.SetGlobalVector(ShapeId, new Vector4(strength, Mathf.Floor(Time.time * churnRate) % 50f, Time.time % 1000f, height));
        Shader.SetGlobalVectorArray(SplatsId, _splats);
    }

    // Every enemy in the cloud, not behind a wall, is poisoned.
    private void PoisonInside()
    {
        float r = Radius();
        Vector3 c = _base + Vector3.up * (height * 0.5f);
        int n = Physics.OverlapCapsuleNonAlloc(_base + Vector3.up * 0.2f, _base + Vector3.up * height, r, Near, enemies, QueryTriggerInteraction.Ignore);
        _seen.Clear();
        var poison = new Poisoned.Poison { light = light, mid = mid, dark = dark, material = dotMaterial, tick = tick, cloudDamage = cloudDamage, afterDamage = afterDamage, slow = slow, bubblesPerSecond = bubblesPerSecond, tint = poisonedTint };
        for (int i = 0; i < n; i++)
        {
            var enemy = Near[i].GetComponentInParent<Enemy>();
            if (enemy == null || !_seen.Add(enemy)) continue;
            Vector3 at = Near[i].bounds.center;
            Vector3 flat = new Vector3(at.x - _base.x, 0f, at.z - _base.z);
            if (flat.magnitude > r) continue;
            if (Physics.Linecast(c, at, surfaces, QueryTriggerInteraction.Ignore)) continue;
            Poisoned.Apply(enemy, poison, afterPoison);
        }
    }

    // The splash: globs flying out and falling, splatting where they land.
    private void Globs()
    {
        for (int i = 0; i < _globs.Count; i++)
        {
            var g = _globs[i];
            if (g.landed) continue;
            g.velocity += Vector3.down * (globGravity * Time.deltaTime);
            Vector3 step = g.velocity * Time.deltaTime;
            if (Physics.Raycast(g.at, step, out RaycastHit hit, step.magnitude + 0.02f, surfaces, QueryTriggerInteraction.Ignore))
            {
                g.landed = true;
                g.at = hit.point;
                if (_splatCount < _splats.Length)
                    _splats[_splatCount++] = new Vector4(hit.point.x, hit.point.y, hit.point.z, Random.Range(splatSize.x, splatSize.y));
            }
            else g.at += step;
            _globs[i] = g;
            if (g.landed || _cam == null || dotMaterial == null) continue;
            // A little blob: light in the middle, ringed in the middle green.
            Vector3 right = _cam.transform.right, up = _cam.transform.up, toward = -_cam.transform.forward * 0.01f;
            float dot = ArcPixels.Dot;
            ArcPixels.Add(g.at + toward, light, dot, false, dotMaterial);
            ArcPixels.Add(g.at + right * dot, mid, dot, false, dotMaterial);
            ArcPixels.Add(g.at - right * dot, mid, dot, false, dotMaterial);
            ArcPixels.Add(g.at + up * dot, mid, dot, false, dotMaterial);
            ArcPixels.Add(g.at - up * dot, dark, dot, false, dotMaterial);
        }
    }

    // The cloud: puffs of gas, each a disc of dots facing the camera, thinner towards its edge so you can see
    // through, drifting slowly round and breathing. Most dots the middle green, darker underneath, a few light.
    private void Cloud()
    {
        if (_cam == null || dotMaterial == null) return;
        float strength = Strength();
        if (strength <= 0f) return;
        float r = Radius();
        Transform cam = _cam.transform;
        Vector3 right = cam.right, up = cam.up;
        float dot = ArcPixels.Dot;
        int frame = Mathf.FloorToInt(Time.time * churnRate);
        for (int p = 0; p < _puffs.Count; p++)
        {
            var puff = _puffs[p];
            float angle = _age * puff.drift;
            Vector2 home = new Vector2(puff.home.x * Mathf.Cos(angle) - puff.home.y * Mathf.Sin(angle), puff.home.x * Mathf.Sin(angle) + puff.home.y * Mathf.Cos(angle));
            float breathe = 0.85f + 0.15f * Mathf.Sin(Time.time * 1.3f + puff.seed);
            float size = puff.size * breathe * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(_age / creepTime));
            Vector3 c = _base + new Vector3(home.x * r, puff.y * height, home.y * r);
            int n = Mathf.CeilToInt(size / dot);
            int salt = Mathf.FloorToInt(puff.seed * 1000f);
            for (int a = -n; a <= n; a++)
            for (int b = -n; b <= n; b++)
            {
                float local = Mathf.Sqrt(a * a + b * b) * dot / size;
                if (local > 1f) continue;
                float h = ElectricBomb.Hash(salt + (a + 64) * 131 + (b + 64), frame);
                if (h > density * strength * (1f - local * local)) continue;
                float shade = ElectricBomb.Hash(salt + (a + 64) * 37 + (b + 64) * 7, frame / 3);
                Color col = shade < 0.1f ? light : (b < 0 && shade < 0.7f) || shade > 0.8f ? dark : mid;
                ArcPixels.Add(c + right * (a * dot) + up * (b * dot), col, dot, false, dotMaterial);
            }
        }
    }

    private void OnDestroy()
    {
        if (_owner != this) return;
        _owner = null;
        Shader.SetGlobalVector(AtId, Vector4.zero);
    }

    private static Vector4 ForShader(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
}
