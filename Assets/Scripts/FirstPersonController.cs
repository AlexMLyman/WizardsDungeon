using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInput))]
public class FirstPersonController : MonoBehaviour
{
    #region References
    [Header("References")]
    [Tooltip("The CinemachineCameraTarget is the transform the Camera follows (drag here).")]
    [SerializeField]
    private Transform CinemachineCameraTarget;
    [SerializeField]
    private PlayerStats playerStats;
    [Tooltip("Cinemachine Camera for FOV/zoom control.")]
    [SerializeField]
    private CinemachineCamera cinemachineCamera;
    [Tooltip("The overlay camera used to render the weapon.")]
    [SerializeField] 
    private Camera weaponCamera; 

    #endregion

    #region Player Movement Settings
    [Header("Player")]
    public float MoveSpeed = 4.0f;
    public float SprintSpeed = 6.0f;
    public float RotationSpeed = 50.0f;
    public float SpeedChangeRate = 50.0f;
    [Tooltip("Grip on ice, in m/s of speed gained or lost each second (Alex, 2026-12-29). Steady, like friction, instead of the floor's quick ease: from a sprint you slide about speed²/(2×grip) metres, you turn wide, and a dash carries far.")]
    public float iceGrip = 3f;
    public bool invertLookY = false;
    public float height = 3f;
    public float extraHeight = 1f;

    [Space(10)]
    public float JumpHeight = 1.2f;
    public float Gravity = -15.0f;
    [Tooltip("Gravity multiplier while actively rising with jump held. >1 makes the launch feel explosive (fast off the ground, rapidly losing steam) instead of a constant drift upward. Note: raising this makes the actual peak height fall short of JumpHeight, since the launch velocity below is still computed from the un-multiplied Gravity - bump JumpHeight up too if you want to keep the same max height.")]
    public float riseGravityMultiplier = 1.0f;
    public float fallGravityMultiplier = 2.0f; // Gravity multiplier on descent/cut jump
    public float jumpCutMultiplier = 2.0f;     // Multiplier when cutting the jump

    [Header("Gentle Fall")]
    [Tooltip("A short period after walking off a ledge where gravity is reduced.")]
    public float gentleFallTime = 0.2f; // 200ms of gentle fall
    [Tooltip("The gravity multiplier to use during the gentle fall period. 1.0 is normal gravity.")]
    public float gentleFallMultiplier = 1.0f;
    public float coyoteTime = 0.15f;           
    private float lastGroundedTime = -99f; // reset by anything that throws the player up, so it only counts after stepping off

    [Space(10)]
    public float JumpTimeout = 0.1f;
    public float FallTimeout = 0.15f;
    private float _jumpTimeoutDelta;
    private float _fallTimeoutDelta;

    [Header("Player Grounded")]
    public bool Grounded = true;
    public float GroundedOffset = -0.14f;
    public float GroundedRadius = 0.5f;
    public LayerMask GroundLayers;
    public bool HeadRoom = true;


    [Header("Cinemachine")]
    public float TopClamp = 90.0f;
    public float BottomClamp = -90.0f;

    
    // Private fields to store the camera's original settings
    private CinemachineThirdPersonFollow _thirdPersonFollow;
    private float _defaultCameraYDamping;


    [Header("Cinemachine Zoom")]
    [Tooltip("Aim zoom on right mouse / left trigger. Off (Alex, 2026-12-30): the game is about running around and shooting, not careful long shots, and many boomer shooters don't have it.")]
    public bool aimZoom = false;
    public float baseFOV = 85f;
    public float weaponFOV = 85f;
    [Tooltip("The amount to add to the base FOV when zoomed. Should be negative.")]
    public float zoomFOVAdditive = -30f; 
    public float zoomSpeed = 20f; 

    [Header("Movement FOV")]
    public float sprintFOVAdd = 8f;
    public float sprintFOVRiseTime = 0.12f;
    public float sprintFOVFallTime = 0.18f;

    public float dashFOVAdd = 12f;
    public float dashFOVRiseTime = 0.06f; 
    public float dashFOVDuration = 0.18f;
    public float dashFOVFallTime = 0.18f;
    public float externalFOVAdd = 0f;

    // Private FOV state
    private float _sprintFOVCurrent = 0f;
    private float _dashFOVCurrent = 0f;
    private float _dashFOVTimer = 0f;
    private float _dashFOVTarget = 0f;      // current target amplitude for dash channel
    private float _finalFOV = 50f;     // cache final FOV applied each frame
    private float _zoomFOVCurrent;

   
    private Vector3 lastPosition;
    private bool wasGrounded;
    private CinemachineBasicMultiChannelPerlin _noiseController;

    [Header("Dash")]
    public float dashDistance = 10f;           // meters per dash
    public float dashDuration = 0.22f;         // seconds the burst lasts
    public float dashCooldown = 0.5f;          // seconds between dashes
    public float dashFrictionMultiplier = 0.05f; // lower = slipperier during dash
    public float dashIFrameTime = 0.08f;       // optional: early frames invuln window
    public bool allowAirDash = true;
    public int maxAirDashes = 1;               // 1 per airtime
    public float dashInputLeniency = 0.2f;     // seconds to buffer a dash press
    public float dashSteerLock = 0.12f;        // seconds where input doesn't steer

    [Tooltip("Streaks that fly past the camera opposite to the dash (see DashStreakVisual).")]
    [SerializeField] private DashStreakVisual dashStreakVisual;
    [Tooltip("How long the streaks last. A little longer than the dash lets them trail off.")]
    [SerializeField] private float dashStreakDuration = 0.25f;

    private bool _dashRequested;
    private float _dashRequestTimer = 0f;
    private bool _isDashing = false;
    private float _dashTimer = 0f;
    private float _dashCooldownTimer = 0f;
    private int _airDashesUsed = 0;
    private Vector3 _dashDirection = Vector3.zero;
    private Vector3 _shove; // speed added by a heavy hit, on top of walking
    private const float ShoveFade = 6f;
    private Vector3 _shoved; // how much of the last step was the shove
    private Vector3 _preDashHorizontalVel = Vector3.zero; // for blending back after dash
    private float _dashIFrameTimer = 0f;
    private float _dashSteerLockTimer = 0f;

    // Read by PlayerStats.TakeDamage to grant a brief global damage immunity during the early
    // part of a dash - _dashIFrameTimer was already being set/ticked down here regardless, this
    // just gives something outside this class a way to actually read it.
    public bool IsDashInvulnerable => _dashIFrameTimer > 0f;

    // Fired once per dash start with the world-space horizontal dash direction - lets things
    // like WeaponDashKick react without FirstPersonController needing to know they exist.
    public event System.Action<Vector3> DashStarted;


