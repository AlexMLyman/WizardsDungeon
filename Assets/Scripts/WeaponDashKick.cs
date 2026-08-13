using System.Collections;
using UnityEngine;

// Lives on the weapons holder - the single parent transform every individual weapon
// GameObject is a child of - and punches that whole transform in the opposite direction of a
// dash when one starts, then lerps it back to rest. Deliberately holder-level, not per-weapon
// like UIWeaponBob/UIWeaponFireAnim/Weapon's switch-slide: a dash affects everything the
// player is holding at once, not just whichever weapon happens to be equipped.
public class WeaponDashKick : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Defaults to a FirstPersonController found on a parent if left empty.")]
    [SerializeField] private FirstPersonController playerController;
    [Tooltip("The transform to kick. Defaults to this object's own Transform if left empty.")]
    [SerializeField] private Transform weaponsTransform;

    [Header("Kick Distance (per dash direction)")]
    [Tooltip("How far the weapons kick back when dashing forward.")]
    [SerializeField] private float forwardDashKick = 0.15f;
    [Tooltip("How far the weapons kick forward when dashing backward.")]
    [SerializeField] private float backDashKick = 0.15f;
    [Tooltip("How far the weapons kick right when dashing left.")]
    [SerializeField] private float leftDashKick = 0.15f;
    [Tooltip("How far the weapons kick left when dashing right.")]
    [SerializeField] private float rightDashKick = 0.15f;

    [Header("Motion")]
    [Tooltip("How fast the weapons snap out to the kick offset.")]
    [SerializeField] private float kickSpeed = 25f;
    [Tooltip("How fast the weapons return to rest afterward.")]
    [SerializeField] private float recoverySpeed = 8f;

    private Vector3 _restPosition;
    private Coroutine _kickCoroutine;

    private void Start()
    {
        if (weaponsTransform == null) weaponsTransform = transform;
        if (playerController == null) playerController = GetComponentInParent<FirstPersonController>();

        _restPosition = weaponsTransform.localPosition;

        if (playerController != null) playerController.DashStarted += HandleDashStarted;
    }

    private void OnDestroy()
    {
        if (playerController != null) playerController.DashStarted -= HandleDashStarted;
    }

    private void HandleDashStarted(Vector3 worldDashDirection)
    {
        // Classify the dash into whichever of the player's local forward/back/left/right axes
        // it's closest to, so "four directions, each customizable" maps onto a single lookup
        // instead of a continuous blend - matches how the user actually thinks about dashing.
        Transform player = playerController.transform;
        float forwardDot = Vector3.Dot(worldDashDirection, player.forward);
        float rightDot = Vector3.Dot(worldDashDirection, player.right);

        Vector3 localKickDirection;
        float kickDistance;
        if (Mathf.Abs(forwardDot) >= Mathf.Abs(rightDot))
        {
            bool dashedForward = forwardDot >= 0f;
            localKickDirection = dashedForward ? Vector3.back : Vector3.forward;
            kickDistance = dashedForward ? forwardDashKick : backDashKick;
        }
        else
        {
            bool dashedRight = rightDot >= 0f;
            localKickDirection = dashedRight ? Vector3.left : Vector3.right;
            kickDistance = dashedRight ? rightDashKick : leftDashKick;
        }

        if (_kickCoroutine != null) StopCoroutine(_kickCoroutine);
        _kickCoroutine = StartCoroutine(KickRoutine(_restPosition + localKickDirection * kickDistance));
    }

    private IEnumerator KickRoutine(Vector3 kickPosition)
    {
        while (Vector3.Distance(weaponsTransform.localPosition, kickPosition) > 0.001f)
        {
            weaponsTransform.localPosition = Vector3.Lerp(weaponsTransform.localPosition, kickPosition, Time.deltaTime * kickSpeed);
            yield return null;
        }

        while (Vector3.Distance(weaponsTransform.localPosition, _restPosition) > 0.001f)
        {
            weaponsTransform.localPosition = Vector3.Lerp(weaponsTransform.localPosition, _restPosition, Time.deltaTime * recoverySpeed);
            yield return null;
        }

        weaponsTransform.localPosition = _restPosition;
    }
}
