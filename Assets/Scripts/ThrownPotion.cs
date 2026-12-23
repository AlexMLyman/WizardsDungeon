using UnityEngine;

/// <summary>
/// A potion in flight, thrown by PotionBag. It tumbles along an arc and shatters on the first thing it touches
/// (no bouncing): the bottle breaks into falling glass (SpritePieces) and its burst (a PotionBurst prefab, such
/// as FireBlast) starts there. Meets walls with a small sphere, so it gets through doorways, and enemies with a
/// bigger one, about as big as it looks. Hitting an enemy breaks it on the floor under the enemy.
/// </summary>
public class ThrownPotion : MonoBehaviour
{
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private PotionBurst burst;
    [SerializeField] private float gravity = 16f;
    [Tooltip("How fat it is for hitting walls and floors, in meters.")]
    [SerializeField] private float radius = 0.12f;
    [Tooltip("How fat it is for hitting enemies, in meters.")]
    [SerializeField] private float enemyRadius = 0.4f;
    [Tooltip("Degrees a second it tumbles.")]
    [SerializeField] private float spin = 720f;
    [SerializeField] private float maxFlightTime = 5f;
    [SerializeField] private LayerMask surfaces = (1 << 0) | (1 << 3);
    [SerializeField] private LayerMask enemies = 1 << 6;

    private Vector3 _velocity, _sweepFrom;
    private float _age, _roll;
    private static readonly Collider[] Near = new Collider[4];

    /// <param name="sweepFrom">Where the first stretch of flight is checked from (the camera), so it can't start inside a wall.</param>
    public void Throw(Vector3 sweepFrom, Vector3 velocity)
    {
        _sweepFrom = sweepFrom;
        _velocity = velocity;
        _roll = Random.Range(0f, 360f);
    }

    private void Update()
    {
        _age += Time.deltaTime;
        _velocity += Vector3.down * (gravity * Time.deltaTime);
        Vector3 next = transform.position + _velocity * Time.deltaTime;
        Vector3 step = next - _sweepFrom;
        Vector3 dir = step.normalized;
        bool wall = Physics.SphereCast(_sweepFrom, radius, dir, out RaycastHit hit, step.magnitude, surfaces, QueryTriggerInteraction.Ignore);
        bool foe = Physics.SphereCast(_sweepFrom, enemyRadius, dir, out RaycastHit hitFoe, step.magnitude, enemies, QueryTriggerInteraction.Ignore);
        if (foe && (!wall || hitFoe.distance <= hit.distance)) { OnEnemy(hitFoe.distance > 0f ? hitFoe.point : _sweepFrom); return; }
        if (wall) { Shatter(hit.distance > 0f ? hit.point : _sweepFrom, hit.normal); return; }
        if (Physics.OverlapSphereNonAlloc(next, enemyRadius, Near, enemies, QueryTriggerInteraction.Ignore) > 0) { OnEnemy(next); return; }

        transform.position = next;
        _sweepFrom = next;
        _roll += spin * Time.deltaTime;
        var cam = Camera.main;
        if (cam != null) transform.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up) * Quaternion.Euler(0f, 0f, _roll);
        if (_age > maxFlightTime) Destroy(gameObject);
    }

    // It broke on an enemy: the burst starts on the floor under it.
    private void OnEnemy(Vector3 at)
    {
        if (Physics.Raycast(at + Vector3.up * 0.1f, Vector3.down, out RaycastHit floor, 6f, surfaces, QueryTriggerInteraction.Ignore))
            Shatter(floor.point, floor.normal);
        else
            Shatter(at, Vector3.up);
    }

    private void Shatter(Vector3 point, Vector3 normal)
    {
        transform.position = point + normal * 0.1f;
        if (sprite != null)
        {
            float floorY = Physics.Raycast(point + normal * 0.1f, Vector3.down, out RaycastHit below, 6f, surfaces, QueryTriggerInteraction.Ignore)
                ? below.point.y : point.y;
            SpritePieces.Shatter(sprite, floorY, Vector3.ProjectOnPlane(_velocity, Vector3.up).normalized * 0.5f, 0f);
        }
        if (burst != null) Instantiate(burst, point, Quaternion.identity).Begin(point, normal);
        Destroy(gameObject);
    }
}
