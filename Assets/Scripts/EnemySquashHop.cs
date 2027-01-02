using UnityEngine;

// Lives on the visual child of an enemy (no Rigidbody on this object), so it's free to
// write straight to the local Transform - nothing else here competes for position/scale.
public class EnemySquashHop : MonoBehaviour
{
    [Header("Idle Squash & Stretch")]
    [SerializeField] private float squashStretchSpeed = 3f;
    [Tooltip("How much the sprite compresses vertically (and widens) at the bottom of the idle pulse.")]
    [SerializeField] private float squashAmount = 0.15f;
    [Tooltip("How much the sprite stretches vertically (and narrows) at the top of the idle pulse.")]
    [SerializeField] private float stretchAmount = 0.1f;

    [Header("Walk Hop")]
    [Tooltip("Looks for an EnemyBrain on a parent to know when to switch from idle to walking, and to read its shared walk-cycle phase so the hop stays locked to Billboard's waddle instead of running on its own timer.")]
    [SerializeField] private float walkHopHeight = 0.15f;
    [Tooltip("If enabled, the walk cycle also squashes/stretches in sync with the hop (squash on foot-plant, stretch at the peak) instead of just bouncing with a fixed scale.")]
    [SerializeField] private bool squashStretchWhileWalking = false;
    [Tooltip("How much the sprite compresses vertically (and widens) at the bottom of each hop. Only used if Squash Stretch While Walking is enabled.")]
    [SerializeField] private float walkSquashAmount = 0.08f;
    [Tooltip("How much the sprite stretches vertically (and narrows) at the top of each hop. Only used if Squash Stretch While Walking is enabled.")]
    [SerializeField] private float walkStretchAmount = 0.08f;
    [Tooltip("Squashes towards its feet instead of its middle. For anything that squashes a lot while standing on the floor.")]
    [SerializeField] private bool keepFeetDown = false;
    [Tooltip("For slimes that get about in bounces (EnemyBrain's Hop Height): how far it squashes flat on landing and stretches tall on take-off, as a share of its size.")]
    [SerializeField, Range(0f, 0.8f)] private float bounceSquash = 0f;

    [Header("Attack")]
    [Tooltip("How far the sprite squashes down, feet planted, while EnemyBrain winds up. Below 0 it stretches up.")]
    [SerializeField, Range(-0.6f, 0.6f)] private float windupSquash = 0.22f;
    [Tooltip("How far it squashes while it ducks first, if EnemyBrain has it ducking.")]
    [SerializeField, Range(0f, 0.6f)] private float duckSquash = 0.38f;
    [Tooltip("Side-to-side shake late in the windup, in meters.")]
    [SerializeField] private float windupShake = 0.05f;
    [Tooltip("How far it springs up when it fires, and how long that takes to settle. Below 0 it slams down.")]
    [SerializeField, Range(-0.6f, 0.6f)] private float fireStretch = 0.28f;
    [SerializeField] private float fireStretchTime = 0.25f;

    [Header("Transition")]
    [Tooltip("How quickly scale/position blend back to their base values when switching between idle and walking.")]
    [SerializeField] private float transitionSpeed = 10f;

    private EnemyBrain _brain;
    private EnemyLook _look;
    private Billboard _billboard;
    private Vector3 _baseScale;
    private Vector3 _basePosition;
    private float _idleTimer;
    private float _ducked, _duckedAt = float.NegativeInfinity;

    private const float JoltTime = 0.16f, JoltSize = 0.14f; // meters
    private float _joltedAt = float.NegativeInfinity;

    /// <summary>A quick hard shudder, for a hit that doesn't stop it.</summary>
    public void Jolt(float size = 1f) { _joltedAt = Time.time; _joltSize = size; }
    private float _joltSize = 1f;

    /// <summary>Pops it up off the ground by height (m) and back down over time, in real seconds so it shows even in a special's slow motion (CrimsonBloom's hits).</summary>
    public void Pop(float height, float time) { _popHeight = height; _poppedAt = Time.unscaledTime; _popTime = Mathf.Max(time, 0.01f); }
    private float _popHeight, _poppedAt = float.NegativeInfinity, _popTime = 1f;

