using UnityEngine;
using UnityEngine.Rendering;
using System.Collections;

// Owns the graphics tier and the frame-rate target.
// The choice is applied immediately, survives a restart (PlayerPrefs) and defaults to Auto,
// which picks a tier from a short on-device benchmark instead of the device name.
public class QualitySelector : MonoBehaviour
{
    public const string TierKey = "gfx.tier";    // auto | high | mobile
    public const string FpsKey = "fps.target";   // auto | 30 | 60 | 120

    public static QualitySelector Instance { get; private set; }
    public static bool IsHighTier { get; private set; }
    public static string TierSetting { get; private set; } = "auto";
    public static string FpsSetting { get; private set; } = "auto";
    public static int MeasuredFps { get; private set; }
    public static bool BenchmarkDone { get; private set; }

    int highLevel = -1, mobileLevel = -1;
    RenderPipelineAsset highAsset, mobileAsset;

    void Awake()
    {
        Instance = this;
        highLevel = FindLevel("High");
        mobileLevel = FindLevel("Mobile");
        if (highLevel < 0) highLevel = QualitySettings.names.Length - 1;
        if (mobileLevel < 0) mobileLevel = 0;
        highAsset = Resources.Load<RenderPipelineAsset>("URP-High");
        mobileAsset = Resources.Load<RenderPipelineAsset>("URP-Mobile");

        TierSetting = PlayerPrefs.GetString(TierKey, "auto");
        FpsSetting = PlayerPrefs.GetString(FpsKey, "auto");
        ApplyTier(TierSetting);
        ApplyFps(FpsSetting);
        StartCoroutine(Benchmark());
    }

    IEnumerator Benchmark()
    {
        // short sample at the cheapest tier so a slow device does not stutter while measuring
        ApplyLevel(false);
        yield return null; yield return null;
        const int frames = 45;
        float t0 = Time.realtimeSinceStartup;
        for (int i = 0; i < frames; i++) yield return null;
        float dt = Time.realtimeSinceStartup - t0;
        MeasuredFps = Mathf.RoundToInt(frames / Mathf.Max(0.001f, dt));
        BenchmarkDone = true;
        Debug.Log("[Quality] benchmark fps=" + MeasuredFps + " cores=" + SystemInfo.processorCount
                  + " ramMB=" + SystemInfo.systemMemorySize + " shader=" + SystemInfo.graphicsShaderLevel);

        if (TierSetting == "auto")
            ApplyTier(MeasuredFps >= 45 ? "high" : "mobile");
        ApplyFps(FpsSetting);
    }

    public void SetTier(string tier)
    {
        TierSetting = tier;
        PlayerPrefs.SetString(TierKey, tier);
        PlayerPrefs.Save();
        ApplyTier(tier);
    }

    public void SetFps(string fps)
    {
        FpsSetting = fps;
        PlayerPrefs.SetString(FpsKey, fps);
        PlayerPrefs.Save();
        ApplyFps(fps);
    }

    void ApplyTier(string tier)
    {
        bool high = tier == "high" || (tier == "auto" && BenchmarkDone && MeasuredFps >= 45);
        if (tier == "auto" && !BenchmarkDone) high = false;   // start cheap, benchmark then decide
        ApplyLevel(high);
    }

    void ApplyLevel(bool high)
    {
        IsHighTier = high;
        QualitySettings.SetQualityLevel(high ? highLevel : mobileLevel, true);
        QualitySettings.renderPipeline = high ? highAsset : mobileAsset;
        // texture-resolution tier: High uses full textures, Mobile drops one mip level
        QualitySettings.masterTextureLimit = high ? 0 : 1;
        Debug.Log("[Quality] tier=" + (high ? "High" : "Mobile") + " setting=" + TierSetting
                  + " measuredFps=" + MeasuredFps);
    }

    void ApplyFps(string fps)
    {
        int target;
        switch (fps)
        {
            case "30": target = 30; break;
            case "60": target = 60; break;
            case "120": target = 120; break;
            default: target = IsHighTier ? 120 : 60; break;
        }
        Application.targetFrameRate = target;
        QualitySettings.vSyncCount = 0;
        Debug.Log("[Quality] targetFrameRate=" + target + " setting=" + fps);
    }

    static int FindLevel(string name)
    {
        string[] names = QualitySettings.names;
        for (int i = 0; i < names.Length; i++)
            if (names[i] == name) return i;
        return -1;
    }
}
