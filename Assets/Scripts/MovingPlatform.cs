using System.Collections.Generic;
using UnityEngine;

// A platform, gate or lift that slides by loweredOffset while its buttons are pressed and back when released.
// Kinematic so it pushes and carries the player and extras properly.
[RequireComponent(typeof(Rigidbody))]
public class MovingPlatform : MonoBehaviour
{
    // Where it moves to while activated, relative to its start. Down for gates, up for lifts.
    public Vector3 loweredOffset = new Vector3(0f, -5f, 0f);
    public float speed = 4f;
    // How many different buttons must be pressed at the same time.
    public int requiredButtons = 1;
    // Seconds it stays activated after the buttons are released. 0 = closes right away.
    public float stayOpenTime = 0f;

    Rigidbody body;
    Vector3 raisedPosition;
    readonly HashSet<Object> pressedBy = new HashSet<Object>();
    float lastActivatedTime = float.NegativeInfinity;

    public bool IsActivated => pressedBy.Count >= requiredButtons || Time.time - lastActivatedTime < stayOpenTime;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        raisedPosition = body.position;
    }

    public void SetPressed(Object button, bool pressed)
    {
        if (pressed) pressedBy.Add(button);
        else pressedBy.Remove(button);
    }

    void FixedUpdate()
    {
        if (pressedBy.Count >= requiredButtons) lastActivatedTime = Time.time;

        Vector3 target = IsActivated ? raisedPosition + loweredOffset : raisedPosition;
        body.MovePosition(Vector3.MoveTowards(body.position, target, speed * Time.fixedDeltaTime));
    }
}
