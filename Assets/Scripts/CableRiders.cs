using UnityEngine;

// Moves a set of hanging handles (T-bars) along a lift cable from start to end, evenly spaced, looping forever.
public class CableRiders : MonoBehaviour
{
    public Vector3 start;
    public Vector3 end;
    public float speed = 3f;
    public Transform[] riders = new Transform[0];

    float travelled;

    void Update()
    {
        float length = Vector3.Distance(start, end);
        if (length < 0.01f || riders.Length == 0) return;

        travelled += speed * Time.deltaTime;
        for (int i = 0; i < riders.Length; i++)
        {
            if (riders[i] == null) continue;
            float along = Mathf.Repeat(travelled + i * length / riders.Length, length);
            riders[i].position = Vector3.Lerp(start, end, along / length);
        }
    }
}
