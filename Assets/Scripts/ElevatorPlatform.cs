using UnityEngine;

// A start or end platform that works like an elevator.
// The end platform has a trigger on top and tells the LevelManager when the player has landed on it.
public class ElevatorPlatform : MonoBehaviour
{
    public bool isExit;
    public float speed = 5f;

    void OnTriggerStay(Collider other)
    {
        if (!isExit) return;

        var player = other.GetComponent<PlayerController>();
        if (player == null || !player.enabled) return;

        // Only count it once the player has actually landed, not while flying over it.
        var body = other.attachedRigidbody;
        if (body != null && Mathf.Abs(body.linearVelocity.y) > 0.05f) return;

        LevelManager.Instance?.ReachExit(this);
    }
}
