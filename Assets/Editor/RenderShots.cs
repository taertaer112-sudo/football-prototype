using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

// Renders the stadium scene to PNG files without building a player.
// Runs inside the editor under a virtual display (Xvfb + Mesa llvmpipe).
public static class RenderShots
{
    public static void Capture()
    {
        const int W = 960, H = 540;
        string outDir = "/tmp/proj/out/shots";
        Directory.CreateDirectory(outDir);

        // Render with the Mobile pipeline asset: it is the tier that must look right on
        // ordinary hardware, and its 2048 shadow map renders in a fraction of the time.
        var mobileAsset = Resources.Load<UnityEngine.Rendering.RenderPipelineAsset>("URP-Mobile");
        if (mobileAsset != null) QualitySettings.renderPipeline = mobileAsset;

        EditorSceneManager.OpenScene("Assets/Scenes/Stadium.unity");
        Camera cam = null;
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (c.CompareTag("MainCamera")) { cam = c; break; }
        if (cam == null) { Debug.LogError("[RenderShots] no main camera"); return; }

        Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (var cv in canvases)
        {
            cv.renderMode = RenderMode.ScreenSpaceCamera;
            cv.worldCamera = cam;
            cv.planeDistance = 1f;
        }

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 1;
        cam.targetTexture = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);

        string[] names = { "broadcast", "wide_sky", "goal_closeup", "shadow_view", "wide_noshadow", "ball_closeup", "hoarding_closeup" };
        Vector3[] positions = {
            new Vector3(0, 13.5f, -34.5f),
            new Vector3(0, 11.5f, -36f),
            new Vector3(46f, 2.2f, 7f),
            new Vector3(-26f, 6f, 20f),
            new Vector3(0, 11.5f, -36f),
            new Vector3(-1.55f, 0.5f, 1.15f),
            new Vector3(49f, 1.80f, 3.1f)
        };
        Vector3[] targets = {
            new Vector3(0, 3f, 3f),
            new Vector3(0, 6.5f, 12f),
            new Vector3(52.5f, 1.2f, 0),
            new Vector3(8f, 0.2f, -4f),
            new Vector3(0, 6.5f, 12f),
            new Vector3(0f, 0.11f, 0f),
            new Vector3(56f, 1.78f, 3.1f)
        };

        float[] fovs = { 44f, 60f, 45f, 42f, 60f, 34f, 50f };
        int only = -1;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int a = 0; a < args.Length - 1; a++)
            if (args[a] == "-shotIndex") int.TryParse(args[a + 1], out only);
        for (int i = 0; i < positions.Length; i++)
        {
            if (only >= 0 && i != only) continue;
            if (i == 4)
                foreach (var lt in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    lt.shadows = LightShadows.None;
            Transform t = cam.transform;
            t.position = positions[i];
            t.LookAt(targets[i]);
            cam.fieldOfView = fovs[i];
            // measure real frame time of this camera view so the HUD can show a true number
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int bench = 1;
            for (int b = 0; b < bench; b++) cam.Render();
            sw.Stop();
            float fps = bench / Mathf.Max(0.0001f, (float)sw.Elapsed.TotalSeconds);
            foreach (var cv in canvases)
                foreach (var fc in cv.GetComponentsInChildren<FpsCounter>(true))
                {
                    if (fc.label != null)
                        fc.label.text = string.Format("{0:0.0} FPS  |  {1}", fps, QualitySettings.names[QualitySettings.GetQualityLevel()]);
                }
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string path = outDir + "/stadium_" + names[i] + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log("[RenderShots] wrote " + path);
        }

        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("[RenderShots] done");
    }
}
