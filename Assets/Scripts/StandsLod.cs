using UnityEngine;

// Cheap distance LOD for the stands: the individual seat rows are only drawn when the
// camera is close. Far away the concrete rake and roof still read as a stand, so the
// thousands of seat meshes are skipped entirely.
public class StandsLod : MonoBehaviour
{
    public float seatRowDistance = 85f;
    Renderer[] seatRows;
    bool shown = true;

    void Awake()
    {
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (r.gameObject.name.StartsWith("SeatRow")) list.Add(r);
        seatRows = list.ToArray();
        Debug.Log("[StandsLod] seat row renderers=" + seatRows.Length);
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null || seatRows == null) return;
        bool close = (cam.transform.position - transform.position).sqrMagnitude < seatRowDistance * seatRowDistance;
        if (close == shown) return;
        shown = close;
        for (int i = 0; i < seatRows.Length; i++)
            if (seatRows[i] != null) seatRows[i].enabled = close;
    }
}
