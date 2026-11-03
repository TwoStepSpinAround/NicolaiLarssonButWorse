using UnityEngine;

// Freezing mist. Everything standing in it slowly freezes (see Frost).
public class FreezeZone : MonoBehaviour
{
    void OnTriggerStay(Collider other)
    {
        var frost = other.GetComponentInParent<Frost>();
        if (frost != null) frost.Chill();
    }
}
