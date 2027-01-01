using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A glob of electricity fired by the BombLauncher. It flies in an arc and splats on the first thing it
/// touches, then sits there crackling and sends out arcs in pulses: a big one at once,
/// then smaller ones, further apart, until it's spent (the arcs are only for show). Damage is simple: the whoosh
/// hits every enemy it reaches once, hard (Weapon Damage on the launcher) and throws it outward; then a few small
/// zaps hurt whatever is still inside. A direct hit does a little more and charges the enemy: the zaps follow it
/// wherever the whoosh throws it, so a direct hit kills even the toughest zombie (40) by the end. The bomb then
/// drops to the floor under the enemy.
/// While it discharges it is a sphere of electricity, like a plasma ball: thin tendrils keep crackling out from
/// the knot in the middle to the sphere's edge, and every floor and wall inside the sphere crackles (the field,
/// drawn by the environment shaders from ElectricField.hlsl), starting with a shockwave racing out to the edge. The sphere itself
/// shows as glass: a slowly turning shell of dots, with floors and walls seen through it tinted. It leaves the staff the
/// size of the ball in the staff's head and swells to its own size over the first moment of flight.
/// </summary>
public class ElectricBomb : MonoBehaviour
{
    [SerializeField] private ElectricColors colors = ElectricColors.Violet;
    [SerializeField] private ElectricSparks sparks;
    [SerializeField] private Material arcMaterial;

    [Header("Flight")]
    [SerializeField] private float gravity = 14f;
    [Tooltip("How fat it is for hitting walls and floors, in meters: small, so it gets through doorways.")]
    [SerializeField] private float radius = 0.15f;
    [Tooltip("How fat it is for hitting enemies, in meters: about as big as it looks, so it smashes into anything it seems to touch.")]
    [SerializeField] private float enemyRadius = 0.45f;
    [SerializeField] private float maxFlightTime = 4f;

    [Header("Discharge")]
    [Tooltip("How long it keeps throwing arcs after it splats, in seconds.")]
    [SerializeField] private float duration = 0.5f;
    [Tooltip("Time between pulses at first; each pulse waits a little longer than the last.")]
    [SerializeField] private float pulseEvery = 0.25f;
    [SerializeField] private int firstArcs = 12;
    [SerializeField] private int laterArcs = 6;
    [Tooltip("How far an arc reaches, in meters.")]
    [SerializeField] private float arcReach = 2.6f;
    [SerializeField] private float arcMinLength = 0.5f;
    [SerializeField] private float arcWidth = 0.16f;
    [SerializeField] private int landingSparks = 8;
    [Tooltip("Sparks thrown when it splats.")]
    [SerializeField] private int splatSparks = 64;
    [Tooltip("Its size once it has splatted, compared with in flight: a small knot, so the field and arcs are the show.")]
    [SerializeField] private float restScale = 0.45f;
    [Tooltip("How much bigger the ball swells as it splats, easing back down. The glow swells with it.")]
    [SerializeField] private float landPop = 4f;
    [Tooltip("A smaller swell with each pulse of arcs.")]
    [SerializeField] private float pulsePop = 1.4f;
    [SerializeField] private float popEase = 5f;
    [Tooltip("Seconds to swell from the size it left the staff at to its own.")]
    [SerializeField] private float growTime = 0.2f;

    [Tooltip("Extra damage to an enemy hit directly. It is also charged: every zap reaches it, however far it was thrown.")]
    [SerializeField] private float directDamage = 10f;

    [Header("Zaps")]
    [Tooltip("Small shocks to every enemy still inside the sphere, spread over the discharge after the whoosh.")]
    [SerializeField] private int zaps = 5;
    [SerializeField] private float zapDamage = 1.5f;
    [Tooltip("A small jolt with each zap.")]
    [SerializeField] private float zapForce = 40f;
    [SerializeField] private float zapWidth = 0.1f;

    [Header("Field")]
    [Tooltip("Seconds for the sphere to whoosh out to its full size, with the shockwave at its edge.")]
    [SerializeField] private float shockTime = 0.22f;
    [SerializeField] private float shockWidth = 0.85f;
    [Tooltip("How strong the field stays between pulses (each pulse brightens it).")]
    [SerializeField, Range(0f, 1f)] private float fieldHold = 0.7f;
    [Tooltip("Seconds it takes to fade once the arcs stop.")]
    [SerializeField] private float fieldFade = 0.35f;
    [Tooltip("How far the knot (and the middle of the sphere) sits off the surface it splatted on.")]
    [SerializeField] private float lift = 0.35f;

