using UnityEngine;

// The warmth around a fire. Standing in it thaws a chilled box quickly (see Frost).
public class HeatZone : MonoBehaviour
{
    void OnTriggerStay(Collider other)
    {
        var frost = other.GetComponentInParent<Frost>();
        if (frost != null) frost.Warm();
    }
}
