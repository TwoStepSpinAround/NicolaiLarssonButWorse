using UnityEngine;

// A steep icy slope. Anything on it slides straight down at a fixed speed and can't climb back up,
// so going down a chute is a one-way trip. Momentum carries on onto slippery ice at the bottom.
public class SlideChute : MonoBehaviour
{
    // Direction along the surface, pointing downhill.
    public Vector3 slopeDirection = Vector3.forward;
    public float speed = 8f;
}
