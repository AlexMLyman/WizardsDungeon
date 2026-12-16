using UnityEngine;

/// <summary>
/// The shot an enemy gathers while EnemyBrain winds up: specks stream in, a growing copy of the
/// projectile forms at the fire point, and its glow builds on the tiles. Only reads the brain, so a
/// cancelled or interrupted windup clears itself. Without an orb and glow it's just the specks, for melee.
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

    [Tooltip("For a flame it holds: leaves this in its hand when it's killed. Optional.")]
    [SerializeField] private GameObject goesOut;

    private EnemyBrain _brain;
    private Enemy _enemy;
    private Vector3 _hand;
    private Vector3 _fullScale;

    private void Awake()
    {
        _brain = GetComponentInParent<EnemyBrain>();
        _enemy = GetComponentInParent<Enemy>();
        if (orb == null) return;
        _fullScale = orb.localScale;
        orb.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (goesOut != null)
        {
            if (_enemy != null && _enemy.IsDead)
            {
                Instantiate(goesOut, _hand, Quaternion.LookRotation(Vector3.down));
                gameObject.SetActive(false);
                return;
            }
            _hand = _brain.FirePoint;
        }
        float charge = _brain == null ? 0f : _brain.IsAiming ? 1f : _brain.WindupProgress;
        bool charging = charge > 0f;

        if (orb != null && orb.gameObject.activeSelf != charging) orb.gameObject.SetActive(charging);

        bool emit = charging && charge < specksUntil;
        if (emit && !specks.isEmitting) specks.Play();
        else if (!emit && specks.isEmitting) specks.Stop(false, ParticleSystemStopBehavior.StopEmitting);

        if (orb == null && glow != null) glow.Level = charge;
        if (!charging) return;
        transform.position = _brain.FirePoint;
        if (orb != null) orb.localScale = _fullScale * (Mathf.Ceil(charge * steps) / steps);
        if (glow != null) glow.Level = charge;
    }
}
