using System.Collections;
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

    [Header("Death - Settling")]
    [Tooltip("How long the ragdoll must stay below the stillness thresholds below, continuously, before it's considered settled and flattens into stage 2. Any motion above the thresholds resets this back to zero - so a hard launch that bounces around gets to keep tumbling, while a light knock that barely moves settles almost immediately, instead of both waiting out the same fixed delay.")]
    [SerializeField] private float settleStillTime = 0.2f;
    [Tooltip("Below this linear speed (m/s), the ragdoll counts as 'still' for the settle check.")]
    [SerializeField] private float settleLinearThreshold = 0.15f;
    [Tooltip("Below this angular speed (rad/s), the ragdoll counts as 'still' for the settle check.")]
    [SerializeField] private float settleAngularThreshold = 1f;
    [Tooltip("Safety cap: flattens anyway after this long even if it never fully settles below the thresholds above (e.g. stuck rocking right at the edge of them, or fell somewhere it'll never stop moving).")]
    [SerializeField] private float maxTumbleTime = 5f;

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
    private Rigidbody _rigidbody;
    private EnemySquashHop _squashHop;
    private EnemyBrain _brain;
    private Billboard _billboard;
    private Collider _corpseCollider;
    private Coroutine _knockbackCoroutine;

    // Tracks whatever surface the ragdoll is actually resting against (floor, wall, whatever),
    // so DeathSequence can flatten it against that surface instead of always assuming the
    // floor. Only recorded once dead - see RecordContact.
    private Vector3 _restContactNormal = Vector3.up;
    private Vector3 _restContactPoint;
    private bool _hasRestContact;

    private void Awake()
    {
        _health = maxHealth;
        _rigidbody = GetComponent<Rigidbody>();
        _squashHop = GetComponentInChildren<EnemySquashHop>();
        _brain = GetComponent<EnemyBrain>();
        _billboard = GetComponentInChildren<Billboard>();
        _corpseCollider = GetComponentInChildren<Collider>();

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

    private void Die(Vector3 hitDirection, float force)
    {
        _isDead = true;

        if (_knockbackCoroutine != null)
        {
            StopCoroutine(_knockbackCoroutine);
            _knockbackCoroutine = null;
        }

        if (_squashHop != null) _squashHop.enabled = false;
        if (_brain != null) _brain.enabled = false;

        // Billboard is deliberately left enabled - it lives on the visual child, not this
        // Rigidbody, so it doesn't fight the ragdoll for control, and the corpse should keep
        // facing the camera while it tumbles. Disabling _brain above is what stops its waddle.

        _rigidbody.isKinematic = false;
        _rigidbody.AddForce(hitDirection.normalized * force * deathForceMultiplier, ForceMode.Impulse);
        _rigidbody.AddTorque(Random.insideUnitSphere * deathTorque, ForceMode.Impulse);

        GameEventManager.EnemyKilled();

        StartCoroutine(DeathSequence());
    }

    // Tracked continuously while dead (both Enter and Stay, since Stay only starts firing the
    // frame *after* contact begins) so DeathSequence always has the most recent surface the
    // ragdoll actually settled against, whatever that turns out to be.
    private void OnCollisionEnter(Collision collision) => RecordContact(collision);
    private void OnCollisionStay(Collision collision) => RecordContact(collision);

    private void RecordContact(Collision collision)
    {
        if (!_isDead) return;

        ContactPoint contact = collision.GetContact(0);
        _restContactNormal = contact.normal;
        _restContactPoint = contact.point;
        _hasRestContact = true;
    }

    private IEnumerator DeathSequence()
    {
        // Wait for the ragdoll to actually stop moving, rather than a fixed delay - stage 1 is
        // meant to sell the hit (sail through the air, bounce off things), and how long that
        // takes legitimately varies with how hard it was launched. Requiring settleStillTime of
        // *continuous* stillness (not just cumulative time below the thresholds) means a bump
        // mid-count starts the clock over, so it can't flatten mid-bounce.
        float stillTimer = 0f;
        float totalTumbleTime = 0f;
        while (stillTimer < settleStillTime && totalTumbleTime < maxTumbleTime)
        {
            bool isStill = _rigidbody.linearVelocity.sqrMagnitude < settleLinearThreshold * settleLinearThreshold
                && _rigidbody.angularVelocity.sqrMagnitude < settleAngularThreshold * settleAngularThreshold;

            stillTimer = isStill ? stillTimer + Time.deltaTime : 0f;
            totalTumbleTime += Time.deltaTime;
            yield return null;
        }

        // Freeze the ragdoll in whatever pose it landed in. Left dynamic, it could still drift
        // or get bumped later (e.g. by another enemy's ragdoll) even after settling once.
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
        _rigidbody.isKinematic = true;

        // Stop the billboard "corpse tumbling" look and snap into a fixed steamrolled pancake
        // pose instead: lying flat against whatever it landed on, camera-facing turned off.
        // Overriding root rotation directly here is safe - the Rigidbody is kinematic now and
        // nothing else drives this Transform any more.
        // Capture the billboard's current facing yaw before disabling it, so the flatten below
        // can use it - ties the fall direction to which way the sprite was actually facing
        // instead of a random one.
        float facingYaw = _billboard != null ? _billboard.transform.eulerAngles.y : transform.eulerAngles.y;

        if (_billboard != null)
        {
            _billboard.enabled = false;
            // Billboard was overwriting this every frame to face the camera; without resetting
            // it, it holds whatever arbitrary leftover value it had the instant it got disabled.
            _billboard.transform.localRotation = Quaternion.identity;
        }

        // No collider at all from here on - stops blocking the player (and everything else),
        // and there's nothing left relying on collision to hold the corpse up: it's kinematic
        // and about to be posed explicitly. Disabled before the ground raycast below so it
        // can't hit its own collider.
        if (_corpseCollider != null) _corpseCollider.enabled = false;

        // The old (pre-flatten) collider's rest height doesn't carry over once it's rotated
        // flat and disabled, so snap explicitly to the surface instead of leaving whatever small
        // gap that mismatch would otherwise leave. Two cases: if the ragdoll actually came to
        // rest against something other than a floor/ceiling (a wall - _restContactNormal isn't
        // close to straight up), splat against that surface directly using the physics contact
        // that settled there. Otherwise, fall back to the original ground raycast. Defaults to
        // world up (and leaves position untouched) if neither applies, reproducing the old
        // flat-ground-only behavior exactly.
        Vector3 surfaceNormal = Vector3.up;
        if (_hasRestContact && Mathf.Abs(Vector3.Dot(_restContactNormal, Vector3.up)) < groundNormalThreshold)
        {
            surfaceNormal = _restContactNormal;
            transform.position = _restContactPoint + surfaceNormal * groundClearance;
        }
        else if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit groundHit, 5f, groundLayerMask))
        {
            surfaceNormal = groundHit.normal;
            // Offset along the normal, not just world Y - a pure Y offset wouldn't give even
            // clearance above a sloped surface.
            transform.position = groundHit.point + surfaceNormal * groundClearance;
        }

        // X=90 lays the sprite flat against a level floor (face up); flip to -90 if it ends up
        // facing into the floor. Yaw matches the billboard's last facing angle, which - combined
        // with the X tilt - lands the head opposite of the direction the sprite's face was
        // pointing, i.e. it topples straight backward from wherever it was facing, feet staying
        // roughly in place. FromToRotation then tilts that whole flat-ground pose to lie flush
        // with the actual surface normal instead - on level ground the normal is world up, so
        // this is an identity rotation and changes nothing; against a wall or slope it tips the
        // corpse to match without disturbing the yaw/fall-direction already baked into the Euler
        // part (the same math generalizes to any surface, not just floors).
        transform.rotation = Quaternion.FromToRotation(Vector3.up, surfaceNormal) * Quaternion.Euler(90f, facingYaw, 0f);

        yield return new WaitForSeconds(corpseLifetime);
        Destroy(gameObject);
    }
}
