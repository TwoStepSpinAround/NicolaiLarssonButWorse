using UnityEngine;

// Physics movement shared by the player and its extras, so they react identically to the same commands.
// Runs before other scripts so the colliders are set up before Extra looks at them.
[RequireComponent(typeof(Rigidbody))]
[DefaultExecutionOrder(-100)]
public class BoxMover : MonoBehaviour
{
    public float moveSpeed = 6f;
    public float jumpForce = 6f;
    // A little extra reach so the check still finds the ground when standing on a tilted seesaw.
    public float groundCheckDistance = 0.2f;
    // Extras and the player lose their grip on different kinds of ice (see IceSurface). Set by Extra.
    public bool isExtra;
    // Below this speed a slide counts as stopped and the box takes commands again.
    public float iceStopSpeed = 0.5f;

    Rigidbody body;
    bool sliding;
    float airborneUntil;
    // Highest point since last touching the ground, for fall damage.
    float fallStartY = float.NaN;
    bool wasGrounded;
    // The ski lift currently carrying this box, if any.
    SkiLift riding;

    // Zero friction so boxes slide down walls instead of sticking to them while pushing into them.
    // Movement sets the horizontal velocity directly every physics step, so boxes still stop dead on the ground.
    static PhysicsMaterial frictionless;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        if (frictionless == null)
        {
            frictionless = new PhysicsMaterial("Frictionless")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
        }
        AddRoundedFoot();
        foreach (var collider in GetComponents<Collider>())
            collider.sharedMaterial = frictionless;

        // Every box can be chilled by freezing mist.
        if (GetComponent<Frost>() == null) gameObject.AddComponent<Frost>();
    }

    // The floor is built from several boxes, and a hard-edged box sliding across the seam between two
    // of them can catch on the edge as if hitting an invisible wall. The box collider is lifted slightly
    // and a sphere carries the weight underneath, so the box glides over seams. The sphere sits inside
    // the box's footprint, so walls, buttons and stacking still see a plain box.
    void AddRoundedFoot()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null || GetComponent<SphereCollider>() != null) return;

        const float lift = 0.05f;
        box.center = new Vector3(0f, lift * 0.5f, 0f);
        box.size = new Vector3(1f, 1f - lift, 1f);

        var foot = gameObject.AddComponent<SphereCollider>();
        foot.center = Vector3.zero;
        foot.radius = 0.5f;
    }

    // Throws the box into the air (jump pads, launch strips). For a moment it counts as airborne, so a slope
    // or the ground it just left can't cancel the launch, and it keeps its momentum through the air.
    public void Launch(Vector3 velocity)
    {
        body.linearVelocity = velocity;
        airborneUntil = Time.time + 0.25f;
        sliding = true;
    }

    // Call from FixedUpdate. direction is a world-space direction on the ground plane.
    public void Move(Vector3 direction, bool jump)
    {
        if (riding != null)
        {
            Ride();
            return;
        }
        if (body.isKinematic) return;

        bool grounded = GroundCheck(out var ground) && Time.time >= airborneUntil;
        var lift = grounded ? ground.collider.GetComponentInParent<SkiLift>() : null;
        if (lift != null)
        {
            // Hop on: ride kinematically so the cable path isn't blocked by anything.
            riding = lift;
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            Ride();
            return;
        }
        TrackFall(grounded);
        var ice = grounded ? ground.collider.GetComponentInParent<IceSurface>() : null;
        var chute = grounded ? ground.collider.GetComponentInParent<SlideChute>() : null;
        var ski = grounded ? ground.collider.GetComponentInParent<SkiSlope>() : null;
        bool onIce = ice != null && ice.IsSlipperyFor(isExtra);
        Vector3 velocity = body.linearVelocity;
        float flatSpeed = new Vector2(velocity.x, velocity.z).magnitude;

        if (ski != null)
        {
            // Skiing: always downhill at speed, steering sideways only. Following the slope keeps the box on it.
            Vector3 down = ski.slopeDirection.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, new Vector3(down.x, 0f, down.z)).normalized;
            float steer = Vector3.Dot(direction, side);
            body.linearVelocity = down * ski.speed + side * steer * ski.steerSpeed;
            sliding = true;
        }
        else if (chute != null)
        {
            // Chutes push everything straight down; there's no climbing back up.
            body.linearVelocity = chute.slopeDirection.normalized * chute.speed;
            sliding = true;
        }
        else
        {
            // A slide ends when the box is stopped by something or reaches ground it can grip.
            if (sliding && (flatSpeed < iceStopSpeed || (grounded && !onIce))) sliding = false;
            MoveOnFlat(direction, onIce, velocity);
        }

        if (jump && grounded)
        {
            body.linearVelocity = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z);
            body.AddForce(Vector3.up * jumpForce, ForceMode.VelocityChange);
        }
    }

    // Carried along by a ski lift until it reaches the lift's origin, then set down there.
    void Ride()
    {
        Vector3 destination = riding.Destination;
        Vector3 next = Vector3.MoveTowards(body.position, destination, riding.speed * Time.fixedDeltaTime);
        body.MovePosition(next);
        if ((destination - next).sqrMagnitude > 0.0025f) return;

        riding = null;
        body.isKinematic = false;
        body.linearVelocity = Vector3.zero;
        sliding = false;
        fallStartY = destination.y;
        wasGrounded = true;
    }

    // In levels with fall damage, landing after dropping too far kills the box (see LevelManager).
    void TrackFall(bool grounded)
    {
        float y = body.position.y;
        if (float.IsNaN(fallStartY)) fallStartY = y;

        if (grounded)
        {
            var level = LevelManager.Instance;
            if (!wasGrounded && level != null && level.fallDamageHeight > 0f && fallStartY - y > level.fallDamageHeight)
                level.OnFell(gameObject);
            fallStartY = y;
        }
        else
        {
            fallStartY = Mathf.Max(fallStartY, y);
        }
        wasGrounded = grounded;
    }

    void MoveOnFlat(Vector3 direction, bool onIce, Vector3 velocity)
    {
        if (sliding)
        {
            // Keep gliding: no steering, no braking. Jumps still work.
        }
        else if (onIce && direction.sqrMagnitude > 0.01f)
        {
            // Start a slide along the nearest straight line (north/south/east/west), like an ice puzzle.
            Vector3 axis = Mathf.Abs(direction.x) > Mathf.Abs(direction.z)
                ? new Vector3(Mathf.Sign(direction.x), 0f, 0f)
                : new Vector3(0f, 0f, Mathf.Sign(direction.z));
            body.linearVelocity = new Vector3(axis.x * moveSpeed, velocity.y, axis.z * moveSpeed);
            sliding = true;
        }
        else
        {
            Vector3 move = direction * moveSpeed;
            body.linearVelocity = new Vector3(move.x, velocity.y, move.z);
        }
    }

    bool GroundCheck(out RaycastHit hit)
    {
        float halfHeight = transform.localScale.y * 0.5f;
        return Physics.Raycast(transform.position, Vector3.down, out hit, halfHeight + groundCheckDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }
}
