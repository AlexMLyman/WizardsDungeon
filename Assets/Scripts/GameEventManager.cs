// GameEventManager.cs
using System;

public static class GameEventManager
{
    // A simple, static event that any script can subscribe to or invoke.
    // When an enemy dies, it will call this event.
    public static event Action onEnemyKilled;

    public static void EnemyKilled()
    {
        // The ?.Invoke() is a safe way to call the event,
        // ensuring it doesn't cause an error if no one is listening.
        onEnemyKilled?.Invoke();
    }
}