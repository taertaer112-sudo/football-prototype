using UnityEngine;

// Slow television-style pan across the pitch.
public class BroadcastCamera : MonoBehaviour
{
    public Transform lookTarget;
    public float panAmplitude = 6f;
    public float panSpeed = 0.12f;
    public float baseHeight = 21f;
    public float baseDistance = 46f;
    Vector3 startPos;

    void Start() { startPos = transform.position; if (lookTarget != null) transform.LookAt(lookTarget.position); }

    void LateUpdate()
    {
        float x = Mathf.Sin(Time.time * panSpeed) * panAmplitude;
        transform.position = new Vector3(startPos.x + x, baseHeight, startPos.z - baseDistance * 0.0f);
        if (lookTarget != null) transform.LookAt(lookTarget.position + new Vector3(x * 0.25f, 0f, 0f));
    }
}
