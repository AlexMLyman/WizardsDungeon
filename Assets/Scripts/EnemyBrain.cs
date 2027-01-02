using System.Collections.Generic;
using UnityEngine;

// Everything an enemy decides, as one state machine: Patrol -> Fight <-> Windup, and for melee Windup -> Lunge -> Recover -> Fight.
//   Patrol: wanders around its room until it notices the player.
//   Fight:  keeps moving around the player between shots, and chases through doorways when it can't
//           see them. The shot cooldown runs during this state.
//   Windup: stands still and charges a shot or a lunge.
//   Lunge:  flies at where the player was standing, and hurts them once if it reaches them.
//   Volley: stands still and fires the rest of a burst, for those that shoot several in a row.
//   Recover: stands there worn out, after hopping back if it's a kind that does. The player's chance.
// A melee enemy in Fight goes straight at the player instead of circling. One that swings never stops walking: it winds
// up on the move, hits if the player is still in reach, and goes again.
// It walks using LevelNav, so it stays out of walls in any level that has one. New behavior is another
// case in the switch below, not another component. Billboard, EnemySquashHop and EnemyCharge only read it.
[RequireComponent(typeof(Rigidbody))]
public class EnemyBrain : MonoBehaviour
{
    private enum State { Patrol, Fight, Windup, Lunge, Recover, Volley, Panic }
    private enum Attack { Shoot, Lunge, Swing }
    private const float FallSpeed = 14f;

    [SerializeField] private Attack attack = Attack.Shoot;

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
    [Tooltip("Whether fire that would kill it makes it run about in a panic for a moment first (goblins), rather than keep coming and drop (zombies).")]
    [SerializeField] private bool panicsOnFire;
    [Tooltip("On fire and panicking: how much faster than its chase speed it runs about, and how much faster its legs go.")]
    [SerializeField] private float panicPace = 1.3f;
    [SerializeField] private float panicLegs = 2.2f;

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
    [Tooltip("The first part of the windup, when it skids to a stop and ducks before rearing up. 0 for none.")]
    [SerializeField, Range(0f, 0.9f)] private float duck = 0f;
    [Tooltip("Eases the telegraph's ramp-up (0 = start of windup, 1 = about to fire).")]
    [SerializeField] private AnimationCurve telegraphCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Fire")]
    [SerializeField] private EnemyProjectile projectilePrefab;
    [SerializeField] private float projectileSpeed = 14f;
    [SerializeField] private float projectileDamage = 12f;
    [Tooltip("Where shots charge and leave from: height above this enemy's pivot, then distance in front of it towards the player.")]
    [SerializeField] private float fireHeight = -0.35f;
    [SerializeField] private float fireForward = 0.45f;
    [Tooltip("And how far to the side the hand is drawn, in meters to the left of its feet.")]
    [SerializeField] private float fireAside = 0f;
    [Tooltip("Shots in a row, each aimed afresh at where the player is, and the seconds between them.")]
    [SerializeField, Min(1)] private int burst = 1;
    [SerializeField] private float burstGap = 0.25f;
    [Tooltip("For cowards: runs away when the player is closer than this. 0 never does.")]
    [SerializeField] private float fleeWithin = 0f;
    [Tooltip("After running for this many seconds it stops and shoots anyway.")]
    [SerializeField] private float fleeFor = 1.5f;

    [Header("Swing")]
    [Tooltip("How close it gets to the player, middle to middle.")]
    [SerializeField] private float pressUpTo = 1.1f;
    [Tooltip("How close the player has to be to start a swing, and still be when it lands to get hurt.")]
    [SerializeField] private float swingReach = 2f;
    [SerializeField] private float swingDamage = 8f;
    [Tooltip("From one swing landing to the next one starting.")]
    [SerializeField] private float swingPause = 0.45f;
    [Tooltip("Walking speed while its arms are up, as a share of its chase speed.")]
    [SerializeField, Range(0f, 1f)] private float swingWalk = 0.6f;