    [Header("Plasma tendrils")]
    [Tooltip("Seconds between new tendrils from the knot to the sphere's edge. They do no damage.")]
    [SerializeField] private float tendrilEvery = 0.05f;
    [SerializeField] private int tendrilsEach = 2;
    [SerializeField] private float tendrilWidth = 0.09f;

    [Header("Glass")]
    [Tooltip("A shell of dots on the sphere's surface, turning slowly, so it reads as a ball in 3D.")]
    [SerializeField] private bool shell = true;
    [SerializeField] private int shellDots = 260;
    [Tooltip("Share of the shell's dots lit at any moment; they flicker 20 times a second.")]
    [SerializeField, Range(0f, 1f)] private float shellLit = 0.55f;
    [Tooltip("How fast the shell turns, in degrees a second.")]
    [SerializeField] private float shellSpin = 25f;
    [Tooltip("After whooshing out (Shock Time), seconds for the shell to settle from all lit and bright to its usual flicker.")]
    [SerializeField] private float whooshSettle = 0.25f;
    [Tooltip("How strongly floors and walls seen through the sphere are tinted towards its dark color (0 for none).")]
    [SerializeField, Range(0f, 1f)] private float tint = 0.35f;
    [Tooltip("The branching cracks on the floor and walls inside the sphere. Off leaves the haze, rim and shockwave.")]
    [SerializeField] private bool floorCracks = true;

    [SerializeField] private LayerMask surfaces = (1 << 0) | (1 << 3);
    [SerializeField] private LayerMask enemies = 1 << 6;

    private Vector3 _velocity, _sweepFrom, _normal, _splat;
    private LayerMask _mask;
    private float _damage, _force, _age, _nextPulse, _wait, _pop = 1f;
    private Vector3 _restSize, _fullSize;
    private float _startShare = 1f, _nextTendril;
    private Quaternion _spinAxis;
    private static Vector3[] _shellDirs;
    private static readonly int ShockGlassId = Shader.PropertyToID("_ShockGlass");

    private static ElectricBomb _fieldOwner;
    private static readonly int ShockAtId = Shader.PropertyToID("_ShockAt"), ShockShapeId = Shader.PropertyToID("_ShockShape"),
        ShockLightId = Shader.PropertyToID("_ShockLight"), ShockMidId = Shader.PropertyToID("_ShockMid"), ShockDarkId = Shader.PropertyToID("_ShockDark");
    private bool _landed;
    private int _pulse;
    private ElectricSparks _sparks;
    private readonly List<Vector3> _chosen = new();
    private readonly HashSet<IDamageable> _struck = new();
    private readonly HashSet<Breakable> _smashed = new();
    private readonly HashSet<IDamageable> _whooshed = new();
    private readonly HashSet<IDamageable> _zapped = new();
    private IDamageable _charged;
    private Collider _chargedCollider;
    private int _zapsDone;
    private static readonly Collider[] Near = new Collider[32];

    /// <param name="sweepFrom">Where the first stretch of flight is checked from (the camera), so it can't start inside a wall.</param>
    /// <param name="startWorldSize">How big, in world units, the ball looked in the staff (0 to skip the swell).</param>
    public void Launch(Vector3 sweepFrom, Vector3 velocity, LayerMask hittable, float damage, float force, float startWorldSize = 0f)
    {
        _sweepFrom = sweepFrom;
        _velocity = velocity;
        _mask = hittable | surfaces;
        _damage = damage;
        _force = force;
        var bolt = GetComponent<ElectricBolt>();
        Transform look = bolt != null && bolt.Renderer != null ? bolt.Renderer.transform : transform;
        float fullWorld = look.lossyScale.x;
        _startShare = startWorldSize > 0f && fullWorld > 0f ? Mathf.Clamp(startWorldSize / fullWorld, 0.05f, 1f) : 1f;
        transform.localScale = _fullSize * _startShare;
    }

    private void Awake() => _fullSize = transform.localScale;

