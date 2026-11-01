using UnityEngine;

// A platform (or gate) that slides down while lowered and back up when released.
// Kinematic so it pushes and carries the player and extras properly.
[RequireComponent(typeof(Rigidbody))]
public class MovingPlatform : MonoBehaviour
{
    public Vector3 loweredOffset = new Vector3(0f, -5f, 0f);
    public float speed = 4f;

    Rigidbody body;
    Vector3 raisedPosition;
    bool lowered;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        raisedPosition = body.position;
    }

    public void SetLowered(bool value)
    {
        lowered = value;
    }

    void FixedUpdate()
    {
        Vector3 target = lowered ? raisedPosition + loweredOffset : raisedPosition;
        body.MovePosition(Vector3.MoveTowards(body.position, target, speed * Time.fixedDeltaTime));
    }
}