    [Header("Mantle")]
    [Tooltip("Pulls the player up onto a ledge just out of jumping reach, while in the air and moving towards it.")]
    [SerializeField] private bool allowMantle = true;
    [Tooltip("How far above the player's feet a ledge can be and still be grabbed.")]
    [SerializeField] private float mantleReach = 1.5f;
    [Tooltip("Seconds to climb a ledge at full reach. Lower ones are quicker.")]
    [SerializeField] private float mantleDuration = 0.3f;
    [Tooltip("Degrees the camera dips while climbing.")]
    [SerializeField] private float mantleDip = 5f;

    private bool _isMantling;
    private bool _isBouncing; // thrown up by lava
    private float _mantleTimer, _mantleTime;
    private Vector3 _mantleFrom, _mantleTo;

    [Header("Frozen")]
    [Tooltip("Seconds the player can't move at all. After that they can, but slowly and without dashing.")]
    [SerializeField] private float frozenTime = 0.4f;
    [Tooltip("Seconds at the end in which the speed comes back.")]
    [SerializeField] private float thawTime = 0.6f;
    [Tooltip("Share of the normal speed while slowed.")]
    [Range(0f, 1f)] public float SlowedSpeed = 0.35f;
    [Tooltip("Share of the normal jump height while slowed.")]
    [SerializeField, Range(0f, 1f)] private float slowedJump = 0.5f;
    [Tooltip("SpeedChangeRate while slowed. Lower takes longer to get going and to stop.")]
    [SerializeField] private float slowedGrip = 4f;
    [Tooltip("Seconds after thawing before it can happen again.")]
    [SerializeField] private float freezeImmunity = 2f;
    [SerializeField, Range(0f, 1f)] private float freezeShake = 0.6f;

    private float _stuckUntil = -99f, _slowedUntil = -99f;
    private bool IsStuck => Time.time < _stuckUntil;
    private bool IsFrozen => Time.time < _slowedUntil;

    /// <summary>1 while slowed by ice, going down to 0 as it thaws.</summary>
    public float Heaviness => Mathf.Clamp01((_slowedUntil - Time.time) / Mathf.Max(thawTime, 0.01f));
    /// <summary>Right after being frozen, when the player can't move.</summary>
    public bool IsFrozenSolid => IsStuck;

    [Header("Dash Gravity Control")]
    public bool suspendGravityDuringAirDash = true;  // disable gravity while dashing in air
    public bool clampUpwardVelocityOnAirDashStart = true; // optional: prevent gaining height on start
    public float maxUpwardVelOnAirDashStart = 0.0f; // e.g., 0 = no extra climb during air dash


    [Header("Quick Turn")]
    [Tooltip("Degrees added to the look target on a spin press - a quick 180 by default. Reuses the same yaw-chasing SmoothDamp as normal mouse look (lookSmoothTime), so it resolves fast without a separate animation system.")]
    public float spinTurnAngle = 180f;


    [Header("Look Sensitivity")]
    public bool scaleSensitivityWithFOV = true;
    public float sensitivityFOVReference = 90f; // “base” perceived FOV for neutral feel
    public float MouseSensitivity = 1.5f;
    public float GamepadSensitivity = 10f;
    [Tooltip("How long look rotation takes to catch up to its target angle. A mouse only reports a new position whenever its hardware polls (often 125-1000Hz), which can be far less often than the render framerate - snapping straight to the raw target on only the frames a sample arrives reads as a visible stepwise 'grid'. Chasing it with a short SmoothDamp instead fills the in-between frames with motion. Keep this small: it trades a couple of milliseconds of lag for removing the steps, not a deliberately floaty feel.")]
    public float lookSmoothTime = 0.03f;

    #endregion


    #region Attack Settings
    [Header("Push Spell")]
    [Tooltip("Which layers the weapons can hit, besides the environment. The push spell is set up on Assets/Resources/PushWave.prefab.")]
    [SerializeField] private LayerMask attackableLayers;
    [Tooltip("How much the view jolts back as the push goes off. 1 is as much as a heavy hit.")]
    [SerializeField] private float pushRecoil = 1.2f;
    [Tooltip("How much the screen shakes as the push goes off.")]
    [SerializeField, Range(0f, 1f)] private float pushShake = 0.9f;
    [Tooltip("How much the screen shakes when the player takes a heavy hit. Lighter hits shake it less.")]
    [SerializeField, Range(0f, 1f)] private float hurtShake = 0.6f;

    private bool _attackInput; // Cache attack input
    #endregion
    private HashSet<Collider> _enemiesHitDuringDash = new HashSet<Collider>();
    
    #region Weapon Handling
    [Header("Weapon Handling")]
    [SerializeField] private List<Weapon> weapons;
    private int _currentWeaponIndex = 0;
    public IReadOnlyList<Weapon> Weapons => weapons;
    public int CurrentWeaponIndex => _currentWeaponIndex;
    private Weapon _currentWeapon;
    private bool _switchWeaponLeftInput;
    private bool _switchWeaponRightInput;
    private bool _lastAttackInput = false;
    private bool _isSwitchingWeapon = false;
    #endregion

    

    [Header("Bulldozer Physics")]
    [Tooltip("How effortlessly you push enemies out of the way by walking into them.")]
    public float walkPushPower = 4f;
    
    // (Keep your existing dashPlow variables here if you want the dash to still hit hard!)
    public float dashPlowForce = 25f;
    public float dashPlowUpwardForce = 8f;
    public float dashPlowDamage = 0f;
    [Tooltip("Metres ahead that a dash breaks barrels. Any later and they break behind the camera, unseen.")]
    [SerializeField] private float dashSmashReach = 3f;
    [Tooltip("How far past the end of the dash the pieces and loot are thrown, in metres.")]
    [SerializeField] private float dashSmashThrow = 2.5f;
    [Tooltip("Real seconds the game almost stops for on the first barrel of a dash. 0 turns it off.")]
    [SerializeField] private float dashSmashPause = 0.06f;
    private bool _smashedThisDash;


    [Header("Strafe Tilt")]
    [Tooltip("How many degrees the camera tilts when strafing left or right.")]
    [SerializeField] private float strafeTiltAmount = 2.5f;
    [Tooltip("How quickly the camera smoothly leans into the tilt.")]
    [SerializeField] private float strafeTiltSpeed = 10f;

    [Header("Dash Lean")]
    [Tooltip("How many extra degrees the camera leans into a sideways dash. Forward and back dashes don't lean.")]
    [SerializeField] private float dashLeanAmount = 6f;
    [Tooltip("Seconds to lean in, roughly.")]
    [SerializeField] private float dashLeanInTime = 0.04f;
    [Tooltip("Seconds to straighten up after the dash, roughly.")]
    [SerializeField] private float dashLeanOutTime = 0.12f;
    

