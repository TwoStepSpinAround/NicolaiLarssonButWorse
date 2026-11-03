using UnityEngine;

// A start or end platform that works like an elevator.
// The end platform has a trigger on top and tells the LevelManager when the player is standing on it.
public class ElevatorPlatform : MonoBehaviour
{
    public bool isExit;
    public float speed = 5f;
    // How far the player's feet may be from the platform's top surface and still count as standing on it.
    public float standTolerance = 0.1f;

    void OnTriggerStay(Collider other)
    {
        if (!isExit) return;

        var player = other.GetComponent<PlayerController>();
        if (player == null || !player.enabled) return;

        // Only count it once the player has actually landed, not while flying over it.
        var body = other.attachedRigidbody;
        if (body != null && Mathf.Abs(body.linearVelocity.y) > 0.05f) return;

        if (!IsStandingOnTop(other)) return;

        LevelManager.Instance?.ReachExit(this);
    }

    // Feet resting on the top surface and the player's center over the platform,
    // so touching or sliding along the side of the platform never counts.
    bool IsStandingOnTop(Collider player)
    {
        Bounds top = GetComponent<Renderer>().bounds;
        Bounds feet = player.bounds;

        bool onSurface = Mathf.Abs(feet.min.y - top.max.y) <= standTolerance;
        bool overPlatform = feet.center.x > top.min.x && feet.center.x < top.max.x
            && feet.center.z > top.min.z && feet.center.z < top.max.z;
        return onSurface && overPlatform;
    }
}