    public ElectricColors Colors => colors;
    public Material ArcMaterial => arcMaterial;
    public ElectricSparks SparksPrefab => sparks;

    // From landing until it's gone: the discharge, then the fade.
    private float Life => duration + Mathf.Max(0.2f, fieldFade);

    /// <summary>Seconds until it's gone (more than its whole life while still flying).</summary>
    public float TimeLeft => _landed ? Life - _age : Life + maxFlightTime;

    /// <summary>0 until it lands, then up to 1 at early seconds before it's gone.</summary>
    public float Readiness(float early) => _landed ? Mathf.Clamp01(_age / Mathf.Max(Life - early, 0.01f)) : 0f;

    private void Start()
    {
        _sparks = ElectricSparks.For(sparks, colors);
        _spinAxis = Random.rotationUniform;
    }

    private void Update()
    {
        _age += Time.deltaTime;
        if (!_landed) Fly();
        else Discharge();
    }

    private void Fly()
    {
        _velocity += Vector3.down * (gravity * Time.deltaTime);
        Vector3 next = transform.position + _velocity * Time.deltaTime;
        Vector3 step = next - _sweepFrom;
        Vector3 dir = step.normalized;
        bool wall = Physics.SphereCast(_sweepFrom, radius, dir, out RaycastHit hit, step.magnitude, _mask & ~enemies, QueryTriggerInteraction.Ignore);
        bool foe = Physics.SphereCast(_sweepFrom, enemyRadius, dir, out RaycastHit hitFoe, step.magnitude, _mask & enemies, QueryTriggerInteraction.Ignore);
        if (foe && (!wall || hitFoe.distance <= hit.distance))
        {
            // A cast that starts touching something reports no point: use where the ball is.
            Land(hitFoe.distance > 0f ? hitFoe.point : _sweepFrom, hitFoe.distance > 0f ? hitFoe.normal : -dir, hitFoe.collider);
            return;
        }
        if (wall)
        {
            Land(hit.distance > 0f ? hit.point : _sweepFrom, hit.normal, hit.collider);
            return;
        }
        // An enemy that stepped into the ball since last frame: a sphere cast doesn't see what it starts inside.
        if (Physics.OverlapSphereNonAlloc(next, enemyRadius, Near, _mask & enemies, QueryTriggerInteraction.Ignore) > 0)
        {
            Land(next, -dir, Near[0]);
            return;
        }
        transform.position = next;
        _sweepFrom = next;
        if (_startShare < 1f)
        {
            float g = Mathf.Clamp01(_age / Mathf.Max(growTime, 0.001f));
            transform.localScale = _fullSize * Mathf.Lerp(_startShare, 1f, g * (2f - g));
        }
        if (_age > maxFlightTime) Destroy(gameObject);
    }

    private void Land(Vector3 point, Vector3 normal, Collider struck)
    {
        _landed = true;
        _age = 0f;
        var direct = struck.GetComponentInParent<IDamageable>();
        if (direct != null && direct is not Breakable)
        {
            _charged = direct;
            _chargedCollider = struck;
            direct.TakeDamage(directDamage, point, _velocity.normalized, 0f);
            // Down to the floor under it; it doesn't stay stuck to the enemy. Its whoosh hits it first.
            if (Physics.Raycast(point + Vector3.up * 0.1f, Vector3.down, out RaycastHit floor, 6f, surfaces, QueryTriggerInteraction.Ignore))
            {
                point = floor.point;
                normal = floor.normal;
            }
            else
            {
                point -= _velocity.normalized * 0.3f;
                normal = Vector3.up;
            }
        }
        _normal = normal;
        _splat = point;
        transform.position = point + normal * lift;
        _restSize = _fullSize * restScale;
        _pop = landPop;
        transform.localScale = _restSize * _pop;
        if (_sparks != null) _sparks.Burst(point + normal * 0.1f, normal, splatSparks, 9f, 0.85f, 3.5f);
        _fieldOwner = this;
        ElectricPalette.Get(colors, out Color light, out Color mid, out Color dark);
        Shader.SetGlobalVector(ShockLightId, ForShader(light));
        Shader.SetGlobalVector(ShockMidId, ForShader(mid));
        Shader.SetGlobalVector(ShockDarkId, ForShader(dark));
        Field();
        _wait = pulseEvery;
        _nextPulse = 0f;
    }