    [Header("Lunge")]
    [Tooltip("How close it gets before it attacks.")]
    [SerializeField] private float lungeRange = 3.5f;
    [SerializeField] private float lungeSpeed = 14f;
    [SerializeField] private float lungeTime = 0.32f;
    [Tooltip("How close it has to pass to hurt the player, measured from middle to middle.")]
    [SerializeField] private float lungeReach = 1.4f;
    [SerializeField] private float lungeDamage = 15f;
    [Tooltip("For slimes: a lunge that lands also poisons the player for this many ticks, one at once and one a second after. 0 for none.")]
    [SerializeField, Min(0)] private int poisonTicks = 0;
    [SerializeField] private float poisonDamage = 3f;
    [Tooltip("The part of the windup during which it still follows the player. After that, stepping aside dodges it.")]
    [SerializeField, Range(0f, 1f)] private float aimsUntil = 0.4f;
    [Tooltip("How long it's worn out afterwards.")]
    [SerializeField] private float recoverTime = 0.9f;
    [Tooltip("Most enemies of this kind of attack that can be winding up or lunging at once. The rest run around the player until it's their turn. 0 for no limit.")]
    [SerializeField] private int mostAtOnce = 0;
    [Tooltip("How far off the straight line it runs at the player, in degrees. Each one picks its own side, so a group spreads out.")]
    [SerializeField] private float weave = 35f;
    [Tooltip("For goblins: turns this many bounces apart, at random, as it lands, so it comes in sharp zigzags. 0 weaves smoothly.")]
    [SerializeField] private Vector2Int zigzag = Vector2Int.zero;
    [Tooltip("How high it jumps in a lunge, in meters. 0 stays on the ground.")]
    [SerializeField] private float leapHeight = 0f;
    [Tooltip("Hops away again after a lunge: how fast, and for how long. It's worn out after that.")]
    [SerializeField] private float hopBackSpeed = 0f;
    [SerializeField] private float hopBackTime = 0.35f;

    [Header("Heavy Swing (a lunge that's a slam)")]
    [Tooltip("Keeps walking at the player while it winds up, as a share of its chase speed, until its aim locks. 0 stands still.")]
    [SerializeField, Range(0f, 1f)] private float windupWalk = 0f;
    [Tooltip("The part of the lunge it flies with its weapon still raised. It only swings, and can only hurt, after that.")]
    [SerializeField, Range(0f, 0.9f)] private float raisedUntil = 0f;
    [Tooltip("Shots that don't kill it can't stop it once it has begun to wind up. They still hurt, and the push spell still throws it.")]
    [SerializeField] private bool unstoppable = false;
    [Tooltip("How far a hit throws the player back, in meters.")]
    [SerializeField] private float shove = 0f;
    [Tooltip("After a miss, it stays bent over its weapon, out of breath, for this long instead of resting as usual. 0 for no difference.")]
    [SerializeField] private float missTime = 0f;
    [Tooltip("Keeps its hitting pose for this long afterwards.")]
    [SerializeField] private float slumpTime = 0f;
    [Tooltip("How far it tips over while winding up, in degrees. It tips the other way as it slams.")]
    [SerializeField] private float tip = 0f;
    [Tooltip("Dust that bursts out along the floor where the weapon lands. Empty for none.")]
    [SerializeField] private SlamDust slamRing;
    [Tooltip("How far to the side of its feet the weapon lands, in meters.")]
    [SerializeField] private float slamAside = 0.9f;
    [Tooltip("How much it shakes the view of a player right next to it. Fades to nothing 9 m away.")]
    [SerializeField, Range(0f, 1f)] private float slamShake = 0.6f;
    [Tooltip("Chips of stone knocked up off the floor by the slam. Empty for none.")]
    [SerializeField] private GameObject slamDust;
    [SerializeField] private Color dustColor = new Color32(150, 150, 150, 255);

    [Header("Cooldown")]
    [Tooltip("How long after firing before this enemy can windup again.")]
    [SerializeField] private float cooldownDuration = 1.75f;
    [Tooltip("Random +/- added to cooldown so enemies sharing a room don't fire in lockstep.")]
    [SerializeField] private float cooldownJitter = 0.4f;

    [Tooltip("Shambling, for zombies: 0 walks smoothly; above 0 it limps, tipping over in lurches, and 1 stops completely between steps.")]
    [SerializeField, Range(0f, 1f)] private float lurch = 0f;

    [Header("Bouncing (slimes)")]
    [Tooltip("For slimes: it only gets about in bounces this high, in meters, sitting squashed on the floor between them. 0 walks.")]
    [SerializeField] private float hopHeight = 0f;
    [Tooltip("The part of each bounce it spends sitting on the floor.")]
    [SerializeField, Range(0.1f, 0.8f)] private float hopRest = 0.4f;

    /// <summary>Makes this one chase faster or slower than the others.</summary>
    public void ScaleChase(float by) => chaseSpeed *= by;

    private float _slowFactor = 1f, _slowUntil;

