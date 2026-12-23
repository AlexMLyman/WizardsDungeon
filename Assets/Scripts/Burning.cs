using UnityEngine;

/// <summary>
/// An enemy on fire, added to it by whatever set it alight (FireBlast). It burns for a while after the last
/// time it was lit, taking a little damage every tick (without being staggered, so it keeps fighting), with
/// flames on the ground at its feet. When the fire would kill a kind that panics (goblins, not zombies), it may
/// panic instead (EnemyBrain's Panic state): it runs about wildly for a moment, on fire, then burns up. Any
/// other hit while it panics finishes it. Flares up as it dies, then goes out.
/// </summary>
public class Burning : MonoBehaviour
{
    public struct Fire
    {
        public PixelFire.Look look;
        public float tick, damage;
        public float panicChance;   // that a burn that would kill it makes it panic instead
        public Vector2 panicTime;
        public float height, width;
    }

    private const float FlareTime = 0.5f;

    private Enemy _enemy;
    private Fire _fire;
    private Vector3 _from;
    private float _until, _nextTick, _seed, _diedAt = -1f;
    private Vector3 _lastFoot;
    private Camera _cam;

    /// <summary>Sets an enemy alight, or keeps it burning, for at least the given time from now.</summary>
    public static Burning Ignite(Enemy enemy, in Fire fire, float duration, Vector3 from)
    {
        if (enemy == null || enemy.IsDead) return null;
        if (!enemy.TryGetComponent(out Burning burning))
        {
            burning = enemy.gameObject.AddComponent<Burning>();
            burning._enemy = enemy;
            burning._seed = Random.value * 100f;
            burning._nextTick = Time.time + fire.tick;
        }
        burning._fire = fire;
        burning._from = from;
        burning._until = Mathf.Max(burning._until, Time.time + duration);
        return burning;
    }

    /// <summary>
    /// Fire damage that would kill it may make it panic instead, if it's free to run. True if it panicked.
    /// </summary>
    public static bool TryPanic(Enemy enemy, float damage, in Fire fire, Vector3 from)
    {
        if (enemy == null || enemy.IsDead || damage < enemy.Health || Random.value >= fire.panicChance) return false;
        float time = Random.Range(fire.panicTime.x, fire.panicTime.y);
        if (!enemy.Panic(time, from)) return false;
        Ignite(enemy, fire, time + 0.5f, from);
        return true;
    }

    private void Update()
    {
        if (_cam == null) _cam = Camera.main;
        if (_enemy == null) { Destroy(this); return; }

        if (_enemy.IsDead)
        {
            // Flares up as it dies, then goes out.
            if (_diedAt < 0f) _diedAt = Time.time;
            float k = (Time.time - _diedAt) / FlareTime;
            if (k >= 1f) { Destroy(this); return; }
            PixelFire.Column(_fire.look, _cam, _lastFoot, _fire.height * 2f, _fire.width * 1.4f, _seed, 1f - k * k);
            return;
        }

        if (Time.time > _until) { Destroy(this); return; }

        if (!_enemy.Doomed && Time.time >= _nextTick)
        {
            _nextTick += _fire.tick;
            if (!TryPanic(_enemy, _fire.damage, _fire, _from)) _enemy.TakeDamageOverTime(_fire.damage);
            if (_enemy == null || _enemy.IsDead) return;
        }

        // Flames on the ground at its feet, from its body, which moves smoothly, not its sprite and collider,
        // which squash and hop. Taller while it panics.
        Vector3 root = transform.position;
        float ground = Physics.Raycast(root + Vector3.up * 0.5f, Vector3.down, out RaycastHit floor, 3f, (1 << 0) | (1 << 3), QueryTriggerInteraction.Ignore)
            ? floor.point.y : root.y - 1f;
        if (_cam == null) return;
        Vector3 right = Vector3.ProjectOnPlane(_cam.transform.right, Vector3.up).normalized;
        Vector3 toward = Vector3.ProjectOnPlane(-_cam.transform.forward, Vector3.up).normalized;
        _lastFoot = new Vector3(root.x, ground, root.z) + toward * 0.2f;
        // Bigger enemies burn with bigger flames.
        float grow = Mathf.Max(1f, _enemy.Size);
        float height = _fire.height * grow * (_enemy.Doomed ? 1.6f : 1f), width = _fire.width * Mathf.Sqrt(grow), step = width * ArcPixels.Dot;
        // Dies down over its last half second.
        float size = Mathf.Clamp01((_until - Time.time) / 0.5f);
        PixelFire.Column(_fire.look, _cam, _lastFoot - right * step, height * 0.8f, width, _seed, size);
        PixelFire.Column(_fire.look, _cam, _lastFoot + right * step, height, width, _seed + 3.3f, size);
    }
}
