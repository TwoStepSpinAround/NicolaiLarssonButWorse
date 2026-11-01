using System.Collections.Generic;
using UnityEngine;

// A floor button that is pressed while the player or an extra stands on it.
// While pressed it lowers its target platform; when released the platform goes back up.
public class PressureButton : MonoBehaviour
{
    public MovingPlatform target;
    public Transform visual;
    public Material releasedMaterial;
    public Material pressedMaterial;
    public float pressDepth = 0.04f;

    readonly HashSet<Collider> pressing = new HashSet<Collider>();
    Vector3 visualUp;
    bool wasPressed;

    void Awake()
    {
        if (visual != null) visualUp = visual.localPosition;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<BoxMover>() != null) pressing.Add(other);
    }

    void OnTriggerExit(Collider other)
    {
        pressing.Remove(other);
    }

    void FixedUpdate()
    {
        pressing.RemoveWhere(c => c == null || !c.enabled);
        bool pressed = pressing.Count > 0;

        if (target != null) target.SetLowered(pressed);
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