    /// <summary>
    /// Slows it down for a while: it moves, and does everything (windups, attacks, its walk), at this share of
    /// its speed. A stronger slow replaces a weaker one; the same or weaker one only makes it last longer.
    /// </summary>
    public void Slow(float factor, float duration)
    {
        factor = Mathf.Clamp(factor, 0.05f, 1f);
        float now = Time.time;
        if (now >= _slowUntil || factor < _slowFactor - 0.001f) { _slowFactor = factor; _slowUntil = now + duration; }
        else _slowUntil = Mathf.Max(_slowUntil, now + duration);
    }

    /// <summary>The share of its speed it's going at: 1 unless it's slowed.</summary>
    public float SlowFactor => Time.time < _slowUntil ? _slowFactor : 1f;
    private float Dt => Time.deltaTime * SlowFactor;
    private float FixedDt => Time.fixedDeltaTime * SlowFactor;
    public bool PanicsOnFire => panicsOnFire;

    public bool IsMoving { get; private set; }
    public float WalkPhase { get; private set; }

    // One limping stride, from 0 to 1: a quick step onto the good leg, then a slow drag onto the bad one.
    private const float BadLegFrom = 0.4f, Jerk = 0.22f;
    private float Stride => Mathf.Repeat(WalkPhase / (Mathf.PI * 2f), 1f);

    /// <summary>Which way it's tipping, from -1 to 1, for Billboard.</summary>
    public float Sway
    {
        get
        {
            if (lurch <= 0f) return Mathf.Sin(WalkPhase);
            const float good = -0.5f, bad = 1f; // leans further on the bad leg
            float s = Stride;
            float sway = s < BadLegFrom ? Mathf.Lerp(bad, good, Snap(s)) : Mathf.Lerp(good, bad, Snap(s - BadLegFrom));
            return sway * _badLeg;
        }
    }

    // Quick, a little too far, then back.
    private static float Snap(float t)
    {
        t /= Jerk;
        return t < 1f ? Mathf.SmoothStep(0f, 1.08f, t) : Mathf.SmoothStep(1.08f, 1f, (t - 1f) * 1.5f);
    }

    public bool Hops => hopHeight > 0f;
    // A bounce is one walk cycle: sitting for hopRest of it, then in the air.
    private bool InHopAir => Hops && Stride >= hopRest;
    private float HopAirT => (Stride - hopRest) / (1f - hopRest);
    private bool Walking => _state < State.Windup || _state == State.Panic;
    /// <summary>In the middle of getting about by bouncing, on the floor or in the air.</summary>
    public bool Bouncing => Hops && enabled && Walking && (IsMoving || InHopAir);

    /// <summary>
    /// For EnemySquashHop, over one bounce: -1 is squashed flat, 1 stretched tall. It lands flat, gathers itself up,
    /// shoots up tall, rounds out at the top and stretches a little again as it falls.
    /// </summary>
    public float HopStretch
    {
        get
        {
            if (!Bouncing) return 0f;
            if (!InHopAir) return -Mathf.Sin(Mathf.PI * Mathf.Sqrt(Stride / hopRest));
            float u = HopAirT;
            return 0.9f * (1f - u) * (1f - u) + 0.35f * u * u * u * u;
        }
    }

    // Speeds up as it throws its weight onto a leg, more on the good one. Averages out at 1.
    // A slime only moves while it's in the air.
    private float StepPush
    {
        get
        {
            if (Hops) return InHopAir ? 1f / (1f - hopRest) : 0f;
            if (lurch <= 0f) return 1f;
            float s = Stride, push = s < 0.35f ? Mathf.Sin(s / 0.35f * Mathf.PI)
                : s >= BadLegFrom && s < BadLegFrom + 0.5f ? Mathf.Sin((s - BadLegFrom) / 0.5f * Mathf.PI) * 0.837f : 0f;
            return Mathf.Lerp(1f, push * push * 2.857f, lurch);
        }
    }

