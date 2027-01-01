using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A fire potion's burst. Bigger and harder-hitting than the electric bomb, as hand grenades are in boomer
/// shooters. A fireball rolls out (puffs of flame flung outward and rising, sparks thrown off the shatter, and
/// every floor and wall inside the sphere catches, drawn by the environment shaders from FireField.hlsl): every
/// enemy it reaches takes one heavy hit, is thrown outward and catches fire, and breakables inside explode. Some
/// the whoosh would kill panic instead, running about on fire before they burn up. Then flames stand up out of
/// the ground and burn for a few seconds, setting alight every enemy inside, with embers rising, and die down.
/// Enemies keep burning (Burning) for a while after they leave. It doesn't hurt the player, but throws them back.
/// The flames, puffs, sparks and embers are world pixels drawn by ArcPixels; everything that moves flickers at
/// flickerRate, as pixel fire does.
/// </summary>
public class FireBlast : PotionBurst
{
    [SerializeField] private Color light = new Color32(255, 214, 96, 255);
    [SerializeField] private Color mid = new Color32(240, 120, 32, 255);
    [SerializeField] private Color dark = new Color32(150, 40, 20, 255);
    [Tooltip("For the shell and embers, drawn as world pixels by ArcPixels (Electric.mat).")]
    [SerializeField] private Material dotMaterial;

    [Header("Blast")]
    [SerializeField] private float radius = 4f;
    [Tooltip("Seconds for the sphere to whoosh out to full size.")]
    [SerializeField] private float whooshTime = 0.3f;
    [SerializeField] private float whooshWidth = 1.2f;
    [Tooltip("How far the middle of the sphere sits off the surface it broke on.")]
    [SerializeField] private float lift = 0.3f;
    [Tooltip("Damage to every enemy the whoosh reaches, once.")]
    [SerializeField] private float burstDamage = 40f;
    [SerializeField] private float burstForce = 450f;
    [Tooltip("It doesn't hurt the player, but throws them back up to this far (m) and up at this speed (m/s) at the middle, nothing at the edge.")]
    [SerializeField] private float playerPush = 7f;
    [SerializeField] private float playerLift = 6f;

    [Header("Burning")]
    [Tooltip("Seconds the floor burns after the whoosh.")]
    [SerializeField] private float burnTime = 3f;
    [SerializeField] private float burnTick = 0.5f;
    [Tooltip("Damage to every enemy on fire, each tick, inside the fire or out.")]
    [SerializeField] private float burnDamage = 1f;
    [Tooltip("Seconds an enemy keeps burning after it was last in the fire.")]
    [SerializeField] private float afterburn = 2.5f;
    [Tooltip("Chance that an enemy the whoosh would kill panics instead (and isn't thrown), and chance that one the burning would kill does.")]
    [SerializeField, Range(0f, 1f)] private float whooshPanic = 0.5f;
    [SerializeField, Range(0f, 1f)] private float burnPanic = 0.5f;
    [Tooltip("Seconds it runs about in a panic before it burns up.")]
    [SerializeField] private Vector2 panicTime = new Vector2(1.2f, 2.2f);
    [Tooltip("How strongly it burns once the whoosh is over (it flares to full with the whoosh).")]
    [SerializeField, Range(0f, 1f)] private float burnStrength = 0.75f;
    [SerializeField] private float fadeTime = 0.6f;

    [Tooltip("Frames a second for everything that flickers.")]
    [SerializeField] private float flickerRate = 12f;

    [Header("Fireball")]
    [Tooltip("Puffs of flame flung out as it shatters, rising and burning out.")]
    [SerializeField] private int puffs = 26;
    [Tooltip("How far out each puff goes, as a share of the radius.")]
    [SerializeField] private Vector2 puffReach = new Vector2(0.4f, 0.85f);
    [Tooltip("Radius of a puff, meters.")]
    [SerializeField] private Vector2 puffSize = new Vector2(0.4f, 0.65f);
    [Tooltip("Seconds a puff lasts after the whoosh is out.")]
    [SerializeField] private Vector2 puffLinger = new Vector2(0.25f, 0.6f);
    [SerializeField] private float puffRise = 1.2f;

