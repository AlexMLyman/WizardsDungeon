using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An ice potion's burst: sharp, then still, the opposite of fire. Frost races out across every floor and wall
/// inside (FrostField.hlsl) and crystal spikes shoot up out of the floor as the front reaches them, then nothing
/// moves but the odd glint. Every enemy the front reaches is frozen solid (Frozen) and takes a modest hit; one
/// that dies of it bursts into ice shards. Once the freeze is over the frost melts from the edge in and the
/// spikes break apart. It doesn't hurt the player, but one that breaks close by pushes them back. The spikes and
/// shards are world pixels drawn by ArcPixels (IceShards).
/// </summary>
public class IceBurst : PotionBurst
{
    [SerializeField] private Color light = new Color32(220, 246, 255, 255);
    [SerializeField] private Color mid = new Color32(110, 200, 245, 255);
    [SerializeField] private Color dark = new Color32(40, 96, 190, 255);
    [Tooltip("Multiplied into a frozen enemy's sprite.")]
    [SerializeField] private Color frozenTint = new Color32(150, 205, 255, 255);
    [Tooltip("For the spikes and shards, drawn as world pixels by ArcPixels (Electric.mat).")]
    [SerializeField] private Material dotMaterial;

    [Header("Freeze")]
    [SerializeField] private float radius = 3.5f;
    [Tooltip("Seconds for the frost to race out to full size.")]
    [SerializeField] private float spreadTime = 0.22f;
    [SerializeField] private float frontWidth = 0.9f;
    [Tooltip("How far the middle sits off the surface it broke on.")]
    [SerializeField] private float lift = 0.2f;
    [Tooltip("Damage to every enemy the frost reaches, once, after freezing it (so one it kills shatters).")]
    [SerializeField] private float damage = 15f;
    [Tooltip("Seconds an enemy stays frozen.")]
    [SerializeField] private float freezeTime = 3f;
    [Tooltip("Once it thaws, the share of its speed an enemy goes at, and for how long.")]
    [SerializeField, Range(0.05f, 1f)] private float thawSlow = 0.5f;
    [SerializeField] private float thawSlowTime = 1.5f;
    [Tooltip("Seconds the frost holds after it's out, then how long it takes to melt.")]
    [SerializeField] private float holdTime = 3.5f;
    [SerializeField] private float meltTime = 0.8f;

    [Header("Spikes")]
    [SerializeField] private int spikes = 16;
    [Tooltip("Length of a spike near the middle, meters; they shrink towards the edge.")]
    [SerializeField] private Vector2 spikeLength = new Vector2(0.5f, 1.2f);
    [Tooltip("Half-width of a spike's base, in dots.")]
    [SerializeField] private Vector2 spikeWidth = new Vector2(2f, 3.5f);
    [Tooltip("Seconds a spike takes to shoot up.")]
    [SerializeField] private float spikeGrow = 0.08f;

    [Header("Player")]
    [Tooltip("It doesn't hurt the player, but pushes them back up to this far (m) and up at this speed (m/s) at the middle, nothing at the edge.")]
    [SerializeField] private float playerPush = 2.5f;
    [SerializeField] private float playerLift = 2.5f;

    [SerializeField] private LayerMask surfaces = (1 << 0) | (1 << 3);
    [SerializeField] private LayerMask enemies = 1 << 6;

    private struct Spike { public Vector3 at, axis; public float length, width, lit, seed; }

    private Vector3 _mid, _normal;
    private float _age;
    private bool _started, _broken;
    private Camera _cam;
    private readonly List<Spike> _spikes = new();
    private readonly HashSet<Enemy> _hit = new();
    private static readonly Collider[] Near = new Collider[48];

    private static IceBurst _owner;
    private static readonly int AtId = Shader.PropertyToID("_IceAt"), ShapeId = Shader.PropertyToID("_IceShape"),
        LightId = Shader.PropertyToID("_IceLight"), MidId = Shader.PropertyToID("_IceMid"), DarkId = Shader.PropertyToID("_IceDark");

    private IceShards.Look Look => new IceShards.Look { light = light, mid = mid, dark = dark, material = dotMaterial };
    private float MeltAt => spreadTime + holdTime;

    public override void Begin(Vector3 point, Vector3 normal)
    {
        _normal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
        _mid = point + _normal * lift;
        _cam = Camera.main;
        _owner = this;
        Shader.SetGlobalVector(LightId, ForShader(light));
        Shader.SetGlobalVector(MidId, ForShader(mid));
        Shader.SetGlobalVector(DarkId, ForShader(dark));
        PushPlayer(_mid, radius, playerPush, playerLift, surfaces);
        MakeSpikes();
        IceShards.Burst(Look, _mid, 30, 7f, Vector3.one * 0.1f);   // the bottle bursting
        _started = true;
        Field();
    }