    // The rest pose is read once. Reading it again on every enable would keep a half-squashed pose
    // for good if a hit interrupted the windup.
    private void Awake()
    {
        _brain = GetComponentInParent<EnemyBrain>();
        _look = GetComponentInParent<EnemyLook>();
        _billboard = GetComponent<Billboard>();
        _baseScale = transform.localScale;
        _basePosition = transform.localPosition;
    }

    private void OnEnable() => _idleTimer = Random.value * Mathf.PI * 2f; // so a group doesn't breathe together

    private void OnDisable()
    {
        _ducked = 0f;
        transform.localScale = _baseScale;
        transform.localPosition = _basePosition;
    }

    private void Update()
    {
        Pose();
        float jolt = 1f - (Time.time - _joltedAt) / JoltTime;
        if (jolt > 0f) transform.localPosition += transform.localRotation * Vector3.right * ((int)(Time.time * 30f) % 2 == 0 ? JoltSize : -JoltSize) * (jolt * _joltSize) / transform.parent.lossyScale.x;
        float pop = (Time.unscaledTime - _poppedAt) / _popTime;
        if (pop < 1f) transform.localPosition += Vector3.up * (_popHeight * Mathf.Sin(pop * Mathf.PI) / transform.parent.lossyScale.y);
        if (_brain == null || _brain.Air <= 0f) return;
        // A leap is on top of everything else, and comes down exactly when the brain says so.
        bool fromPose = (_look != null && _look.LeansFromFeet) || _brain.Hops; // keeps the squash's lift
        transform.localPosition = new Vector3(transform.localPosition.x, (fromPose ? transform.localPosition.y : _basePosition.y) + _brain.Air / transform.parent.lossyScale.y, transform.localPosition.z);
    }

    // Billboard turns it around its pivot, which is well above its feet. This moves it so that it leans from its feet
    // instead, and up if any of it would go into the floor. Late, so that it's the same lean Billboard is about to use.
    private void LateUpdate()
    {
        if (_look == null || !_look.LeansFromFeet || _billboard == null) return;
        float lean = _billboard.Lean, angle = lean * Mathf.Deg2Rad, high = transform.localScale.y * 0.5f;
        if (lean == 0f) return;
        Vector3 right = Quaternion.Euler(0f, transform.localEulerAngles.y, 0f) * Vector3.right;
        transform.localPosition += right * (-high * Mathf.Sin(angle)) + Vector3.up * (high * (Mathf.Cos(angle) - 1f) + _look.Dip(lean, transform.localScale));
    }

    // How far a squash around its middle would lift its feet.
    private Vector3 Feet(float scaleY) => keepFeetDown ? Vector3.up * (_baseScale.y * (scaleY - 1f) * 0.5f) : Vector3.zero;