    #region Weapon Holder
    [Header("Weapon Holder")]
    [Tooltip("How much the weapon camera's FOV changes in relation to the main camera's FOV.")]
    [Range(0f, 1f)]
    [SerializeField] private float weaponFOVSyncRatio = 0.5f;
    #endregion
    // Private state for the tilt
    private float _currentStrafeTilt = 0f;
    [Tooltip("How many degrees being hurt knocks the camera, at most.")]
    [SerializeField] private float hurtKnock = 4f;
    [Tooltip("Seconds for the camera to settle again, roughly.")]
    [SerializeField] private float hurtKnockTime = 0.1f;
    private Vector2 _hurtKnock; // pitch and roll
    private Vector3 _cameraRestPosition;
    private float _dashLeanTarget = 0f; // set when a dash starts
    private float _dashLean = 0f;
    private float _dashMovement = 1f; // share of the dash really happening; 0 when blocked by a wall


    [Tooltip("Which layers are considered environment for the purposes of showing hit effects.")]
    [SerializeField] private LayerMask environmentLayers; 

    #region Private fields / cached inputs

    // Cached inputs read in Update and consumed in FixedUpdate
    private Vector2 _moveInput;
    private Vector2 _lookInput;
    private bool _jumpInput;
    private bool _sprintInput;
    private bool _zoomInput;
    private bool _dashInput;
    private bool _pushbackInput;
    private bool _spinInput;

    // Jump buffering variables
    private bool lastJumpInput = false;
    private bool jumpQueued = false;
    private const float jumpBufferTime = 0.15f;
    private float jumpBufferCounter = 0f;

    private bool _lastDashInput = false; 

    private float _cinemachineTargetPitch;
    private float _targetYaw;
    private float _smoothedPitch;
    private float _yawSmoothVelocity;
    private float _pitchSmoothVelocity;
    private float _speed;
    private float _verticalVelocity;
    private float _lastFrameVerticalVelocity = 0f;
    private bool _isLockedInLaunch = false;
    private float _launchLockTimer = 0f;
    private Vector3 _launchHorizontalVel;


    private CharacterController _controller;
    private Inputs _input;
    private PlayerInput _playerInput;
    private GameObject _mainCamera;

    private const float _threshold = 0.001f; // Minimum input threshold for movement

    private LayerMask _hittableMask;
    private ChromaticAberration chromaticAberration;
    private Vignette vignette;

    #endregion

    #region UnityCallbacks

    private void Awake(){

        lastPosition = transform.position;
        _controller = GetComponent<CharacterController>();
        _input = GetComponent<Inputs>();
        _playerInput = GetComponent<PlayerInput>();
        _mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
        _targetYaw = transform.eulerAngles.y;

        if (cinemachineCamera != null)
        {
            // Get the ThirdPersonFollow component instead.
            _thirdPersonFollow = cinemachineCamera.GetComponent<CinemachineThirdPersonFollow>();

            if (_thirdPersonFollow != null)
            {
                // ThirdPersonFollow has a simple float property for YDamping.
                _defaultCameraYDamping = _thirdPersonFollow.Damping.y;
            }
            else
            {
                // Updated the warning to be accurate for your setup.
                Debug.LogWarning("Could not find a 'ThirdPersonFollow' component on the assigned CinemachineCamera. .");
            }
        }

        // Initialize timers
        _jumpTimeoutDelta = JumpTimeout;
        _fallTimeoutDelta = FallTimeout;

        wasGrounded = Grounded;
        Cursor.visible = false;
        if (cinemachineCamera != null){
            _noiseController = cinemachineCamera.GetComponent<CinemachineBasicMultiChannelPerlin>();
        }

        _hittableMask = attackableLayers | environmentLayers;
        if (CinemachineCameraTarget != null) _cameraRestPosition = CinemachineCameraTarget.localPosition;

        InitializeWeapons();
    }


    private void Update(){
        if (PauseManager.IsPaused){
            return;
        }

        TickPoison();

        // 1. Cache all inputs from the Inputs component once per frame
        _moveInput = _input.move;
        _jumpInput = _input.jump;
        _sprintInput = _input.sprint;
        _zoomInput = aimZoom && _input.zoom;
        _dashInput = _input.dash;
        _attackInput = _input.attack;
        _pushbackInput = _input.kick;
        _spinInput = _input.spin;
        _switchWeaponLeftInput = _input.switchWeaponLeft;
        _switchWeaponRightInput = _input.switchWeaponRight; 
        _lookInput = _input.look;


        if (_dashInput && !_lastDashInput){
            _dashRequested = true;
            _dashRequestTimer = dashInputLeniency;
        }
        // If a dash has been requested, count down its buffer time.
        // If the timer runs out before the dash is consumed, cancel the request.
        if (_dashRequested){
            if (_dashRequestTimer > 0f){
                _dashRequestTimer -= Time.deltaTime;
            }
            else{
                _dashRequested = false;
            }
        }
        // Store the current dash input state for the next frame's comparison
        _lastDashInput = _dashInput;
        // Jump buffer logic: queue jump when button just pressed
        jumpQueued = _jumpInput && !lastJumpInput;
        lastJumpInput = _jumpInput;

        if (jumpQueued){
            jumpBufferCounter = jumpBufferTime;
        }
        else{
            jumpBufferCounter -= Time.deltaTime;
        }
        // Handle non-physics visual effects like zoom camera adjustments
        UpdateMovementFOV();
        HandleFOV();

        // Before CameraRotation() so this frame's yaw chase already includes the flip.
        HandleSpin();

        // Look rotation runs here (render rate), not FixedUpdate (physics tick rate) - the
        // physics tick runs far less often than frames render, so applying it there made the
        // camera's orientation only change a few dozen times a second no matter how high the
        // framerate was, which reads as a smooth blur at high mouse speed but a visible
        // stepwise stutter at slow, deliberate look speed.
        CameraRotation();
    }

private void FixedUpdate()
{
    // First, determine if we are grounded in this frame.
    GroundedCheck();

    // Immediately check if we JUST landed.
    if (!wasGrounded && Grounded ){
        _airDashesUsed = 0;
    }
    if (Grounded && _verticalVelocity <= 0f) lastGroundedTime = Time.time;

    if (_isLockedInLaunch){
        _launchLockTimer -= Time.fixedDeltaTime;
        if (_launchLockTimer <= 0f){
            _isLockedInLaunch = false;
        }
    }


    HandleNormalMovement();


    // At the very end of the frame, update wasGrounded for the next frame's comparison.
    wasGrounded = Grounded;
    // AND CACHE THE CURRENT VERTICAL VELOCITY FOR THE NEXT FRAME'S CHECK
    _lastFrameVerticalVelocity = _verticalVelocity;
}

    // New method to group our standard movement logic
    private void HandleNormalMovement()
    {
        if (_isMantling || TryStartMantle()){
            TickMantle();
        }
        else{
            HasHeadroom();
            TryConsumeDashRequest();
            JumpAndGravity();
            Move();
        }
        HandlePushback();
        HandleWeaponSwitching();
        HandleShooting();
    }


    private void LateUpdate(){

    }

    #endregion



    #region Movement and Input Handling

