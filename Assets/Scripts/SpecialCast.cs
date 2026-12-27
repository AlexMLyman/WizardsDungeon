using UnityEngine;

/// <summary>
/// Shared by every weapon's special (Alex, 2026-12-26): a special is an epic moment, so casting one knocks every
/// enemy shot in the air out of the sky. Being hit by four bullets the moment you cast feels awful.
/// </summary>
public static class SpecialCast
{
    private static float _guardUntil;

    // Static, so reset on entering play mode in case domain reload is off.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetGuard() => _guardUntil = 0f;

    /// <summary>
    /// For the next few real seconds, any enemy shot fizzles out before it can move. Clearing the air once wasn't
    /// enough: enemies kept firing during the special and hit the player (Alex, 2026-12-26). Call it every frame
    /// while a special plays; the seconds are the grace after it ends.
    /// </summary>
    public static void Guard(float seconds) => _guardUntil = Mathf.Max(_guardUntil, Time.unscaledTime + seconds);

    public static bool Guarding => Time.unscaledTime < _guardUntil;

    public static void ClearShots()
    {
        var flying = EnemyProjectile.Flying.ToArray();
        foreach (var shot in flying) if (shot != null) shot.FizzleOut();
    }
}
