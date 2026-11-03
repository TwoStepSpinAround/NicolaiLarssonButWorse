using UnityEngine;

// The column of air under an icicle. Anything with a BoxMover passing through it sets the icicle off.
public class IcicleSensor : MonoBehaviour
{
    public Icicle icicle;

    void OnTriggerEnter(Collider other)
    {
        if (icicle != null && other.GetComponentInParent<BoxMover>() != null) icicle.Trigger();
    }
}