    private void TryConsumeDashRequest(){
        // Cooldowns
        if (_dashCooldownTimer > 0f) _dashCooldownTimer -= Time.fixedDeltaTime;
        if (_dashIFrameTimer > 0f) _dashIFrameTimer -= Time.fixedDeltaTime;
        if (_dashSteerLockTimer > 0f) _dashSteerLockTimer -= Time.fixedDeltaTime;

        if (IsFrozen) _dashRequested = false;
        if (_isDashing) return; // already dashing
        if (!_dashRequested || _dashRequestTimer <= 0f) return;
        if (_dashCooldownTimer > 0f) return;

        // Check air dash allowance
        if (!Grounded){
            if (!allowAirDash) return;
            if (_airDashesUsed >= maxAirDashes) return;
        }
        if (_isLockedInLaunch) return; 


        // Determine dash direction from input; if no move input, dash forward
        Vector2 move = _moveInput;
        Vector3 dir;
        if (move.sqrMagnitude > 0.0001f){
            dir = (transform.right * move.x + transform.forward * move.y).normalized;
        }else{
            dir = transform.forward;
        }

        // Horizontal-only dash; optional slight vertical assist
        Vector3 horizDir = new Vector3(dir.x, 0f, dir.z).normalized;
        _dashDirection = horizDir;

        // Begin dash
        _isDashing = true;
        _dashTimer = dashDuration;
        _enemiesHitDuringDash.Clear();
        _smashedThisDash = false;
        _dashCooldownTimer = dashCooldown;
        _dashSteerLockTimer = dashSteerLock;
        _dashIFrameTimer = dashIFrameTime;
        _preDashHorizontalVel = new Vector3(_controller.velocity.x, 0f, _controller.velocity.z);

        if (!Grounded){
            _airDashesUsed++;

            // If gravity is suspended, cancel all vertical momentum for a clean horizontal dash.
            if (suspendGravityDuringAirDash){
                _verticalVelocity = 0f;
            }

            // Also respect your existing setting to prevent gaining height during a dash.
            if (clampUpwardVelocityOnAirDashStart && _verticalVelocity > maxUpwardVelOnAirDashStart){
                _verticalVelocity = maxUpwardVelOnAirDashStart;
            }
        }

        // Consume request
        _dashRequested = false;
        _dashRequestTimer = 0f;

        // Optional: instant FOV spike or impulse hook (Cinemachine)
        DashStartImpulse();
    }

    /// <summary>Knocks the player back this far. They can still walk, shoot and dash out of it.</summary>
    public void Shove(Vector3 distance){
        if (IsDashInvulnerable) return;
        distance.y = 0f;
        _shove = distance * ShoveFade;
    }

    /// <summary>A shove that also throws the player up a little, at this speed (m/s).</summary>
    public void Shove(Vector3 distance, float lift){
        if (IsDashInvulnerable) return;
        Shove(distance);
        _verticalVelocity = Mathf.Max(_verticalVelocity, lift);
    }

