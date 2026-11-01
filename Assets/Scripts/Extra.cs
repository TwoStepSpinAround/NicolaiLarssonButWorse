using System.Collections.Generic;
using UnityEngine;

// A duplicate of the player. While Shift is held it stays put as a solid block you can stand on;
// once activated it copies the player's movement commands.
[RequireComponent(typeof(BoxMover))]
public class Extra : MonoBehaviour
{
    public Material ghostMaterial;
    public Material solidMaterial;

    public bool IsActive { get; private set; }
    public BoxMover Mover { get; private set; }

    Rigidbody body;
    Collider box;
    Renderer rend;
    readonly List<Collider> ignored = new List<Collider>();

    void Awake()
    {
        Mover = GetComponent<BoxMover>();
        body = GetComponent<Rigidbody>();
        box = GetComponent<Collider>();
        rend = GetComponent<Renderer>();

        body.isKinematic = true;
        if (ghostMaterial != null) rend.sharedMaterial = ghostMaterial;

        // The extra spawns inside the player. Let them pass through each other until
        // they have moved apart, so the player can walk out and then climb on top.
        foreach (var hit in Physics.OverlapBox(transform.position, transform.localScale * 0.5f, transform.rotation))
        {
            if (hit == box || hit.GetComponent<BoxMover>() == null) continue;
            Physics.IgnoreCollision(box, hit, true);
            ignored.Add(hit);
        }
    }

    public void Activate()
    {
        IsActive = true;
        if (solidMaterial != null) rend.sharedMaterial = solidMaterial;
        body.isKinematic = false;
    }

    void FixedUpdate()
    {
        for (int i = ignored.Count - 1; i >= 0; i--)
        {
            var other = ignored[i];
            if (other != null)
            {
                Bounds shrunk = box.bounds;
                shrunk.Expand(-0.02f);
                if (shrunk.Intersects(other.bounds)) continue;
                Physics.IgnoreCollision(box, other, false);
            }
            ignored.RemoveAt(i);
        }
    }
}
