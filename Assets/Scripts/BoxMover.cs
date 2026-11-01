using UnityEngine;

// Physics movement shared by the player and its extras, so they react identically to the same commands.
[RequireComponent(typeof(Rigidbody))]
public class BoxMover : MonoBehaviour
{
    public float moveSpeed = 6f;
    public float jumpForce = 6f;
    // A little extra reach so the check still finds the ground when standing on a tilted seesaw.
    public float groundCheckDistance = 0.2f;

    Rigidbody body;

    // Zero friction so boxes slide down walls instead of sticking to them while pushing into them.
    // Movement sets the horizontal velocity directly every physics step, so boxes still stop dead on the ground.
    static PhysicsMaterial frictionless;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        if (frictionless == null)
        {
            frictionless = new PhysicsMaterial("Frictionless")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
        }
        GetComponent<Collider>().sharedMaterial = frictionless;
    }

    // Call from FixedUpdate. direction is a world-space direction on the ground plane.
    public void Move(Vector3 direction, bool jump)
    {
        if (body.isKinematic) return;

        Vector3 move = direction * moveSpeed;
        body.linearVelocity = new Vector3(move.x, body.linearVelocity.y, move.z);

        if (jump && IsGrounded())
        {
            body.linearVelocity = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
            body.AddForce(Vector3.up * jumpForce, ForceMode.VelocityChange);
        }
    }

    bool IsGrounded()
    {
        float halfHeight = transform.localScale.y * 0.5f;
        return Physics.Raycast(transform.position, Vector3.down, halfHeight + groundCheckDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }
}
