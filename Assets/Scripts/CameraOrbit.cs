using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// Orbits the Cinemachine camera around its target while the right mouse button is held.
// The cursor is hidden and locked to the game window, except while R is held so the HUD can be clicked.
[RequireComponent(typeof(CinemachineOrbitalFollow))]
public class CameraOrbit : MonoBehaviour
{
    public float horizontalSensitivity = 0.2f;
    public float verticalSensitivity = 0.15f;
    public bool invertY = false;

    CinemachineOrbitalFollow orbit;

    void Awake()
    {
        orbit = GetComponent<CinemachineOrbitalFollow>();
    }

    void OnEnable()
    {
        SetCursorVisible(false);
    }

    // Clicking back into the window after alt-tabbing hides the cursor again.
    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) SetCursorVisible(IsShowCursorHeld() || HudUI.ScreenOpen);
    }

    void Update()
    {
        // Menu and win screens own the cursor, and the game is paused while they're open.
        if (HudUI.ScreenOpen) return;

        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.rKey.wasPressedThisFrame) SetCursorVisible(true);
            if (keyboard.rKey.wasReleasedThisFrame) SetCursorVisible(false);
        }

        var mouse = Mouse.current;
        if (mouse == null || !mouse.rightButton.isPressed) return;

        Vector2 delta = mouse.delta.ReadValue();

        // ClampValue wraps the horizontal axis around 360 degrees and clamps the vertical one.
        float horizontal = delta.x * horizontalSensitivity;
        orbit.HorizontalAxis.Value = orbit.HorizontalAxis.ClampValue(orbit.HorizontalAxis.Value + horizontal);

        float vertical = delta.y * verticalSensitivity * (invertY ? 1f : -1f);
        orbit.VerticalAxis.Value = orbit.VerticalAxis.ClampValue(orbit.VerticalAxis.Value + vertical);
    }

    static bool IsShowCursorHeld() => Keyboard.current != null && Keyboard.current.rKey.isPressed;

    static void SetCursorVisible(bool visible)
    {
        Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = visible;
    }
}
