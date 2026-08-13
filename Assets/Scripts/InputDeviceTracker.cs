using UnityEngine;

// InputDeviceTracker.cs
public enum ControlScheme { MouseKeyboard, Gamepad, Unknown }

public class InputDeviceTracker : MonoBehaviour{
    public static InputDeviceTracker Instance { get; private set; }

    public ControlScheme CurrentScheme { get; private set; } = ControlScheme.Unknown;

    void Awake(){
        if (Instance == null) {
            Instance = this;
            DontDestroyOnLoad(gameObject);   // persist between scenes
        } else {
            Destroy(gameObject);             // enforce singleton
        }
    }

    public void NotifyScheme(ControlScheme scheme){
        if (scheme == CurrentScheme) return; // no change
        CurrentScheme = scheme;
        OnSchemeChanged?.Invoke(scheme);     // broadcast to listeners
    }

    // No subscribers yet - CurrentScheme above covers everything read today (FirstPersonController
    // polls it directly). Kept for planned onscreen prompts (e.g. swapping "Press E"/"Press A"
    // icons) that should react the instant the scheme changes rather than polling every frame -
    // same "not consumed yet, but there for when it is" reasoning as PlayerStats.ConsumeMana.
    public event System.Action<ControlScheme> OnSchemeChanged;

}
