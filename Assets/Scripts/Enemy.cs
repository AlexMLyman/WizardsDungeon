using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Enemy : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 30f;

    [Header("Hit Reaction (non-lethal)")]
    [Tooltip("Scales incoming hit force for knockback on hits that don't kill. Same units caveat as Death Force Multiplier - keep small.")]
    [SerializeField] private float hitForceMultiplier = 0.015f;
    [Tooltip("How long the enemy stays a physics ragdoll after a non-lethal hit before snapping back to kinematic (AI-controlled) state.")]
    [SerializeField] private float knockbackRecoveryTime = 0.25f;

    [Header("Death - Knockback")]
    [Tooltip("Scales the incoming hit force (from TakeDamage) for the death launch, applied as an instant impulse. Weapon impact force defaults to 500, which was tuned for continuous ForceMode.Force elsewhere, not a one-shot impulse - keep this small.")]
    [SerializeField] private float deathForceMultiplier = 0.03f;
    [Tooltip("Random tumble applied on death, so the corpse doesn't fly back in a perfectly straight line.")]
    [SerializeField] private float deathTorque = 5f;

    [Header("Death - Flying and Landing")]
    [Tooltip("Fastest a hit can throw a body (m/s). Much faster than this is too quick to see.")]
    [SerializeField] private float maxLaunch = 45f;
    [Tooltip("Upward kick, as a share of the launch speed, so a body leaves the floor instead of scraping along it.")]
    [SerializeField] private float launchLift = 0.25f;
    [SerializeField] private float maxLift = 5f;
    [Tooltip("Gravity on a body, as a multiple of normal.")]
    [SerializeField] private float bodyGravity = 2.5f;
    [Tooltip("How far a hit turns the body, in degrees. Usually near the low end. Near the high end is an occasional cartwheel.")]
    [SerializeField] private Vector2 tumble = new Vector2(95f, 480f);
    [Tooltip("How suddenly it turns. Higher is a sharper jolt that stops sooner.")]
    [SerializeField] private float tumbleSnap = 18f;
    [Tooltip("How far it rocks back when hit head-on, in degrees.")]
    [SerializeField] private float rockBack = 45f;
    [Tooltip("On: a body that hits a wall splats there, if it fits. Off: it drops to the floor.")]
    [SerializeField] private bool splatOnWalls = true;
    [Tooltip("How fast it must be flying into a wall to splat on it (m/s).")]
    [SerializeField] private float splatSpeed = 3f;
    [Tooltip("Width of the body's collider while it flies, in meters.")]
    [SerializeField] private float bodySize = 0.9f;
    [Tooltip("How far it slides after landing, in seconds of its speed.")]
    [SerializeField] private float landingSlide = 0.12f;
    [Tooltip("How long it takes to fall flat after landing on a floor. Walls are instant.")]
    [SerializeField] private float toppleTime = 0.12f;
    [Tooltip("It falls flat after this long even if it hasn't hit anything.")]
    [SerializeField] private float longestFlight = 1.5f;

    // Once settled, the ragdoll is frozen back to kinematic (so it holds its landed pose
    // instead of rocking on the ground forever), flattened, and its collider is turned off
    // entirely - once it's kinematic and explicitly posed flat, physics isn't holding it up
    // any more, so there's no longer a reason to keep colliding with anything (including the
    // player, which is what used to require a layer switch instead).
    [Header("Death - Cleanup")]
    [Tooltip("How closely a resting contact's surface normal must point straight up (1 = dot product with world up) to count as \"ground\" and use the ground raycast below. Below this, the corpse flattens against whatever surface it actually settled against instead (e.g. a wall it splatted into).")]
    [SerializeField] private float groundNormalThreshold = 0.7f;
    [Tooltip("Layer(s) considered ground, used to snap the flattened corpse exactly onto the floor and orient it flush with the surface normal - disabling the collider drops the physics resting contact that used to determine its position, so this replaces it with an explicit raycast down.")]
    [SerializeField] private LayerMask groundLayerMask;
    [Tooltip("Small offset added above the surface the corpse is flattening against (ground or wall), along its normal, so the flattened sprite doesn't z-fight with the geometry it's lying on.")]
    [SerializeField] private float groundClearance = 0.02f;
    [Tooltip("How long the flattened corpse sticks around before it's removed entirely.")]
    [SerializeField] private float corpseLifetime = 3f;

    private float _health;
    private bool _isDead;
    public bool IsDead => _isDead;
    private Rigidbody _rigidbody;
    private EnemySquashHop _squashHop;
    private EnemyBrain _brain;
    private Billboard _billboard;
    private Collider _corpseCollider;
    private SpriteRenderer _sprite;
    private Coroutine _knockbackCoroutine;

    // Tracks whatever surface the ragdoll is actually resting against (floor, wall, whatever),
    // so DeathSequence can flatten it against that surface instead of always assuming the
    // floor. Only recorded once dead - see RecordContact.
    private Vector3 _restContactNormal = Vector3.up;
    private Vector3 _restContactPoint;
    private bool _hasRestContact;
    private float _contactTime;
    private bool _hitWall;
    private Vector3 _velocity; // just before the latest physics step, so not yet changed by an impact
    private float _roll; // how far it had turned when it hit
    private Lava _lava; // what it fell into

    private const float PileGap = 0.012f; // between bodies lying over each other, so they don't flicker
    private static readonly List<Enemy> Lying = new List<Enemy>();
    private Vector3 _lyingOn, _lyingNormal;
    private int _pile; // how many bodies are under this one

    private void Awake()
    {
        _health = maxHealth;
        _rigidbody = GetComponent<Rigidbody>();
        _squashHop = GetComponentInChildren<EnemySquashHop>();
        _brain = GetComponent<EnemyBrain>();
        _billboard = GetComponentInChildren<Billboard>();
        _corpseCollider = GetComponentInChildren<Collider>();
        _sprite = GetComponentInChildren<SpriteRenderer>();

        // Kinematic while alive: a future AI/movement script gets full, uncontested control.
        // Only the death impulse below makes this a dynamic ragdoll.
        _rigidbody.isKinematic = true;

        // The death impulse can be fast enough to tunnel through thin floor/wall colliders
        // between physics steps under the default Discrete detection mode.
        _rigidbody.collisionDetectionMode = CollisionDetectionMode.Continuous;
    }

    public void TakeDamage(float damageAmount, Vector3 hitPoint, Vector3 hitDirection, float force)
    {
        if (_isDead) return;

        if (_brain != null) _brain.Wake();
        _health -= damageAmount;
        if (_health <= 0f)
        {
            Die(hitDirection, force);
        }
        else
        {
            ApplyKnockback(hitDirection, force);
        }
    }

    private void ApplyKnockback(Vector3 hitDirection, float force)
    {
        if (_knockbackCoroutine != null) StopCoroutine(_knockbackCoroutine);
        _knockbackCoroutine = StartCoroutine(KnockbackRoutine(hitDirection, force));
    }

    private IEnumerator KnockbackRoutine(Vector3 hitDirection, float force)
    {
        if (_squashHop != null) _squashHop.enabled = false;
        if (_brain != null) _brain.enabled = false;

        _rigidbody.isKinematic = false;
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.AddForce(hitDirection.normalized * force * hitForceMultiplier, ForceMode.Impulse);

        yield return new WaitForSeconds(knockbackRecoveryTime);

        // A later hit during the wait may have already killed this enemy - let Die() own
        // the rigidbody/squash-hop state in that case instead of stomping it here.
        if (_isDead) yield break;

        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
        _rigidbody.isKinematic = true;

        if (_squashHop != null) _squashHop.enabled = true;
        if (_brain != null) _brain.enabled = true;

        _knockbackCoroutine = null;
    }

    private void StopActing()
    {
        _isDead = true;

        if (_knockbackCoroutine != null)
        {
            StopCoroutine(_knockbackCoroutine);
            _knockbackCoroutine = null;
        }

        if (_squashHop != null) _squashHop.enabled = false;
        if (_brain != null) _brain.enabled = false;
    }

    private void Die(Vector3 hitDirection, float force)
    {
        StopActing();

        // Billboard is deliberately left enabled - it lives on the visual child, not this
        // Rigidbody, so it doesn't fight the ragdoll for control, and the corpse should keep
        // facing the camera while it tumbles. Disabling _brain above is what stops its waddle.

        _rigidbody.isKinematic = false;
        _rigidbody.interpolation = RigidbodyInterpolation.Interpolate; // physics runs slower than the screen, so it would stutter
        Vector3 launch = Vector3.ClampMagnitude(hitDirection.normalized * force * deathForceMultiplier / _rigidbody.mass, maxLaunch);
        float speed = launch.magnitude;
        launch.y = Mathf.Max(launch.y, Mathf.Min(speed * launchLift, maxLift));
        _rigidbody.AddForce(launch, ForceMode.VelocityChange);
        _velocity = launch;
        // The living enemy's box is as tall as it is, so it would catch on everything as it tips over.
        if (_corpseCollider is BoxCollider box) box.size = Vector3.one * (bodySize / box.transform.lossyScale.x);
        _rigidbody.AddTorque(Random.insideUnitSphere * deathTorque, ForceMode.Impulse);

        // Knocking it over makes it clear at once that this one is dead. It turns the way it's thrown.
        if (_billboard != null && speed > 1f)
        {
            float sideways = Vector3.Dot(_billboard.transform.right, launch.normalized);
            float way = Mathf.Abs(sideways) > 0.2f ? -Mathf.Sign(sideways) : Random.value < 0.5f ? 1f : -1f;
            float strength = Mathf.Lerp(0.8f, 1.2f, speed / maxLaunch);
            float chance = Random.value;
            float turn = Mathf.Lerp(tumble.x, tumble.y, chance * chance * chance) * strength;
            float away = Vector3.Dot(_billboard.transform.forward, launch.normalized);
            _billboard.Knock(way * turn, Mathf.Max(0f, away) * rockBack, tumbleSnap);
        }

        GameEventManager.EnemyKilled();

        StartCoroutine(DeathSequence());
    }

    // Tracked continuously while dead (both Enter and Stay, since Stay only starts firing the
    // frame *after* contact begins) so DeathSequence always has the most recent surface the
    // ragdoll actually settled against, whatever that turns out to be.
    private void OnCollisionEnter(Collision collision) => RecordContact(collision);
    private void OnCollisionStay(Collision collision) => RecordContact(collision);

    /// <summary>Kills a living enemy that has been knocked into lava. False if there's no lava under it.</summary>
    public bool FallInLava()
    {
        if (_isDead || !Physics.Raycast(transform.position, Vector3.down, out RaycastHit ground, 10f, groundLayerMask)
            || !ground.collider.TryGetComponent(out Lava lava)) return false;
        StopActing();
        GameEventManager.EnemyKilled();
        StartCoroutine(Sink(lava));
        return true;
    }

    // Goes under still facing the camera, at whatever angle it was thrown.
    private IEnumerator Sink(Lava lava)
    {
        if (!_rigidbody.isKinematic) _rigidbody.linearVelocity = _rigidbody.angularVelocity = Vector3.zero;
        _rigidbody.isKinematic = true;
        _rigidbody.interpolation = RigidbodyInterpolation.None;
        if (_corpseCollider != null) _corpseCollider.enabled = false;
        if (_billboard != null) _billboard.enabled = true;

        Vector3 from = transform.position, to = from;
        Bounds sprite = _sprite.bounds;
        to.y += lava.SurfaceHeight - sprite.center.y - sprite.size.magnitude * 0.5f; // enough to hide it at any angle
        lava.Splash(from);
        for (float t = 0f; t < lava.settings.sinkTime; t += Time.deltaTime)
        {
            transform.position = Vector3.Lerp(from, to, t / lava.settings.sinkTime);
            yield return null;
        }
        Destroy(gameObject);
    }

    private void RecordContact(Collision collision)
    {
        if (collision.collider.TryGetComponent(out Lava lava))
        {
            if (_isDead) _lava = lava; // DeathSequence takes it from there
            else FallInLava();
            return;
        }
        if (!_isDead || (groundLayerMask & (1 << collision.gameObject.layer)) == 0) return;

        ContactPoint contact = collision.GetContact(0);
        bool isWall = Mathf.Abs(contact.normal.y) < groundNormalThreshold;
        // Brushing along a wall doesn't count, only flying into one.
        if (isWall && collision.collider.GetComponentInParent<Door>() != null) return; // it would be left hanging when the door opens
        if (isWall && (!splatOnWalls || Vector3.Dot(_velocity, contact.normal) > -splatSpeed)) return;
        if (!isWall && _hitWall && _contactTime == Time.fixedTime) return; // hit both at once: the wall counts
        _hitWall = isWall;
        _restContactNormal = contact.normal;
        _restContactPoint = contact.point;
        _hasRestContact = true;
        _contactTime = Time.fixedTime;
    }

    private IEnumerator DeathSequence()
    {
        // Fly until it runs into something, then end there at once. It used to bounce around upright until
        // it was completely still, which left dead enemies looking alive for too long.
        var physicsStep = new WaitForFixedUpdate();
        for (float flight = 0f; flight < longestFlight; flight += Time.fixedDeltaTime)
        {
            _velocity = _rigidbody.linearVelocity;
            _rigidbody.AddForce(Physics.gravity * (bodyGravity - 1f), ForceMode.Acceleration);
            yield return physicsStep;
            if (_lava != null)
            {
                yield return Sink(_lava);
                yield break;
            }
            bool touching = _hasRestContact && Time.fixedTime - _contactTime < 0.03f;
            if (touching && (_hitWall || flight > 0.08f)) break; // it starts out touching the floor
        }
        bool onWall = _hasRestContact && _hitWall;

        // Freeze the ragdoll in whatever pose it landed in. Left dynamic, it could still drift
        // or get bumped later (e.g. by another enemy's ragdoll) even after settling once.
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
        _rigidbody.isKinematic = true;
        _rigidbody.interpolation = RigidbodyInterpolation.None; // so it doesn't fight the pose below
        transform.position = _rigidbody.position;

        // From here the root holds the pose, and nothing else drives it: the Rigidbody is kinematic and the
        // Billboard, which was turning the sprite to face the camera, is off.
        Quaternion fromRotation = transform.rotation;
        if (_billboard != null)
        {
            fromRotation = _billboard.transform.rotation;
            _roll = _billboard.Roll;
            _billboard.enabled = false;
            _billboard.transform.localRotation = Quaternion.identity;
        }
        Vector3 facing = fromRotation * Vector3.forward;
        float facingYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;

        // No collider at all from here on - stops blocking the player (and everything else),
        // and there's nothing left relying on collision to hold the corpse up: it's kinematic
        // and about to be posed explicitly. Disabled before the ground raycast below so it
        // can't hit its own collider.
        if (_corpseCollider != null) _corpseCollider.enabled = false;

        // Find where it ends up, then move there.
        Vector3 fromPosition = transform.position;
        float slide = 0f;
        if (!onWall)
        {
            Vector3 velocity = new Vector3(_velocity.x, 0f, _velocity.z);
            slide = Mathf.Min(velocity.magnitude * landingSlide, 3f);
            if (Physics.Raycast(fromPosition, velocity, out RaycastHit stop, slide + 0.5f, groundLayerMask)) slide = Mathf.Max(0f, stop.distance - 0.5f);
            transform.position += velocity.normalized * slide;
        }
        if (!LieDown(facingYaw))
        {
            // Nothing but lava below, so it slides out over it and goes in.
            Vector3 over = transform.position;
            float slideTime = slide * 0.07f;
            for (float t = 0f; t < slideTime; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(fromPosition, over, t / slideTime);
                yield return null;
            }
            transform.position = over;
            yield return Sink(_lava);
            yield break;
        }
        Vector3 toPosition = transform.position;
        Quaternion toRotation = transform.rotation;

        float turnTime = Mathf.Max(0.01f, onWall ? toppleTime * 0.5f : toppleTime);
        float moveTime = turnTime + slide * 0.07f;
        for (float t = 0f; t < moveTime; t += Time.deltaTime)
        {
            float move = 1f - t / moveTime, turn = onWall ? 1f : Mathf.Clamp01(t / turnTime); // turning on a wall would swing through it
            Vector3 position = Vector3.Lerp(fromPosition, toPosition, 1f - move * move); // slows to a stop
            position.y = Mathf.Lerp(fromPosition.y, toPosition.y, turn * turn);
            transform.SetPositionAndRotation(position, Quaternion.Slerp(fromRotation, toRotation, turn * turn));
            yield return null;
        }
        transform.SetPositionAndRotation(toPosition, toRotation);

        yield return new WaitForSeconds(corpseLifetime);
        Destroy(gameObject);
    }

    // Puts the flattened corpse against the wall it hit, if the whole sprite fits there, or else on the
    // floor below. Ledges, corners and doorways would otherwise leave half of it hanging in the air.
    // False if it's above lava instead.
    private bool LieDown(float yaw)
    {
        Vector3 above = transform.position + Vector3.up * 0.5f;
        if (_hasRestContact && _hitWall && Mathf.Abs(_restContactNormal.y) < groundNormalThreshold
            && Physics.Raycast(_restContactPoint + _restContactNormal * 0.3f, -_restContactNormal, out RaycastHit wall, 0.6f, groundLayerMask)
            && Mathf.Abs(wall.normal.y) < 0.1f)
        {
            if (TryLieOn(wall.point, wall.normal, yaw)) return true;
            above += wall.normal * 0.3f;
        }

        // A hard hit can leave it slightly inside a wall, where there's no floor to find, so back out the way it came.
        RaycastHit ground = default;
        Vector3 back = -new Vector3(_velocity.x, 0f, _velocity.z).normalized * 0.4f;
        bool found = false;
        for (int i = 0; i < 5 && !found; i++)
            found = Physics.Raycast(above + back * i, Vector3.down, out ground, 30f, groundLayerMask);
        if (!found) return true;
        if (ground.collider.TryGetComponent(out _lava)) return false;
        if (!TryLieOn(ground.point, ground.normal, yaw)) Place(ground.point, ground.normal, yaw); // nowhere better
        return true;
    }

    // Looks for a spot on this surface, as near as possible, where all of the sprite lies against it.
    private bool TryLieOn(Vector3 point, Vector3 normal, float yaw)
    {
        Quaternion flat = FlatAgainst(normal, yaw);
        for (float distance = 0f; distance < 1.7f; distance += 0.3f)
            for (int i = 0; i < (distance > 0f ? 12 : 1); i++)
            {
                Vector3 spot = point + flat * Quaternion.Euler(0f, 0f, i * 30f) * Vector3.right * distance;
                if (Physics.Linecast(point + normal * 0.2f, spot + normal * 0.2f, groundLayerMask)) continue; // through a wall
                if (!FitsAt(spot, normal, flat)) continue;
                Place(spot, normal, yaw);
                return true;
            }
        return false;
    }

    private bool FitsAt(Vector3 spot, Vector3 normal, Quaternion flat)
    {
        if (_sprite == null) return true;
        Bounds sprite = _sprite.sprite.bounds;
        Vector3 scale = _sprite.transform.lossyScale;
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                // Not quite to the edge, because the sprite's own corners are empty.
                Vector3 offset = sprite.center + new Vector3(sprite.extents.x * x, sprite.extents.y * y, 0f) * 0.85f;
                Vector3 from = spot + flat * Vector3.Scale(offset, scale) + normal * 0.3f;
                if (!Physics.Raycast(from, -normal, out RaycastHit hit, 0.4f, groundLayerMask)
                    || Vector3.Dot(hit.normal, normal) < 0.95f) return false;
            }
        return true;
    }

    // Overriding the root directly is safe: the Rigidbody is kinematic by now and nothing else drives it.
    private void Place(Vector3 point, Vector3 normal, float yaw)
    {
        // On top of any body already lying here on the same surface.
        _pile = 0;
        foreach (var other in Lying)
        {
            Vector3 apart = other._lyingOn - point;
            if (apart.sqrMagnitude < 9f && Mathf.Abs(Vector3.Dot(apart, normal)) < 0.5f && Vector3.Dot(other._lyingNormal, normal) > 0.9f)
                _pile = Mathf.Max(_pile, other._pile + 1);
        }
        _lyingOn = point;
        _lyingNormal = normal;
        Lying.Add(this);
        transform.SetPositionAndRotation(point + normal * (groundClearance + _pile * PileGap), FlatAgainst(normal, yaw));
    }

    private void OnDestroy() => Lying.Remove(this);

    private Quaternion FlatAgainst(Vector3 normal, float yaw)
    {
        if (normal.y < 0.5f)
        {
            // On a wall: at whatever angle it hit, except upright, which looks like it's still standing.
            float roll = Mathf.DeltaAngle(0f, _roll);
            if (Mathf.Abs(roll) < 75f) roll = roll < 0f ? -80f : 80f;
            return Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
        }
        // On a floor: on its back, head away from the way it was facing, tipped to match any slope.
        return Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(90f, yaw, 0f);
    }
}
