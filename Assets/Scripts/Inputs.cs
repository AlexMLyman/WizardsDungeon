using UnityEngine;
using UnityEngine.InputSystem;

public class Inputs : MonoBehaviour
{
    [Header("Character Input Values")]
    public Vector2 move;
    public Vector2 look;
    public bool jump;
    public bool attack;
    public bool kick;
    public bool dash;
    public bool spin;
    public bool sprint;
    public bool zoom; 
    public bool switchWeaponLeft;
    public bool switchWeaponRight; 
    public bool sprintActive = false;
    // Renamed with new meanings (2027-01-01) so an open Editor doesn't keep the old values it had in memory.
    [Tooltip("Sprint turns off once you've stopped moving for this long (s), so a one-frame dip through the stick's " +
             "dead zone doesn't cancel it.")]
    public float sprintStopDelay = 0.1f;
    [Tooltip("A sprint click within this long (s) of letting go is ignored. The stick click bounces on release: the " +
             "DualSense logged a phantom 4 ms press 5 ms after a release, which toggled sprint straight back off " +
             "(Alex, 2027-01-01: light taps often didn't start a sprint; a firm hold did).")]
    public float sprintReleaseBounce = 0.06f;
    private float _stillFor, _sprintToggledAt = -10f, _sprintReleasedAt = -10f;

    [Header("Movement Settings")]
    public bool analogMovement;

    [Header("Mouse Cursor Settings")]
    public bool cursorLocked = true;
    public bool cursorInputForLook = true;

    // Called by PlayerInput via UnityEvents or SendMessages
    public void Move(InputAction.CallbackContext context)
    {
        move = context.ReadValue<Vector2>();
    }

    // Sprint stops when you've stood still for Sprint Stop Delay, counted from the later of when you stopped and when
    // you clicked it on, so a click just before you push the stick still counts.
    private void Update()
    {
        _stillFor = move == Vector2.zero ? _stillFor + Time.unscaledDeltaTime : 0f;
        if (sprintActive && _stillFor >= sprintStopDelay && Time.unscaledTime - _sprintToggledAt >= sprintStopDelay)
            sprintActive = false;
        sprint = sprintActive;
    }

    public void Look(InputAction.CallbackContext context){
        if (context.control != null){
            var tracker = InputDeviceTracker.Instance;
            if (tracker != null){
                if (context.control.device is Mouse || context.control.device is Keyboard)
                    tracker.NotifyScheme(ControlScheme.MouseKeyboard);
                else if (context.control.device is Gamepad)
                    tracker.NotifyScheme(ControlScheme.Gamepad);
                else
                    tracker.NotifyScheme(ControlScheme.Unknown);
            }
        }

        if (cursorInputForLook){
            look = context.ReadValue<Vector2>();
        }
        else
            look = Vector2.zero;
    }

    public void Jump(InputAction.CallbackContext context){
        jump = context.performed;
    }

    public void Sprint(InputAction.CallbackContext context){
        if (context.canceled) _sprintReleasedAt = Time.unscaledTime;
        if (context.performed && Time.unscaledTime - _sprintReleasedAt >= sprintReleaseBounce){
            sprintActive = !sprintActive;
            _sprintToggledAt = Time.unscaledTime;
        }
        sprint = sprintActive;
    }

    public void Zoom(InputAction.CallbackContext context){
        zoom = context.ReadValueAsButton();
    }

    public void Attack(InputAction.CallbackContext context){
        attack = context.ReadValueAsButton();
    }

    public void Kick(InputAction.CallbackContext context){
        kick = context.performed;
    }

    public void Dash(InputAction.CallbackContext context){
        dash = context.ReadValueAsButton();
    }

    public void Spin(InputAction.CallbackContext context){
        spin = context.performed;
    }

    public void SwitchWeaponLeft(InputAction.CallbackContext context){
        if (context.performed)
            switchWeaponLeft = true;
    }

    public void SwitchWeaponRight(InputAction.CallbackContext context){
        if (context.performed)
            switchWeaponRight = true;
    }

    private void OnApplicationFocus(bool hasFocus){
        SetCursorState(cursorLocked);
    }

    private void SetCursorState(bool newState){
        Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
    }
}
