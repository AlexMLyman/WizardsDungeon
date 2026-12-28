using UnityEngine;
using System.Collections;

// Lives on the weapon GameObject itself (alongside Weapon/Shotgun/etc.), so each weapon can
// have its own recoil feel. Weapon.PlayFireEffects() calls PlayFireAnimation() directly once a
// shot is actually confirmed to fire - this deliberately doesn't listen to the raw fire input
// itself, so it can't play on an empty-ammo click or on a weapon that isn't even equipped.
public class UIWeaponFireAnim : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The world-space Transform to animate. Defaults to this object's own Transform if left empty.")]
    public Transform weaponTransform;

    [Header("Animation Settings")]
    [Tooltip("How many degrees to tilt the staff backward on the X axis to fake a forward thrust.")]
    public float recoilAngleX = 30f;
    
    [Tooltip("How many degrees to twist the staff on the Y axis during the thrust.")]
    public float recoilAngleY = -15f;

    [Tooltip("How many degrees to roll the staff on the Z axis during the thrust.")]
    public float recoilAngleZ = 0f;

    [Tooltip("How fast the staff snaps forward when you fire.")]
    public float thrustSpeed = 25f;
    
    [Tooltip("How fast the staff smoothly returns to its resting position.")]
    public float recoverySpeed = 8f;

    [Header("Lean While Firing (in place of the kick)")]
    [Tooltip("For rapid fire (the book, Alex 2026-12-27): no kick per shot. It pitches forward while you're firing and leans back to rest when you stop. A kick replayed ten times a second just rocked back and forth out of time with the shots.")]
    [SerializeField] private bool leanWhileFiring;
    [Tooltip("How far it pitches forward while firing, in degrees.")]
    [SerializeField] private float leanAngle = 10f;
    [Tooltip("How fast it pitches forward when you start firing.")]
    [SerializeField] private float leanInSpeed = 18f;
    [Tooltip("How fast it leans back to rest when you stop.")]
    [SerializeField] private float leanOutSpeed = 6f;
    [Tooltip("How long after the last shot it still counts as firing, in seconds: a bit more than the time between shots.")]
    [SerializeField] private float leanHold = 0.15f;
    private float _lastShot = -99f;
    private bool _started;

    // Internal state
    private Coroutine _fireCoroutine;
    private Quaternion _defaultRotation;

    void Start()
    {
        if (weaponTransform == null) weaponTransform = transform;

        // Store the initial rotation so we always know where "home" is
        _defaultRotation = weaponTransform.localRotation;
        _started = true;
    }

    public void PlayFireAnimation()
    {
        if (weaponTransform == null) return;
        if (leanWhileFiring) { _lastShot = Time.time; return; }

        // If we are already mid-animation and fire again, stop the current animation 
        // so we can seamlessly start a new one from the current position.
        if (_fireCoroutine != null)
        {
            StopCoroutine(_fireCoroutine);
        }

        _fireCoroutine = StartCoroutine(FireRoutine());
    }

    private IEnumerator FireRoutine()
    {
        // Calculate the target rotation applying the X (thrust), Y (twist), and Z (roll) angles
        Quaternion targetRotation = _defaultRotation * Quaternion.Euler(recoilAngleX, recoilAngleY, recoilAngleZ);

        // Phase 1: The violent snap forward and twist
        // We loop until the angle is extremely close to our target
        while (Quaternion.Angle(weaponTransform.localRotation, targetRotation) > 0.5f)
        {
            weaponTransform.localRotation = Quaternion.Slerp(weaponTransform.localRotation, targetRotation, Time.deltaTime * thrustSpeed);
            yield return null; // Wait for the next frame
        }

        // Phase 2: The smooth recovery
        while (Quaternion.Angle(weaponTransform.localRotation, _defaultRotation) > 0.5f)
        {
            weaponTransform.localRotation = Quaternion.Slerp(weaponTransform.localRotation, _defaultRotation, Time.deltaTime * recoverySpeed);
            yield return null;
        }

        // Clean up: explicitly snap it exactly to the default rotation to prevent micro-drifts
        weaponTransform.localRotation = _defaultRotation;
    }

    private void Update()
    {
        if (!leanWhileFiring || !_started || weaponTransform == null) return;
        bool firing = Time.time - _lastShot < leanHold;
        Quaternion target = firing ? _defaultRotation * Quaternion.Euler(leanAngle, 0f, 0f) : _defaultRotation;
        weaponTransform.localRotation = Quaternion.Slerp(weaponTransform.localRotation, target, Time.deltaTime * (firing ? leanInSpeed : leanOutSpeed));
    }

    private void OnDisable()
    {
        _lastShot = -99f;
        if (leanWhileFiring && _started && weaponTransform != null) weaponTransform.localRotation = _defaultRotation;
    }
}