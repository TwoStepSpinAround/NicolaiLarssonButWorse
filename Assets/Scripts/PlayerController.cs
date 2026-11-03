using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Reads WASD/Space and drives the player box and every active extra with the same commands.
// Hold Shift to place an extra at the player's position; release Shift to set it moving.
// Depending on the level's rules, extras can be inverted (move opposite), be echoes (replay your moves
// a few seconds late), and E/Q swap places with your newest moving extra / your reflection.
[RequireComponent(typeof(BoxMover))]
public class PlayerController : MonoBehaviour
{
    BoxMover mover;
    Rigidbody body;
    Vector2 moveInput;
    bool jumpRequested;
    Extra heldExtra;

    // Every physics step's command, so echo extras can replay them later.
    readonly List<(Vector3 direction, bool jump)> history = new List<(Vector3, bool)>();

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
            heldExtra.Activate(history.Count);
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
        if (keyboard == null || HudUI.ScreenOpen) return;

        moveInput = Vector2.zero;
        if (keyboard.wKey.isPressed) moveInput.y += 1f;
        if (keyboard.sKey.isPressed) moveInput.y -= 1f;
        if (keyboard.dKey.isPressed) moveInput.x += 1f;
        if (keyboard.aKey.isPressed) moveInput.x -= 1f;
        moveInput = Vector2.ClampMagnitude(moveInput, 1f);

        if (keyboard.spaceKey.wasPressedThisFrame) jumpRequested = true;

        var level = LevelManager.Instance;
        if (level == null) return;

        if (keyboard.shiftKey.wasPressedThisFrame && heldExtra == null)
        {
            var extra = level.SpawnExtra(transform.position);
            if (extra != null)
            {
                if (level.holdExtras) heldExtra = extra;
                else extra.Activate(history.Count);
            }
        }
        if (keyboard.shiftKey.wasReleasedThisFrame && heldExtra != null)
        {
            heldExtra.Activate(history.Count);
            heldExtra = null;
        }

        if (level.allowSwap)
        {
            if (keyboard.eKey.wasPressedThisFrame) SwapWithNewestExtra(level);
            if (keyboard.qKey.wasPressedThisFrame && level.reflections.Length > 0 && level.reflections[0] != null)
                SwapPlaces(level.reflections[0].GetComponent<Rigidbody>());
        }
    }

    void FixedUpdate()
    {
        Vector3 direction = GetCameraRelativeDirection(moveInput);
        history.Add((direction, jumpRequested));
        mover.Move(direction, jumpRequested);

        var level = LevelManager.Instance;
        if (level != null)
        {
            int echoSteps = level.echoDelay > 0f ? Mathf.RoundToInt(level.echoDelay / Time.fixedDeltaTime) : 0;
            foreach (var extra in level.Extras)
            {
                if (extra == null || !extra.IsActive) continue;

                Vector3 command = direction;
                bool jump = jumpRequested;
                if (echoSteps > 0)
                {
                    // Replay what the player did echoSteps ago, but nothing from before the echo was sent off.
                    int step = history.Count - 1 - echoSteps;
                    if (step >= extra.ActivatedStep) (command, jump) = history[step];
                    else (command, jump) = (Vector3.zero, false);
                }
                if (extra.Inverted) command = -command;
                extra.Mover.Move(command, jump);
            }
            foreach (var reflection in level.reflections)
            {
                if (reflection != null) reflection.Mover.Move(reflection.ReflectDirection(direction), jumpRequested);
            }
        }

        jumpRequested = false;
    }

    // Held extras stay put and can't be swapped with; only extras that are moving count.
    void SwapWithNewestExtra(LevelManager level)
    {
        for (int i = level.Extras.Count - 1; i >= 0; i--)
        {
            var extra = level.Extras[i];
            if (extra != null && extra.IsActive)
            {
                SwapPlaces(extra.GetComponent<Rigidbody>());
                return;
            }
        }
    }

    void SwapPlaces(Rigidbody other)
    {
        Vector3 mine = body.position;
        Vector3 theirs = other.position;

        body.position = theirs;
        transform.position = theirs;
        other.position = mine;
        other.transform.position = mine;

        body.linearVelocity = Vector3.zero;
        if (!other.isKinematic) other.linearVelocity = Vector3.zero;
        Physics.SyncTransforms();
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