    private void DashStartImpulse(){
        _dashFOVTarget = dashFOVAdd;   // aim for full amplitude
        _dashFOVTimer = dashFOVDuration;
        _dashMovement = 1f;
        _dashLeanTarget = -Vector3.Dot(_dashDirection, transform.right) * dashLeanAmount;
        DashStarted?.Invoke(_dashDirection);

        if (dashStreakVisual != null){
            dashStreakVisual.Play(_dashDirection, dashStreakDuration);
        }
    }



private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.moveDirection.y < -0.5f && hit.collider.TryGetComponent(out Ice _)) _onIceUntil = Time.time + 0.15f;

        if (hit.collider.TryGetComponent(out Lava lava)){
            if (lava.settings.kind == LavaSettings.Kind.Poison) WadePoison(lava);
            else TouchLava(lava);
            return;
        }

        if (_isDashing && hit.moveDirection.y > -0.3f && hit.collider.GetComponentInParent<Breakable>() is Breakable { enabled: true } breakable){
            Smash(breakable, 0f);
            return;
        }

        Rigidbody body = hit.collider.attachedRigidbody;

        if (body == null || body.isKinematic) return;
        if (hit.moveDirection.y < -0.3f) return;

        // --- 1. THE DASHING EXPLOSION ---
        if (_isDashing)
        {
            // Have we already hit this exact enemy during this dash? If so, ignore!
            if (_enemiesHitDuringDash.Contains(hit.collider)) return;
            
            // Add them to the list so we don't hit them again next frame
            _enemiesHitDuringDash.Add(hit.collider);

            Vector3 pushDirection = hit.point - transform.position;
            pushDirection.y = 0; 
            pushDirection.Normalize();

            float rightDot = Vector3.Dot(pushDirection, transform.right);
            Vector3 sideDeflection = rightDot > 0 ? transform.right : -transform.right;
            pushDirection = (pushDirection + sideDeflection * 0.5f).normalized;

            Vector3 finalForce = (pushDirection * dashPlowForce) + (Vector3.up * dashPlowUpwardForce);
            
            body.linearVelocity = Vector3.zero; 
            body.AddForce(finalForce, ForceMode.VelocityChange);

            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable != null)
            {
                damageable.TakeDamage(dashPlowDamage, hit.point, pushDirection, 0f);
            }
            return; 
        }

        // --- 2. THE WALKING BULLDOZER ---
        Vector3 pushDir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);
        
        // Find out how fast the enemy is ALREADY moving in the direction we are pushing them
        float currentSpeedInPushDir = Vector3.Dot(body.linearVelocity, pushDir);

        // Only add force if they are moving slower than our walkPushPower
        if (currentSpeedInPushDir < walkPushPower)
        {
            // Calculate exactly how much extra speed they need to match our push power
            float speedNeeded = walkPushPower - currentSpeedInPushDir;
            
            body.AddForce(pushDir * speedNeeded, ForceMode.VelocityChange);
        }
    }

    private void UpdateMovementFOV(){
        // Sprint FOV target
        float targetSprintAdd = (_sprintInput && _moveInput.sqrMagnitude > 0.0001f) ? sprintFOVAdd : 0f;
        float sprintTime = targetSprintAdd > _sprintFOVCurrent ? sprintFOVRiseTime : sprintFOVFallTime;
        float sprintLerpT = (sprintTime > 0f) ? Time.deltaTime / sprintTime : 1f;
        _sprintFOVCurrent = Mathf.Lerp(_sprintFOVCurrent, targetSprintAdd, sprintLerpT);

        // Dash FOV: attack while timer > 0, then decay toward 0 after it ends
        if (_dashFOVTimer > 0f){
            _dashFOVTimer -= Time.deltaTime;

            // Attack (rise) toward target during active window
            if (dashFOVRiseTime > 0f){
                float t = Time.deltaTime / dashFOVRiseTime;
                _dashFOVCurrent = Mathf.Lerp(_dashFOVCurrent, _dashFOVTarget * _dashMovement, t);
            }
            else{
                _dashFOVCurrent = _dashFOVTarget * _dashMovement;
            }
        }
        else{
            // Decay toward 0 after spike
            float t = (dashFOVFallTime > 0f) ? Time.deltaTime / dashFOVFallTime : 1f;
            _dashFOVCurrent = Mathf.Lerp(_dashFOVCurrent, 0f, t);
        }

        // Safety clamps
        _dashFOVCurrent = Mathf.Clamp(_dashFOVCurrent, 0f, dashFOVAdd);
        _sprintFOVCurrent = Mathf.Clamp(_sprintFOVCurrent, 0f, sprintFOVAdd);
    }


    private void GroundedCheck(){
        Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z);
        Grounded = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers, QueryTriggerInteraction.Ignore);
    }

    private void HasHeadroom(){
        // The CharacterController already has a height. We will check above it.
        float headCheckHeight = height + extraHeight;
        Vector3 headPosition = transform.position + Vector3.up * headCheckHeight;
        float headRadius = _controller.radius * 0.95f; // Slightly smaller to avoid edge cases
        // Use your GroundLayers or another suitable layer mask
        HeadRoom = !Physics.CheckSphere(headPosition, headRadius, GroundLayers, QueryTriggerInteraction.Ignore);
    }





    private void JumpAndGravity(){

        // If an air dash wants to suspend gravity, it takes top priority
        if (suspendGravityDuringAirDash && _isDashing){
            _verticalVelocity = 0f;
            return;
        }

        // Check if we hit our head while moving upward, and prevent us from sticking to the ceiling
        if (_verticalVelocity > 0f && !HeadRoom){
            _verticalVelocity = -2f;
        }

        //tick down timers if grounded
        if (Grounded){
            _fallTimeoutDelta = FallTimeout;
            if (_verticalVelocity <= 0f && !_isDashing){
                _verticalVelocity = -5f;
            }
            if (_jumpTimeoutDelta > 0f){
                _jumpTimeoutDelta -= Time.fixedDeltaTime;
            }

        }
        float currentGravityMultiplier = 1.0f;
        float timeSinceGrounded = Time.time - lastGroundedTime;

        if (_verticalVelocity <= 0f) _isBouncing = false;

        // jump
        bool canJump = !_isBouncing && !IsStuck && jumpBufferCounter > 0f && (Grounded || (Time.time - lastGroundedTime) <= coyoteTime) && HeadRoom;
        //execute jump
        if (canJump && _jumpTimeoutDelta <= 0.01f){
            _verticalVelocity = Mathf.Sqrt(JumpHeight * Mathf.Lerp(1f, slowedJump, Heaviness) * -2f * Gravity);
            _jumpTimeoutDelta = JumpTimeout;
            jumpBufferCounter = 0f;
            lastGroundedTime = -99f;
        }

        //fall
        // Condition for Gentle Fall: We are falling (not jumping up) and recently left the ground.
        if (!Grounded && _verticalVelocity <= 0.0f && timeSinceGrounded <= gentleFallTime){
                currentGravityMultiplier = gentleFallMultiplier;
        }
        // Thrown up by lava: the same height whether or not jump is held.
        else if (_isBouncing){
            currentGravityMultiplier = riseGravityMultiplier;
        }
            // Condition for Jump Cut: We are moving up and released the jump button.
        else if (!_jumpInput && _verticalVelocity > 0f){
            currentGravityMultiplier = jumpCutMultiplier;
        }
        // Condition for Explosive Rise: still going up with jump held. By elimination this can
        // only be reached with _jumpInput true (the Jump Cut branch above already claimed the
        // !_jumpInput case), so it doesn't need to check that explicitly.
        else if (_verticalVelocity > 0f){
            currentGravityMultiplier = riseGravityMultiplier;
        }
        // Condition for Fast Fall: We are already falling.
        else if (_verticalVelocity < 0f){
            currentGravityMultiplier = fallGravityMultiplier;
        }

        // Apply the correct gravity multiplier
        _verticalVelocity += Gravity * currentGravityMultiplier * Time.fixedDeltaTime;
    
    }

