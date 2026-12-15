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

    [Header("Attack")]
    [Tooltip("How far the sprite squashes down, feet planted, while EnemyBrain winds up.")]
    [SerializeField, Range(0f, 0.6f)] private float windupSquash = 0.22f;
    [Tooltip("Side-to-side shake late in the windup, in meters.")]
    [SerializeField] private float windupShake = 0.05f;
    [Tooltip("How far it springs up when it fires, and how long that takes to settle.")]
    [SerializeField, Range(0f, 0.6f)] private float fireStretch = 0.28f;
    [SerializeField] private float fireStretchTime = 0.25f;

    [Header("Transition")]
    [Tooltip("How quickly scale/position blend back to their base values when switching between idle and walking.")]
    [SerializeField] private float transitionSpeed = 10f;

    private EnemyBrain _brain;
    private Vector3 _baseScale;
    private Vector3 _basePosition;
    private float _idleTimer;

    // The rest pose is read once. Reading it again on every enable would keep a half-squashed pose
    // for good if a hit interrupted the windup.
    private void Awake()
    {
        _brain = GetComponentInParent<EnemyBrain>();
        _baseScale = transform.localScale;
        _basePosition = transform.localPosition;
    }

    private void OnEnable() => _idleTimer = 0f;

    private void OnDisable()
    {
        transform.localScale = _baseScale;
        transform.localPosition = _basePosition;
    }

    private void Update()
    {
        // The .enabled check matters once the brain can be disabled while IsMoving was still
        // true (e.g. Windup stopping mid-stride, or Enemy.Die()/KnockbackRoutine()) - without
        // it this freezes mid-hop at whatever WalkPhase it last had instead of settling back to
        // idle, since IsMoving/WalkPhase stop updating but keep their last value. Mirrors the
        // identical guard Billboard.UpdateFacing() already has on the same read.
        bool isWalking = _brain != null && _brain.enabled && _brain.IsMoving;

        if (UpdateAttackPose()) return;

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
            }
            else
            {
                transform.localScale = Vector3.Lerp(transform.localScale, _baseScale, Time.deltaTime * transitionSpeed);
            }
        }
        else
        {
            _idleTimer += Time.deltaTime * squashStretchSpeed;

            // Smooth 0..1..0, no kink - a gentle breathing pulse, not a bounce.
            float phase = (Mathf.Sin(_idleTimer) + 1f) * 0.5f;
            float scaleY = Mathf.Lerp(1f - squashAmount, 1f + stretchAmount, phase);
            float scaleXZ = Mathf.Lerp(1f + squashAmount, 1f - stretchAmount, phase);
            transform.localScale = new Vector3(_baseScale.x * scaleXZ, _baseScale.y * scaleY, _baseScale.z * scaleXZ);

            transform.localPosition = Vector3.Lerp(transform.localPosition, _basePosition, Time.deltaTime * transitionSpeed);
        }
    }

    // Squashes down while charging, then springs up as the shot leaves. Returns false when neither
    // is happening.
    private bool UpdateAttackPose()
    {
        if (_brain == null || !_brain.enabled) return false;

        float windup = _brain.WindupProgress;
        float fired = _brain.TimeSinceFired / fireStretchTime;
        if (windup <= 0f && fired >= 1f) return false;

        float stretch, shake = 0f;
        if (windup > 0f)
        {
            stretch = -windupSquash * Mathf.Sqrt(windup);
            if (windup > 0.5f) shake = (int)(Time.time * 30f) % 2 == 0 ? windupShake : -windupShake;
        }
        else
        {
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