    [Header("Sparks")]
    [Tooltip("Bright sparks thrown off the shatter, falling.")]
    [SerializeField] private int sparks = 40;
    [SerializeField] private Vector2 sparkSpeed = new Vector2(4f, 9f);
    [SerializeField] private float sparkGravity = 14f;

    [Header("Flames")]
    [Tooltip("Flames standing up out of the ground inside the sphere, lit as the whoosh reaches them.")]
    [SerializeField] private int flames = 26;
    [Tooltip("Height of a flame in the middle of the fire, meters; they shrink towards the edge.")]
    [SerializeField] private Vector2 flameHeight = new Vector2(0.9f, 1.7f);
    [Tooltip("Half-width of a flame's base, in dots.")]
    [SerializeField] private Vector2 flameWidth = new Vector2(2f, 4f);
    [Tooltip("How much taller the flames in the middle of the fire are; they shrink to under half height at the edge.")]
    [SerializeField] private float centreBoost = 1.35f;
    [Tooltip("How far a flame's tip sways, in dots.")]
    [SerializeField] private float flameSway = 2.5f;
    [Tooltip("Height of the flames at a burning enemy's feet, meters, and the half-width of each, in dots.")]
    [SerializeField] private float alightHeight = 0.6f;
    [SerializeField] private float alightWidth = 2.5f;

    [Header("Embers")]
    [SerializeField] private float embersPerSecond = 50f;
    [SerializeField] private Vector2 emberLife = new Vector2(0.5f, 1.2f);
    [SerializeField] private float emberRise = 1.6f;

    [SerializeField] private LayerMask surfaces = (1 << 0) | (1 << 3);
    [SerializeField] private LayerMask enemies = 1 << 6;

    private struct Ember { public Vector3 at, velocity; public float age, life; public bool falls; }
    private struct Puff { public Vector3 dir; public float reach, size, life, seed; }
    private struct Flame { public Vector3 at; public float height, width, lit, seed; }

    private Vector3 _point, _normal, _mid;
    private float _age, _nextTick, _emberDebt;
    private bool _started;
    private readonly List<Ember> _embers = new();
    private readonly List<Puff> _puffs = new();
    private readonly List<Flame> _flames = new();
    private Camera _cam;
    private readonly HashSet<IDamageable> _hit = new();
    private readonly HashSet<IDamageable> _seen = new();
    private readonly HashSet<Breakable> _smashed = new();
    private static readonly Collider[] Near = new Collider[48];

    private static FireBlast _owner;
    private static readonly int AtId = Shader.PropertyToID("_FireAt"), ShapeId = Shader.PropertyToID("_FireShape"),
        LightId = Shader.PropertyToID("_FireLight"), MidId = Shader.PropertyToID("_FireMid"), DarkId = Shader.PropertyToID("_FireDark");

    public override void Begin(Vector3 point, Vector3 normal)
    {
        _point = point;
        _normal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
        _mid = point + _normal * lift;
        _owner = this;
        Shader.SetGlobalVector(LightId, ForShader(light));
        Shader.SetGlobalVector(MidId, ForShader(mid));
        Shader.SetGlobalVector(DarkId, ForShader(dark));
        _started = true;
        _nextTick = whooshTime;
        _cam = Camera.main;
        PushPlayer(_mid, radius, playerPush, playerLift, surfaces);
        MakePuffs();
        MakeSparks();
        MakeFlames();
        Field();
    }

    private void Update()
    {
        if (!_started) return;
        _age += Time.deltaTime;
        Field();
        if (_age <= whooshTime + 0.05f) { Smash(); Burst(); }
        if (_age >= _nextTick && _age < whooshTime + burnTime) { Burn(); _nextTick += burnTick; }
        if (_age < whooshTime + burnTime) Lightable.LightWithin(_mid, Radius());   // unlit torches catch
        if (_cam == null) _cam = Camera.main;
        Puffs();
        Flames();
        Embers();
        if (_age >= whooshTime + burnTime + fadeTime) Destroy(gameObject);
    }

    private float Radius()
    {
        if (_age >= whooshTime) return radius;
        float t = _age / whooshTime;
        return radius * (1f - (1f - t) * (1f - t));
    }

