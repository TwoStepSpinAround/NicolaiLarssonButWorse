using System.Collections.Generic;
using UnityEngine;

// An orange field that flips any extra passing through it: an inverted extra moves the opposite way
// to you (you walk north, it walks south). Passing through again flips it back. The player is unaffected.
public class InverterField : MonoBehaviour
{
    // A box has two colliders, so count how many of each extra's colliders are inside
    // and flip only when it first enters.
    readonly Dictionary<Extra, int> inside = new Dictionary<Extra, int>();

    void OnTriggerEnter(Collider other)
    {
        var extra = other.GetComponent<Extra>();
        if (extra == null) return;

        inside.TryGetValue(extra, out int count);
        if (count == 0) extra.ToggleInverted();
        inside[extra] = count + 1;
    }

    void OnTriggerExit(Collider other)
    {
        var extra = other.GetComponent<Extra>();
        if (extra == null || !inside.TryGetValue(extra, out int count)) return;

        if (count <= 1) inside.Remove(extra);
        else inside[extra] = count - 1;
    }
}
