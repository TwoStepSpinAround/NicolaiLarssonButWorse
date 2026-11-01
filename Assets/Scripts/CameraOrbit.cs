using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

// Orbits the Cinemachine camera around its target while the right mouse button is held.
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

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        if (mouse.rightButton.wasPressedThisFrame) SetCursorLocked(true);
        if (mouse.rightButton.wasReleasedThisFrame) SetCursorLocked(false);
        if (!mouse.rightButton.isPressed) return;

        Vector2 delta = mouse.delta.ReadValue();

        // ClampValue wraps the horizontal axis around 360 degrees and clamps the vertical one.
        float horizontal = delta.x * horizontalSensitivity;
        orbit.HorizontalAxis.Value = orbit.HorizontalAxis.ClampValue(orbit.HorizontalAxis.Value + horizontal);

        float vertical = delta.y * verticalSensitivity * (invertY ? 1f : -1f);
        orbit.VerticalAxis.Value = orbit.VerticalAxis.ClampValue(orbit.VerticalAxis.Value + vertical);
    }

    void OnDisable()
    {
        SetCursorLocked(false);
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
