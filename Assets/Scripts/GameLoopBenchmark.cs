using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Measures the game loop on the device it runs on: frame times, the 1% low, and whether the frame
/// that was rendered is actually not black. It writes one line per run to persistentDataPath so the
/// result survives the app being closed, and logs the same line.
/// </summary>
public class GameLoopBenchmark : MonoBehaviour
{
    public float warmupSeconds = 3f;
    public float measureSeconds = 60f;
    public float partialEverySeconds = 10f;
    // Firebase cannot screenshot a Unity surface, so the benchmark takes its own pictures.
    public float[] screenshotSeconds = new float[] { 5f, 20f, 40f, 60f };
    // Two shots of the same player half a second apart: if the two pictures differ, the rig is
    // animating. A single still cannot tell a posed player from a frozen one.
    public float[] closeUpSeconds = new float[] { 8f, 8.5f, 26f, 26.5f };
    int _nextCloseUp;
    public bool forceHighestQuality = true;
    int _nextShot;
    public int sampleWidth = 64;
    public int sampleHeight = 36;

    readonly List<float> _frameMs = new List<float>();
    float _t;
    float _nextPartialAt;
    bool _measuring;
    Camera _cam;
    Texture2D _probe;
    RenderTexture _rt;
    double _lumaSum;
    int _lumaFrames;

    static float _firstFrameAt = -1f;