private void Move()
    {
        Vector3 targetHorizontalVel;
        float changeRate = SpeedChangeRate;
        bool dashing = _isDashing && !_isLockedInLaunch; // the last step of a dash clears _isDashing below

        if (_isLockedInLaunch){
            // While locked, the "target" is our decaying launch velocity.
            targetHorizontalVel = _launchHorizontalVel;
            // Apply simple air friction/drag to the launch velocity
            _launchHorizontalVel = Vector3.Lerp(_launchHorizontalVel, Vector3.zero, Time.fixedDeltaTime * 1.5f);
        }
        else if (_isDashing){
            float dashSpeed = dashDistance / Mathf.Max(0.01f, dashDuration);
            targetHorizontalVel = _dashDirection * dashSpeed;
            _dashTimer -= Time.fixedDeltaTime;
            if (_dashTimer <= 0f) { _isDashing = false; }
        }
        else{
            float targetSpeed = _sprintInput ? SprintSpeed : MoveSpeed;
            if (InPoison) targetSpeed *= _poisonPool.settings.wadeSpeed;
            if (_moveInput == Vector2.zero) targetSpeed = 0.0f;
            if (IsFrozen){
                targetSpeed *= IsStuck ? 0f : Mathf.Lerp(1f, SlowedSpeed, Heaviness);
                // Stuck to the ground at once, but a jump carries on.
                if (!IsStuck || !Grounded) changeRate = Mathf.Lerp(SpeedChangeRate, slowedGrip, Heaviness);
            }


            Vector3 inputDirection = new Vector3(_moveInput.x, 0.0f, _moveInput.y);
            Vector3 relativeDirection = (transform.right * inputDirection.x + transform.forward * inputDirection.z).normalized;

            targetHorizontalVel = relativeDirection * targetSpeed;
        }

        // Smoothly interpolate the current horizontal velocity towards the target
        if (dashing || _isLockedInLaunch) _shove = Vector3.zero;
        Vector3 currentHorizontalVel = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z) - _shoved;
        Vector3 finalHorizontalVel = Vector3.Lerp(currentHorizontalVel, targetHorizontalVel, Time.fixedDeltaTime * changeRate);
        // Ice: a fixed pull toward the target instead of an ease, so speed bleeds off slowly and evenly.
        if (OnIce && !dashing && !_isLockedInLaunch && !IsStuck)
            finalHorizontalVel = Vector3.MoveTowards(currentHorizontalVel, targetHorizontalVel, iceGrip * Time.fixedDeltaTime);

        // Combine horizontal and vertical movement for the final move call
        Vector3 finalVelocity = finalHorizontalVel + _shove + Vector3.up * _verticalVelocity;

        if (dashing) SmashAhead();
        Vector3 before = transform.position;
        _controller.Move(finalVelocity * Time.fixedDeltaTime);

        // What the shove really did this step, so that the next one doesn't count it as walking. A wall ends it.
        _shoved = Vector3.zero;
        if (_shove != Vector3.zero){
            Vector3 way = _shove.normalized;
            float walk = Vector3.Dot(finalHorizontalVel, way), went = Vector3.Dot(_controller.velocity, way);
            _shoved = way * Mathf.Clamp(went - walk, 0f, _shove.magnitude);
            _shove = _shoved.magnitude < _shove.magnitude * 0.5f || _shove.magnitude < 0.2f ? Vector3.zero : _shove * Mathf.Exp(-ShoveFade * Time.fixedDeltaTime);
        }

        // Dashing into something calms the dash effects down.
        if (dashing){
            float wanted = Vector3.Dot(finalHorizontalVel, _dashDirection) * Time.fixedDeltaTime;
            float moved = Vector3.Dot(transform.position - before, _dashDirection);
            _dashMovement = wanted > 0.001f ? Mathf.Clamp01(moved / wanted) : 0f;
            if (dashStreakVisual != null) dashStreakVisual.SetMovement(_dashMovement);
        }
    }

    // Breaks whatever this dash is about to run into, while it's still far enough ahead to be seen.
    private void SmashAhead(){
        float left = dashDistance / Mathf.Max(0.01f, dashDuration) * Mathf.Max(0f, _dashTimer);
        float radius = _controller.radius;
        Vector3 from = transform.position + Vector3.up * (radius + 0.3f);
        float reach = Mathf.Min(dashSmashReach, left + 0.1f);
        // Anything that doesn't break shields what's behind it.
        while (Physics.SphereCast(from, radius * 0.95f, _dashDirection, out RaycastHit hit, reach, environmentLayers, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<Breakable>() is Breakable { enabled: true } breakable)
            Smash(breakable, left - hit.distance);
    }

    private void Smash(Breakable breakable, float dashLeft){
        breakable.Break(_dashDirection, Mathf.Max(0f, dashLeft) + dashSmashThrow);
        if (_smashedThisDash) return;
        _smashedThisDash = true;
        HitPause.Play(dashSmashPause);
    }

    // Looks for a ledge in the direction the player is pushing: a wall close in front, with a flat top
    // within reach and room to stand on it. Works with any ground collider.
    private bool TryStartMantle(){
        if (!allowMantle || (Grounded && !InPoison) || IsStuck || _isLockedInLaunch || _moveInput.sqrMagnitude < 0.01f) return false;
        if (_verticalVelocity > 5f) return false; // let a jump do its part first

        Vector3 push = (transform.right * _moveInput.x + transform.forward * _moveInput.y).normalized;
        float radius = _controller.radius;
        Vector3 feet = transform.position;

        // Low down, so it meets the ledge's face even when the top is nearly level with the feet.
        if (!Physics.SphereCast(feet + Vector3.up * 0.25f, 0.2f, push, out RaycastHit wall, radius + 0.15f, GroundLayers, QueryTriggerInteraction.Ignore)) return false;
        if (Mathf.Abs(wall.normal.y) > 0.3f || Vector3.Dot(push, -wall.normal) < 0.5f) return false;

        Vector3 inward = -new Vector3(wall.normal.x, 0f, wall.normal.z).normalized;
        Vector3 over = new Vector3(wall.point.x, feet.y + mantleReach, wall.point.z) + inward * (radius + 0.05f);
        if (!Physics.Raycast(over, Vector3.down, out RaycastHit top, mantleReach, GroundLayers, QueryTriggerInteraction.Ignore)) return false;
        float climb = top.point.y - feet.y;
        if (top.normal.y < 0.7f || climb < _controller.stepOffset) return false;

        // Room to stand on the ledge, and room to rise up beside it.
        Vector3 to = top.point + Vector3.up * 0.05f;
        if (!HasRoomAt(to) || !HasRoomAt(new Vector3(feet.x, to.y, feet.z))) return false;

        _isMantling = true;
        _isDashing = false;
        _mantleTimer = 0f;
        _mantleTime = mantleDuration * Mathf.Lerp(0.5f, 1f, climb / mantleReach);
        _mantleFrom = feet;
        _mantleTo = to;
        return true;
    }

    private bool HasRoomAt(Vector3 feet){
        float r = _controller.radius * 0.9f;
        Vector3 bottom = feet + Vector3.up * (_controller.radius + 0.05f);
        Vector3 top = feet + Vector3.up * (_controller.height - _controller.radius);
        return !Physics.CheckCapsule(bottom, top, r, GroundLayers, QueryTriggerInteraction.Ignore);
    }

    private void TickMantle(){
        _mantleTimer += Time.fixedDeltaTime;
        float t = Mathf.Clamp01(_mantleTimer / _mantleTime);

        // Up first, then over the edge.
        float up = Mathf.Sin(Mathf.Clamp01(t / 0.7f) * Mathf.PI * 0.5f);
        float over = Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.5f);
        Vector3 at = Vector3.Lerp(_mantleFrom, _mantleTo, over);
        at.y = Mathf.Lerp(_mantleFrom.y, _mantleTo.y, up);
        _controller.Move(at - transform.position);

        _verticalVelocity = 0f;
        if (t >= 1f) _isMantling = false;
    }

    /// <summary>Makes the look direction match the player's rotation, after being moved somewhere new.</summary>
    public void FaceForward(){
        _targetYaw = transform.eulerAngles.y;
        _yawSmoothVelocity = _pitchSmoothVelocity = 0f;
        _cinemachineTargetPitch = _smoothedPitch = 0f;
        _verticalVelocity = 0f;
        _isDashing = _isMantling = _isBouncing = false;
    }

    // Standing in a poison pool: a sting on stepping in, then poisoned every second while in it and for a few
    // seconds after, and slowed while walking. Walking into the edge climbs out (TryStartMantle).
    private float _onIceUntil = -99f;
    private bool OnIce => Time.time < _onIceUntil && Grounded;

    private Lava _poisonPool;
    private float _inPoisonUntil = -99f;
    private bool InPoison => _poisonPool != null && Time.time < _inPoisonUntil;

    private void WadePoison(Lava pool){
        bool stepIn = !InPoison;
        _poisonPool = pool;
        _inPoisonUntil = Time.time + 0.2f;
        if (!stepIn) return;
        pool.Splash(transform.position);
        if (playerStats == null) return;
        playerStats.TakeDamage(pool.settings.damage, Vector3.up, ScreenFeedback.Kind.Poison);
    }

    private void TickPoison(){
        if (!InPoison || playerStats == null) return;
        // Keeps the poison topped up, so it ticks every second while wading and runs out Linger Seconds after.
        playerStats.Poison(_poisonPool.settings.tickDamage, _poisonPool.settings.lingerSeconds);
    }

    // Hurts, and throws the player back up with full control and a fresh dash, so they can get to safety.
    private void TouchLava(Lava lava){
        if (_isBouncing) return; // already on the way up
        Bounce(lava.settings.bounceHeight);
        lava.Splash(transform.position);
        if (playerStats != null) playerStats.TakeDamage(lava.settings.damage, Vector3.up, ScreenFeedback.Kind.Lava);
    }

    /// <summary>Thrown straight up to about this height, whether or not jump is held, with full control and a fresh
    /// dash: lava's bounce, also used by rune wards (Alex, 2027-01-01).</summary>
    public void Bounce(float height){
        _isBouncing = true;
        _isDashing = _isMantling = _isLockedInLaunch = false;
        _airDashesUsed = 0;
        _dashCooldownTimer = 0f;
        jumpBufferCounter = 0f;
        lastGroundedTime = -99f;
        _verticalVelocity = Mathf.Sqrt(2f * height * -Gravity * riseGravityMultiplier);
    }

    /// <summary>Stuck for a moment, then slow and unable to dash until the time is up. The push spell breaks it.
    /// Does nothing while frozen or shortly after.</summary>
    public void Freeze(float seconds){
        if (Time.time < _slowedUntil + freezeImmunity) return;
        _stuckUntil = Time.time + Mathf.Min(frozenTime, seconds);
        _slowedUntil = Time.time + seconds;
        _isDashing = _dashRequested = false;
        ScreenShake.Add(freezeShake);
        ScreenFeedback.Freeze(seconds);
    }

    private void BreakIce(){
        if (!IsFrozen) return;
        _stuckUntil = _slowedUntil = Time.time;
        ScreenFeedback.BreakIce();
    }

    /// <summary>Jolts the view the way a hit was going. Mostly a tilt, which doesn't spoil the player's aim.</summary>
    public void KnockCamera(Vector3 direction, float strength){
        Vector3 local = transform.InverseTransformDirection(direction.normalized);
        _hurtKnock = new Vector2((local.z - Mathf.Abs(local.y)) * 0.5f, -local.x) * (hurtKnock * strength);
    }

    /// <param name="strength">0 to 1.</param>
    public void ShakeFromHit(float strength) => ScreenShake.Add(hurtShake * strength);

    private void InitializeWeapons(){
        if (weapons.Count == 0) return;

        for (int i = 0; i < weapons.Count; i++){
            weapons[i].Initialize(this, _mainCamera.transform, _hittableMask, playerStats);
            if (i == _currentWeaponIndex){
                _currentWeapon = weapons[i];
                _currentWeapon.Show();
            }
            else{
                weapons[i].Hide();
            }
        }
    }

    private void SetWeaponActive(bool isActive)
        {
            if (_currentWeapon != null)
            {
                if (isActive)
                {
                    _currentWeapon.Show();
                }
                else
                {
                    _currentWeapon.Hide();
                }
            }
        }

    // Quick 180 (or whatever spinTurnAngle is set to) on a fresh spin press. Just offsets
    // _targetYaw and lets CameraRotation()'s existing SmoothDampAngle chase resolve it - same
    // mechanism normal mouse look already uses, so this needed no separate animation/coroutine.
    // Consuming (_input.spin = false) rather than edge-detecting a "was pressed last frame" flag
    // mirrors how HandlePushback() consumes _input.kick - context.performed only goes true again
    // on a genuinely new press, so resetting it here is enough to stop it re-triggering forever.
    private void HandleSpin(){
        if (_spinInput){
            _targetYaw += spinTurnAngle;
            _input.spin = false;
        }
    }

