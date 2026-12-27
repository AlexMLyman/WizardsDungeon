using System.Collections.Generic;
using UnityEngine;

// A real, dodgeable enemy projectile - deliberately NOT the player's Weapon/Projectile model
// (that one resolves the hit with an instant raycast at fire time and the "projectile" is purely
// a cosmetic tracer catching up to an already-decided result). This one has no pre-decided hit:
// it moves via plain Transform writes each frame and sweeps a Physics.SphereCast for exactly the
// distance it's about to travel, so whether it connects depends on where the player actually is
// when it arrives. No Rigidbody, no Collider - avoids putting a physics body in the scene for
// the lifetime of every shot, which matters since this game is meant to stay lightweight.
public class EnemyProjectile : MonoBehaviour
{
    [Tooltip("Layers this projectile can hit - Player + Environment. Enemy/Corpse/Weapon are deliberately excluded so it can't hit the enemy that fired it or any other enemy.")]
    [SerializeField] private LayerMask hittableLayers;
    [Tooltip("Sweep radius for the per-frame SphereCast - roughly the sprite's visual size.")]
    [SerializeField] private float radius = 0.15f;
    [SerializeField] private GameObject hitEffect;

    /// <summary>Every shot in the air.</summary>
    public static readonly List<EnemyProjectile> Flying = new List<EnemyProjectile>();
    private void OnEnable() => Flying.Add(this);
    private void OnDisable() => Flying.Remove(this);

    private Vector3 _travelDirection;
    private float _speed;
    private float _damage;
    private bool _hasHit;

    public void Launch(Vector3 direction, float speed, float damage)
    {
        _travelDirection = direction.normalized;
        _speed = speed;
        _damage = damage;
        transform.rotation = Quaternion.LookRotation(_travelDirection);
    }

    private void Update()
    {
        if (_hasHit) return;
        if (SpecialCast.Guarding) { FizzleOut(); return; }   // a special is playing: no shot gets through

        float step = _speed * Time.deltaTime;
        Vector3 start = transform.position;

        // Sweeps the exact distance this frame is about to move, rather than moving first and
        // checking after - the same "don't tunnel through a thin collider in one step" reasoning
        // Rigidbody's Continuous collision detection exists for, done manually so this object
        // never needs a Rigidbody/Collider of its own at all.
        if (Physics.SphereCast(start, radius, _travelDirection, out RaycastHit hit, step, hittableLayers, QueryTriggerInteraction.Ignore))
        {
            HandleHit(hit.collider, hit.point, hit.normal);
            return;
        }

        transform.position = start + _travelDirection * step;
    }

    /// <summary>Ends it in the air, hurting nobody.</summary>
    public void FizzleOut()
    {
        if (_hasHit) return;
        _hasHit = true;
        if (hitEffect != null) Instantiate(hitEffect, transform.position, Quaternion.LookRotation(_travelDirection));
        Destroy(gameObject);
    }

    private void HandleHit(Collider other, Vector3 hitPoint, Vector3 normal)
    {
        _hasHit = true;

        IDamageable damageable = other.GetComponentInParent<IDamageable>();
        if (damageable != null)
        {
            damageable.TakeDamage(_damage, hitPoint, _travelDirection, 0f);
        }
        // Not on the player, where it would go off in front of the camera. Turned to face the surface,
        // so its light sits just off the wall.
        else if (hitEffect != null)
        {
            Instantiate(hitEffect, hitPoint, Quaternion.LookRotation(-normal));
        }

        Destroy(gameObject);
    }
}
