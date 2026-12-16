using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Throws a new pickup in an arc to somewhere it can be reached. It can't be picked up until it lands.
/// </summary>
public class LootToss : MonoBehaviour
{
    private const float FlightTime = 0.45f, ArcHeight = 1.3f, BounceTime = 0.18f, BounceHeight = 0.25f;

    /// <param name="distance">How far to throw it. A wall in the way stops it short.</param>
    /// <param name="carried">Thrown by a dash: starts fast enough to stay ahead of the player, then slows down.</param>
    public static void Throw(GameObject pickup, Vector3 from, Vector3 direction, float distance, Transform parent, bool carried = false)
    {
        if (pickup == null) return;
        int walls = LayerMask.GetMask("Environment");
        distance = Breakable.FreeDistance(from, 0.35f, direction, distance, carried);

        // Straight down instead, if it would go off into lava.
        if (!FloorBelow(from + direction * distance, walls, out Vector3 floor) && !FloorBelow(from, walls, out floor)) floor = from;

        floor = FreeSpot(floor);
        GameObject go = Instantiate(pickup, from, Quaternion.identity, parent);
        var toss = go.AddComponent<LootToss>();
        toss._landing = floor;
        toss.StartCoroutine(Fly(go, from, floor + Vector3.up * pickup.transform.position.y, carried));
    }

    private const float Apart = 0.9f;
    private Vector3 _landing;

    /// <summary>The nearest spot to this one on the same floor with no other pickup on it. Two in one place flicker.</summary>
    public static Vector3 FreeSpot(Vector3 floor)
    {
        int walls = LayerMask.GetMask("Environment");
        var taken = new List<Vector3>();
        foreach (var other in FindObjectsByType<Pickup>(FindObjectsSortMode.None))
            taken.Add(other.TryGetComponent(out LootToss toss) ? toss._landing : other.transform.position);

        float turn = Random.value * 360f;
        for (int ring = 0; ring < 4; ring++)
            for (int i = 0; i < (ring == 0 ? 1 : ring * 6); i++)
            {
                Vector3 spot = floor + Quaternion.Euler(0f, turn + i * 60f / Mathf.Max(ring, 1), 0f) * Vector3.forward * (ring * Apart * 1.05f);
                if (taken.Exists(t => Mathf.Abs(t.y - spot.y) < 2f && new Vector2(t.x - spot.x, t.z - spot.z).sqrMagnitude < Apart * Apart)) continue;
                if (ring > 0)
                {
                    Vector3 up = Vector3.up * 0.5f, way = spot - floor;
                    if (Physics.Raycast(floor + up, way, way.magnitude + 0.35f, walls, QueryTriggerInteraction.Ignore)) continue;
                    if (!FloorBelow(spot + up, walls, out Vector3 ground) || Mathf.Abs(ground.y - floor.y) > 0.3f) continue;
                    spot.y = ground.y;
                }
                return spot;
            }
        return floor;
    }

    private static bool FloorBelow(Vector3 point, int walls, out Vector3 floor)
    {
        bool found = Physics.Raycast(point, Vector3.down, out RaycastHit hit, 10f, walls, QueryTriggerInteraction.Ignore);
        floor = hit.point;
        return found && !hit.collider.TryGetComponent<Lava>(out _);
    }

    private static IEnumerator Fly(GameObject go, Vector3 from, Vector3 to, bool carried)
    {
        var bob = go.GetComponent<PickupBob>();
        var trigger = go.GetComponent<Collider>();
        if (bob != null) bob.enabled = false;
        trigger.enabled = false;

        for (float t = 0f; t < FlightTime; t += Time.deltaTime)
        {
            float k = t / FlightTime;
            go.transform.position = Vector3.Lerp(from, to, carried ? 1f - (1f - k) * (1f - k) * (1f - k) : k) + Vector3.up * (4f * ArcHeight * k * (1f - k));
            yield return null;
        }
        for (float t = 0f; t < BounceTime; t += Time.deltaTime)
        {
            float k = t / BounceTime;
            go.transform.position = to + Vector3.up * (4f * BounceHeight * k * (1f - k));
            yield return null;
        }
        go.transform.position = to;
        if (bob != null) bob.enabled = true; // bobs around wherever it is when switched on
        trigger.enabled = true;
        Destroy(go.GetComponent<LootToss>());
    }
}
