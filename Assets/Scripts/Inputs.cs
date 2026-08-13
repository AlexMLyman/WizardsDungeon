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
    
    [Header("Movement Settings")]
    public bool analogMovement;

    [Header("Mouse Cursor Settings")]
    public bool cursorLocked = true;
    public bool cursorInputForLook = true;

    // Called by PlayerInput via UnityEvents or SendMessages
    public void Move(InputAction.CallbackContext context)
    {
        move = context.ReadValue<Vector2>();
        // If movement stops, disable sprint
        if (move == Vector2.zero)
        {
            sprintActive = false;
        }
        // Update the sprint value, so the controller can read it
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
        if (context.performed){
            sprintActive = !sprintActive;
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
