using UnityEngine;
using UnityEngine.UI;

// On-screen frame-rate readout: smoothed FPS plus the active quality tier.
public class FpsCounter : MonoBehaviour
{
    public Text label;
    public float smoothing = 0.9f;
    float fps;
    float acc;
    int frames;

    void Update()
    {
        acc += Time.unscaledDeltaTime;
        frames++;
        if (acc >= 0.25f)
        {
            float inst = frames / acc;
            fps = fps <= 0f ? inst : Mathf.Lerp(fps, inst, 1f - smoothing);
            acc = 0f; frames = 0;
            if (label != null)
                label.text = string.Format("{0:0} FPS  |  {1}", fps, QualitySettings.names[QualitySettings.GetQualityLevel()]);
        }
    }
}