    private void Pose()
    {
        // The .enabled check matters once the brain can be disabled while IsMoving was still
        // true (e.g. Windup stopping mid-stride, or Enemy.Die()/KnockbackRoutine()) - without
        // it this freezes mid-hop at whatever WalkPhase it last had instead of settling back to
        // idle, since IsMoving/WalkPhase stop updating but keep their last value. Mirrors the
        // identical guard Billboard.UpdateFacing() already has on the same read.
        bool isWalking = _brain != null && _brain.enabled && _brain.IsMoving;

        if (UpdateAttackPose()) return;

        if (_brain != null && _brain.Bouncing && bounceSquash > 0f)
        {
            // Keeps its volume, roughly: as tall as it stretches, it gets that much thinner. Update lifts it by the brain's Air.
            float stretch = _brain.HopStretch * bounceSquash;
            float scaleY = 1f + stretch, scaleXZ = 1f / Mathf.Sqrt(Mathf.Max(0.2f, scaleY));
            transform.localScale = new Vector3(_baseScale.x * scaleXZ, _baseScale.y * scaleY, _baseScale.z * scaleXZ);
            transform.localPosition = _basePosition + Vector3.up * (_baseScale.y * (scaleY - 1f) * 0.5f);
            return;
        }

        if (isWalking)
        {
            // Cos(phase) hits zero at exactly the phases where Billboard's Sin(phase)
            // waddle is at its extremes (the corners of the arc) - so the hop bottoms
            // out precisely on a foot plant, by construction rather than by tuning two
            // separate timers to line up.
            float hopPhase = Mathf.Abs(Mathf.Cos(_brain.WalkPhase));
            float hop = hopPhase * walkHopHeight;
            transform.localPosition = _basePosition + Vector3.up * hop;

            if (squashStretchWhileWalking)
            {
                // Reuses hopPhase (0 at foot-plant, 1 at the peak) as the squash/stretch driver
                // too, instead of a separate timer - guarantees it stays locked to the hop by
                // construction, the same reasoning as the Cos/Sin relationship above.
                float scaleY = Mathf.Lerp(1f - walkSquashAmount, 1f + walkStretchAmount, hopPhase);
                float scaleXZ = Mathf.Lerp(1f + walkSquashAmount, 1f - walkStretchAmount, hopPhase);
                transform.localScale = new Vector3(_baseScale.x * scaleXZ, _baseScale.y * scaleY, _baseScale.z * scaleXZ);
                transform.localPosition += Feet(scaleY);
            }
            else
            {
                transform.localScale = Vector3.Lerp(transform.localScale, _baseScale, Time.deltaTime * transitionSpeed);
            }
        }
        else
        {
            bool panting = _brain != null && _brain.IsRecovering;
            _idleTimer += Time.deltaTime * squashStretchSpeed * (panting ? 4f : 1f);

            // Smooth 0..1..0, no kink - a gentle breathing pulse, not a bounce.
            float phase = (Mathf.Sin(_idleTimer) + 1f) * 0.5f;
            float scaleY = Mathf.Lerp(1f - squashAmount, 1f + stretchAmount, phase);
            float scaleXZ = Mathf.Lerp(1f + squashAmount, 1f - stretchAmount, phase);
            transform.localScale = new Vector3(_baseScale.x * scaleXZ, _baseScale.y * scaleY, _baseScale.z * scaleXZ);

            transform.localPosition = keepFeetDown ? _basePosition + Feet(scaleY)
                : Vector3.Lerp(transform.localPosition, _basePosition, Time.deltaTime * transitionSpeed);
        }
    }

    // Squashes down while charging, then springs up as the shot leaves. Returns false when neither
    // is happening.
    private bool UpdateAttackPose()
    {
        if (_brain == null || !_brain.enabled) return false;

        float windup = _brain.WindupProgress;
        float fired = _brain.TimeSinceFired / fireStretchTime;
        if (windup <= 0f && fired >= 1f && !_brain.IsRaised) return false;

        float stretch, shake = 0f;
        if (_brain.IsRaised) stretch = -windupSquash;
        else if (windup > 0f)
        {
            float rear = _brain.RearProgress;
            if (_brain.IsDucking)
            {
                _duckedAt = Time.time;
                _ducked = Mathf.MoveTowards(_ducked, -duckSquash, Time.deltaTime * duckSquash / 0.08f);
                stretch = _ducked;
            }
            else
            {
                stretch = -windupSquash * Mathf.Sqrt(rear);
                // Springs up out of the duck, a little too far, then settles.
                float up = (Time.time - _duckedAt) / 0.16f;
                if (up < 1f) stretch = Mathf.LerpUnclamped(_ducked, -windupSquash, 1f + 1.9f * Mathf.Pow(up - 1f, 3f) + 0.9f * Mathf.Pow(up - 1f, 2f));
                else if (_ducked < 0f) stretch = -windupSquash;
            }
            if (rear > 0.5f) shake = (int)(Time.time * 30f) % 2 == 0 ? windupShake : -windupShake;
        }
        else
        {
            _ducked = 0f;
            stretch = fireStretch * (1f - fired) * Mathf.Cos(fired * Mathf.PI * 1.5f);
        }

        transform.localScale = new Vector3(_baseScale.x * (1f - stretch * 0.7f), _baseScale.y * (1f + stretch), _baseScale.z);
        // The sprite is one unit tall around its center, so this keeps its feet on the floor.
        Vector3 feet = Vector3.up * (_baseScale.y * stretch * 0.5f);
        Vector3 side = transform.localRotation * Vector3.right * (shake / transform.parent.lossyScale.x);
        transform.localPosition = _basePosition + feet + side;
        return true;
    }
}
