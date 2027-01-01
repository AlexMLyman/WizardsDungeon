using UnityEngine;

/// <summary>
/// Whether a surface takes marks: enemy goop (WallSplat), the book's rune stamps and the amulet's shard marks and
/// chips. Only the level does; props such as torches, braziers and lamps (Lightable) don't (Alex, 2026-12-31).
/// </summary>
public static class SurfaceMarks
{
    private static readonly Collider[] Near = new Collider[8];

    public static bool Allowed(Collider c) => c != null && c.GetComponentInParent<Lightable>() == null;

    /// <summary>False when the point is on or in a prop that takes no marks. Triggers don't count.</summary>
    public static bool AllowedAt(Vector3 point)
    {
        int n = Physics.OverlapSphereNonAlloc(point, 0.08f, Near, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (Near[i].GetComponentInParent<Lightable>() != null) return false;
        return true;
    }
}
