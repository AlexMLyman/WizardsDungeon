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
}
