using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// When what's left of one kill goes away: first the body, then its splats. Everything from that kill shares it, so a
/// crowded floor loses whole kills, oldest first, rather than splats from under bodies that are still there.
/// </summary>
public class Remains
{
    /// <summary>How long the splats outlast the body. Each adds up to half a second either way.</summary>
    public const float SplatsAfter = 2.5f;

    private static readonly List<Remains> All = new List<Remains>();

    public float BodyUntil { get; private set; }
    public float SplatsUntil => BodyUntil + SplatsAfter;

    public Remains(float bodyTime)
    {
        BodyUntil = Time.time + bodyTime;
        All.RemoveAll(r => r.SplatsUntil < Time.time);
        All.Add(this);
    }

    /// <summary>Makes the oldest kill still lying around go now.</summary>
    public static void EndOldest()
    {
        foreach (Remains r in All)
            if (r.BodyUntil > Time.time) { r.BodyUntil = Time.time; return; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Clear() => All.Clear();
}
