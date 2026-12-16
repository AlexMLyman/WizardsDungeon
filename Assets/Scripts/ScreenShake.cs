using UnityEngine;

/// <summary>
/// Shakes the view. Anything can call Add; FirstPersonController applies it to the camera. It only rolls the view
/// and nudges it sideways and up and down, never turning it, so shots still go where the player was aiming.
/// </summary>
public static class ScreenShake
{
    private const string Setting = "ScreenShake";
    private const float Roll = 2f;       // degrees, for a shake of 1
    private const float Nudge = 0.08f;   // meters, for a shake of 1
    private const float Speed = 22f;     // jolts per second
    private const float FadeTime = 0.35f; // for a shake of 1. Smaller ones are shorter.

    private static float _left, _between;
    private static Vector3 _from, _to; // sideways, up and roll, each -1 to 1
    private static float _amount = -1f;

    /// <summary>The player's own setting, 0 (off) to 1. Saved between sessions. For the options menu.</summary>
    public static float Amount
    {
        get => _amount >= 0f ? _amount : _amount = PlayerPrefs.GetFloat(Setting, 1f);
        set { _amount = Mathf.Clamp01(value); PlayerPrefs.SetFloat(Setting, _amount); }
    }

    /// <param name="strength">0 to 1. Shakes don't add up; the stronger one wins.</param>
    public static void Add(float strength)
    {
        strength = Mathf.Clamp01(strength);
        if (strength < _left) return;
        _left = strength;
        _between = 0f;
        _from = Vector3.zero;
        _to = new Vector3(Pick(1f), 1f, Pick(1f)); // the first jolt is up
    }

    /// <summary>Call once a frame.</summary>
    public static void Step(float deltaTime, out float roll, out Vector3 nudge)
    {
        roll = 0f;
        nudge = Vector3.zero;
        if (_left <= 0f) return;
        _left = Mathf.Max(0f, _left - deltaTime / FadeTime);
        _between += deltaTime * Speed;
        if (_between >= 1f)
        {
            // Swings back the other way each time, by a random amount.
            _between %= 1f;
            _from = _to;
            _to = new Vector3(-Mathf.Sign(_from.x) * Random.Range(0.4f, 1f), -Mathf.Sign(_from.y) * Random.Range(0.4f, 1f), -Mathf.Sign(_from.z) * Random.Range(0.5f, 1f));
        }
        Vector3 now = Vector3.Lerp(_from, _to, _between) * (_left * Amount);
        roll = now.z * Roll;
        nudge = new Vector3(now.x, now.y, 0f) * Nudge;
    }

    private static float Pick(float size) => Random.value < 0.5f ? -size : size;

    // Not carried over when Unity starts play mode without reloading scripts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { _left = 0f; _amount = -1f; }
}
