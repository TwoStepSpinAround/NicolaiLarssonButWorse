using UnityEngine;

// A hanging icicle. When anything walks or slides underneath (see IcicleSensor) it shakes for a moment,
// then drops and crushes whatever is below: the player has to restart, extras are lost.
// Once it lands it stays as a solid block of ice that stops sliding boxes and is heavy enough to hold a
// button down. Icicles that land on a chute shatter instead, so they never block the way down.
public class Icicle : MonoBehaviour
{
    public Transform spike;
    public float warnTime = 0.6f;
    public float fallAcceleration = 30f;

    enum State { Hanging, Warning, Falling, Landed }

    State state;
    float timer;
    float speed;
    Vector3 hangPosition;
    BoxCollider spikeCollider;
    float groundHeight;
    bool shattersOnLanding;

    void Awake()
    {
        hangPosition = spike.localPosition;
        spikeCollider = spike.GetComponent<BoxCollider>();
        spikeCollider.enabled = false;

        // Work out where it will land.
        Vector3 tip = SpikeCenter() + Vector3.down * HalfExtents().y;
        if (Physics.Raycast(tip, Vector3.down, out var hit, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            groundHeight = hit.point.y;
            shattersOnLanding = hit.collider.GetComponentInParent<SlideChute>() != null;
        }
        else
        {
            groundHeight = -100f;
        }
    }

    public void Trigger()
    {
        if (state != State.Hanging) return;
        state = State.Warning;
        timer = warnTime;
    }

    void Update()
    {
        if (state != State.Warning) return;

        // Rattle in place as a warning.
        timer -= Time.deltaTime;
        Vector2 jitter = Random.insideUnitCircle * 0.06f;
        spike.localPosition = hangPosition + new Vector3(jitter.x, 0f, jitter.y);
        if (timer <= 0f)
        {
            spike.localPosition = hangPosition;
            state = State.Falling;
        }
    }

    void FixedUpdate()
    {
        if (state != State.Falling) return;

        speed += fallAcceleration * Time.fixedDeltaTime;
        spike.position += Vector3.down * speed * Time.fixedDeltaTime;

        // Crush anything it falls on.
        var level = LevelManager.Instance;
        foreach (var hit in Physics.OverlapBox(SpikeCenter(), HalfExtents(), spike.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (level != null && hit.attachedRigidbody != null) level.Crush(hit.attachedRigidbody.gameObject);
        }

        float bottom = SpikeCenter().y - HalfExtents().y;
        if (bottom <= groundHeight) Land(groundHeight - bottom);
    }

    void Land(float correction)
    {
        state = State.Landed;
        if (shattersOnLanding)
        {
            Destroy(spike.gameObject);
            return;
        }
        spike.position += Vector3.up * correction;
        spikeCollider.enabled = true;
    }

    Vector3 SpikeCenter() => spike.TransformPoint(spikeCollider.center);
    Vector3 HalfExtents() => Vector3.Scale(spikeCollider.size, spike.lossyScale) * 0.5f;
}
