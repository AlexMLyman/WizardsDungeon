using UnityEngine;

// Lives on the weapon GameObject itself (alongside Weapon/Shotgun/etc.), so each weapon can
// have its own bob feel. Only ever runs while that weapon's GameObject is active, so having
// one of these per weapon under weaponHolder is enough by itself to make bob per-weapon -
// Weapon.Show()/Hide() already SetActive the non-equipped weapons off, which stops Update()
// from running on them for free.
public class UIWeaponBob : MonoBehaviour, IWeaponBob
{
    [Header("References")]
    [Tooltip("Drag your player's CharacterController here so we can read their speed. Defaults to the first CharacterController found on a parent if left empty.")]
    public CharacterController playerController;
    [Tooltip("The world-space Transform to animate. Defaults to this object's own Transform if left empty.")]
    public Transform weaponTransform;

    [Header("Bob Settings (world units, in meters)")]
    [Tooltip("If disabled, this weapon never does the walk/run bob below - it just stays on whatever the idle/Static Bob branch does (rest, or the idle float), regardless of player movement. Useful for a weapon that should float in place the whole time, like a hovering tome.")]
    public bool enableWalkBob = true;
    public float walkBobSpeed = 12f;
    public float walkBobAmount = 0.015f;

    [Space(10)]
    public float runBobSpeed = 18f;
    public float runBobAmount = 0.035f;
    [Tooltip("Speed threshold to switch from walking bob to running bob.")]
    public float sprintSpeedThreshold = 5f;

    [Header("Smoothing")]
    [Tooltip("How fast the weapon returns to the center when you stop moving.")]
    public float returnSpeed = 8f;

    [Header("Static Bob (idle float)")]
    [Tooltip("If enabled, replaces the dead-still rest pose with an idle up/down float - like a pickup - whenever the player isn't moving. Switches over to the walk/run bob above the moment the player moves; the two never compose.")]
    [SerializeField] private bool staticBob = false;
    [SerializeField] private float staticBobSpeed = 2f;
    [Tooltip("How far up from rest the idle float goes.")]
    [SerializeField] private float staticBobHeight = 0.05f;

    [Header("Floating weapons (book, amulet): showing the walk")]
    [Tooltip("How a floating weapon (Static Bob on, walk bob off) shows that you're walking. Being tried out (Alex, 2026-12-26): in the editor, B cycles every floating weapon through them in Play mode.")]
    [SerializeField] private FloatStyle floatStyle = FloatStyle.OneRhythm;
    [Tooltip("How far a floating weapon bobs with each step, at walking pace (running is 1.5x).")]
    [SerializeField] private float floatStepAmount = 0.035f;
    [Tooltip("String: how stiff the spring to the walking hand is. Lower is looser and later.")]
    [SerializeField] private float stringStiffness = 70f;
    [Tooltip("String: how quickly its swinging dies down. Lower overshoots more.")]
    [SerializeField] private float stringDamping = 7f;
    [Tooltip("String and Drift: how far it lags when you start, stop or strafe, per m/s of change.")]
    [SerializeField] private float lagPerSpeed = 0.012f;
    [Tooltip("Drift: how far it swings out when you turn, per degree a frame.")]
    [SerializeField] private float turnLag = 0.006f;

    public enum FloatStyle
    {
        Float,      // the old way: floats the same whether you walk or not
        OneRhythm,  // one wave: the slow float speeds up and shrinks into the step bob as you walk
        String,     // hangs on a soft spring from an unseen hand that walk-bobs; follows late and loose
        Drift,      // always the float; walking shows only as lag when you start, stop, strafe or turn
    }

    // Shared, so B switches every floating weapon at once. -1: each uses its own Float Style.
    private static int _tryStyle = -1;
    private static float _labelUntil;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTry() { _tryStyle = -1; _labelUntil = 0f; }

    private FloatStyle Style => _tryStyle >= 0 ? (FloatStyle)_tryStyle : floatStyle;
    private bool Floating => staticBob && !enableWalkBob;

    // Floating state
    private float _floatPhase, _move;
    private Vector3 _springPos, _springVel, _smoothVel, _lagOffset;
    private bool _springReady;
    private float _lastYaw;

    // Internal state
    private float _timer;
    private float _staticBobPhase;
    private Vector3 _defaultPosition;

    // While the player is slowed by ice, the weapon bobs slowly and drags behind when they turn.
    private const float HeavyBobSpeed = 0.45f, HeavyBobAmount = 2f, DragPerDegree = 0.004f, MaxDrag = 0.12f, DragReturn = 4f;
    private FirstPersonController _player;
    private Vector3 _drag;
    private Vector3 _lastAngles;

