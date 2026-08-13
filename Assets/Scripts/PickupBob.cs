using UnityEngine;

// Idle life for a pickup sitting on the ground: bobs up/down and squashes/stretches in sync,
// both driven off one phase value so they can't drift apart. Pickup.cs disables this once the
// item is magnetized so it stops fighting the fly-to-player animation for control of the
// transform.
public class PickupBob : MonoBehaviour, IWeaponBob
{
    [Header("Bob")]
    [SerializeField] private float bobSpeed = 2f;
    [Tooltip("How far up from its rest position the sprite bobs.")]
    [SerializeField] private float bobHeight = 0.15f;

    [Header("Squash & Stretch (synced to bob)")]
    [Tooltip("If enabled, the sprite squashes at the bottom of the bob and stretches at the top.")]
    [SerializeField] private bool squashStretch = true;
    [SerializeField] private float squashAmount = 0.1f;
    [SerializeField] private float stretchAmount = 0.1f;

    private Vector3 _basePosition;
    private Vector3 _baseScale;
    private float _phase;

    private void OnEnable()
    {
        _basePosition = transform.localPosition;
        _baseScale = transform.localScale;
        // Randomized so a room full of pickups doesn't bob in unison.
        _phase = Random.Range(0f, Mathf.PI * 2f);
    }

    private void Update()
    {
        _phase += Time.deltaTime * bobSpeed;

        // Smooth 0..1..0, same shape EnemySquashHop uses for its idle pulse.
        float t = (Mathf.Sin(_phase) + 1f) * 0.5f;

        transform.localPosition = _basePosition + Vector3.up * (t * bobHeight);

        if (squashStretch)
        {
            float scaleY = Mathf.Lerp(1f - squashAmount, 1f + stretchAmount, t);
            float scaleXZ = Mathf.Lerp(1f + squashAmount, 1f - stretchAmount, t);
            transform.localScale = new Vector3(_baseScale.x * scaleXZ, _baseScale.y * scaleY, _baseScale.z * scaleXZ);
        }
    }
}