    private void Discharge()
    {
        Field();
        Shell();
        if (_age <= shockTime + 0.05f) { Smash(); Whoosh(); }
        if (_zapsDone < zaps && _age < duration)
        {
            // Evenly from just after landing to the end of the discharge.
            float at = Mathf.Lerp(0.1f, duration, (_zapsDone + 0.5f) / zaps);
            if (_age >= at) { Zap(); _zapsDone++; }
        }
        if (_age < duration)
        {
            _pop = Mathf.MoveTowards(_pop, 1f, (_pop - 1f + 0.1f) * popEase * Time.deltaTime);
            if (_age >= _nextPulse)
            {
                if (_pulse > 0) _pop = Mathf.Max(_pop, pulsePop);
                Pulse(_pulse == 0 ? firstArcs : Mathf.Max(1, laterArcs - _pulse / 3));
                _pulse++;
                _nextPulse += _wait;
                _wait *= 1.15f;
            }
            transform.localScale = _restSize * _pop;
            if (_age >= _nextTendril) { Tendrils(); _nextTendril = _age + tendrilEvery; }
            return;
        }
        // Spent: shrink away.
        float t = (_age - duration) / 0.2f;
        if (_age - duration >= Mathf.Max(0.2f, fieldFade)) { Destroy(gameObject); return; }
        transform.localScale = _restSize * Mathf.Max(0f, 1f - t);
    }

    private void Pulse(int count)
    {
        if (arcMaterial == null) return;
        Vector3 at = transform.position;
        _chosen.Clear();
        _struck.Clear();
        int made = 0;

        // Enemies first.
        int n = Physics.OverlapSphereNonAlloc(at, arcReach, Near, enemies, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n && made < count; i++)
        {
            int j = Random.Range(i, n);
            (Near[i], Near[j]) = (Near[j], Near[i]);
            var target = Near[i].GetComponentInParent<IDamageable>();
            if (target == null || !_struck.Add(target)) continue;
            Vector3 to = Near[i].bounds.center;
            if (Physics.Linecast(at, to, surfaces, QueryTriggerInteraction.Ignore)) continue;   // behind a wall
            Vector3 dir = (to - at).normalized;
            ElectricArc.Strike(at, to, -dir, Random.Range(0f, 0.04f), arcMaterial, colors, arcWidth, _sparks, landingSparks);
            _chosen.Add(dir);
            made++;
        }

        // The rest to surfaces: every other one fans out over the surface it sits on, the others go anywhere
        // away from it (walls, the ceiling).
        for (int tries = 0; tries < (count - made) * 6 && made < count; tries++)
        {
            Vector3 dir;
            if (tries % 2 == 0)
            {
                Vector3 across = Vector3.ProjectOnPlane(Random.onUnitSphere, _normal).normalized;
                dir = (_splat + across * Random.Range(arcReach * 0.45f, arcReach * 0.95f) - at).normalized;
            }
            else
            {
                dir = Random.onUnitSphere;
                if (Vector3.Dot(dir, _normal) < 0f) dir = Vector3.Reflect(dir, _normal);
            }
            bool close = false;
            foreach (var d in _chosen) if (Vector3.Angle(d, dir) < 30f) { close = true; break; }
            if (close) continue;
            if (!Physics.Raycast(at, dir, out RaycastHit hit, arcReach, surfaces, QueryTriggerInteraction.Ignore)) continue;
            if (hit.distance < arcMinLength) continue;
            ElectricArc.Strike(at, hit.point + hit.normal * 0.02f, hit.normal, Random.Range(0f, 0.05f), arcMaterial, colors,
                               arcWidth, _sparks, landingSparks);
            _chosen.Add(dir);
            made++;
        }
    }

    // The field on the floor and walls: the shockwave as it lands, then crackling, brighter with each pulse,
    // fading once the arcs stop.
    private float Strength()
    {
        float pop = Mathf.Clamp01((_pop - 1f) / Mathf.Max(pulsePop - 1f, 0.01f));
        float strength = Mathf.Lerp(fieldHold, 1f, pop);
        if (_age > duration) strength *= 1f - Mathf.Clamp01((_age - duration) / Mathf.Max(fieldFade, 0.01f));
        return strength;
    }

