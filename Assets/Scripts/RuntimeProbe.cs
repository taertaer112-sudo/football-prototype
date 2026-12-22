using UnityEngine;
using UnityEngine.Rendering;
using System.Collections;
using System.IO;
using System.Text;

// Behavioural probe for the graphics tiers and the stands LOD.
// Runs inside the real built player when it is launched with "-probe -tier high|mobile":
// it applies the tier through the same QualitySelector the settings menu uses, logs what the
// renderer actually reports, counts the seat rows that survive the LOD at two camera distances
// and saves one screenshot per tier. Nothing here changes gameplay; without the flag it is inert.
public class RuntimeProbe : MonoBehaviour
{
    static string Arg(string name)
    {
        string[] a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++)
            if (a[i] == name) return a[i + 1];
        return null;
    }

    void Start()
    {
        if (Arg("-probe") == null) return;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        string outDir = "/tmp/proj/out/probe";
        Directory.CreateDirectory(outDir);
        string tier = Arg("-tier") ?? "high";
        var sb = new StringBuilder();

        sb.AppendLine("device=" + SystemInfo.deviceModel + " gpu=" + SystemInfo.graphicsDeviceName);
        sb.AppendLine("cpu=" + SystemInfo.processorCount + " cores ram=" + SystemInfo.systemMemorySize + "MB");
        sb.AppendLine("requested tier=" + tier);

        var qs = QualitySelector.Instance;
        sb.AppendLine("QualitySelector present=" + (qs != null));
        if (qs != null) qs.SetTier(tier);

        // let the pipeline switch settle and the benchmark finish
        for (int i = 0; i < 90; i++) yield return null;

        var rpa = QualitySettings.renderPipeline;
        sb.AppendLine("renderPipeline=" + (rpa != null ? rpa.name : "none"));
        sb.AppendLine("shadowDistance=" + QualitySettings.shadowDistance.ToString("0.0"));
        sb.AppendLine("shadowCascades=" + QualitySettings.shadowCascades);
        sb.AppendLine("shadowResolution=" + QualitySettings.shadowResolution);
        sb.AppendLine("antiAliasing=" + QualitySettings.antiAliasing);
        sb.AppendLine("globalTextureMipmapLimit=" + QualitySettings.globalTextureMipmapLimit);
        sb.AppendLine("lodBias=" + QualitySettings.lodBias);
        sb.AppendLine("qualityLevel=" + QualitySettings.GetQualityLevel());
        sb.AppendLine("measuredBenchmarkFps=" + QualitySelector.MeasuredFps);
        sb.AppendLine("resolvedHighTier=" + QualitySelector.IsHighTier);

        // --- LOD behaviour: seat rows must be drawn near the stands and skipped far away
        Camera cam = Camera.main;
        Renderer[] all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        int seatTotal = 0;
        foreach (var r in all) if (r.gameObject.name.StartsWith("SeatRow")) seatTotal++;
        sb.AppendLine("seatRowRenderersTotal=" + seatTotal);

        if (cam != null)
        {
            Vector3 original = cam.transform.position;
            Vector3 near = new Vector3(0f, 6f, 20f);
            Vector3 far = new Vector3(0f, 6f, 240f);
            cam.transform.position = near;
            for (int i = 0; i < 5; i++) yield return null;
            sb.AppendLine("seatRowsEnabled_near20m=" + CountEnabledSeatRows());
            cam.transform.position = far;
            for (int i = 0; i < 5; i++) yield return null;
            sb.AppendLine("seatRowsEnabled_far240m=" + CountEnabledSeatRows());
            cam.transform.position = original;
            for (int i = 0; i < 5; i++) yield return null;
            sb.AppendLine("seatRowsEnabled_afterReturn=" + CountEnabledSeatRows());
        }

        // --- frame rate over 60 frames at this tier
        int frames = 60;
        float t0 = Time.realtimeSinceStartup;
        for (int i = 0; i < frames; i++) yield return null;
        float dt = Time.realtimeSinceStartup - t0;
        sb.AppendLine("fps60frames=" + Mathf.RoundToInt(frames / Mathf.Max(0.0001f, dt)));

        // --- screenshot as the visual evidence of the applied tier
        string shot = outDir + "/tier_" + tier + ".png";
        if (cam != null)
        {
            var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(shot, tex.EncodeToPNG());
        }
        sb.AppendLine("screenshot=" + shot + " exists=" + File.Exists(shot));

        File.WriteAllText(outDir + "/probe_" + tier + ".txt", sb.ToString());
        Debug.Log("[Probe]\n" + sb.ToString());
        yield return new WaitForSeconds(0.2f);
        Application.Quit();
    }

    static int CountEnabledSeatRows()
    {
        int n = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.gameObject.name.StartsWith("SeatRow") && r.enabled && r.gameObject.activeInHierarchy) n++;
        return n;
    }
}