    // Read by EnemySquashHop and EnemyCharge, so the visuals never keep their own attack timers.
    public float WindupProgress => enabled && _state == State.Windup ? Mathf.Clamp01(_stateTimer / windupDuration) : 0f;
    /// <summary>In the first part of a windup, before it rears up.</summary>
    public bool IsDucking => WindupProgress > 0f && WindupProgress < duck;
    /// <summary>From 0 to 1 over the rest of the windup, after any ducking.</summary>
    public float RearProgress => Mathf.InverseLerp(duck, 1f, WindupProgress);
    /// <summary>Seconds since it stopped following the player during a windup. Below 0 if it hasn't yet.</summary>
    public float SinceAimLocked => enabled && _state == State.Windup ? _stateTimer - windupDuration * aimsUntil : -1f;
    public float TimeSinceFired => Time.time - _firedAt;
    /// <summary>In a burst: its arm is out, having just let go of one, or it's about to throw the next.</summary>
    public bool JustThrew => enabled && _state == State.Volley && TimeSinceFired < 0.12f;
    public bool IsAiming => enabled && _state == State.Volley && !JustThrew && _shotsLeft > 0;
    /// <summary>In the middle of an attack that shots can't interrupt.</summary>
    public bool IsCommitted => unstoppable && enabled && (_state == State.Windup || _state == State.Lunge);
    public bool IsLunging => enabled && _state == State.Lunge;
    /// <summary>In the air with its weapon still up, about to bring it down.</summary>
    public bool IsRaised => IsLunging && _stateTimer < lungeTime * raisedUntil;
    public bool IsRecovering => enabled && _state == State.Recover && !HoppingBack;
    /// <summary>Still in its hitting pose, just after.</summary>
    public bool IsSlumped => enabled && _state == State.Recover && (_missed ? _stateTimer < _restTime - 0.15f : _stateTimer < slumpTime);

    /// <summary>How far it's tipping over because of its weapon, in degrees, for Billboard. EnemySquashHop keeps its feet in place.</summary>
    public float Tip
    {
        get
        {
            if (tip == 0f || !enabled) return 0f;
            float side = _sprite != null && _sprite.flipX ? -1f : 1f, degrees = 0f;
            if (_state == State.Windup)
            {
                float rear = RearProgress;
                degrees = -Mathf.Sqrt(rear) - (rear > 0.4f ? Mathf.Sin(_stateTimer * 22f) * 0.2f : 0f); // teetering
            }
            else if (_state == State.Lunge) degrees = Mathf.Lerp(-1f, 1f, (_stateTimer / lungeTime - raisedUntil) / ((1f - raisedUntil) * 0.5f));
            else if (IsSlumped) degrees = Mathf.Max(0f, 1f - _stateTimer / 0.3f);
            return degrees * tip * side;
        }
    }
    private bool HoppingBack => _state == State.Recover && hopBackSpeed > 0f && _stateTimer < hopBackTime;

    /// <summary>How far off the ground a leap has it, in meters. Only the sprite goes up; EnemySquashHop does it.</summary>
    public float Air => !enabled ? 0f
        : leapHeight > 0f && _state == State.Lunge ? Arc(_stateTimer / lungeTime) * leapHeight
        : leapHeight > 0f && HoppingBack ? Arc(_stateTimer / hopBackTime) * leapHeight * 0.5f
        : Walking && InHopAir ? Arc(HopAirT) * hopHeight : 0f;
    private static float Arc(float t) => Mathf.Max(0f, 4f * t * (1f - t));
    public Vector3 FirePoint
    {
        get
        {
            Vector3 toPlayer = _player != null ? _player.position - transform.position : transform.forward;
            toPlayer.y = 0f;
            toPlayer.Normalize();
            Vector3 left = new Vector3(-toPlayer.z, 0f, toPlayer.x) * -fireAside; // as the player sees it
            return SightPoint + toPlayer * fireForward + (_sprite != null && _sprite.flipX ? -left : left);
        }
    }
    private Vector3 SightPoint => transform.position + Vector3.up * fireHeight;

