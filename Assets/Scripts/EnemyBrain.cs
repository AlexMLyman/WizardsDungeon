using System.Collections.Generic;
using UnityEngine;

// Everything an enemy decides, as one state machine: Patrol -> Fight <-> Windup.
//   Patrol: wanders around its room until it notices the player.
//   Fight:  keeps moving around the player between shots, and chases through doorways when it can't
//           see them. The shot cooldown runs during this state.
//   Windup: stands still and charges a shot.
// It walks using LevelNav, so it stays out of walls in any level that has one. New behavior is another
// case in the switch below, not another component. Billboard, EnemySquashHop and EnemyCharge only read it.
[RequireComponent(typeof(Rigidbody))]
public class EnemyBrain : MonoBehaviour
{
    private enum State { Patrol, Fight, Windup }
    private const float FallSpeed = 14f;

    [Header("Patrol")]
    [Tooltip("How far from where it started it wanders before it notices the player.")]
    [SerializeField] private float wanderRadius = 5f;
    [SerializeField] private float moveSpeed = 1.5f;
    [Tooltip("How far away it can notice the player. It also wakes if the player enters its room or hurts it.")]
    [SerializeField] private float noticeRange = 18f;

    [Header("Fight Movement")]
    [Tooltip("Speed while moving around the player.")]
    [SerializeField] private float fightSpeed = 3f;
    [Tooltip("Speed while following the player out of sight.")]
    [SerializeField] private float chaseSpeed = 4.5f;
    [Tooltip("The distance from the player it tries to keep.")]
    [SerializeField] private float preferredDistance = 7f;
    [Tooltip("Half its width, for staying clear of walls.")]
    [SerializeField] private float bodyRadius = 0.6f;

    [Header("Walk Animation")]
    [Tooltip("Shared speed for the walk-cycle animation (hop + waddle) at patrol speed; it speeds up when the enemy does. Kept in one place, driven by one phase value, so they can't drift out of sync with each other.")]
    [SerializeField] private float walkAnimSpeed = 2f;

