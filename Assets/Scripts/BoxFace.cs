using UnityEngine;

// Turns the box's face (its eyes) toward the direction it is moving.
// Only the face turns; the box itself stays axis-aligned so it never catches on walls.
public class BoxFace : MonoBehaviour
{
    public Transform face;
    public float turnSpeed = 720f;

    Rigidbody body;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
    }

    void Update()
    {
        if (face == null || body == null || body.isKinematic) return;

        Vector3 flat = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
        if (flat.sqrMagnitude < 0.25f) return;

        // Snap to the four sides of the box so the eyes always sit flat on a face.
        float yaw = Mathf.Round(Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg / 90f) * 90f;
        face.localRotation = Quaternion.RotateTowards(face.localRotation, Quaternion.Euler(0f, yaw, 0f), turnSpeed * Time.deltaTime);
    }
}