    void Start()
    {
        if (weaponTransform == null) weaponTransform = transform;
        if (playerController == null) playerController = GetComponentInParent<CharacterController>();

        if (playerController != null) _player = playerController.GetComponent<FirstPersonController>();

        _defaultPosition = weaponTransform.localPosition;
        // Randomized so weapons that happen to be visible at the same time don't float in lockstep.
        _staticBobPhase = Random.Range(0f, Mathf.PI * 2f);
    }

    void Update()
    {
        if (playerController == null || weaponTransform == null) return;

        weaponTransform.localPosition -= _drag;
        Bob();
        Drag();
        weaponTransform.localPosition += _drag;
    }

    private void OnDisable() => _drag = Vector3.zero;

    private void Drag()
    {
        Vector3 angles = weaponTransform.parent != null ? weaponTransform.parent.eulerAngles : Vector3.zero;
        float heavy = _player != null ? _player.Heaviness : 0f;
        if (heavy > 0f)
        {
            _drag.x -= Mathf.DeltaAngle(_lastAngles.y, angles.y) * DragPerDegree * heavy;
            _drag.y += Mathf.DeltaAngle(_lastAngles.x, angles.x) * DragPerDegree * heavy;
            _drag = Vector3.ClampMagnitude(_drag, MaxDrag);
        }
        _drag = Vector3.Lerp(_drag, Vector3.zero, Time.deltaTime * Mathf.Lerp(15f, DragReturn, heavy));
        _lastAngles = angles;
    }

    private void Bob()
    {
        if (_player != null && _player.IsFrozenSolid) return; // stuck, like the rest of the player

        if (Floating && Style != FloatStyle.Float) { FloatBob(); return; }

        // Get the player's horizontal speed (ignoring vertical falling/jumping)
        Vector3 horizontalVelocity = new Vector3(playerController.velocity.x, 0, playerController.velocity.z);
        float currentSpeed = horizontalVelocity.magnitude;

        if (enableWalkBob && currentSpeed > 0.1f)
        {
            // 1. Determine our target speed and amount based on walking vs running
            bool isRunning = currentSpeed > sprintSpeedThreshold;
            float targetBobSpeed = isRunning ? runBobSpeed : walkBobSpeed;
            float targetBobAmount = isRunning ? runBobAmount : walkBobAmount;

            if (_player != null)
            {
                targetBobSpeed *= Mathf.Lerp(1f, HeavyBobSpeed, _player.Heaviness);
                targetBobAmount *= Mathf.Lerp(1f, HeavyBobAmount, _player.Heaviness);
            }

            // 2. Advance the mathematical timer
            _timer += Time.deltaTime * targetBobSpeed;

            // 3. Calculate the Figure-8 motion using Sine and Cosine
            // Sin handles the Up/Down. Cosine handles the Left/Right (at half speed).
            float bobY = Mathf.Sin(_timer) * targetBobAmount;
            float bobX = Mathf.Cos(_timer / 2f) * (targetBobAmount / 2f);

            // 4. Set the target position
            Vector3 targetPosition = _defaultPosition + new Vector3(bobX, bobY, 0f);

            // 5. Smoothly move the weapon towards the target
            weaponTransform.localPosition = Vector3.Lerp(weaponTransform.localPosition, targetPosition, Time.deltaTime * 15f);
        }
        else
        {
            // Reset the timer so the wave starts fresh next time we move
            _timer = 0f;

            // Idle: either float in place (Static Bob) or just settle dead still at rest,
            // depending on the toggle - never both at once with the walk/run bob above, since
            // this whole branch only runs while currentSpeed is below the threshold.
            Vector3 restTarget = _defaultPosition;
            if (staticBob)
            {
                _staticBobPhase += Time.deltaTime * staticBobSpeed;
                restTarget += Vector3.up * (Mathf.Sin(_staticBobPhase) * staticBobHeight);
            }

            weaponTransform.localPosition = Vector3.Lerp(weaponTransform.localPosition, restTarget, Time.deltaTime * returnSpeed);
        }
    }

    // One continuous motion for a floating weapon, so the float and the walk never fight each other.
    private void FloatBob()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 vel = playerController.velocity; vel.y = 0f;
        float speed = vel.magnitude;
        bool running = speed > sprintSpeedThreshold;
        _move = Mathf.MoveTowards(_move, Mathf.Clamp01(speed / 3f), dt * 3f);   // eased, so starting and stopping blend

