using UnityEngine;
using UnityEngine.InputSystem;


public class PauseManager : MonoBehaviour{
    public static bool IsPaused { get; private set; }

    [SerializeField] private GameObject pauseMenuUI; // assign in inspector
    public InputActionReference pauseAction; // assign in inspector, points to your "Pause" action

    private void OnEnable(){
        if (pauseAction == null) return;
        pauseAction.action.performed += OnPause;   // Subscribe to the performed event
        pauseAction.action.Enable();               // Enable the action
    }

    private void OnDisable(){
        if (pauseAction == null) return;
        pauseAction.action.performed -= OnPause;   // Always unsubscribe to avoid errors
    }

    private void Awake(){
        // Ensure menu is closed and timescale is normal at start
        IsPaused = false;
        if (pauseMenuUI != null) pauseMenuUI.SetActive(false);
        Time.timeScale = 1f;
    }

    // Call this from your Input System action callback or Player Input script
    public void OnPause(InputAction.CallbackContext context){
        // Only react on start of press (for Button type)
        TogglePause();
    }

    public void TogglePause(){
        IsPaused = !IsPaused;

        if (pauseMenuUI != null) pauseMenuUI.SetActive(IsPaused);
        Time.timeScale = IsPaused ? 0f : SlowMotion.Scale;

        Cursor.lockState = IsPaused ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = IsPaused;
    }
}
