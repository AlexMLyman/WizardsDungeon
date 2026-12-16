using UnityEngine;

/// <summary>
/// Dust from something heavy hitting the floor: one clear ring that rushes outwards, quickly slows down, then
/// shrinks away. Every puff leaves at the same speed so that it stays a circle. Removes itself.
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class SlamDust : MonoBehaviour
{
    [SerializeField] private Color color = new Color32(245, 245, 245, 255);
    [SerializeField] private int puffs = 44;
    [Tooltip("How fast the ring starts out, in m/s. It goes about a fifth of this many meters.")]
    [SerializeField] private float speed = 11f;
    [Tooltip("Puffs take turns being the smaller and the bigger of these, so that the ring looks lumpy.")]
    [SerializeField] private Vector2 size = new Vector2(0.32f, 0.46f);
    [SerializeField] private float lifetime = 0.6f;
    [Tooltip("How fast the puffs turn, in degrees per second. Each starts at its own angle and turns either way.")]
    [SerializeField] private Vector2 tumble = new Vector2(150f, 450f);

    private void Start()
    {
        var dust = GetComponent<ParticleSystem>();
        for (int i = 0; i < puffs; i++)
        {
            Vector3 way = Quaternion.Euler(0f, i * 360f / puffs, 0f) * Vector3.forward;
            dust.Emit(new ParticleSystem.EmitParams
            {
                position = transform.position + way * 0.3f + Vector3.up * 0.15f,
                velocity = way * speed,
                startSize = i % 2 == 0 ? size.x : size.y,
                startLifetime = lifetime,
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(tumble.x, tumble.y) * (Random.value < 0.5f ? -1f : 1f),
                startColor = color
            }, 1);
        }
        Destroy(gameObject, lifetime + 0.1f);
    }
}