    // The sphere's radius: it whooshes out with the landing shockwave, easing in like the push spell's ring.
    private float GlassRadius()
    {
        if (_age >= shockTime) return arcReach;
        float t = _age / shockTime;
        return arcReach * (1f - (1f - t) * (1f - t));
    }

    private void Field()
    {
        if (_fieldOwner != this) return;
        float strength = Strength();
        // The field, its rim and the shockwave all grow with the sphere; the shockwave rides just inside the rim.
        float r = Mathf.Max(GlassRadius(), 0.05f);
        float front = _age < shockTime ? r : 0f;
        Vector3 mid = _splat + _normal * lift;
        Shader.SetGlobalVector(ShockAtId, new Vector4(mid.x, mid.y, mid.z, strength > 0f ? r : 0f));
        Shader.SetGlobalVector(ShockShapeId, new Vector4(strength, front, Mathf.Floor(Time.time * 20f) % 50f, shockWidth));
        Shader.SetGlobalVector(ShockGlassId, new Vector4(tint * strength, GlassRadius(), floorCracks ? 0f : 1f, 0f));
    }

    // The glass: dots spread evenly over the sphere, turning slowly and flickering, left out below the surface
    // it splatted on. Seen in perspective they bunch up at the sphere's outline.
    private void Shell()
    {
        if (!shell || arcMaterial == null || shellDots <= 0) return;
        float strength = Strength();
        if (strength <= 0f) return;
        if (_shellDirs == null || _shellDirs.Length != shellDots) _shellDirs = Fibonacci(shellDots);
        float r = GlassRadius();
        Vector3 mid = _splat + _normal * lift;
        Quaternion spin = _spinAxis * Quaternion.Euler(0f, _age * shellSpin, 0f) * Quaternion.Inverse(_spinAxis);
        ElectricPalette.Get(colors, out Color light, out Color midColor, out Color dark);
        int frame = Mathf.FloorToInt(Time.time * 20f);
        // The whoosh: all lit and bright while it grows, settling after.
        float whoosh = _age < shockTime ? 1f : 1f - Mathf.Clamp01((_age - shockTime) / Mathf.Max(whooshSettle, 0.001f));
        float lit = Mathf.Lerp(shellLit * Mathf.Lerp(0.6f, 1f, strength), 1f, whoosh);
        float lightShare = Mathf.Lerp(0.15f, 0.6f, whoosh), midShare = Mathf.Lerp(0.65f, 1f, whoosh);
        for (int i = 0; i < _shellDirs.Length; i++)
        {
            float h = Hash(i, frame);
            if (h >= lit) continue;
            Vector3 v = spin * _shellDirs[i];
            if (Vector3.Dot(v, _normal) * r < -lift) continue;   // under the surface it sits on
            Vector3 p = ArcPixels.Centre(ArcPixels.Cell(mid + v * r));
            float pick = h / Mathf.Max(lit, 0.001f);
            Color c = pick < lightShare ? light : pick < midShare ? midColor : dark;
            ArcPixels.Add(p, c, ArcPixels.Dot, false, arcMaterial);
        }
    }

    /// <summary>Directions spread evenly over a sphere.</summary>
    public static Vector3[] Fibonacci(int count)
    {
        var dirs = new Vector3[count];
        float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
        for (int i = 0; i < count; i++)
        {
            float y = 1f - 2f * (i + 0.5f) / count;
            float ring = Mathf.Sqrt(1f - y * y);
            float a = golden * i;
            dirs[i] = new Vector3(Mathf.Cos(a) * ring, y, Mathf.Sin(a) * ring);
        }
        return dirs;
    }

    /// <summary>A repeatable random number from 0 to 1 for dot i in a given frame.</summary>
    public static float Hash(int i, int frame)
    {
        uint h = (uint)(i * 73856093) ^ (uint)(frame * 19349663);
        h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
        return (h & 0xffff) / 65536f;
    }

