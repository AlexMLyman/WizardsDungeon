using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The push spell: a ring of magic that runs out from the player and throws back everything it reaches, unless a
/// wall is in the way. It follows the ground: up and down ramps, and over ledges up to one block high. Set up on Assets/Resources/PushWave.prefab, which loads itself so that scenes don't need it.
/// The ring is drawn by PushRing.hlsl on whatever it crosses (floors, walls and lava); the puffs along it are particles.
/// </summary>
public class PushWave : MonoBehaviour
{
    [Tooltip("Seconds between uses.")]
    [SerializeField] private float cooldown = 4f;
    [Tooltip("How far it reaches, in meters.")]
    [SerializeField] private float range = 9f;
    [Tooltip("Seconds it takes to get there. Fastest at the start.")]
    [SerializeField] private float duration = 0.3f;

    [Header("Push")]
    [SerializeField] private float damage = 1f;
    [Tooltip("Damage to an enemy frozen solid: the push smashes the ice (Alex, 2026-12-24). Enough to finish most enemies.")]
    [SerializeField] private float frozenDamage = 40f;
    [Tooltip("How fast enemies are thrown outwards (m/s). 20 is about 10 meters.")]
    [SerializeField] private float throwSpeed = 20f;
    [Tooltip("How fast they are thrown upwards (m/s).")]
    [SerializeField] private float throwLift = 5.5f;
    [Tooltip("How far barrels and pots are thrown as they break, in meters.")]
    [SerializeField] private float breakCarry = 2.5f;
    [SerializeField] private LayerMask enemyLayers = 1 << 6;
    [SerializeField] private LayerMask wallLayers = 1 << 3;

    [Header("Look")]
    [SerializeField] private Color frontColor = new Color32(170, 236, 255, 255);
    [SerializeField] private Color middleColor = new Color32(58, 140, 255, 255);
    [SerializeField] private Color backColor = new Color32(28, 52, 170, 255);
    [Tooltip("From the front of the ring to its back, in meters.")]
    [SerializeField] private float width = 2.6f;
    [Tooltip("How far up walls it goes, in meters from the floor next to them.")]
    [SerializeField] private float climb = 0.9f;
    [SerializeField] private ParticleSystem puffs;
    [Tooltip("All the way round.")]
    [SerializeField] private int puffCount = 130;

    private const int Directions = 32, Steps = 12;
    private const float MaxLedge = 3.2f; // the highest it goes straight up
    private static readonly int RingId = Shader.PropertyToID("_PushRing"), ShapeId = Shader.PropertyToID("_PushShape"),
        FrontId = Shader.PropertyToID("_PushFront"), MiddleId = Shader.PropertyToID("_PushMiddle"), BackId = Shader.PropertyToID("_PushBack"),
        GroundId = Shader.PropertyToID("_PushGround"), GroundFromId = Shader.PropertyToID("_PushGroundFrom");

    private static PushWave _current;

    private readonly HashSet<Enemy> _thrown = new HashSet<Enemy>();
    private readonly List<Breakable> _breakables = new List<Breakable>();
    private readonly Collider[] _found = new Collider[64];
    // How far it gets each way, and the height of the ground at each step, so puffs follow it and stay in the room.
    private readonly float[] _free = new float[Directions];
    private readonly float[,] _ground = new float[Directions, Steps + 1];
    private readonly float[] _path = new float[Steps + 1];
    private readonly RaycastHit[] _hits = new RaycastHit[8];
    private Texture2D _groundMap;
    private Vector3 _feet;
    private float _age = float.MaxValue, _puffsDue, _readyAt;

    private Vector3 Middle => _feet + Vector3.up;

    /// <summary>Gets it ready, so the first use doesn't cause a hitch.</summary>
    public static void Load()
    {
        if (_current == null) _current = Instantiate(Resources.Load<PushWave>("PushWave"));
    }

    /// <summary>False if it isn't ready again yet.</summary>
    public static bool TryCast(Vector3 feet)
    {
        Load();
        if (Time.time < _current._readyAt) return false;
        _current.Begin(feet);
        return true;
    }

