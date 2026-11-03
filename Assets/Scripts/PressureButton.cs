using System.Collections.Generic;
using UnityEngine;

// A floor button that is pressed while enough weight stands on it: the player, extras, reflections, crates
// or anything marked with ButtonWeight (like a fallen icicle).
// Each box or crate counts as one weight; heavy buttons need several (e.g. a crate plus an extra).
// While pressed it activates its target platform (several buttons can share one target).
public class PressureButton : MonoBehaviour
{
    public MovingPlatform target;
    public int requiredWeight = 1;
    public Transform visual;
    public Material releasedMaterial;
    public Material pressedMaterial;
    public float pressDepth = 0.04f;

    readonly HashSet<Collider> pressing = new HashSet<Collider>();
    readonly HashSet<Rigidbody> weights = new HashSet<Rigidbody>();
    Vector3 visualUp;
    bool wasPressed;

    void Awake()
    {
        if (visual != null) visualUp = visual.localPosition;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<BoxMover>() != null || other.GetComponent<Crate>() != null || other.GetComponent<ButtonWeight>() != null)
            pressing.Add(other);
    }

    void OnTriggerExit(Collider other)
    {
        pressing.Remove(other);
    }

    void FixedUpdate()
    {
        pressing.RemoveWhere(c => c == null || !c.enabled);

        // A box has two colliders (body and foot), so count bodies, not colliders.
        weights.Clear();
        foreach (var c in pressing)
            if (c.attachedRigidbody != null) weights.Add(c.attachedRigidbody);
        bool pressed = weights.Count >= requiredWeight;

        if (target != null) target.SetPressed(this, pressed);
        if (pressed == wasPressed) return;
        wasPressed = pressed;

        if (visual != null)
        {
            visual.localPosition = visualUp + (pressed ? Vector3.down * pressDepth : Vector3.zero);
            var mat = pressed ? pressedMaterial : releasedMaterial;
            if (mat != null) visual.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
