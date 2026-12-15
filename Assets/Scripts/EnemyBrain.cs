using UnityEngine;

// Single per-enemy state machine (Patrol -> Windup -> Cooldown -> Patrol) replacing the old
// standalone EnemyPatrol - absorbs its ping-pong movement and shared walk-cycle timing
// (WalkPhase/IsMoving, still the single source of truth Billboard/EnemySquashHop read) as the
// Patrol state, and adds the ranged-attack telegraph/fire/cooldown on top. One component owning
// all of an enemy's behavior, rather than multiple components fighting over control via
// .enabled toggling - a future state (e.g. room-local repositioning) is just another case in the
// switch below, not a new component.
[RequireComponent(typeof(Rigidbody))]
public class EnemyBrain : MonoBehaviour
{
    private enum State { Patrol, Windup, Cooldown }

    [Header("Patrol Movement")]
    [Tooltip("How far (in meters) from the spawn point to walk before turning back.")]
    [SerializeField] private float patrolDistance = 5f;
    [SerializeField] private float moveSpeed = 1.5f;
    [Tooltip("How close to a waypoint counts as 'arrived', before turning back the other way.")]
    [SerializeField] private float arriveThreshold = 0.05f;

    [Header("Walk Animation")]
    [Tooltip("Shared speed for the walk-cycle animation (hop + waddle). Kept in one place, driven by one phase value, so they can't drift out of sync with each other.")]
    [SerializeField] private float walkAnimSpeed = 2f;

    [Header("Detection")]
    [Tooltip("How far this enemy can notice and fire on the player.")]
    [SerializeField] private float attackRange = 11f;
    [Tooltip("Layers that block line of sight to the player (walls) - set to Environment.")]
    [SerializeField] private LayerMask losBlockingLayers;
    [Tooltip("Height above the player's pivot to look at and aim for.")]
    [SerializeField] private float aimHeight = 1f;

    [Header("Windup (telegraph)")]
    [Tooltip("How long the enemy charges up before firing - the player's reaction+dash window.")]
    [SerializeField] private float windupDuration = 0.55f;
    [Tooltip("How much the sprite's own colors brighten by the end of the windup. 1 is twice as bright.")]
    [SerializeField] private float telegraphBrighten = 1.2f;
    [Tooltip("Eases the telegraph's ramp-up (0 = start of windup, 1 = about to fire).")]
    [SerializeField] private AnimationCurve telegraphCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Fire")]
    [SerializeField] private EnemyProjectile projectilePrefab;
    [SerializeField] private float projectileSpeed = 14f;
    [SerializeField] private float projectileDamage = 12f;
    [Tooltip("Where shots charge and leave from: height above this enemy's pivot, then distance in front of it towards the player.")]
    [SerializeField] private float fireHeight = -0.35f;
    [SerializeField] private float fireForward = 0.45f;

    [Header("Cooldown")]
    [Tooltip("How long after firing before this enemy can windup again.")]
    [SerializeField] private float cooldownDuration = 1.75f;
    [Tooltip("Random +/- added to cooldown so enemies sharing a room don't fire in lockstep.")]
    [SerializeField] private float cooldownJitter = 0.4f;

    public bool IsMoving { get; private set; }
    public float WalkPhase { get; private set; }

    // Read by EnemySquashHop and EnemyCharge, so the visuals never keep their own attack timers.
    public float WindupProgress => enabled && _state == State.Windup ? Mathf.Clamp01(_stateTimer / windupDuration) : 0f;
    public float TimeSinceFired => Time.time - _firedAt;
    public Vector3 FirePoint
    {
        get
        {
            Vector3 toPlayer = _player != null ? _player.position - transform.position : transform.forward;
            toPlayer.y = 0f;
            return SightPoint + toPlayer.normalized * fireForward;
        }
    }
    private Vector3 SightPoint => transform.position + Vector3.up * fireHeight;