    private State _state;
    private Vector3 _lungeWay;
    private bool _lungeDone; // it only gets one try at hurting the player
    private bool _missed;
    private int _shotsLeft;
    private float _fled; // seconds it has been running away
    private bool _fleeing;
    private float _side;
    private int _turnAt; // which bounce it zigzags on next
    private float _restTime;
    private Vector3 _backWay;
    private Vector3 _skid; // its speed as it began to wind up
    private float _badLeg = 1f, _pace = 1f;
    private float _stateTimer;
    private float _firedAt = float.NegativeInfinity;
    private Rigidbody _rigidbody;
    private Vector3 _home;
    private Vector3 _target;
    private float _speed;
    private float _nextMoveIn; // pause before picking another place to go
    private float _panicSize = 1f; // bigger ones run farther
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
        _side = Random.Range(-1f, 1f);
        WalkPhase = Random.value * Mathf.PI * 2f; // so a group doesn't walk in step
        _badLeg = Random.value < 0.5f ? -1f : 1f;
        if (lurch > 0f) _pace = Random.Range(0.8f, 1.2f);
        if (zigzag.y > 0) _side = _side < 0f ? -1f : 1f;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) _player = playerObj.transform;
    }

    // Also runs when Enemy switches this back on after a knockback, so it never resumes half a windup.
    private void OnEnable()
    {
        Active.Add(this);
        _state = _awake ? State.Fight : State.Patrol;
        if (burst > 1) _stateTimer = Mathf.Max(_stateTimer, 0.8f); // a hit in the middle of a burst ends it, rather than starting it over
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
        if (IsMoving || (InHopAir && Walking)) // a bounce, once begun, is finished
        {
            WalkPhase += Dt * walkAnimSpeed * _pace * (_speed / Mathf.Max(0.1f, moveSpeed));
        }

        if (_player == null) return;

        switch (_state)
        {
            case State.Patrol: TickPatrol(); break;
            case State.Fight: TickFight(); break;
            case State.Windup: TickWindup(); break;
            case State.Lunge: TickLunge(); break;
            case State.Recover: TickRecover(); break;
            case State.Volley: TickVolley(); break;
            case State.Panic: TickPanic(); break;
        }
    }

    /// <summary>On fire and about to die: runs about wildly, away from the player, then burns up (Enemy.BurnUp).</summary>
    /// <param name="size">How big it is, 1 for a small goblin: bigger ones take longer strides.</param>
    public void Panic(float time, float size)
    {
        _state = State.Panic;
        _stateTimer = time;
        _panicSize = Mathf.Max(1f, size);
        _target = transform.position;
        _nextMoveIn = 0f;
        _speed = chaseSpeed * panicPace;
        _pace = panicLegs / Mathf.Sqrt(_panicSize);
        SetFlash(0f);
    }

    private void TickPanic()
    {
        _speed = chaseSpeed * panicPace * Mathf.Sqrt(_panicSize);
        _stateTimer -= Dt;
        if (_stateTimer <= 0f)
        {
            GetComponent<Enemy>().BurnUp();
            return;
        }
        // A new way to run every moment, mostly away from the player, never far.
        if ((_nextMoveIn -= Dt) > 0f && !Arrived) return;
        _nextMoveIn = Random.Range(0.2f, 0.45f) * Mathf.Sqrt(_panicSize);
        Vector3 here = transform.position, away = here - _player.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = Random.insideUnitCircle.normalized;
        for (int tries = 0; tries < 6; tries++)
        {
            Vector3 way = Quaternion.Euler(0f, Random.Range(-80f, 80f) + (tries > 2 ? 180f : 0f), 0f) * away.normalized;
            Vector3 spot = here + way * (Random.Range(1.2f, 2.5f) * _panicSize);
            if (CanWalk(here, spot)) { _target = spot; return; }
        }
    }

    private void FixedUpdate()
    {
        Vector3 current = _rigidbody.position;
        Vector3 next = current;
        if (_state == State.Lunge)
        {
            if (!_lungeDone && DistanceToPlayer > Closest && !TryMove(_lungeWay * (lungeSpeed * FixedDt), ref next)) Recover(); // ran into something
        }
        else if ((_state == State.Windup && attack != Attack.Swing) || _state == State.Volley)
        {
            if (_state == State.Windup && attack == Attack.Lunge && _stateTimer < windupDuration * duck)
                TryMove(_skid * ((1f - _stateTimer / (windupDuration * duck)) * FixedDt), ref next);
            else if (attack == Attack.Lunge && windupWalk > 0f)
            {
                if (_stateTimer < windupDuration * aimsUntil && DistanceToPlayer > lungeReach)
                    TryMove(_lungeWay * (chaseSpeed * windupWalk * FixedDt) + StepApart(current), ref next);
            }
            // Rears back, which also stops it filling the screen.
            else if (attack == Attack.Lunge && DistanceToPlayer < lungeRange * 0.75f) TryMove(-_lungeWay * (fightSpeed * FixedDt), ref next);
        }
        else if (_state == State.Recover)
        {
            if (HoppingBack) TryMove(_backWay * (hopBackSpeed * FixedDt), ref next);
            else TryMove(StepApart(current), ref next); // a pack that lands in a heap spreads out again
        }
        else
        {
            Vector3 goal = new Vector3(_target.x, current.y, _target.z);
            float push = StepPush;
            Vector3 step = Vector3.MoveTowards(current, goal, _speed * push * FixedDt) - current;
            Vector3 apart = StepApart(current);
            // Being pushed into a wall by a neighbour mustn't stop it walking, or a crowd jams in doorways.
            // Failing that, slide along the wall, to get round corners.
            if (push <= 0f) TryMove(apart, ref next); // a slime sitting between bounces
            else if (!TryMove(step + apart, ref next) && !TryMove(step, ref next)
                && !TryMove(new Vector3(step.x, 0f, 0f), ref next) && !TryMove(new Vector3(0f, 0f, step.z), ref next))
            {
                _target = current; // blocked, so pick somewhere else
                TryMove(apart, ref next);
            }
        }
        IsMoving = (_state < State.Windup || _state == State.Panic || attack == Attack.Swing)
            && ((next - current).sqrMagnitude > 0.00001f || (Hops && !Arrived)); // sitting between bounces still counts

        // Follow ramps, and drop to the floor after being knocked off a ledge.
        LevelNav nav = LevelNav.Current;
        if (nav != null)
        {
            if (_pivotHeight < 0f) _pivotHeight = current.y - nav.GroundHeight(current);
            float y = nav.GroundHeight(next) + _pivotHeight;
            next.y = y > current.y ? y : Mathf.MoveTowards(current.y, y, FallSpeed * Time.fixedDeltaTime); // falling isn't slowed
            if (next.y <= y && nav.IsOverLava(next) && GetComponent<Enemy>().FallInLava()) return;
        }
        if (next != current) _rigidbody.MovePosition(next);
    }

    private const float Closest = 1.2f; // from the player, in a lunge

    private float DistanceToPlayer
    {
        get
        {
            if (_player == null) return float.MaxValue;
            Vector3 apart = _player.position - _rigidbody.position;
            apart.y = 0f;
            return apart.magnitude;
        }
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
        float shove = (mostAtOnce > 0 ? chaseSpeed * 0.8f : fightSpeed * 0.5f) * FixedDt; // packs run faster, so have to push harder
        foreach (var other in Active)
        {
            if (other == this) continue;
            Vector3 apart = current - other._rigidbody.position;
            apart.y = 0f;
            float gap = bodyRadius * 2.5f - apart.magnitude;
            if (gap > 0f) step += apart.normalized * Mathf.Min(gap, shove);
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
        if (!Arrived || (_nextMoveIn -= Dt) > 0f) return;
        _nextMoveIn = Random.Range(0.5f, 2f);
        Vector2 offset = Random.insideUnitCircle * wanderRadius;
        Vector3 spot = _home + new Vector3(offset.x, 0f, offset.y);
        if (CanWalk(transform.position, spot)) _target = spot;
    }

    private void TickFight()
    {
        _stateTimer -= Dt;
        if (attack != Attack.Shoot)
        {
            Rush();
            return;
        }

        if (!InRangeAndSighted())
        {
            _speed = chaseSpeed;
            _nextMoveIn = 0f;
            LevelNav nav = LevelNav.Current;
            _target = nav != null && nav.TryStepToPlayer(transform.position, bodyRadius, out Vector3 step) ? step : transform.position;
            return;
        }

        if (fleeWithin > 0f && Flee()) return;
        if (_stateTimer <= 0f && MyTurn)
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
        if (!Arrived || (_nextMoveIn -= Dt) > 0f) return;
        _nextMoveIn = Random.Range(0f, 0.3f);
        PickFightingSpot();
    }

    // Runs from the player until it's well clear, has run long enough, or is cornered. Then it shoots.
    private bool Flee()
    {
        float distance = DistanceToPlayer;
        if (!_fleeing)
        {
            if (distance >= fleeWithin) _fled = 0f;
            if (distance >= fleeWithin || _fled >= fleeFor) return false;
            _fleeing = true;
            _nextMoveIn = 0f;
        }
        _fled += Dt;
        if (distance > fleeWithin * 1.4f || _fled >= fleeFor) { _fleeing = false; return false; }

        _speed = chaseSpeed;
        if (!Arrived && (_nextMoveIn -= Dt) > 0f) return true;
        _nextMoveIn = 0.35f;
        Vector3 away = transform.position - _player.position;
        away.y = 0f;
        float best = distance + 0.5f;
        bool found = false;
        for (int i = 0; i < 9; i++)
        {
            Vector3 spot = transform.position + Quaternion.Euler(0f, (i - 4) * 25f + Random.Range(-10f, 10f), 0f) * away.normalized * 2.5f;
            Vector3 apart = spot - _player.position;
            apart.y = 0f;
            if (apart.magnitude <= best || !CanWalk(transform.position, spot)) continue;
            best = apart.magnitude - Random.value * 0.5f;
            _target = spot;
            found = true;
        }
        if (!found) { _fleeing = false; _fled = fleeFor; } // cornered
        return found;
    }

    // Runs at the player, a little to one side and weaving, or finds its way round if there's no straight line.
    private void Rush()
    {
        if (attack == Attack.Swing)
        {
            if (_stateTimer <= 0f && DistanceToPlayer < swingReach && PlayerIsLevel && Sees(swingReach))
            {
                _state = State.Windup;
                _stateTimer = 0f;
            }
            else Chase(chaseSpeed, pressUpTo);
            return;
        }

        Vector3 toPlayer = _player.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        if (_stateTimer <= 0f && distance < lungeRange && !InHopAir && MyTurn && PlayerIsLevel && Sees(lungeRange) && CanWalk(transform.position, transform.position + toPlayer * 0.6f))
        {
            _state = State.Windup;
            _stateTimer = 0f;
            _lungeWay = toPlayer.normalized;
            Vector3 going = _target - transform.position;
            going.y = 0f;
            _skid = going.normalized * (_speed * 0.8f);
            return;
        }

        if (mostAtOnce > 0 && distance < lungeRange + 0.5f && Circle(toPlayer)) return;
        Chase(chaseSpeed, lungeReach);
    }

    private bool MyTurn
    {
        get
        {
            if (mostAtOnce <= 0) return true;
            int busy = 0;
            foreach (EnemyBrain other in Active)
                if (other != this && other.mostAtOnce > 0 && (other.attack == Attack.Shoot) == (attack == Attack.Shoot)
                    && (other._state == State.Windup || other._state == State.Lunge || other._state == State.Volley)) busy++;
            return busy < mostAtOnce;
        }
    }

    // Runs around the player, just close enough to attack.
    private bool Circle(Vector3 toPlayer)
    {
        Zigzag();
        _speed = chaseSpeed * 0.8f;
        if ((_nextMoveIn -= Dt) > 0f) return true;
        _nextMoveIn = 0.15f;
        Vector3 away = -toPlayer.normalized * (lungeRange * 0.9f);
        // Stays where the player can see it, so that its windup isn't wasted behind their back.
        float round = Vector3.SignedAngle(_player.forward, away, Vector3.up);
        if (Mathf.Abs(round) > 35f) _side = -Mathf.Sign(round);
        for (int i = 0; i < 2; i++)
        {
            Vector3 spot = _player.position + Quaternion.Euler(0f, 35f * Mathf.Sign(_side), 0f) * away;
            spot.y = transform.position.y;
            if (CanWalk(transform.position, spot)) { _target = spot; return true; }
            _side = -_side; // a wall that way
        }
        _nextMoveIn = 0f;
        return false;
    }

    // Changes side every few steps, exactly as it lands.
    private void Zigzag()
    {
        int bounce = Mathf.FloorToInt(WalkPhase / Mathf.PI + 0.5f); // counted as each one lands
        if (zigzag.y <= 0 || bounce < _turnAt) return;
        _turnAt = bounce + Random.Range(zigzag.x, zigzag.y + 1);
        _side = -_side;
        _nextMoveIn = 0f;
    }

    private void Chase(float speed, float upTo)
    {
        _speed = speed;
        Zigzag();
        if ((_nextMoveIn -= Dt) > 0f) return;
        _nextMoveIn = 0.15f;
        Vector3 toPlayer = _player.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        Vector3 at = transform.position;
        if (CanWalk(at, at + toPlayer))
        {
            float aside = zigzag.y > 0 ? _side * weave
                : (_side + Mathf.Sin(Time.time * 3f + _side * 20f) * 0.5f) * weave * Mathf.Clamp01((distance - 2.5f) / 5f);
            Vector3 step = Quaternion.Euler(0f, aside, 0f) * toPlayer.normalized * Mathf.Min(2.5f, distance - upTo);
            _target = distance <= upTo ? at : CanWalk(at, at + step) ? at + step : at + toPlayer;
            return;
        }
        LevelNav nav = LevelNav.Current;
        _target = nav != null && nav.TryStepToPlayer(at, bodyRadius, out Vector3 next) ? next : at;
    }

    // Jumping over it works, and so does standing on something.
    private bool PlayerIsLevel => Mathf.Abs(_player.position.y - (transform.position.y - Mathf.Max(_pivotHeight, 0f))) < 1.3f;

    private void TickLunge()
    {
        bool raised = IsRaised;
        _stateTimer += Dt;
        if (raised && !IsRaised) _firedAt = Time.time; // the swing itself, for EnemySquashHop
        Vector3 toPlayer = _player.position - transform.position;
        toPlayer.y = 0f;
        if (!_lungeDone && !IsRaised && toPlayer.magnitude < lungeReach && PlayerIsLevel)
        {
            _lungeDone = true;
            Hurt(lungeDamage, _lungeWay);
            if (poisonTicks > 0 && _player.GetComponentInParent<PlayerStats>() is PlayerStats stats) stats.Poison(poisonDamage, poisonTicks - 1);
            if (shove > 0f && _player.GetComponentInParent<FirstPersonController>() is FirstPersonController player) player.Shove(_lungeWay * shove);
        }
        if (_stateTimer >= lungeTime) Recover();
    }

    private void Hurt(float damage, Vector3 direction)
    {
        var target = _player.GetComponentInParent<IDamageable>();
        if (target != null) target.TakeDamage(damage, _player.position + Vector3.up * aimHeight, direction, 0f);
    }

    private void Recover()
    {
        _missed = missTime > 0f && !_lungeDone;
        if (slamDust != null || slamRing != null) Slam();
        _state = State.Recover;
        _stateTimer = 0f;
        _target = transform.position;
        _restTime = _missed ? missTime : recoverTime * Random.Range(0.8f, 1.25f);
        _backWay = Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * -_lungeWay;
    }

    private void Slam()
    {
        float feet = transform.position.y - Mathf.Max(_pivotHeight, 0f);
        Vector3 at = transform.position + _lungeWay * 0.4f;
        if (_sprite != null) at += _sprite.transform.right * (_sprite.flipX ? slamAside : -slamAside); // drawn with it on the left
        at.y = feet + 0.1f;
        new Stuffing { burst = slamDust, amount = 1f, color = dustColor, dark = dustColor * 0.6f + Color.black * 0.4f }.Throw(at, Vector3.up, 16);
        if (slamRing != null) Instantiate(slamRing, at, Quaternion.identity);
        float shake = slamShake * Mathf.InverseLerp(9f, 2f, DistanceToPlayer);
        if (shake > 0f) ScreenShake.Add(shake);
    }

    private void TickRecover()
    {
        _stateTimer += Dt;
        if (_stateTimer < _restTime + (hopBackSpeed > 0f ? hopBackTime : 0f)) return;
        _state = State.Fight;
        _stateTimer = mostAtOnce > 0 ? Random.Range(0.2f, 1f) : 0f; // lets someone else have a turn
        _nextMoveIn = 0f;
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
        if (attack == Attack.Shoot && !InRangeAndSighted())
        {
            SetFlash(0f);
            _stateTimer = 0.3f;
            _state = State.Fight;
            return;
        }

        _stateTimer += Dt;
        SetFlash(telegraphCurve.Evaluate(RearProgress));
        if (attack == Attack.Lunge && _stateTimer < windupDuration * aimsUntil)
        {
            Vector3 toPlayer = _player.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer != Vector3.zero) _lungeWay = toPlayer.normalized;
        }
        if (attack == Attack.Swing) Chase(chaseSpeed * swingWalk, pressUpTo);
        if (_stateTimer < windupDuration) return;

        SetFlash(0f);
        if (attack == Attack.Swing)
        {
            if (DistanceToPlayer < swingReach && PlayerIsLevel) Hurt(swingDamage, (_player.position - transform.position).normalized);
            _firedAt = Time.time;
            _stateTimer = swingPause;
            _state = State.Fight;
            return;
        }
        if (attack == Attack.Lunge)
        {
            _firedAt = Time.time;
            _stateTimer = 0f;
            _lungeDone = false;
            _state = State.Lunge;
            return;
        }
        Fire();
        if (burst > 1)
        {
            _shotsLeft = burst - 1;
            _stateTimer = 0f;
            _state = State.Volley;
            return;
        }
        EndShooting();
    }

    private void TickVolley()
    {
        _stateTimer += Dt;
        if (_stateTimer < burstGap) return;
        _stateTimer = 0f;
        if (_shotsLeft-- > 0) Fire();
        else EndShooting();
    }

    private void EndShooting()
    {
        _fled = 0f;
        _fleeing = false;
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
        if (fireAside != 0f && Physics.Linecast(transform.position, firePoint, losBlockingLayers)) firePoint = SightPoint; // its hand is in a wall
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
