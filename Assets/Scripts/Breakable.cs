using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A prop that any hit smashes: the player's shots, kick and dash, enemy shots, or a thrown body. The collider
/// goes on this object or under it, on the Environment layer. While this component is off, hits do nothing.
/// </summary>
public class Breakable : MonoBehaviour, IDamageable
{
    [Tooltip("Cut into pieces that fly apart.")]
    [SerializeField] private SpriteRenderer sprite;
    [Tooltip("Optional particles, spawned in the middle of the sprite.")]
    [SerializeField] private GameObject breakEffect;
    [Header("Loot")]
    [Range(0f, 1f)]
    [SerializeField] private float dropChance = 0.5f;
    [Tooltip("One of these is picked at random. List one twice to make it twice as likely.")]
    [SerializeField] private List<GameObject> drops = new List<GameObject>();

    private bool _broken;

    public void TakeDamage(float damageAmount, Vector3 hitPoint, Vector3 hitDirection, float force) => Break(hitDirection);

    /// <param name="direction">The way the hit was going, which the pieces follow.</param>
    /// <param name="carry">How many metres the hit carries the pieces and loot along. 0 lets them fall around it.</param>
    public void Break(Vector3 direction, float carry = 0f)
    {
        if (_broken || !enabled) return;
        _broken = true;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false; // or loot would land on top of it

        Vector3 middle = sprite.bounds.center;
        SpritePieces.Shatter(sprite, transform.position.y, direction, carry);
        if (breakEffect != null) Instantiate(breakEffect, middle, breakEffect.transform.rotation);
        if (drops.Count > 0 && Random.value < dropChance)
        {
            Vector2 side = Random.insideUnitCircle.normalized;
            Vector3 way = carry > 0f ? Quaternion.Euler(0f, Random.Range(-10f, 10f), 0f) * direction : new Vector3(side.x, 0f, side.y);
            LootToss.Throw(drops[Random.Range(0, drops.Count)], middle, way, Mathf.Max(0.6f, carry * 0.8f), transform.parent, carry > 0f);
        }
        Destroy(gameObject);
    }

    /// <summary>How far something can fly before it meets a wall, up to max.</summary>
    /// <param name="throughBreakables">Ignore barrels in the way, for things carried by a dash that is about to smash them too.</param>
    public static float FreeDistance(Vector3 from, float radius, Vector3 direction, float max, bool throughBreakables)
    {
        foreach (RaycastHit hit in Physics.SphereCastAll(from, radius, direction, max, LayerMask.GetMask("Environment"), QueryTriggerInteraction.Ignore))
        {
            if (hit.distance <= 0f) continue; // started inside it
            if (throughBreakables && hit.collider.GetComponentInParent<Breakable>() != null) continue;
            max = Mathf.Min(max, hit.distance);
        }
        return max;
    }
}