    private State _state;
    private float _stateTimer;
    private float _firedAt = float.NegativeInfinity;
    private Rigidbody _rigidbody;
    private Vector3 _pointA;
    private Vector3 _pointB;
    private Vector3 _target;
    private Transform _player;
    private SpriteRenderer _sprite;
    private MaterialPropertyBlock _flashBlock;
    private static readonly int BrightenId = Shader.PropertyToID("_Brighten");

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody>();
        _pointA = transform.position;
        _pointB = _pointA + transform.forward * patrolDistance;
        _target = _pointB;
        _sprite = GetComponentInChildren<SpriteRenderer>();
        _flashBlock = new MaterialPropertyBlock();

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) _player = playerObj.transform;
    }

    // Re-entry point after Enemy re-enables this post-knockback - always resume clean rather
    // than a stale mid-windup timer, and make sure an in-progress flash doesn't stay stuck on.
    private void OnEnable()
    {
        _state = State.Patrol;
        _stateTimer = 0f;
        SetFlash(0f);
    }

    // Enemy.Die() disables this component to stop a mid-Windup attack from finishing on a
    // corpse - but disabling alone doesn't touch whatever flash amount was last set via the
    // MaterialPropertyBlock, so a kill mid-telegraph left the corpse permanently
    // brightened. Clearing it here (mirroring OnEnable's reset) means any disable path -
    // death or knockback - always leaves the sprite in its normal, unflashed state.
    private void OnDisable()
    {
        SetFlash(0f);
    }

    private void Update()
    {
        // Advanced here (render rate) rather than in FixedUpdate, since that's how
        // Billboard/EnemySquashHop consume it - keeps the visual smooth regardless of the
        // physics tick rate.
        if (IsMoving)
        {
            WalkPhase += Time.deltaTime * walkAnimSpeed;
        }

        if (_player == null) return;

        switch (_state)
        {
            case State.Patrol: TickPatrolDetection(); break;
            case State.Windup: TickWindup(); break;
            case State.Cooldown: TickCooldown(); break;
        }
    }

    private void FixedUpdate()
    {
        if (_state == State.Windup)
        {
            IsMoving = false;
            return;
        }

        // Horizontal-only: Y is left untouched so it doesn't fight EnemySquashHop (or physics)
        // for control of that axis - same reasoning the old EnemyPatrol used.
        Vector3 current = _rigidbody.position;
        Vector3 flatCurrent = new Vector3(current.x, 0f, current.z);
        Vector3 flatTarget = new Vector3(_target.x, 0f, _target.z);

        IsMoving = moveSpeed > 0f && Vector3.Distance(flatCurrent, flatTarget) > arriveThreshold;

        Vector3 flatNext = Vector3.MoveTowards(flatCurrent, flatTarget, moveSpeed * Time.fixedDeltaTime);
        _rigidbody.MovePosition(new Vector3(flatNext.x, current.y, flatNext.z));

        if (Vector3.Distance(flatNext, flatTarget) <= arriveThreshold)
        {
            _target = _target == _pointB ? _pointA : _pointB;
        }
    }

    private void TickPatrolDetection()
    {
        if (!InRangeAndSighted()) return;

        _state = State.Windup;
        _stateTimer = 0f;
    }

    private void TickWindup()
    {
        // Losing the shot mid-telegraph (player breaks LOS or dashes out of range) cancels
        // cleanly back to patrol instead of firing blind at a stale position.
        if (!InRangeAndSighted())
        {
            SetFlash(0f);
            _state = State.Patrol;
            return;
        }

        _stateTimer += Time.deltaTime;
        SetFlash(telegraphCurve.Evaluate(Mathf.Clamp01(_stateTimer / windupDuration)));

        if (_stateTimer >= windupDuration)
        {
            Fire();
            SetFlash(0f);
            _stateTimer = 0f;
            _state = State.Cooldown;
        }
    }

    private void TickCooldown()
    {
        _stateTimer += Time.deltaTime;
        if (_stateTimer >= cooldownDuration + Random.Range(-cooldownJitter, cooldownJitter))
        {
            _state = State.Patrol;
        }
    }

    private bool InRangeAndSighted()
    {
        Vector3 origin = SightPoint;
        Vector3 target = _player.position + Vector3.up * aimHeight;

        Vector3 flatDelta = target - origin;
        flatDelta.y = 0f;
        if (flatDelta.magnitude > attackRange) return false;

        return !Physics.Linecast(origin, target, losBlockingLayers);
    }

    private void Fire()
    {
        Vector3 firePoint = FirePoint;
        Vector3 aimPoint = _player.position + Vector3.up * aimHeight;
        Vector3 direction = (aimPoint - firePoint).normalized;

        EnemyProjectile proj = Instantiate(projectilePrefab, firePoint, Quaternion.identity);
        proj.Launch(direction, projectileSpeed, projectileDamage);
        _firedAt = Time.time;
    }

    private void SetFlash(float amount)
    {
        if (_sprite == null) return;
        // In steps, to match the pixel art.
        _flashBlock.SetFloat(BrightenId, Mathf.Ceil(amount * 5f) / 5f * telegraphBrighten);
        _sprite.SetPropertyBlock(_flashBlock);
    }
}
