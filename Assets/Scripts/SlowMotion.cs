using UnityEngine;

/// <summary>
/// Slows the whole game for a big moment (a special attack), holds it, then eases it back to full speed. Times
/// are real seconds. Physics steps are shortened to match, so things still move smoothly while slowed. A hit
/// pause during it returns to the slowed speed, not to full speed (HitPause asks Scale).
/// </summary>
public class SlowMotion : MonoBehaviour
{
    private static SlowMotion _current;
    private static float _baseFixed = -1f;

    /// <summary>The game speed it wants right now (1 when there's no slow motion).</summary>
    public static float Scale { get; private set; } = 1f;

    private float _scale, _hold, _ease, _age;

    /// <param name="scale">Game speed while slowed, e.g. 0.3.</param>
    /// <param name="hold">Real seconds at that speed.</param>
    /// <param name="ease">Real seconds to ease back to full speed after.</param>
    public static void Play(float scale, float hold, float ease)
    {
        if (_current == null) _current = new GameObject("Slow Motion").AddComponent<SlowMotion>();
        _current._scale = Mathf.Clamp(scale, 0.05f, 1f);
        _current._hold = hold;
        _current._ease = ease;
        _current._age = 0f;
        Apply(_current._scale);
    }

    private void Update()
    {
        if (PauseManager.IsPaused) return;
        _age += Time.unscaledDeltaTime;
        float k = _age < _hold ? 0f : Mathf.Clamp01((_age - _hold) / Mathf.Max(_ease, 0.001f));
        k = k * k * (3f - 2f * k);
        Apply(Mathf.Lerp(_scale, 1f, k));
        if (k >= 1f) Destroy(gameObject);
    }

    private static void Apply(float scale)
    {
        if (_baseFixed < 0f) _baseFixed = Time.fixedDeltaTime;
        Scale = scale;
        Time.fixedDeltaTime = _baseFixed * scale;
        if (!HitPause.Active && !PauseManager.IsPaused) Time.timeScale = scale;
    }

    // Also when the scene changes, so the game can't be left slow.
    private void OnDestroy()
    {
        if (_current == this) _current = null;
        Scale = 1f;
        if (_baseFixed > 0f) Time.fixedDeltaTime = _baseFixed;
        if (!HitPause.Active && !PauseManager.IsPaused) Time.timeScale = 1f;
    }
}
