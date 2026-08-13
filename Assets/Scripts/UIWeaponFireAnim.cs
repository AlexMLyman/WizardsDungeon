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

    // Internal state
    private Coroutine _fireCoroutine;
    private Quaternion _defaultRotation;

    void Start()
    {
        if (weaponTransform == null) weaponTransform = transform;

        // Store the initial rotation so we always know where "home" is
        _defaultRotation = weaponTransform.localRotation;
    }

    public void PlayFireAnimation()
    {
        if (weaponTransform == null) return;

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
}