using UnityEngine;

// A wall only extras bump into: the player (and reflections) walk straight through it.
// The opposite of a laser grid. Put it on any object with a collider, e.g. a cube.
[RequireComponent(typeof(Collider))]
public class ExtraWall : MonoBehaviour
{
    void Start()
    {
        var level = LevelManager.Instance;
        if (level == null) return;

        var own = GetComponents<Collider>();
        if (level.player != null) IgnoreAll(own, level.player.GetComponents<Collider>());
        foreach (var reflection in level.reflections)
            if (reflection != null) IgnoreAll(own, reflection.GetComponents<Collider>());
    }

    static void IgnoreAll(Collider[] mine, Collider[] theirs)
    {
        foreach (var a in mine)
            foreach (var b in theirs)
                Physics.IgnoreCollision(a, b, true);
    }
}