    private void Update()
    {
        if (!_started) return;
        _age += Time.deltaTime;
        if (_cam == null) _cam = Camera.main;
        Field();
        if (_age <= spreadTime + 0.05f) FreezeReached();
        if (_age >= MeltAt && !_broken) BreakSpikes();
        DrawSpikes();
        if (_age >= MeltAt + meltTime) Destroy(gameObject);
    }

    private float Radius()
    {
        if (_age >= spreadTime) return radius;
        float t = _age / spreadTime;
        return radius * (1f - (1f - t) * (1f - t));
    }

    private float Strength() => _age < MeltAt ? 1f : 1f - Mathf.Clamp01((_age - MeltAt) / Mathf.Max(meltTime, 0.01f));

    private void Field()
    {
        if (_owner != this) return;
        float strength = Strength();
        float r = Mathf.Max(Radius(), 0.05f);
        Shader.SetGlobalVector(AtId, new Vector4(_mid.x, _mid.y, _mid.z, strength > 0f ? radius : 0f));
        Shader.SetGlobalVector(ShapeId, new Vector4(strength, _age < spreadTime ? r : 0f, Mathf.Floor(Time.time * 4f) % 50f, frontWidth));
    }

    // Each enemy the front reaches, not behind a wall: frozen, then hit (so one it kills shatters).
    private void FreezeReached()
    {
        int n = Physics.OverlapSphereNonAlloc(_mid, Radius(), Near, enemies, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var enemy = Near[i].GetComponentInParent<Enemy>();
            if (enemy == null || !_hit.Add(enemy)) continue;
            Vector3 at = Near[i].bounds.center;
            if (Physics.Linecast(_mid, at, surfaces, QueryTriggerInteraction.Ignore)) { _hit.Remove(enemy); continue; }
            Frozen.Apply(enemy, Look, frozenTint, freezeTime, thawSlow, thawSlowTime);
            Vector3 away = at - _mid;
            away.y = 0f;
            enemy.TakeDamage(damage, at, away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward, 0f);
        }
    }

    // Spikes on the ground inside, leaning out from the middle, taller near it; a cluster where it broke.
    private void MakeSpikes()
    {
        for (int tries = 0; tries < spikes * 3 && _spikes.Count < spikes; tries++)
        {
            bool centre = _spikes.Count < 3;
            Vector2 disk = Random.insideUnitCircle * (centre ? 0.4f : radius * 0.9f);
            Vector3 from = new Vector3(_mid.x + disk.x, _mid.y + 0.3f, _mid.z + disk.y);
            if (Physics.Linecast(_mid, from, surfaces, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit ground, radius + 1f, surfaces, QueryTriggerInteraction.Ignore)) continue;
            if (ground.normal.y < 0.5f) continue;
            float d = Vector3.Distance(ground.point, _mid);
            if (d > radius) continue;
            float t = d / radius;
            Vector3 out_ = new Vector3(ground.point.x - _mid.x, 0f, ground.point.z - _mid.z);
            out_ = out_.sqrMagnitude > 0.0001f ? out_.normalized : Random.insideUnitSphere;
            out_.y = 0f;
            Vector3 axis = (Vector3.up * Random.Range(1.6f, 3.5f) + out_.normalized + Random.insideUnitSphere * 0.3f).normalized;
            _spikes.Add(new Spike
            {
                at = ground.point,
                axis = axis,
                length = Random.Range(spikeLength.x, spikeLength.y) * Mathf.Lerp(centre ? 1.4f : 1.1f, 0.5f, t),
                width = Random.Range(spikeWidth.x, spikeWidth.y) * Mathf.Lerp(1f, 0.7f, t),
                lit = spreadTime * (1f - Mathf.Sqrt(1f - t)),   // when the front gets there
                seed = Random.value * 10f
            });
        }
    }

    private void DrawSpikes()
    {
        if (_broken || _cam == null) return;
        var look = Look;
        foreach (var s in _spikes)
        {
            float grow = Mathf.Clamp01((_age - s.lit) / Mathf.Max(spikeGrow, 0.01f));
            IceShards.Spike(look, _cam, s.at, s.axis, s.length, s.width, grow, s.seed);
        }
    }

    // As it melts the spikes break apart.
    private void BreakSpikes()
    {
        _broken = true;
        var look = Look;
        foreach (var s in _spikes)
            IceShards.Burst(look, s.at + s.axis * (s.length * 0.5f), Mathf.RoundToInt(4 + s.length * 8f), 2.5f, Vector3.one * (s.length * 0.3f));
    }

    private void OnDestroy()
    {
        if (_owner != this) return;
        _owner = null;
        Shader.SetGlobalVector(AtId, Vector4.zero);
    }

    private static Vector4 ForShader(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
}
