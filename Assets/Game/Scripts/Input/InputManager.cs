using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using static GameInputAction;

public class InputManager : MonoBehaviour, IPlayerActions
{
    public UnityEvent<Vector2> OnMoveInput;
    public UnityEvent<bool> OnSprintInput;
    public UnityEvent OnInteractInput;
    public UnityEvent OnFlashlightInput;
    private GameInputAction _inputAction;

    public void OnFlashlight(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            OnFlashlightInput?.Invoke();
        }
    }

    public void OnInteract(InputAction.CallbackContext context) 
    { 
        if (context.performed) 
        { 
            OnInteractInput?.Invoke(); 
        } 
    }

    public void OnMove(InputAction.CallbackContext context)
    { 
        OnMoveInput?.Invoke(context.ReadValue<Vector2>());
    }

    public void OnSprint(InputAction.CallbackContext context)
    {
        if (context.performed) 
        { 
            OnSprintInput?.Invoke(true); 
        } 
        else if (context.canceled) 
        { 
            OnSprintInput?.Invoke(false); 
        }
    }

    private void Awake() 
    { 
        _inputAction = new GameInputAction(); 
        _inputAction.Enable();
        _inputAction.Player.Enable();
        _inputAction.Player.SetCallbacks(this); 
    }

}
