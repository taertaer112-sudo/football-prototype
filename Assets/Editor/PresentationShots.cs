using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Renders the presentation on its own: every broadcast camera angle in daylight, then the main
// angle at dusk and under floodlights. It exists so the look can be judged against a real broadcast
// frame instead of against the one wide shot the match capture happens to take.
//
//   -executeMethod PresentationShots.Capture
//
// It rebuilds the scene first, so it photographs the code in this branch and not a stale asset.
public static class PresentationShots
{
    const int W = 1280;
    const int H = 720;
    const string OutDir = "/tmp/proj/out/presentation";

    public static void Capture()
    {
        Directory.CreateDirectory(OutDir);
        FootballBuilder.BuildScene();
        EditorSceneManager.OpenScene("Assets/Scenes/Stadium.unity");

        UnityEngine.Rendering.RenderPipelineAsset mobile =
            Resources.Load<UnityEngine.Rendering.RenderPipelineAsset>("URP-Mobile");
        if (mobile != null) QualitySettings.renderPipeline = mobile;

        Camera cam = Camera.main;
        if (cam == null)
        {
            Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            if (cameras.Length == 0) { Debug.LogError("[Presentation] no camera"); return; }
            cam = cameras[0];
        }

        // Work on copies: switching depth of field on for a broadcast shot must not edit the saved
        // profile or the skybox asset, which is what a shared material reference would do in the editor.
        Volume volume = Object.FindFirstObjectByType<Volume>();
        if (volume != null && volume.sharedProfile != null)
            volume.sharedProfile = Object.Instantiate(volume.sharedProfile);
        if (RenderSettings.skybox != null)
            RenderSettings.skybox = Object.Instantiate(RenderSettings.skybox);

        Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
        {
            canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
            canvases[i].worldCamera = cam;
            canvases[i].planeDistance = 1f;
        }

        RenderTexture target = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = target;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);

        GameObject stadium = GameObject.Find("Stadium");
        string[] modes = { "day", "dusk", "night" };
        StadiumLook.TimeOfDay[] times =
        {
            StadiumLook.TimeOfDay.Day, StadiumLook.TimeOfDay.Dusk, StadiumLook.TimeOfDay.Night
        };

        for (int m = 0; m < modes.Length; m++)
        {
            StadiumLook.ApplyLighting(stadium, times[m]);
            for (int p = 0; p < BroadcastFraming.Presets.Length; p++)
            {
                BroadcastFraming.Preset preset = BroadcastFraming.Presets[p];
                // Daylight gets every angle; dusk and night only the main one, which is enough to
                // judge the light itself without tripling the render time on a software renderer.
                if (m > 0 && preset.name != "broadcast_main") continue;

                BroadcastFraming.Apply(cam, preset);
                cam.Render();
                RenderTexture.active = target;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = null;

                string file = OutDir + "/" + modes[m] + "_" + preset.name + ".png";
                File.WriteAllBytes(file, tex.EncodeToPNG());
                Debug.Log("[Presentation] shot " + modes[m] + "_" + preset.name
                          + " pos=" + preset.position + " fov=" + preset.fieldOfView
                          + " dof=" + preset.depthOfField);
            }
        }

        long triangles = 0;
        int crowdMeshes = 0;
        MeshFilter[] filters = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
        for (int i = 0; i < filters.Length; i++)
        {
            if (filters[i].sharedMesh == null) continue;
            triangles += filters[i].sharedMesh.GetIndexCount(0) / 3;
            if (filters[i].gameObject.name.StartsWith("Crowd_")) crowdMeshes++;
        }
        Debug.Log("[Presentation] budget triangles=" + triangles + " crowdMeshes=" + crowdMeshes
                  + " quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()]
                  + " pipeline=" + (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : "none"));

        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        target.Release();
        Debug.Log("[Presentation] done");
    }
}
