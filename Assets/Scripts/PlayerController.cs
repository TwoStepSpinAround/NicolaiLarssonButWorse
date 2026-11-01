using UnityEngine;
using UnityEngine.InputSystem;

// Reads WASD/Space and drives the player box and every active extra with the same commands.
// Hold Shift to place an extra at the player's position; release Shift to set it moving.
[RequireComponent(typeof(BoxMover))]
public class PlayerController : MonoBehaviour
{
    BoxMover mover;
    Rigidbody body;
    Vector2 moveInput;
    bool jumpRequested;
    Extra heldExtra;

    void Awake()
    {
        mover = GetComponent<BoxMover>();
        body = GetComponent<Rigidbody>();
    }

    // Stops input and physics so the player can ride an elevator platform.
    public void Freeze()
    {
        if (heldExtra != null)
        {
            heldExtra.Activate();
            heldExtra = null;
        }
        moveInput = Vector2.zero;
        jumpRequested = false;
        enabled = false;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
    }

    public void Unfreeze()
    {
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.linearVelocity = Vector3.zero;
        enabled = true;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        moveInput = Vector2.zero;
        if (keyboard.wKey.isPressed) moveInput.y += 1f;
        if (keyboard.sKey.isPressed) moveInput.y -= 1f;
        if (keyboard.dKey.isPressed) moveInput.x += 1f;
        if (keyboard.aKey.isPressed) moveInput.x -= 1f;
        moveInput = Vector2.ClampMagnitude(moveInput, 1f);

        if (keyboard.spaceKey.wasPressedThisFrame) jumpRequested = true;

        var level = LevelManager.Instance;
        if (keyboard.shiftKey.wasPressedThisFrame && heldExtra == null && level != null)
            heldExtra = level.SpawnExtra(transform.position);
        if (keyboard.shiftKey.wasReleasedThisFrame && heldExtra != null)
        {
            heldExtra.Activate();
            heldExtra = null;
        }
    }

    void FixedUpdate()
    {
        Vector3 direction = GetCameraRelativeDirection(moveInput);
        mover.Move(direction, jumpRequested);

        var level = LevelManager.Instance;
        if (level != null)
        {
            foreach (var extra in level.Extras)
            {
                if (extra != null && extra.IsActive) extra.Mover.Move(direction, jumpRequested);
            }
        }

        jumpRequested = false;
    }

    // W moves away from the camera, so controls follow the orbiting camera.
    Vector3 GetCameraRelativeDirection(Vector2 input)
    {
        var cam = Camera.main;
        if (cam == null) return new Vector3(input.x, 0f, input.y);

        Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
        return forward * input.y + right * input.x;
    }
}