        float stepSpeed = running ? runBobSpeed : walkBobSpeed;
        float stepAmount = floatStepAmount * (running ? 1.5f : 1f);
        if (_player != null)
        {
            stepSpeed *= Mathf.Lerp(1f, HeavyBobSpeed, _player.Heaviness);
            stepAmount *= Mathf.Lerp(1f, HeavyBobAmount, _player.Heaviness);
        }

        // Lag from changes in how you move, in the weapon's own space (x right, z forward): it trails behind
        // when you start, swings on when you stop.
        Transform space = weaponTransform.parent != null ? weaponTransform.parent : weaponTransform;
        Vector3 local = space.InverseTransformDirection(vel);
        _smoothVel = Vector3.Lerp(_smoothVel, local, dt * 3f);
        Vector3 lag = -(local - _smoothVel) * lagPerSpeed;
        lag.y = -Mathf.Abs(lag.z) * 0.5f;   // and dips a little as it's dragged
        float yaw = space.eulerAngles.y;
        float turn = Mathf.DeltaAngle(_lastYaw, yaw);
        _lastYaw = yaw;

        Vector3 target;
        switch (Style)
        {
            case FloatStyle.OneRhythm:
            {
                _floatPhase += dt * Mathf.Lerp(staticBobSpeed, stepSpeed, _move);
                float amount = Mathf.Lerp(staticBobHeight, stepAmount, _move);
                Vector3 bob = new Vector3(Mathf.Cos(_floatPhase * 0.5f) * amount * 0.5f * _move, Mathf.Sin(_floatPhase) * amount, 0f);
                target = _defaultPosition + bob;
                weaponTransform.localPosition = Vector3.Lerp(weaponTransform.localPosition, target, dt * 15f);
                return;
            }
            case FloatStyle.String:
            {
                // The unseen hand: the plain walk bob when walking, the slow float when still.
                _floatPhase += dt * staticBobSpeed;
                if (_move > 0.01f) _timer += dt * stepSpeed;
                Vector3 walk = new Vector3(Mathf.Cos(_timer * 0.5f) * stepAmount * 0.75f, Mathf.Sin(_timer) * stepAmount * 1.5f, 0f) * _move;
                Vector3 idle = Vector3.up * Mathf.Sin(_floatPhase) * staticBobHeight * (1f - _move);
                target = _defaultPosition + walk + idle + lag;
                if (!_springReady) { _springPos = weaponTransform.localPosition; _springVel = Vector3.zero; _springReady = true; }
                Vector3 accel = (target - _springPos) * stringStiffness - _springVel * stringDamping;
                _springVel += accel * dt;
                _springPos += _springVel * dt;
                weaponTransform.localPosition = _springPos;
                return;
            }
            default: // Drift
            {
                _floatPhase += dt * staticBobSpeed;
                _lagOffset.x += -turn * turnLag;
                _lagOffset = Vector3.Lerp(_lagOffset, Vector3.zero, dt * 4f);
                _lagOffset = Vector3.ClampMagnitude(_lagOffset, 0.15f);
                target = _defaultPosition + Vector3.up * Mathf.Sin(_floatPhase) * staticBobHeight + Vector3.ClampMagnitude(lag * 1.5f, 0.15f) + _lagOffset;
                weaponTransform.localPosition = Vector3.Lerp(weaponTransform.localPosition, target, dt * 6f);
                return;
            }
        }
    }

#if UNITY_EDITOR
    // B: try the floating styles in Play mode, for every floating weapon at once.
    private void LateUpdate()
    {
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (!Floating || keyboard == null || !keyboard.bKey.wasPressedThisFrame || Time.frameCount == _pressedFrame) return;
        _pressedFrame = Time.frameCount;   // once a frame, though the book and amulet both listen
        int count = System.Enum.GetValues(typeof(FloatStyle)).Length;
        _tryStyle = ((_tryStyle < 0 ? (int)floatStyle : _tryStyle) + 1) % count;
        _labelUntil = Time.unscaledTime + 2f;
    }
    private static int _pressedFrame = -1;

    private void OnGUI()
    {
        if (!Floating || Time.unscaledTime > _labelUntil) return;
        GUI.Label(new Rect(20, 20, 400, 30), "Floating bob: " + Style + "   (B for the next)");
    }
#endif

    private void OnEnable()
    {
        _springReady = false;
        Transform t = weaponTransform != null ? weaponTransform : transform;
        _lastYaw = t.parent != null ? t.parent.eulerAngles.y : 0f;
    }
}