    private float Strength()
    {
        if (_age < whooshTime) return 1f;
        float settle = Mathf.Clamp01((_age - whooshTime) / 0.4f);
        float s = Mathf.Lerp(1f, burnStrength, settle);
        float end = whooshTime + burnTime;
        if (_age > end) s *= 1f - Mathf.Clamp01((_age - end) / Mathf.Max(fadeTime, 0.01f));
        return s;
    }

    private void Field()
    {
        if (_owner != this) return;
        float strength = Strength();
        float r = Mathf.Max(Radius(), 0.05f);
        Shader.SetGlobalVector(AtId, new Vector4(_mid.x, _mid.y, _mid.z, strength > 0f ? r : 0f));
        Shader.SetGlobalVector(ShapeId, new Vector4(strength, _age < whooshTime ? r : 0f, Mathf.Floor(Time.time * 12f) % 50f, whooshWidth));
    }

    // Each enemy inside, not behind a wall.
    private int Inside(float r)
    {
        int n = Physics.OverlapSphereNonAlloc(_mid, r, Near, enemies, QueryTriggerInteraction.Ignore);
        int kept = 0;
        _seen.Clear();
        for (int i = 0; i < n; i++)
        {
            var target = Near[i].GetComponentInParent<IDamageable>();
            if (target == null || !_seen.Add(target)) continue;
            if (Physics.Linecast(_mid, Near[i].bounds.center, surfaces, QueryTriggerInteraction.Ignore)) continue;
            Near[kept++] = Near[i];
        }
        return kept;
    }

    // The whoosh: one heavy hit to each enemy as it reaches it, thrown outward.
    private void Burst()
    {
        int n = Inside(Radius());
        for (int i = 0; i < n; i++)
        {
            var target = Near[i].GetComponentInParent<IDamageable>();
            if (!_hit.Add(target)) continue;
            Vector3 at = Near[i].bounds.center, away = at - _mid;
            away.y = 0f;
            away = (away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward) + Vector3.up * 0.35f;
            var enemy = Near[i].GetComponentInParent<Enemy>();
            if (Burning.TryPanic(enemy, burstDamage, Fire(whooshPanic), _mid)) continue;
            target.TakeDamage(burstDamage, at, away.normalized, burstForce);
            Burning.Ignite(enemy, Fire(burnPanic), afterburn, _mid);
        }
    }

    // Burning: sets alight everything still inside, which keeps it burning (Burning does the damage).
    private void Burn()
    {
        int n = Inside(radius);
        for (int i = 0; i < n; i++)
        {
            var enemy = Near[i].GetComponentInParent<Enemy>();
            if (enemy != null) Burning.Ignite(enemy, Fire(burnPanic), afterburn, _mid);
            else Near[i].GetComponentInParent<IDamageable>().TakeDamage(burnDamage, Near[i].bounds.center, Vector3.up, 0f);
        }
    }

    // Barrels, crates and pots explode as the whoosh reaches them, unless a wall is in the way.
    private void Smash()
    {
        int n = Physics.OverlapSphereNonAlloc(_mid, Radius(), Near, surfaces, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var b = Near[i].GetComponentInParent<Breakable>();
            if (b == null || !b.enabled || !_smashed.Add(b)) continue;
            Vector3 at = Near[i].bounds.center;
            if (Physics.Linecast(_mid, at, out RaycastHit wall, surfaces, QueryTriggerInteraction.Ignore)
                && wall.collider.GetComponentInParent<Breakable>() != b) { _smashed.Remove(b); continue; }
            Vector3 away = at - _mid;
            away.y = 0f;
            b.Break(away.sqrMagnitude > 0.0001f ? away.normalized : Random.insideUnitCircle.normalized);
        }
    }

    private int Frame => Mathf.FloorToInt(Time.time * flickerRate);

    // The way out of the sphere's middle, not into the surface it broke on.
    private Vector3 Outward(Vector3 d) => Vector3.Dot(d, _normal) < 0f ? Vector3.Reflect(d, _normal) : d;

