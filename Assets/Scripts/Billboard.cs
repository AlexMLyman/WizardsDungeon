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

    private EnemyBrain _brain;

    void Start()
    {
        // Cache the camera so we aren't searching for it every frame
        _mainCamera = Camera.main;
        _brain = GetComponentInParent<EnemyBrain>();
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
        float waddleZ = 0f;
        if (_brain != null && _brain.enabled && _brain.IsMoving)
        {
            waddleZ = Mathf.Sin(_brain.WalkPhase) * waddleAngle;
        }

        transform.rotation = facingRotation * Quaternion.Euler(0f, 0f, waddleZ);
    }
}