    [Header("Detection")]
    [Tooltip("How far this enemy can fire on the player.")]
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
    private Vector3 _home;
    private Vector3 _target;
    private float _speed;
    private float _nextMoveIn; // pause before picking another place to go
    private bool _awake;
    private float _pivotHeight = -1f; // above the ground, as placed in the level
    private Room _homeRoom;
    private static readonly List<EnemyBrain> Active = new List<EnemyBrain>();
    private Transform _player;
    private SpriteRenderer _sprite;
    private MaterialPropertyBlock _flashBlock;
    private static readonly int BrightenId = Shader.PropertyToID("_Brighten");

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody>();
        _home = _target = transform.position;
        _sprite = GetComponentInChildren<SpriteRenderer>();
        _flashBlock = new MaterialPropertyBlock();

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) _player = playerObj.transform;
    }

    // Also runs when Enemy switches this back on after a knockback, so it never resumes half a windup.
    private void OnEnable()
    {
        Active.Add(this);
        _state = _awake ? State.Fight : State.Patrol;
        _target = transform.position;
        _nextMoveIn = 0f;
        SetFlash(0f);
    }

    /// <summary>Puts it on a spot on the floor somewhere else, awake.</summary>
    public void Teleport(Vector3 ground)
    {
        LevelNav nav = LevelNav.Current;
        if (_pivotHeight < 0f) _pivotHeight = _rigidbody.position.y - nav.GroundHeight(_rigidbody.position);
        ground.y += _pivotHeight;
        transform.position = _rigidbody.position = _home = _target = ground;
        Physics.SyncTransforms(); // so the next one to teleport doesn't pick the same spot
        Wake();
    }

    /// <summary>Notices the player, for good.</summary>
    public void Wake()
    {
        if (_awake) return;
        _awake = true;
        _state = State.Fight;
        _stateTimer = Random.Range(0.3f, 1f); // so a room full of them doesn't fire at once
        _target = transform.position;
        _nextMoveIn = 0f;
    }

    // Enemy.Die() disables this component to stop a mid-Windup attack from finishing on a
    // corpse - but disabling alone doesn't touch whatever flash amount was last set via the
    // MaterialPropertyBlock, so a kill mid-telegraph left the corpse permanently
    // brightened. Clearing it here (mirroring OnEnable's reset) means any disable path -
    // death or knockback - always leaves the sprite in its normal, unflashed state.
    private void OnDisable()
    {
        Active.Remove(this);
        SetFlash(0f);
    }

    private void Update()
    {
        // Advanced here (render rate) rather than in FixedUpdate, since that's how
        // Billboard/EnemySquashHop consume it - keeps the visual smooth regardless of the
        // physics tick rate.
        if (IsMoving)
        {
            WalkPhase += Time.deltaTime * walkAnimSpeed * (_speed / Mathf.Max(0.1f, moveSpeed));
        }

        if (_player == null) return;

        switch (_state)
        {
            case State.Patrol: TickPatrol(); break;
            case State.Fight: TickFight(); break;
            case State.Windup: TickWindup(); break;
        }
    }

    private void FixedUpdate()
    {
        Vector3 current = _rigidbody.position;
        Vector3 next = current;
        if (_state != State.Windup)
        {
            Vector3 goal = new Vector3(_target.x, current.y, _target.z);
            Vector3 step = Vector3.MoveTowards(current, goal, _speed * Time.fixedDeltaTime) - current;
            Vector3 apart = StepApart(current);
            // Being pushed into a wall by a neighbour mustn't stop it walking, or a crowd jams in doorways.
            // Failing that, slide along the wall, to get round corners.
            if (!TryMove(step + apart, ref next) && !TryMove(step, ref next)
                && !TryMove(new Vector3(step.x, 0f, 0f), ref next) && !TryMove(new Vector3(0f, 0f, step.z), ref next))
            {
                _target = current; // blocked, so pick somewhere else
                TryMove(apart, ref next);
            }
        }
        IsMoving = (next - current).sqrMagnitude > 0.00001f;

        // Follow ramps, and drop to the floor after being knocked off a ledge.
        LevelNav nav = LevelNav.Current;
        if (nav != null)
        {
            if (_pivotHeight < 0f) _pivotHeight = current.y - nav.GroundHeight(current);
            float y = nav.GroundHeight(next) + _pivotHeight;
            next.y = y > current.y ? y : Mathf.MoveTowards(current.y, y, FallSpeed * Time.fixedDeltaTime);
            if (next.y <= y && nav.IsOverLava(next) && GetComponent<Enemy>().FallInLava()) return;
        }
        if (next != current) _rigidbody.MovePosition(next);
    }

    private bool TryMove(Vector3 step, ref Vector3 position)
    {
        if (step.sqrMagnitude < 0.0000001f || !CanWalk(position, position + step)) return false;
        position += step;
        return true;
    }

    // Edges away from other enemies so they don't end up inside each other.
    private Vector3 StepApart(Vector3 current)
    {
        Vector3 step = Vector3.zero;
        foreach (var other in Active)
        {
            if (other == this) continue;
            Vector3 apart = current - other._rigidbody.position;
            apart.y = 0f;
            float gap = bodyRadius * 2.5f - apart.magnitude;
            if (gap > 0f) step += apart.normalized * Mathf.Min(gap, fightSpeed * 0.5f * Time.fixedDeltaTime);
        }
        return step;
    }

    private bool Arrived
    {
        get
        {
            Vector3 left = _target - transform.position;
            return left.x * left.x + left.z * left.z < 0.01f;
        }
    }

    private bool CanWalk(Vector3 from, Vector3 to)
    {
        if (LevelNav.Current != null) return LevelNav.Current.IsClear(from, to, bodyRadius);
        // Levels without a LevelNav: only walls are noticed, not drops.
        Vector3 step = to - from;
        return !Physics.SphereCast(from, bodyRadius * 0.9f, step.normalized, out _, step.magnitude + 0.1f, losBlockingLayers);
    }

    private void TickPatrol()
    {
        LevelNav nav = LevelNav.Current;
        if (nav != null && _homeRoom == null) _homeRoom = nav.RoomAt(_home);
        if (Sees(noticeRange) || (_homeRoom != null && nav.PlayerRoom == _homeRoom))
        {
            Wake();
            return;
        }

        _speed = moveSpeed;
        if (!Arrived || (_nextMoveIn -= Time.deltaTime) > 0f) return;
        _nextMoveIn = Random.Range(0.5f, 2f);
        Vector2 offset = Random.insideUnitCircle * wanderRadius;
        Vector3 spot = _home + new Vector3(offset.x, 0f, offset.y);
        if (CanWalk(transform.position, spot)) _target = spot;
    }

    private void TickFight()
    {
        _stateTimer -= Time.deltaTime;

        if (!InRangeAndSighted())
        {
            _speed = chaseSpeed;
            _nextMoveIn = 0f;
            LevelNav nav = LevelNav.Current;
            _target = nav != null && nav.TryStepToPlayer(transform.position, bodyRadius, out Vector3 step) ? step : transform.position;
            return;
        }

        if (_stateTimer <= 0f)
        {
            _state = State.Windup;
            _stateTimer = 0f;
            return;
        }

        if (_speed != fightSpeed)
        {
            _speed = fightSpeed;
            _target = transform.position; // stop chasing
        }
        if (!Arrived || (_nextMoveIn -= Time.deltaTime) > 0f) return;
        _nextMoveIn = Random.Range(0f, 0.3f);
        PickFightingSpot();
    }

    // Tries a few nearby spots and takes the one closest to the preferred distance from the player.
    private void PickFightingSpot()
    {
        float best = float.MaxValue;
        for (int i = 0; i < 8; i++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            Vector3 spot = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(2f, 4f);
            Vector3 toPlayer = _player.position - spot;
            toPlayer.y = 0f;
            float score = Mathf.Abs(toPlayer.magnitude - preferredDistance) + Random.value * 2f;
            if (score >= best || !CanWalk(transform.position, spot)) continue;
            best = score;
            _target = spot;
        }
    }

    private void TickWindup()
    {
        // Losing the shot (the player breaks line of sight or dashes out of range) cancels it
        // instead of firing blind.
        if (!InRangeAndSighted())
        {
            SetFlash(0f);
            _stateTimer = 0.3f;
            _state = State.Fight;
            return;
        }

        _stateTimer += Time.deltaTime;
        SetFlash(telegraphCurve.Evaluate(Mathf.Clamp01(_stateTimer / windupDuration)));
        if (_stateTimer < windupDuration) return;

        Fire();
        SetFlash(0f);
        _stateTimer = cooldownDuration + Random.Range(-cooldownJitter, cooldownJitter);
        _target = transform.position;
        _state = State.Fight;
    }

    private bool InRangeAndSighted() => Sees(attackRange);

    private bool Sees(float range)
    {
        Vector3 origin = SightPoint;
        Vector3 target = _player.position + Vector3.up * aimHeight;

        Vector3 flatDelta = target - origin;
        flatDelta.y = 0f;
        if (flatDelta.magnitude > range) return false;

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