    private void MakePuffs()
    {
        var dirs = ElectricBomb.Fibonacci(Mathf.Max(puffs, 1));
        Quaternion turn = Random.rotationUniform;
        for (int i = 0; i < puffs; i++)
            _puffs.Add(new Puff
            {
                dir = Outward(turn * dirs[i]),
                reach = radius * Random.Range(puffReach.x, puffReach.y),
                size = Random.Range(puffSize.x, puffSize.y),
                life = whooshTime + Random.Range(puffLinger.x, puffLinger.y),
                seed = Random.value * 100f
            });
    }

    private void MakeSparks()
    {
        for (int i = 0; i < sparks; i++)
            _embers.Add(new Ember
            {
                at = _mid,
                velocity = Outward(Random.onUnitSphere + _normal * 0.3f).normalized * Random.Range(sparkSpeed.x, sparkSpeed.y),
                life = Random.Range(0.4f, 0.9f),
                falls = true
            });
    }

    // Where flames stand: spots on the ground inside the sphere that the middle can see, lit as the whoosh
    // reaches them, taller in the middle.
    private void MakeFlames()
    {
        for (int tries = 0; tries < flames * 3 && _flames.Count < flames; tries++)
        {
            Vector2 disk = Random.insideUnitCircle * radius;
            Vector3 from = new Vector3(_mid.x + disk.x, _mid.y + 0.4f, _mid.z + disk.y);
            if (Physics.Linecast(_mid, from, surfaces, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit ground, radius + 1f, surfaces, QueryTriggerInteraction.Ignore)) continue;
            if (ground.normal.y < 0.5f) continue;
            float d = Vector3.Distance(ground.point, _mid);
            if (d > radius) continue;
            float t = d / radius;
            _flames.Add(new Flame
            {
                at = ground.point,
                height = Random.Range(flameHeight.x, flameHeight.y) * Mathf.Lerp(centreBoost, 0.45f, t),
                width = Random.Range(flameWidth.x, flameWidth.y) * Mathf.Lerp(1f, 0.7f, t),
                lit = whooshTime * (1f - Mathf.Sqrt(1f - t)),   // when the whoosh gets there
                seed = Random.value * 100f
            });
        }
    }

    // A filled disc of dots facing the camera: hot in the middle, darker and ragged out to the edge. heat 1 is
    // fresh; as it drops the light goes first, then holes open up until it's gone.
    private void Blob(Vector3 centre, float size, float heat, float seed)
    {
        if (size <= ArcPixels.Dot * 0.5f || heat <= 0f) return;
        Transform cam = _cam.transform;
        Vector3 right = cam.right, up = cam.up, toward = -cam.forward;
        int n = Mathf.CeilToInt(size / ArcPixels.Dot);
        int frame = Frame;
        int salt = Mathf.FloorToInt(seed * 1000f);
        for (int a = -n; a <= n; a++)
        for (int b = -n; b <= n; b++)
        {
            float local = Mathf.Sqrt(a * a + b * b) * ArcPixels.Dot / size;
            if (local > 1f) continue;
            float h = ElectricBomb.Hash(salt + (a + 64) * 131 + (b + 64), frame);
            if (local > 0.7f && h < (local - 0.7f) * 3f) continue;   // ragged edge
            float v = heat * 1.25f - local * 0.75f + (h - 0.5f) * 0.35f;
            if (v <= 0.05f) continue;
            Color c = v > 0.65f ? light : v > 0.35f ? mid : dark;
            // Hotter dots sit a hair nearer the camera, so the core shows through the edge.
            Vector3 at = centre + right * (a * ArcPixels.Dot) + up * (b * ArcPixels.Dot) + toward * (v * 0.04f);
            ArcPixels.Add(at, c, ArcPixels.Dot, false, dotMaterial);
        }
    }