    private void Begin(Vector3 feet)
    {
        _readyAt = Time.time + cooldown;
        _feet = feet;
        _age = _puffsDue = 0f;
        _thrown.Clear();
        _breakables.Clear();
        foreach (Collider c in Physics.OverlapSphere(Middle, range, wallLayers, QueryTriggerInteraction.Ignore))
        {
            var breakable = c.GetComponentInParent<Breakable>();
            if (breakable != null && !_breakables.Contains(breakable)) _breakables.Add(breakable);
        }
        for (int i = 0; i < Directions; i++)
        {
            _free[i] = Follow(Way(i * Mathf.PI * 2f / Directions), range);
            for (int s = 0; s <= Steps; s++) _ground[i, s] = _path[s];
        }

        // For the shader, which can't tell how high the floor next to a wall is.
        Vector4 from = Vector4.zero;
        if (LevelNav.Current != null)
        {
            if (_groundMap == null)
                _groundMap = new Texture2D(LevelNav.GroundAcross, LevelNav.GroundAcross * LevelNav.GroundLayers, TextureFormat.RGBAHalf, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            from = LevelNav.Current.WriteGround(feet, _groundMap);
            Shader.SetGlobalTexture(GroundId, _groundMap);
        }
        Shader.SetGlobalVector(GroundFromId, from);

        Shader.SetGlobalVector(FrontId, ForShader(frontColor));
        Shader.SetGlobalVector(MiddleId, ForShader(middleColor));
        Shader.SetGlobalVector(BackId, ForShader(backColor));
    }

    private void Update()
    {
        if (_age >= duration) return;
        _age += Time.deltaTime;
        float t = Mathf.Clamp01(_age / duration);
        float radius = range * (1f - (1f - t) * (1f - t));

        bool done = t >= 1f;
        // The last part of the way it thins out.
        Shader.SetGlobalVector(RingId, new Vector4(_feet.x, _feet.y, _feet.z, done ? 0f : radius));
        Shader.SetGlobalVector(ShapeId, new Vector4(Mathf.Min(width, radius), climb, Mathf.Clamp01((1f - t) * 2.5f), _readyAt % 50f));

        Throw(radius);
        EmitPuffs(radius);
    }

    private void Throw(float radius)
    {
        int count = Physics.OverlapSphereNonAlloc(Middle, radius, _found, enemyLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var enemy = _found[i].GetComponentInParent<Enemy>();
            if (enemy == null || _thrown.Contains(enemy) || !Reaches(enemy.transform.position)) continue; // its collider can be inside the wall behind it
            _thrown.Add(enemy);
            enemy.Throw(Away(enemy.transform.position) * throwSpeed + Vector3.up * throwLift, enemy.IsFrozen ? frozenDamage : damage);
        }
        for (int i = _breakables.Count - 1; i >= 0; i--)
        {
            Breakable breakable = _breakables[i];
            if (breakable != null && (breakable.transform.position - _feet).magnitude > radius) continue;
            _breakables.RemoveAt(i);
            if (breakable != null && Reaches(breakable.transform.position + Vector3.up * 0.5f)) breakable.Break(Away(breakable.transform.position), breakCarry);
        }
        for (int i = EnemyProjectile.Flying.Count - 1; i >= 0; i--)
        {
            EnemyProjectile shot = EnemyProjectile.Flying[i];
            if ((shot.transform.position - Middle).magnitude < radius && Reaches(shot.transform.position)) shot.FizzleOut();
        }
    }

    private void EmitPuffs(float radius)
    {
        if (puffs == null) return;
        _puffsDue += puffCount * Time.deltaTime / duration;
        for (; _puffsDue >= 1f; _puffsDue--)
        {
            float angle = Random.value * Mathf.PI * 2f;
            float distance = radius * Random.Range(0.8f, 1f);
            int nearest = Mathf.RoundToInt(angle / (Mathf.PI * 2f) * Directions) % Directions;
            // Not in the player's face, and not inside walls.
            if (distance < 2f || distance > _free[nearest] - 0.3f) continue;
            Vector3 way = Way(angle);
            float step = distance / range * Steps;
            int s = Mathf.Min((int)step, Steps - 1);
            float low = _ground[nearest, s], high = _ground[nearest, s + 1];
            // Sloping along a ramp, but at one height or the other by a ledge.
            float ground = Mathf.Abs(high - low) < 1f ? Mathf.Lerp(low, high, step - s) : step - s < 0.5f ? low : high;
            float size = Random.Range(0.7f, 1.2f) * Mathf.Lerp(0.8f, 2f, distance / range); // small near the player
            puffs.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(_feet.x, ground, _feet.z) + way * distance + Vector3.up * (size * 0.3f + Random.Range(0f, 0.5f)),
                velocity = way * Random.Range(2f, 7f) + Vector3.up * Random.Range(0.3f, 1.6f),
                startSize = size,
                startLifetime = Random.Range(0.45f, 0.9f)
            }, 1);
        }
    }

    // In plain sight, or along the ground to somewhere below it.
    private bool Reaches(Vector3 point)
    {
        if (IsClear(Middle, point)) return true;
        Vector3 to = point - _feet;
        to.y = 0f;
        float distance = to.magnitude;
        if (distance < 0.01f || Follow(to / distance, distance) < distance - 0.01f) return false;
        float above = point.y - _path[Steps];
        return above > -0.5f && above < 2.5f;
    }

    // Goes outwards along the ground until a wall stops it, and returns how far it got. The height of the ground at
    // each step of the way is left in _path.
    private float Follow(Vector3 way, float distance)
    {
        float height = _feet.y, step = distance / Steps;
        _path[0] = height;
        for (int s = 1; s <= Steps; s++)
        {
            Vector3 from = new Vector3(_feet.x, height + 1f, _feet.z) + way * (step * (s - 1));
            Vector3 to = from + way * step;
            if (!IsClear(from, to))
            {
                Vector3 up = Vector3.up * MaxLedge;
                if (!IsClear(from, from + up) || !IsClear(from + up, to + up))
                {
                    for (int rest = s; rest <= Steps; rest++) _path[rest] = height;
                    return step * (s - 1);
                }
                to += up;
            }
            if (Physics.Raycast(to, Vector3.down, out RaycastHit ground, 15f, wallLayers, QueryTriggerInteraction.Ignore)) height = ground.point.y;
            _path[s] = height;
        }
        return distance;
    }

    // Closed doors and walls stop it. Barrels don't.
    private bool IsClear(Vector3 from, Vector3 to)
    {
        Vector3 way = to - from;
        int count = Physics.RaycastNonAlloc(from, way, _hits, way.magnitude, wallLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (_hits[i].collider.GetComponentInParent<Breakable>() == null) return false;
        return true;
    }

    private Vector3 Away(Vector3 from)
    {
        Vector3 way = new Vector3(from.x - _feet.x, 0f, from.z - _feet.z);
        return way.sqrMagnitude > 0.0001f ? way.normalized : Way(Random.value * Mathf.PI * 2f);
    }

    private static Vector3 Way(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
    private static Vector4 ForShader(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

    private void OnDestroy()
    {
        Shader.SetGlobalVector(RingId, Vector4.zero);
        if (_groundMap != null) Destroy(_groundMap);
    }
}
