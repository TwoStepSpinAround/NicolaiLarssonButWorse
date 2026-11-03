using System.Collections.Generic;
using UnityEngine;

// A laser grid: solid for the player, reflections and crates, but extras pass straight through it.
// Walking an extra into it while you are stopped is how you get an extra to the other side.
public class SelectiveBarrier : MonoBehaviour
{
    Collider[] own;
    readonly HashSet<Extra> letThrough = new HashSet<Extra>();

    void Awake()
    {
        own = GetComponents<Collider>();
    }

    void FixedUpdate()
    {
        var level = LevelManager.Instance;
        if (level == null) return;

        foreach (var extra in level.Extras)
        {
            if (extra == null || !letThrough.Add(extra)) continue;
            foreach (var theirs in extra.GetComponents<Collider>())
                foreach (var mine in own)
                    Physics.IgnoreCollision(mine, theirs, true);
        }
    }
}