    // The fireball: puffs flung out with the whoosh, rising and burning out.
    private void Puffs()
    {
        if (dotMaterial == null || _cam == null) return;
        for (int i = 0; i < _puffs.Count; i++)
        {
            var p = _puffs[i];
            if (_age >= p.life) continue;
            float k = Mathf.Clamp01(_age / whooshTime * 1.15f);
            Vector3 at = _mid + p.dir * (p.reach * (1f - (1f - k) * (1f - k))) + Vector3.up * (puffRise * _age * _age * 2f);
            float grow = Mathf.Clamp01(_age / 0.06f);
            float heat = 1f - Mathf.Clamp01((_age - whooshTime * 0.5f) / (p.life - whooshTime * 0.5f));
            Blob(at, p.size * grow * Mathf.Lerp(0.55f, 1f, heat), heat, p.seed);
        }
        // The core: one big blob where it shattered, gone as the whoosh finishes.
        if (_age < whooshTime + 0.15f)
            Blob(_mid + Vector3.up * (_age * 0.8f), radius * 0.3f * Mathf.Clamp01(_age / 0.05f), 1f - _age / (whooshTime + 0.15f), 7.7f);
    }

    private PixelFire.Look Look => new PixelFire.Look { light = light, mid = mid, dark = dark, material = dotMaterial, flicker = flickerRate, sway = flameSway };

    private Burning.Fire Fire(float panic) => new Burning.Fire
    {
        look = Look, tick = burnTick, damage = burnDamage, panicChance = panic, panicTime = panicTime,
        height = alightHeight, width = alightWidth
    };

    // The flames standing in the fire, lit as the whoosh reaches them, dying down with it.
    private void Flames()
    {
        if (dotMaterial == null || _cam == null) return;
        float strength = Strength();
        var look = Look;
        for (int i = 0; i < _flames.Count; i++)
        {
            var f = _flames[i];
            float grow = Mathf.Clamp01((_age - f.lit) / 0.15f);
            float size = grow * Mathf.Clamp01(strength / Mathf.Max(burnStrength, 0.01f));
            // Each flame breathes on its own: a slow swell on top of the flicker.
            size *= 0.75f + 0.25f * Mathf.Sin(Time.time * 2.3f + f.seed);
            PixelFire.Column(look, _cam, f.at, f.height, f.width, f.seed, size);
        }
    }

    // Embers rising off the burning surfaces, light to dark as they go.
    private void Embers()
    {
        if (dotMaterial == null) return;
        float strength = Strength();
        if (_age < whooshTime + burnTime)
        {
            _emberDebt += embersPerSecond * strength * Time.deltaTime;
            while (_emberDebt >= 1f)
            {
                _emberDebt -= 1f;
                Vector2 disk = Random.insideUnitCircle * (radius * 0.85f);
                Vector3 across = Vector3.ProjectOnPlane(new Vector3(disk.x, 0f, disk.y), _normal);
                Vector3 from = _mid + across;
                if (!Physics.Raycast(from, -_normal, out RaycastHit ground, lift + 1.5f, surfaces, QueryTriggerInteraction.Ignore)) continue;
                _embers.Add(new Ember
                {
                    at = ground.point + ground.normal * 0.05f,
                    velocity = Vector3.up * (emberRise * Random.Range(0.5f, 1f)) + Random.insideUnitSphere * 0.3f,
                    life = Random.Range(emberLife.x, emberLife.y)
                });
            }
        }
        for (int i = _embers.Count - 1; i >= 0; i--)
        {
            var e = _embers[i];
            e.age += Time.deltaTime;
            if (e.age >= e.life) { _embers.RemoveAt(i); continue; }
            if (e.falls) e.velocity += Vector3.down * (sparkGravity * Time.deltaTime);
            else e.velocity += new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * (2f * Time.deltaTime);
            Vector3 step = e.velocity * Time.deltaTime;
            if (e.falls && Physics.Raycast(e.at, step, out RaycastHit stop, step.magnitude + 0.02f, surfaces, QueryTriggerInteraction.Ignore))
            {
                // Sparks skip off whatever they hit, losing most of their speed.
                e.velocity = Vector3.Reflect(e.velocity, stop.normal) * 0.35f;
                e.at = stop.point + stop.normal * 0.03f;
            }
            else e.at += step;
            _embers[i] = e;
            float k = e.age / e.life;
            ArcPixels.Add(ArcPixels.Centre(ArcPixels.Cell(e.at)), k < 0.3f ? light : k < 0.7f ? mid : dark, ArcPixels.Dot, false, dotMaterial);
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
