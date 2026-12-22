using UnityEngine;

// Keeps the crowd inside the frame budget without emptying the stands.
//
// The full bowl is about 140k static triangles spread over the four stands and four corners. Unity
// already frustum-culls the sections behind the camera, so a normal frame pays for roughly half of
// that. On the reduced tier the upper corner bands are hidden as well, which is the least visible
// part of the crowd from every camera angle the game uses.
public class CrowdQuality : MonoBehaviour
{
    public GameObject[] extraWhenHigh;

    bool _applied;
    bool _high;

    void Update()
    {
        bool high = HighTier();
        if (_applied && high == _high) return;
        _applied = true;
        _high = high;
        if (extraWhenHigh == null) return;
        for (int i = 0; i < extraWhenHigh.Length; i++)
            if (extraWhenHigh[i] != null) extraWhenHigh[i].SetActive(high);
        Debug.Log("[Presentation] crowd tier=" + (high ? "full" : "reduced") + " hiddenGroups=" + (high ? 0 : extraWhenHigh.Length));
    }

    // The quality levels are named by FootballBuilder: the last one is "High".
    static bool HighTier()
    {
        return QualitySettings.GetQualityLevel() >= QualitySettings.names.Length - 1;
    }
}
