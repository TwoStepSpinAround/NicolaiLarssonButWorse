using UnityEngine;

// The player's reflection on the far side of a mirror. It receives the same movement commands as the
// player, flipped across the mirror plane: walk toward the mirror and it walks toward the mirror too.
// It is solid and presses buttons, but it never carries extras over: extras are not in the mirror.
// Walls that stop only one of you let you shift your reflection out of step.
[RequireComponent(typeof(BoxMover))]
public class Reflection : MonoBehaviour
{
    public Vector3 mirrorPoint = Vector3.zero;
    public Vector3 mirrorNormal = Vector3.right;

    public BoxMover Mover { get; private set; }
    Rigidbody body;

    void Awake()
    {
        Mover = GetComponent<BoxMover>();
        body = GetComponent<Rigidbody>();
    }

    public Vector3 ReflectDirection(Vector3 direction)
    {
        Vector3 n = mirrorNormal.normalized;
        return direction - 2f * Vector3.Dot(direction, n) * n;
    }

    public Vector3 ReflectPoint(Vector3 point)
    {
        Vector3 n = mirrorNormal.normalized;
        return point - 2f * Vector3.Dot(point - mirrorPoint, n) * n;
    }

    // Puts the reflection exactly opposite the player, e.g. once the elevator has arrived.
    public void SnapToMirrorOf(Vector3 playerPosition)
    {
        Vector3 target = ReflectPoint(playerPosition);
        transform.position = target;
        body.position = target;
    }

    public void Freeze()
    {
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
    }

    public void Unfreeze()
    {
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.linearVelocity = Vector3.zero;
    }
}
