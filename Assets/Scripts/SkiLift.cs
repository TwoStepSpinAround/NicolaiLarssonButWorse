using UnityEngine;

// A ski lift (like a drag lift or magic carpet): anything that steps onto this surface is picked up and
// carried back to the lift's origin, then set down there. Riders can't steer or get off on the way, and
// the ride passes through anything in between, like a cable overhead.
//
// `origin` is a world position: where the rider's centre ends up, so about half a unit above the ground
// there. Drag the yellow handle in the Scene view to move it. When the component is added it starts at
// the high end of the object, just above its surface.
[RequireComponent(typeof(Collider))]
public class SkiLift : MonoBehaviour
{
    public Vector3 origin;
    public float speed = 6f;

    public Vector3 Destination => origin;

    void Reset()
    {
        // Start at whichever end of the long (Z) axis is higher.
        Vector3 size = transform.lossyScale;
        Vector3 end = transform.forward * (size.z * 0.5f);
        if (end.y < 0f) end = -end;
        origin = transform.position + end + Vector3.up * (size.y * 0.5f + 0.6f);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position + Vector3.up * (transform.lossyScale.y * 0.5f + 0.6f), origin);
        Gizmos.DrawWireCube(origin, Vector3.one);
    }
}