    void Start()
    {
        if (_firstFrameAt < 0f) _firstFrameAt = Time.realtimeSinceStartup;
        _cam = Camera.main;
        _probe = new Texture2D(sampleWidth, sampleHeight, TextureFormat.RGB24, false);
        _rt = new RenderTexture(sampleWidth, sampleHeight, 0, RenderTextureFormat.Default);
        if (forceHighestQuality && QualitySettings.names != null && QualitySettings.names.Length > 0)
        {
            // Measure the real ceiling, not the tier the device was quietly moved to.
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, true);
        }
        Application.targetFrameRate = 0;   // let the device run free: this measures the ceiling
        QualitySettings.vSyncCount = 0;
        _t = 0f;
    }

    void Update()
    {
        _t += Time.unscaledDeltaTime;

        if (!_measuring && _t >= warmupSeconds) { _measuring = true; _t = 0f; _nextPartialAt = partialEverySeconds; return; }
        if (!_measuring) return;

        _frameMs.Add(Time.unscaledDeltaTime * 1000f);

        // Sample the actual rendered frame every 10th frame: a black screen shows up as near-zero luminance.
        if (_cam != null && _frameMs.Count % 10 == 0)
        {
            RenderTexture previous = _cam.targetTexture;
            _cam.targetTexture = _rt;
            _cam.Render();
            RenderTexture.active = _rt;
            _probe.ReadPixels(new Rect(0, 0, sampleWidth, sampleHeight), 0, 0);
            _probe.Apply();
            Color[] px = _probe.GetPixels();
            double sum = 0;
            for (int i = 0; i < px.Length; i++) sum += 0.2126 * px[i].r + 0.7152 * px[i].g + 0.0722 * px[i].b;
            _lumaSum += sum / px.Length;
            _lumaFrames++;
            _cam.targetTexture = previous;
            RenderTexture.active = null;
        }

        // Firebase Test Lab closes an app in well under a minute, so a single line at the end is a line
        // that is often never written. Every ten seconds the running numbers are logged, so any run that
        // survives long enough produces a number worth reading.
        if (_t >= _nextPartialAt)
        {
            _nextPartialAt += partialEverySeconds;
            Emit("BENCH_PARTIAL t=" + Mathf.FloorToInt(_t) + "s ");
        }

        if (_nextShot < screenshotSeconds.Length && _t >= screenshotSeconds[_nextShot])
        {
            string name = "shot_" + Mathf.FloorToInt(screenshotSeconds[_nextShot]) + "s.png";
            string path = System.IO.Path.Combine(Application.persistentDataPath, name);
            // Captured from the camera that just rendered this frame, so the picture is the frame the
            // device actually drew, at its real resolution.
            bool ok = CaptureTo(path);
            Debug.Log("BENCH_SHOT t=" + Mathf.FloorToInt(screenshotSeconds[_nextShot]) + "s path=" + path + " ok=" + ok);
            if (ok) DumpSmall(_cam, name);
            _nextShot++;
        }

        if (_nextCloseUp < closeUpSeconds.Length && _t >= closeUpSeconds[_nextCloseUp])
        {
            TakeCloseUp(_nextCloseUp);
            _nextCloseUp++;
        }

        if (_t >= measureSeconds) Finish();
    }

    /// <summary>
    /// Photographs one named player from close range. The device's files are pulled by the test run,
    /// and the same frame also goes to logcat as base64 so the picture survives even when files cannot
    /// be pulled off the device.
    /// </summary>
    void TakeCloseUp(int index)
    {
        string name = "closeup_" + index + ".png";
        GameObject target = GameObject.Find("H7");
        if (target == null) target = GameObject.Find("A7");
        if (target == null) { Debug.Log("BENCH_CLOSEUP " + name + " no player found"); return; }

        GameObject camObject = new GameObject("CloseUpCamera");
        try
        {
            Camera cam = camObject.AddComponent<Camera>();
            Vector3 focus = target.transform.position + Vector3.up * 1.0f;
            Vector3 offset = new Vector3(0.62f, 0.30f, -0.72f).normalized * 5.5f;
            cam.transform.position = focus + offset;
            cam.transform.LookAt(focus);
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 400f;
            if (_cam != null)
            {
                cam.cullingMask = _cam.cullingMask;
                cam.clearFlags = _cam.clearFlags;
            }

            RenderTexture rt = RenderTexture.GetTemporary(1024, 1024, 24);
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            cam.Render();
            Texture2D tex = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);

            string path = System.IO.Path.Combine(Application.persistentDataPath, name);
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log("BENCH_CLOSEUP " + name + " player=" + target.name + " pos=" + target.transform.position + " path=" + path);
            DumpSmall(cam, name);
            Object.Destroy(tex);
        }
        catch (System.Exception e)
        {
            Debug.Log("BENCH_CLOSEUP " + name + " failed: " + e.Message);
        }
        finally
        {
            Object.Destroy(camObject);
        }
    }

    /// <summary>Renders a small JPEG and writes it to logcat in base64 chunks (the picture in text form).</summary>
    void DumpSmall(Camera cam, string name)
    {
        if (cam == null) return;
        try
        {
            int w = 640;
            int h = 360;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24);
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            cam.Render();
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);

            byte[] jpg = tex.EncodeToJPG(72);
            string b64 = System.Convert.ToBase64String(jpg);
            const int chunk = 3000;
            int total = (b64.Length + chunk - 1) / chunk;
            for (int i = 0; i < total; i++)
            {
                int start = i * chunk;
                int len = Mathf.Min(chunk, b64.Length - start);
                Debug.Log("SHOTB64 " + name + " " + (i + 1) + "/" + total + " " + b64.Substring(start, len));
            }
            Debug.Log("SHOTB64 " + name + " END bytes=" + jpg.Length);
            Object.Destroy(tex);
        }
        catch (System.Exception e)
        {
            Debug.Log("SHOTB64 " + name + " failed: " + e.Message);
        }
    }

    /// <summary>Writes the current camera frame to a PNG at the device's real resolution.</summary>
    bool CaptureTo(string path)
    {
        if (_cam == null) return false;
        try
        {
            int w = Screen.width;
            int h = Screen.height;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24);
            RenderTexture previousTarget = _cam.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            _cam.targetTexture = rt;
            _cam.Render();
            RenderTexture.active = rt;
            Texture2D shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            shot.Apply();
            System.IO.File.WriteAllBytes(path, shot.EncodeToPNG());
            _cam.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(shot);
            return true;
        }
        catch (System.Exception e)
        {
            Debug.Log("BENCH_SHOT failed: " + e.Message);
            return false;
        }
    }

    void Finish()
    {
        _measuring = false;
        Emit("BENCH_FINAL ");
        _frameMs.Clear();
    }

    /// <summary>Writes one line with the statistics of every frame collected so far.</summary>
    /// <summary>
    /// Reads the device's own thermal sensors. Firebase does not report temperature at all, so this is
    /// the only real reading available. When the files are not readable it says so rather than guessing.
    /// </summary>
    static string Thermal()
    {
        try
        {
            string[] zones = System.IO.Directory.GetDirectories("/sys/class/thermal");
            if (zones == null || zones.Length == 0) return "unavailable";
            StringBuilder sb = new StringBuilder();
            int found = 0;
            for (int i = 0; i < zones.Length && found < 4; i++)
            {
                string type = "?";
                string temp = null;
                try { type = System.IO.File.ReadAllText(System.IO.Path.Combine(zones[i], "type")).Trim(); } catch { }
                try { temp = System.IO.File.ReadAllText(System.IO.Path.Combine(zones[i], "temp")).Trim(); } catch { }
                if (temp == null) continue;
                long milli;
                if (!long.TryParse(temp, out milli)) continue;
                if (found > 0) sb.Append('|');
                sb.Append(type).Append('=').Append((milli / 1000f).ToString("F1")).Append('C');
                found++;
            }
            return found == 0 ? "unavailable" : sb.ToString();
        }
        catch (System.Exception e)
        {
            return "unavailable(" + e.GetType().Name + ")";
        }
    }

    void Emit(string tag)
    {
        if (_frameMs.Count == 0) return;

        List<float> sorted = new List<float>(_frameMs);
        sorted.Sort();
        float p50 = sorted[sorted.Count / 2];
        float p95 = sorted[(int)(sorted.Count * 0.95f)];
        int lowCount = Mathf.Max(1, sorted.Count / 100);
        float sumLow = 0f;
        for (int i = 0; i < lowCount; i++) sumLow += sorted[sorted.Count - 1 - i];
        float worst1Pct = sumLow / lowCount;
        double meanLuma = _lumaFrames > 0 ? _lumaSum / _lumaFrames : 0;

        StringBuilder sb = new StringBuilder();
        sb.Append(tag);
        sb.Append("load_ms=").Append(Mathf.RoundToInt((_firstFrameAt < 0f ? 0f : (Time.realtimeSinceStartup - _firstFrameAt)) * 1000f)).Append(' ');
        sb.Append("device=").Append(SystemInfo.deviceModel).Append(' ');
        sb.Append("gpu=").Append(SystemInfo.graphicsDeviceName).Append(' ');
        sb.Append("tier=").Append(QualitySelector.TierSetting).Append(' ');
        sb.Append("quality_level=").Append(QualitySettings.GetQualityLevel()).Append(' ');
        sb.Append("quality_max=").Append(QualitySettings.names != null ? QualitySettings.names.Length - 1 : 0).Append(' ');
        sb.Append("ram_device_mb=").Append(SystemInfo.systemMemorySize).Append(' ');
        sb.Append("ram_used_mb=").Append(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)).Append(' ');
        sb.Append("frames=").Append(_frameMs.Count).Append(' ');
        sb.Append("fps_p50=").Append((1000f / p50).ToString("F1")).Append(' ');
        sb.Append("fps_p95=").Append((1000f / p95).ToString("F1")).Append(' ');
        sb.Append("fps_1pct_low=").Append((1000f / worst1Pct).ToString("F1")).Append(' ');
        sb.Append("frame_ms_p50=").Append(p50.ToString("F2")).Append(' ');
        sb.Append("mean_luma=").Append(meanLuma.ToString("F4")).Append(' ');
        sb.Append("black_screen=").Append(meanLuma < 0.02 ? "YES" : "no").Append(' ');
        sb.Append("thermal=").Append(Thermal());

        string line = sb.ToString();
        Debug.Log(line);
        System.IO.File.AppendAllText(System.IO.Path.Combine(Application.persistentDataPath, "bench.txt"), line + "\n");
    }
}
