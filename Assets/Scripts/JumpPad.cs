using UnityEngine;

// Launches the player or an extra high into the air when it steps on the pad.
// Steering still works in the air, so hold a direction to fly forward.
public class JumpPad : MonoBehaviour
{
    public float launchSpeed = 12.5f;

    void OnTriggerEnter(Collider other)
    {
        var body = other.attachedRigidbody;
        var mover = other.GetComponent<BoxMover>();
        if (body == null || body.isKinematic || mover == null) return;

        mover.Launch(new Vector3(body.linearVelocity.x, launchSpeed, body.linearVelocity.z));
    }
}
