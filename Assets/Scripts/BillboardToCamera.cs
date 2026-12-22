using UnityEngine;

/// <summary>
/// Turns a small quad so its face looks at the camera while it stays pinned to the bone it hangs on.
/// The shirt number uses this so it stays readable from the broadcast camera, without floating in the
/// world the way a free label does.
/// </summary>
public class BillboardToCamera : MonoBehaviour
{
    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);
    }
}
