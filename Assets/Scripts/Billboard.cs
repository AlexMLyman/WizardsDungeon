using UnityEngine;
using Unity.Cinemachine;

public class Billboard : MonoBehaviour
{
    private Camera _mainCamera;

    [Tooltip("If true, the sprite stands straight up. If false, it tilts to look up/down at the camera.")]
    [SerializeField] private bool lockYAxis = true;

    [Header("Walk Waddle (optional)")]
    [Tooltip("Rocks side-to-side (Z tilt) on top of the camera-facing rotation while an EnemyBrain found on a parent reports it's moving. Lives here rather than in EnemySquashHop because both would otherwise write to rotation and fight over it - one owner avoids that. Driven by EnemyBrain's shared WalkPhase rather than its own timer, so it and the hop can't drift out of sync.")]
    [SerializeField] private float waddleAngle = 15f;

    /// <summary>How far the sprite has tipped over while facing the camera, in degrees.</summary>
    public float Roll { get; private set; }
    private float _lean, _rollTo, _leanTo, _settle;
    private float _tip, _tipAt = float.NegativeInfinity, _tipTime = 1f;

    private EnemyBrain _brain;
    private EnemyLook _look;

    /// <summary>How far it's leaning because of walking or its weapon, in degrees. Not while it's thrown or dead.</summary>
    public float Lean
    {
        get
        {
            if (_brain == null || !_brain.enabled) return 0f;
            float lean = _brain.Tip != 0f ? _brain.Tip : _brain.IsMoving ? _brain.Sway * waddleAngle : 0f;
            return _look != null ? _look.LimitLean(lean) : lean;
        }
    }

    void Start()
    {
        // Cache the camera so we aren't searching for it every frame
        _mainCamera = Camera.main;
        _brain = GetComponentInParent<EnemyBrain>();
        _look = GetComponentInParent<EnemyLook>();
    }

    // CinemachineBrain moves the actual camera in its own LateUpdate, which Unity runs after
    // every regular script's LateUpdate - so a plain LateUpdate here would always read last
    // frame's camera pose, producing a persistent one-frame lag/swim whenever the player moves
    // or looks around. CameraUpdatedEvent fires right after the brain finishes for the frame,
    // so this is guaranteed to see the final camera transform instead of racing it.
    void OnEnable()
    {
        CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
    }

    void OnDisable()
    {
        CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);
    }

    /// <summary>
    /// Knocks the sprite over, for bodies in the air. roll turns it sideways, and can be more than a full
    /// turn; lean tips its head away from the camera. Higher settle is a sharper jolt that stops sooner.
    /// </summary>
    public void Knock(float roll, float lean, float settle)
    {
        _rollTo = Roll + roll;
        _leanTo = lean;
        _settle = settle;
    }

    /// <summary>
    /// Tips it sideways by roll degrees and back over time, in real seconds so it shows even in a special's slow
    /// motion (CrimsonBloom's hits). A quick kick, then easing back.
    /// </summary>
    public void Tip(float roll, float time)
    {
        _tip = roll;
        _tipAt = Time.unscaledTime;
        _tipTime = Mathf.Max(time, 0.01f);
    }

    private void OnCameraUpdated(CinemachineBrain brain)
    {
        UpdateFacing();
    }

    private void UpdateFacing()
    {
        if (_mainCamera == null) return;

        Vector3 lookDirection;
        if (lockYAxis)
        {
            // 1. Get the camera's position, but lock the Y-axis to our current height
            Vector3 targetPosition = new Vector3(_mainCamera.transform.position.x, transform.position.y, _mainCamera.transform.position.z);

            // 2. Calculate the direction AWAY from the target position, so our Forward (+Z)
            // axis points away from the camera and the front (-Z) faces us.
            lookDirection = transform.position - targetPosition;
        }
        else
        {
            // Perfectly match the camera's forward angle
            lookDirection = _mainCamera.transform.forward;
        }

        if (lookDirection.sqrMagnitude < 0.0001f) return;

        Quaternion facingRotation = Quaternion.LookRotation(lookDirection);

        // The .enabled check matters on death: Enemy.Die() disables EnemyBrain but leaves
        // Billboard running (so corpses keep facing the camera). Without it, the waddle would
        // freeze at whatever tilt it had the instant the brain got disabled instead of going to
        // zero, since IsMoving/WalkPhase stop updating but keep their last value.
        // Fastest right after the hit, then easing off.
        float settled = 1f - Mathf.Exp(-_settle * Time.deltaTime);
        Roll = Mathf.Lerp(Roll, _rollTo, settled);
        _lean = Mathf.Lerp(_lean, _leanTo, settled);
        float waddleZ = Lean;

        float k = (Time.unscaledTime - _tipAt) / _tipTime;
        float tip = k < 1f ? _tip * Mathf.Min(1f, k * 8f) * (1f - k) * (1f - k) : 0f;

        transform.rotation = facingRotation * Quaternion.Euler(_lean, 0f, waddleZ + Roll + tip);
    }
}
