using UnityEngine;

// A close-range weapon: fires several independent hitscan pellets in a cone per trigger pull
// instead of Weapon's single precise raycast, each with its own tracer and its own falloff so
// damage drops off the farther a pellet travels before connecting. "Takes longer between fires"
// and "does more damage" need no new fields - that's just Weapon's existing Fire Rate and
// Weapon Damage, tuned higher/lower on this weapon's own Inspector values than the staff's.
public class Shotgun : Weapon
{
    [Header("Shotgun Spread")]
    [Tooltip("How many pellets fire per shot. Weapon Damage above is the per-pellet damage at point-blank range, before falloff - total damage up close is roughly Weapon Damage x Pellet Count.")]
    [SerializeField] private int pelletCount = 8;
    [Tooltip("Max angular deviation (degrees) each pellet can randomly stray from dead-center.")]
    [SerializeField] private float spreadAngle = 4f;
    [Tooltip("How much of the spread goes up and down, against side to side: 1 a round cone, less a flatter fan (Alex, 2026-12-28: less vertical).")]
    [SerializeField, Range(0f, 1f)] private float verticalSpread = 0.5f;
    [Tooltip("Multiplies pellet damage by how far along Weapon Range the pellet's hit was (0 = point-blank, 1 = at Weapon Range). Defaults to full damage up close, tapering off at range - a shotgun should reward getting in close.")]
    [SerializeField] private AnimationCurve damageFalloff = new AnimationCurve(
        new Keyframe(0f, 1f),
        new Keyframe(0.3f, 1f),
        new Keyframe(1f, 0.25f));

    [Tooltip("How much the screen shakes when it fires.")]
    [SerializeField, Range(0f, 1f)] private float fireShake = 0.5f;

    protected override void Fire()
    {
        PlayFireEffects();
        ScreenShake.Add(fireShake);

        Vector3 origin = cameraTransform.position;
        Vector3 spawnPos = GetMuzzlePosition();

        for (int i = 0; i < pelletCount; i++)
        {
            // A random point inside a circle, applied as independent yaw/pitch offsets, spreads
            // pellets evenly across a cone instead of clustering toward the corners the way two
            // independent Random.Range(-spread, spread) axes would.
            Vector2 jitter = Random.insideUnitCircle * spreadAngle;
            Vector3 pelletDirection = Quaternion.AngleAxis(jitter.y, cameraTransform.up)
                * Quaternion.AngleAxis(jitter.x * verticalSpread, cameraTransform.right)
                * cameraTransform.forward;

            (Vector3 endPoint, System.Action onArrive) = ResolveHitscan(origin, pelletDirection, weaponRange, weaponDamage, impactForce, EvaluateFalloff);
            SpawnTracer(spawnPos, endPoint, onArrive);
        }
    }

    private float EvaluateFalloff(float distance)
    {
        return damageFalloff.Evaluate(Mathf.Clamp01(distance / weaponRange));
    }
}