    // Barrels, crates and the like explode as the sphere whooshes out over them, unless a wall is in the way.
    private void Smash()
    {
        Vector3 mid = _splat + _normal * lift;
        Lightable.LightWithin(mid, GlassRadius());   // unlit torches catch, as from a fire grenade (Alex, 2026-12-31)
        int n = Physics.OverlapSphereNonAlloc(mid, GlassRadius(), Near, surfaces, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var b = Near[i].GetComponentInParent<Breakable>();
            if (b == null || !b.enabled || !_smashed.Add(b)) continue;
            Vector3 at = Near[i].bounds.center;
            if (Physics.Linecast(mid, at, out RaycastHit wall, surfaces, QueryTriggerInteraction.Ignore)
                && wall.collider.GetComponentInParent<Breakable>() != b) { _smashed.Remove(b); continue; }
            Vector3 away = at - mid;
            away.y = 0f;
            b.Break(away.sqrMagnitude > 0.0001f ? away.normalized : Random.insideUnitCircle.normalized);
        }
    }

    // Each enemy inside the sphere, not behind a wall: what's hit, where, and which way is out.
    private int Inside(float radius)
    {
        Vector3 mid = _splat + _normal * lift;
        int n = Physics.OverlapSphereNonAlloc(mid, radius, Near, enemies, QueryTriggerInteraction.Ignore);
        int kept = 0;
        _struck.Clear();
        for (int i = 0; i < n; i++)
        {
            var target = Near[i].GetComponentInParent<IDamageable>();
            if (target == null || !_struck.Add(target)) continue;
            if (Physics.Linecast(mid, Near[i].bounds.center, surfaces, QueryTriggerInteraction.Ignore)) continue;
            Near[kept++] = Near[i];
        }
        return kept;
    }

    // The whoosh hits each enemy once as it reaches it, and throws it outward.
    private void Whoosh()
    {
        Vector3 mid = _splat + _normal * lift;
        int n = Inside(GlassRadius());
        for (int i = 0; i < n; i++)
        {
            var target = Near[i].GetComponentInParent<IDamageable>();
            if (!_whooshed.Add(target)) continue;
            Vector3 at = Near[i].bounds.center, away = at - mid;
            away.y = 0f;
            away = (away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward) + Vector3.up * 0.3f;
            target.TakeDamage(_damage, at, away.normalized, _force);
        }
    }

    // A small shock to each enemy still inside: an arc to it, hurting it as it lands.
    private void Zap()
    {
        if (arcMaterial == null) return;
        Vector3 from = transform.position;
        int n = Inside(GlassRadius());
        _zapped.Clear();
        for (int i = 0; i < n; i++) ZapOne(from, Near[i].GetComponentInParent<IDamageable>(), Near[i].bounds.center);
        // The enemy it hit directly is charged: zapped wherever it went.
        if (_charged is Object c && c != null && _chargedCollider != null)
            ZapOne(from, _charged, _chargedCollider.bounds.center);
    }

    private void ZapOne(Vector3 from, IDamageable target, Vector3 to)
    {
        if (target == null || !_zapped.Add(target)) return;
        var alive = target as Object;
        Vector3 dir = (to - from).normalized;
        ElectricArc.Strike(from, to, -dir, 0f, arcMaterial, colors, zapWidth, _sparks, 2,
            () => { if (alive != null) target.TakeDamage(zapDamage, to, dir, zapForce); });
    }

    // Plasma-ball tendrils: from the knot out to the sphere's edge in the open, or to a surface in the way.
    private void Tendrils()
    {
        if (arcMaterial == null) return;
        Vector3 at = transform.position;
        for (int i = 0; i < tendrilsEach; i++)
        {
            Vector3 dir = Random.onUnitSphere;
            if (Vector3.Dot(dir, _normal) < 0f) dir = Vector3.Reflect(dir, _normal);
            float reach = arcReach * Random.Range(0.7f, 1f);
            Vector3 to = at + dir * reach, n = -dir;
            if (Physics.Raycast(at, dir, out RaycastHit hit, reach, surfaces, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance < arcMinLength) continue;
                to = hit.point + hit.normal * 0.02f;
                n = hit.normal;
            }
            ElectricArc.Strike(at, to, n, 0f, arcMaterial, colors, tendrilWidth, null, 0);
        }
    }

    private void OnDestroy()
    {
        if (_fieldOwner != this) return;
        _fieldOwner = null;
        Shader.SetGlobalVector(ShockAtId, Vector4.zero);
        Shader.SetGlobalVector(ShockGlassId, Vector4.zero);
    }

    private static Vector4 ForShader(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
}