private void CameraRotation()
    {
        // 1. Handle Look Input & Pitch/Yaw - accumulate into target angles immediately (no
        // added latency to the "true" facing direction).
        if (_lookInput.sqrMagnitude >= _threshold)
        {
            float fovForScale = scaleSensitivityWithFOV ? _finalFOV : sensitivityFOVReference;
            float sensScale = Mathf.Clamp(fovForScale / Mathf.Max(1f, sensitivityFOVReference), 0.5f, 1.5f);

            if (InputDeviceTracker.Instance.CurrentScheme != ControlScheme.Gamepad)
            {
                // --- MOUSE LOGIC ---
                // No deltaTime multiplication - this frame's mouse delta already represents
                // this frame's movement.
                // A tiny 0.1 multiplier matches the physical hand feel of the good script.
                float mouseMultiplier = 0.1f;
                float yInput = invertLookY ? -_lookInput.y : _lookInput.y;

                _cinemachineTargetPitch += yInput * MouseSensitivity * mouseMultiplier * sensScale;
                _targetYaw += _lookInput.x * MouseSensitivity * mouseMultiplier * sensScale;
            }
            else
            {
                // --- GAMEPAD LOGIC ---
                // Gamepads need deltaTime scaling since a held stick reports a constant value
                // every frame rather than a per-frame delta like the mouse does.
                float deltaTimeMultiplier = Time.deltaTime;
                float yInput = invertLookY ? -_lookInput.y : _lookInput.y;

                _cinemachineTargetPitch += yInput * GamepadSensitivity * RotationSpeed * sensScale * deltaTimeMultiplier;
                _targetYaw += _lookInput.x * GamepadSensitivity * RotationSpeed * sensScale * deltaTimeMultiplier;
            }

            _cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);
        }

        // 2. Handle Strafe Tilt Calculation
        float targetTilt = -_moveInput.x * strafeTiltAmount;
        _currentStrafeTilt = Mathf.Lerp(_currentStrafeTilt, targetTilt, Time.deltaTime * strafeTiltSpeed);

        float leanTime = _isDashing ? dashLeanInTime : dashLeanOutTime;
        _dashLean = Mathf.Lerp(_dashLean, _isDashing ? _dashLeanTarget * _dashMovement : 0f, 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.001f, leanTime)));

        _hurtKnock *= Mathf.Exp(-Time.deltaTime / Mathf.Max(0.001f, hurtKnockTime));

        // 3. Chase the yaw/pitch targets with a short SmoothDamp instead of snapping straight
        // to them. A mouse only reports a new sample whenever its hardware polls (often
        // 125-1000Hz), which can be well below the render framerate - snapping only on the
        // frames a sample happens to land reads as a visible stepwise "grid". This fills the
        // frames in between with motion instead, at the cost of a couple of milliseconds of
        // lag. A held gamepad stick already produces a continuous per-frame delta with no gaps
        // to fill, so this is a practical no-op for it.
        float currentYaw = transform.eulerAngles.y;
        float smoothedYaw = Mathf.SmoothDampAngle(currentYaw, _targetYaw, ref _yawSmoothVelocity, lookSmoothTime);
        transform.Rotate(Vector3.up * Mathf.DeltaAngle(currentYaw, smoothedYaw));

        _smoothedPitch = Mathf.SmoothDampAngle(_smoothedPitch, _cinemachineTargetPitch, ref _pitchSmoothVelocity, lookSmoothTime);

        // 4. Apply Final Rotation
        if (CinemachineCameraTarget != null)
        {
            float dip = _isMantling ? Mathf.Sin(Mathf.Clamp01(_mantleTimer / _mantleTime) * Mathf.PI) * mantleDip : 0f;
            ScreenShake.Step(Time.deltaTime, out float shakeRoll, out Vector3 shakeNudge);
            CinemachineCameraTarget.localRotation = Quaternion.Euler(_smoothedPitch + dip + _hurtKnock.x, 0f, _currentStrafeTilt + _dashLean + _hurtKnock.y + shakeRoll);
            CinemachineCameraTarget.localPosition = _cameraRestPosition + shakeNudge;
        }
    }



    private void HandlePushback(){
        if (!_pushbackInput || !PushWave.TryCast(transform.position)) return;
        _input.kick = false;
        BreakIce();
        KnockCamera(-transform.forward, pushRecoil);
        ScreenShake.Add(pushShake);
    }

    public bool IsEnvironmentLayer(int layer){
        return environmentLayers == (environmentLayers | (1 << layer));
    }

    private void HandleWeaponSwitching()
    {
        // 1. Determine if a switch was requested this frame
        int switchDirection = 0;
        if (_switchWeaponLeftInput)
        {
            switchDirection = -1;
        }
        else if (_switchWeaponRightInput)
        {
            switchDirection = 1;
        }

        // 2. Consume the input immediately, regardless of what happens next.
        // This is the key change to prevent input queuing.
        _input.switchWeaponLeft = false;
        _input.switchWeaponRight = false;

        // 3. Check our two guard conditions:
        //    - Was there any switch input? (switchDirection is not 0)
        //    - Is a switch already in progress?
        //    - Is a special playing? No switching mid-special (Alex, 2026-12-28). Guarding lasts the whole
        //      special and a moment after, for every weapon's special.
        if (switchDirection == 0 || _isSwitchingWeapon || SpecialCast.Guarding)
        {
            return;
        }

        // 4. If we passed the guards, calculate the new index and switch.
        // This is a cleaner way to handle wrapping around the list in both directions.
        int newIndex = (_currentWeaponIndex + switchDirection + weapons.Count) % weapons.Count;
        
        SwitchWeapon(newIndex);
    }


    private System.Collections.IEnumerator SwitchWeaponCoroutine(int newIndex)
    {
        _isSwitchingWeapon = true;

        // Each weapon slides its own transform out/in (see Weapon.SlideOutRoutine/SlideInRoutine)
        // using its own rest position and offset, rather than dipping a shared weaponHolder
        // transform - so different weapons can have their own slide feel, and the outgoing/
        // incoming weapons are two distinct, continuously-moving objects instead of one shared
        // transform reused for both directions with an instant swap in between.
        yield return StartCoroutine(_currentWeapon.SlideOutRoutine());
        _currentWeapon.Hide();

        _currentWeaponIndex = newIndex;
        _currentWeapon = weapons[_currentWeaponIndex];
        _currentWeapon.Show();
        yield return StartCoroutine(_currentWeapon.SlideInRoutine());

        _isSwitchingWeapon = false;
    }



    private void SwitchWeapon(int newIndex){
        if (newIndex < 0 || newIndex >= weapons.Count ) return;

        StartCoroutine(SwitchWeaponCoroutine(newIndex));
    }

    private void HandleShooting(){
        // Skip Tick() entirely while switching, so a shot can't fire mid-slide - but still
        // record _attackInput below, so a semi-auto weapon that was held through the switch
        // doesn't read as a fresh press (and fire immediately) the instant it finishes.
        if (_currentWeapon != null && !_isSwitchingWeapon) {
            _currentWeapon.Tick(_attackInput, _lastAttackInput, _lookInput, _zoomInput);
        }
        _lastAttackInput = _attackInput;
    }


    #endregion

    #region Visual Effects & Camera Adjustments


    private void HandleFOV(){
        if (cinemachineCamera == null) return;

        // 1. Calculate the target for the zoom additive
        float targetZoomAdditive = _zoomInput ? zoomFOVAdditive : 0f;
        _zoomFOVCurrent = Mathf.Lerp(_zoomFOVCurrent, targetZoomAdditive, Time.deltaTime * zoomSpeed);
        // 2. Combine all additives
        float totalAdditive = _sprintFOVCurrent + _dashFOVCurrent + externalFOVAdd + _zoomFOVCurrent;
        // 3. Calculate the final FOV for the main camera
        float finalFOV = baseFOV + totalAdditive;
        // 4. Apply FOV to main Cinemachine camera
        var lens = cinemachineCamera.Lens;
        lens.FieldOfView = finalFOV;
        cinemachineCamera.Lens = lens;
        _finalFOV = finalFOV; // Keep this updated for other systems if they need it
        // 5. Apply the DECOUPLED FOV to the weapon camera
        if (weaponCamera != null){
            // Calculate the difference between the current FOV and the base FOV
            float fovDelta = finalFOV - baseFOV;
            
            // Calculate the target weapon FOV by adding a fraction of that difference
            float targetWeaponFOV = weaponFOV + (fovDelta * weaponFOVSyncRatio);

            // Smoothly interpolate for a fluid motion
            weaponCamera.fieldOfView = Mathf.Lerp(weaponCamera.fieldOfView, targetWeaponFOV, Time.deltaTime * 15f);
        }
    }

    #endregion
    

    private void OnEnable(){
     //   GameEventManager.onEnemyKilled += HandleEnemyKilled;
    }

    private void OnDisable(){
       // GameEventManager.onEnemyKilled -= HandleEnemyKilled;
    }



    public void ApplyLaunch(Vector3 direction, float force, float lockTime){
        // Cancel any existing vertical velocity (like from falling)
        _verticalVelocity = 0f;
        
        // Calculate the launch velocity vector
        Vector3 launchVelocity = direction * force;

        // Apply the velocity components to our controller's state
        _verticalVelocity = launchVelocity.y;
        _launchHorizontalVel = new Vector3(launchVelocity.x, 0, launchVelocity.z);

        // Set the state flags
        _isLockedInLaunch = true;
        _launchLockTimer = lockTime;
        lastGroundedTime = -99f;
        _airDashesUsed = 0; // Reset air dashes so the player can dash after the launch
    }



    #region Utility

    private static float ClampAngle(float angle, float min, float max){
        if (angle < -360f) angle += 360f;
        if (angle > 360f) angle -= 360f;
        return Mathf.Clamp(angle, min, max);
    }

    private void OnDrawGizmosSelected(){
        Color transparentGreen = new Color(0f, 1f, 0f, 0.35f);
        Color transparentRed = new Color(1f, 0f, 0f, 0.35f);

        Gizmos.color = Grounded ? transparentGreen : transparentRed;
        Gizmos.DrawSphere(transform.position + Vector3.up * GroundedOffset, GroundedRadius);
    }




    #endregion
}
