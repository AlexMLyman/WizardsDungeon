using System.Collections;
using UnityEngine;

/// <summary>Slows the whole game almost to a stop for a few frames, to give a heavy hit some weight.</summary>
public class HitPause : MonoBehaviour
{
    private const float Slowed = 0.05f;

    private static HitPause _current;
    public static bool Active => _current != null;

    /// <param name="seconds">Real seconds. 0 does nothing.</param>
    public static void Play(float seconds)
    {
        if (seconds <= 0f || PauseManager.IsPaused || _current != null) return;
        _current = new GameObject("Hit Pause").AddComponent<HitPause>();
        _current.StartCoroutine(_current.Run(seconds));
    }

    private IEnumerator Run(float seconds)
    {
        Time.timeScale = Slowed;
        yield return new WaitForSecondsRealtime(seconds);
        Destroy(gameObject);
    }

    // Also when the scene changes, so the game can't be left slow. Back to slow motion if there is some.
    private void OnDestroy()
    {
        if (_current == this) _current = null;
        if (!PauseManager.IsPaused) Time.timeScale = SlowMotion.Scale;
    }
}
