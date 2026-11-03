using UnityEngine;

// A pushable crate. The player, extras and reflections can shove it around; it counts as weight on
// buttons and can be climbed on. Like the boxes, it rides on a rounded foot so it doesn't snag on floor seams,
// but keeps normal friction so it stops when nothing is pushing it.
[RequireComponent(typeof(Rigidbody))]
public class Crate : MonoBehaviour
{
    void Awake()
    {
        var body = GetComponent<Rigidbody>();
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        var box = GetComponent<BoxCollider>();
        if (box == null || GetComponent<SphereCollider>() != null) return;

        const float lift = 0.05f;
        box.center = new Vector3(0f, lift * 0.5f, 0f);
        box.size = new Vector3(1f, 1f - lift, 1f);
        var foot = gameObject.AddComponent<SphereCollider>();
        foot.radius = 0.5f;
    }
}
