using UnityEngine;

// A glowing field the player can walk through. Any extra that touches it dissolves
// and is given back, so the next test chamber starts with a full set of extras.
public class ExtraField : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        var extra = other.GetComponent<Extra>();
        if (extra != null) LevelManager.Instance?.RemoveExtra(extra);
    }
}
