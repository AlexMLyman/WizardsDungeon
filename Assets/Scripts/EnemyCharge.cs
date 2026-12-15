using UnityEngine;

/// <summary>
/// The shot an enemy gathers while EnemyBrain winds up: specks stream in, a growing copy of the
/// projectile forms at the fire point, and its glow builds on the tiles. Only reads the brain, so a
/// cancelled or interrupted windup clears itself.
/// </summary>
public class EnemyCharge : MonoBehaviour
{
    [Tooltip("The growing shot. Hidden except during the windup.")]
    [SerializeField] private Transform orb;
    [SerializeField] private GlowSource glow;
    [SerializeField] private ParticleSystem specks;
    [Tooltip("Specks stop appearing at this point of the windup, so the last ones arrive as it fires.")]
    [SerializeField, Range(0f, 1f)] private float specksUntil = 0.7f;
    [Tooltip("The shot grows in this many jumps, to match the pixel art.")]
    [SerializeField, Min(1)] private int steps = 6;

    private EnemyBrain _brain;
    private Vector3 _fullScale;

    private void Awake()
    {
        _brain = GetComponentInParent<EnemyBrain>();
        _fullScale = orb.localScale;
        orb.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        float charge = _brain != null ? _brain.WindupProgress : 0f;
        bool charging = charge > 0f;

        if (orb.gameObject.activeSelf != charging) orb.gameObject.SetActive(charging);

        bool emit = charging && charge < specksUntil;
        if (emit && !specks.isEmitting) specks.Play();
        else if (!emit && specks.isEmitting) specks.Stop(false, ParticleSystemStopBehavior.StopEmitting);

        if (!charging) return;
        transform.position = _brain.FirePoint;
        orb.localScale = _fullScale * (Mathf.Ceil(charge * steps) / steps);
        glow.Level = charge;
    }
}
