using System.Collections.Generic;
using UnityEngine;

// A duplicate of the player. While Shift is held it stays put as a solid block you can stand on;
// once activated it copies the player's movement commands.
[RequireComponent(typeof(BoxMover))]
public class Extra : MonoBehaviour
{
    public Material ghostMaterial;
    public Material solidMaterial;

    public Color invertedTint = new Color(1f, 0.55f, 0.15f);

    // Moving and taking the player's commands (not held, not frozen).
    public bool IsActive { get; private set; }
    // Frozen solid by freezing mist: a fixed block of ice from now on.
    public bool Frozen { get; private set; }
    public BoxMover Mover { get; private set; }
    // Moves opposite to the player after passing through an inverter field.
    public bool Inverted { get; private set; }
    // The player's input step when this extra started moving; echoes replay from here.
    public int ActivatedStep { get; private set; }

    Rigidbody body;
    Collider[] ownColliders;
    Renderer rend;
    MaterialPropertyBlock tint;
    readonly List<Collider> ignored = new List<Collider>();

    void Awake()
    {
        Mover = GetComponent<BoxMover>();
        Mover.isExtra = true;
        body = GetComponent<Rigidbody>();
        ownColliders = GetComponents<Collider>();
        rend = GetComponent<Renderer>();

        body.isKinematic = true;
        if (ghostMaterial != null) rend.sharedMaterial = ghostMaterial;

        // The extra spawns inside the player. Let them pass through each other until
        // they have moved apart, so the player can walk out and then climb on top.
        foreach (var hit in Physics.OverlapBox(transform.position, transform.localScale * 0.5f, transform.rotation))
        {
            if (hit.attachedRigidbody == body || hit.GetComponent<BoxMover>() == null) continue;
            SetIgnored(hit, true);
            ignored.Add(hit);
        }
    }

    public void Activate(int inputStep = 0)
    {
        if (Frozen) return;
        IsActive = true;
        ActivatedStep = inputStep;
        if (solidMaterial != null) rend.sharedMaterial = solidMaterial;
        body.isKinematic = false;
    }

    // Frozen by freezing mist: stops for good and becomes a solid block that walls, buttons and stacking treat like ice.
    public void FreezeSolid()
    {
        Frozen = true;
        IsActive = false;
        if (solidMaterial != null) rend.sharedMaterial = solidMaterial;
        body.linearVelocity = Vector3.zero;
        body.isKinematic = true;
    }

    // Flips direction and turns orange (or back), so you can see which extras are inverted.
    public void ToggleInverted()
    {
        Inverted = !Inverted;
        tint ??= new MaterialPropertyBlock();
        rend.GetPropertyBlock(tint);
        if (Inverted) tint.SetColor("_BaseColor", invertedTint);
        else tint.Clear();
        rend.SetPropertyBlock(tint);
    }

    void FixedUpdate()
    {
        for (int i = ignored.Count - 1; i >= 0; i--)
        {
            var other = ignored[i];
            if (other != null)
            {
                Bounds shrunk = OwnBounds();
                shrunk.Expand(-0.02f);
                if (shrunk.Intersects(other.bounds)) continue;
                SetIgnored(other, false);
            }
            ignored.RemoveAt(i);
        }
    }

    void SetIgnored(Collider other, bool ignore)
    {
        foreach (var own in ownColliders)
            Physics.IgnoreCollision(own, other, ignore);
    }

    Bounds OwnBounds()
    {
        Bounds bounds = ownColliders[0].bounds;
        for (int i = 1; i < ownColliders.Length; i++) bounds.Encapsulate(ownColliders[i].bounds);
        return bounds;
    }
}
