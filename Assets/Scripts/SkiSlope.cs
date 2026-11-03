using UnityEngine;

// A ski run. On it you always ski downhill at speed and can't stop, but you can steer to the sides.
// Extras ski too, copying your steering.
public class SkiSlope : MonoBehaviour
{
    // Direction along the surface, pointing downhill.
    public Vector3 slopeDirection = Vector3.forward;
    public float speed = 9f;
    public float steerSpeed = 5f;
}
