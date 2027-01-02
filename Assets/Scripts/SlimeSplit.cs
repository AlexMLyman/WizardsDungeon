using System;
using UnityEngine;

// For slimes: killed, it bursts into goo instead of leaving a body, and if it's a big one, smaller ones pop out of it,
// thrown off to either side, already after the player. Enemy.Die calls Split. Lava takes it whole.
[RequireComponent(typeof(Enemy))]
public class SlimeSplit : MonoBehaviour
{
    [Tooltip("What pops out of it. Empty for the smallest, which just burst.")]
    [SerializeField] private Enemy into;
    [SerializeField, Min(0)] private int count = 2;
    [Tooltip("How fast they're thrown off to the sides, and up, in meters a second.")]
    [SerializeField] private float sideways = 4.5f;
    [SerializeField] private float up = 6f;
    [Tooltip("How hard it bursts, however softly it was killed: 1 is the biggest gout of goo.")]
    [SerializeField, Range(0f, 1f)] private float gush = 0.5f;
    [Tooltip("Extra gouts of goo, thrown after the ones that pop out, to either side.")]
    [SerializeField, Min(0)] private int moreGouts = 0;

    public float Gush => gush;
    public int MoreGouts => moreGouts;

    /// <summary>The player's left to right, along the floor: the way the ones that pop out are thrown.</summary>
    public Vector3 Across
    {
        get
        {
            Vector3 across = Camera.main != null ? Camera.main.transform.right : transform.right;
            across.y = 0f;
            return across.sqrMagnitude > 0.01f ? across.normalized : Vector3.right;
        }
    }

    /// <summary>A slime split: the one that died, and one that came out of it. ArenaWaves counts them in its wave.</summary>
    public static event Action<Enemy, Enemy> Born;

    public void Split(Vector3 launch)
    {
        if (into == null || count <= 0) return;
        Enemy self = GetComponent<Enemy>();
        Vector3 across = Across; // off to the player's left and right, so they don't come down on top of each other
        Vector3 carry = new Vector3(launch.x, 0f, launch.z);
        carry = Vector3.ClampMagnitude(carry * 0.15f, 2f); // a little of the hit that killed it
        float feet = transform.position.y - transform.lossyScale.y * 0.5f;

        for (int i = 0; i < count; i++)
        {
            float side = count == 1 ? 0f : Mathf.Lerp(-1f, 1f, i / (float)(count - 1));
            Vector3 at = transform.position + across * (side * 0.3f);
            at.y = feet + into.transform.position.y; // the prefab's own height above its feet
            Enemy child = Instantiate(into, at, Quaternion.identity);
            Born?.Invoke(self, child);
            Vector3 throwIt = across * (side * sideways * UnityEngine.Random.Range(0.8f, 1.2f)) + carry + Vector3.up * up * UnityEngine.Random.Range(0.85f, 1.1f);
            child.Throw(throwIt, 0f);
        }
    }
}
