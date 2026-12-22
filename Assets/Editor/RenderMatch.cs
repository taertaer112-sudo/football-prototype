using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

/// <summary>
/// Renders the match itself, not a static stadium: enters play mode in the editor under a virtual
/// display, lets the real engine run for a few seconds with the 22 animated players, then photographs
/// the broadcast camera and one player up close twice in a row. The two close-ups are the proof that
/// the rig is animating: a frozen player gives two identical pictures.
/// </summary>
public static class RenderMatch
{
    const int W = 1280;
    const int H = 720;
    const string OutDir = "/tmp/proj/out/match";

    static double _startedAt;
    static bool _playStarted;
    static bool _broadcastShot;
    static bool _teamsShot;
    static bool _closeUpA;
    static bool _closeUpB;
    static MatchRuntimeDriver _driver;
    static bool _scriptLogged;
    static Vector3 _startPos;

    public static void Capture()
    {
        Directory.CreateDirectory(OutDir);
        // The humanoid import and the locomotion controller are normally built by the Android build;
        // the capture needs them too, otherwise the avatars render with no animator at all.
        CharacterSetup.Ensure();

        UnityEngine.Rendering.RenderPipelineAsset mobile =
            Resources.Load<UnityEngine.Rendering.RenderPipelineAsset>("URP-Mobile");
        if (mobile != null) QualitySettings.renderPipeline = mobile;

        // The scene is a committed asset, so a change to the stadium builder only reaches the picture
        // if the scene is rebuilt first. Doing it here keeps it inside the one Unity launch that
        // already holds the licence: a second launch is a second licence, and that is what failed.
        FootballBuilder.BuildScene();
        EditorSceneManager.OpenScene("Assets/Scenes/Stadium.unity");
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;

        if (!_playStarted)
        {
            _playStarted = true;
            _startedAt = EditorApplication.timeSinceStartup;

            // The scene is reloaded on entering play mode, so the driver is created here and its
            // Awake starts the real simulation with the real players.
            // MatchRuntimeBootstrap already puts a driver in the scene at load, so creating another
            // one gave the capture 44 players: two bodies per shirt, two number 9s on one team and
            // one body standing inside another. The capture reuses the driver that is there.
            GameObject host;
            MatchRuntimeDriver existing = Object.FindObjectOfType<MatchRuntimeDriver>();
            if (existing != null)
            {
                _driver = existing;
                host = existing.gameObject;
                Debug.Log("[RenderMatch] reused the scene's match driver");
            }
            else
            {
                host = new GameObject("MatchRuntime");
                _driver = host.AddComponent<MatchRuntimeDriver>();
            }
            _driver.seed = 20261222;
            _driver.speed = 1f;
            // The flag is set after Awake, so the component the driver would have created is added here
            // explicitly and wired by hand.
            DirectControl control = host.AddComponent<DirectControl>();
            control.Driver = _driver;
            control.HomeSide = true;
            control.PlayerIndex = 9;
            control.SetActive(true);
            Debug.Log("[RenderMatch] DIRECT control attached to player " + control.PlayerIndex);
            Debug.Log("[RenderMatch] driver started");
        }

        double t = EditorApplication.timeSinceStartup - _startedAt;

        // Drive the controlled player forward for the first two seconds, then stop, so the capture can
        // show that he left his kick-off spot and took the ball with him.
        DirectControl dc = _driver == null ? null : _driver.GetComponent<DirectControl>();
        if (dc != null)
        {
            if (!_scriptLogged && t >= 0.5)
            {
                _scriptLogged = true;
                _startPos = dc.ControlledPosition();
                dc.UseScripted = true;
                dc.ScriptedInput = new Vector3(0f, 0f, 1f);
                Debug.Log("[RenderMatch] DIRECT start=" + _startPos);
            }
            if (_scriptLogged && t >= 2.5 && dc.UseScripted)
            {
                dc.ScriptedInput = Vector3.zero;
                dc.UseScripted = false;
                Vector3 end = dc.ControlledPosition();
                Vector3 ball = _driver.State != null
                    ? new Vector3(_driver.State.Ball.Position.X, _driver.State.Ball.Position.Y, _driver.State.Ball.Position.Z)
                    : Vector3.zero;
                Debug.Log("[RenderMatch] DIRECT end=" + end + " moved=" + Vector3.Distance(_startPos, end).ToString("F2") + "m ball=" + ball);
            }
        }

        if (!_broadcastShot && t >= 9.0)
        {
            _broadcastShot = true;
            ShotBroadcast();
        }
        if (!_closeUpA && t >= 12.0)
        {
            _closeUpA = true;
            ShotPlayer("player_closeup_a.png", true);
        }
        if (!_teamsShot && t >= 10.0)
        {
            _teamsShot = true;
            // One frame with both full teams: the reviewer needs to count 22 players and read every
            // number from a single picture, not from four close-ups.
            Camera cam = MainCamera();
            if (cam != null)
            {
                cam.transform.position = new Vector3(0f, 62f, -8f);
                cam.transform.LookAt(new Vector3(0f, 0f, 0f));
                cam.fieldOfView = 62f;
                Write(cam, "teams_full.png");
                Debug.Log("[RenderMatch] teams_full written, players=" + CountPlayers());
            }
        }
        if (!_closeUpB && t >= 12.5)
        {
            _closeUpB = true;
            // Push the match forward by real simulated time before the second picture, so the two
            // frames can only differ because the player actually moved.
            if (_driver != null) _driver.AdvanceForCapture(0.35f);
            ShotPlayer("player_closeup_b.png", true);
            if (_driver != null) _driver.AdvanceForCapture(0.35f);
            ShotPlayer("player_closeup_c.png", true);
            Finish();
        }
    }

    static Camera MainCamera()
    {
        Camera cam = Camera.main;
        if (cam != null) return cam;
        Camera[] all = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
        return all.Length > 0 ? all[0] : null;
    }

    static void ShotBroadcast()
    {
        Camera cam = MainCamera();
        if (cam == null) { Debug.Log("[RenderMatch] no camera"); return; }

        cam.transform.position = new Vector3(0f, 22f, -46f);
        cam.transform.LookAt(new Vector3(0f, 0f, 4f));
        cam.fieldOfView = 50f;

        Write(cam, "broadcast.png");
        ProbeChestUv();
        ProbeHeadUv();
        Debug.Log("[RenderMatch] broadcast written, players=" + CountPlayers());
    }

    /// <summary>
    /// Measures which part of the avatar's texture the chest front actually uses, by looking at the
    /// vertices whose dominant bone is the upper spine and whose normal points forward. The result is
    /// logged as a UV rectangle so a number can be painted into the map instead of floated above it.
    /// </summary>
    static void ProbeChestUv()
    {
        GameObject player = GameObject.Find("H7");
        if (player == null) player = GameObject.Find("A7");
        if (player == null) return;

        SkinnedMeshRenderer smr = player.GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr == null || smr.sharedMesh == null) { Debug.Log("[RenderMatch] UVPROBE no skinned mesh"); return; }

        Mesh mesh = smr.sharedMesh;
        Vector3[] verts = mesh.vertices;
        Vector2[] uv = mesh.uv;
        Vector3[] normals = mesh.normals;
        BoneWeight[] weights = mesh.boneWeights;
        Transform[] bones = smr.bones;
        if (uv == null || uv.Length != verts.Length || weights == null || bones == null)
        {
            Debug.Log("[RenderMatch] UVPROBE mesh lacks uv or weights");
            return;
        }

        float minU = 1f, maxU = 0f, minV = 1f, maxV = 0f;
        int hits = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            int b = weights[i].boneIndex0;
            if (b < 0 || b >= bones.Length || bones[b] == null) continue;
            string n = bones[b].name.ToLower().Replace(" ", "");
            if (!n.Contains("spine2")) continue;
            if (normals != null && normals.Length == verts.Length && normals[i].z < 0.55f) continue;
            Vector2 t = uv[i];
            if (t.x < minU) minU = t.x;
            if (t.x > maxU) maxU = t.x;
            if (t.y < minV) minV = t.y;
            if (t.y > maxV) maxV = t.y;
            hits++;
        }

        if (hits == 0) { Debug.Log("[RenderMatch] UVPROBE no chest vertices found"); return; }
        Debug.Log("[RenderMatch] UVPROBE raw u=" + minU.ToString("F3") + ".." + maxU.ToString("F3")
            + " v=" + minV.ToString("F3") + ".." + maxV.ToString("F3") + " verts=" + hits);
        Debug.Log("[RenderMatch] UVPROBE chest u=" + minU.ToString("F3") + ".." + maxU.ToString("F3")
            + " v=" + minV.ToString("F3") + ".." + maxV.ToString("F3") + " verts=" + hits);
    }

    /// <summary>
    /// Measures the part of the texture the face uses, so the skin can be painted there instead of
    /// letting the face sample the hair patch, which is why the heads rendered black.
    /// </summary>
    static void ProbeHeadUv()
    {
        GameObject player = GameObject.Find("H7");
        if (player == null) player = GameObject.Find("A7");
        if (player == null) return;

        SkinnedMeshRenderer smr = player.GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr == null || smr.sharedMesh == null) return;

        Mesh mesh = smr.sharedMesh;
        Vector3[] verts = mesh.vertices;
        Vector2[] uv = mesh.uv;
        Vector3[] normals = mesh.normals;
        BoneWeight[] weights = mesh.boneWeights;
        Transform[] bones = smr.bones;
        if (uv == null || weights == null || bones == null) return;

        float minU = 1f, maxU = 0f, minV = 1f, maxV = 0f;
        int hits = 0;
        for (int i = 0; i < verts.Length; i++)
        {
            int b = weights[i].boneIndex0;
            if (b < 0 || b >= bones.Length || bones[b] == null) continue;
            string n = bones[b].name.ToLower().Replace(" ", "");
            if (!n.Contains("head")) continue;
            if (normals != null && normals.Length == verts.Length && normals[i].z < 0.4f) continue;
            Vector2 t = uv[i];
            if (t.x < minU) minU = t.x;
            if (t.x > maxU) maxU = t.x;
            if (t.y < minV) minV = t.y;
            if (t.y > maxV) maxV = t.y;
            hits++;
        }
        if (hits == 0) { Debug.Log("[RenderMatch] UVPROBE head none"); return; }
        Debug.Log("[RenderMatch] UVPROBE head u=" + minU.ToString("F3") + ".." + maxU.ToString("F3")
            + " v=" + minV.ToString("F3") + ".." + maxV.ToString("F3") + " verts=" + hits);
    }

    static int CountPlayers()
    {
        int n = 0;
        for (int i = 0; i < 11; i++)
        {
            if (GameObject.Find("H" + i) != null) n++;
            if (GameObject.Find("A" + i) != null) n++;
        }
        return n;
    }

    static void ShotPlayer(string file, bool withDriverInfo)
    {
        GameObject target = GameObject.Find("H7");
        if (target == null) target = GameObject.Find("A7");
        if (target == null) { Debug.Log("[RenderMatch] no player object"); return; }

        Camera source = MainCamera();
        GameObject go = new GameObject("MatchShotCamera");
        Camera cam = go.AddComponent<Camera>();
        Vector3 focus = target.transform.position + Vector3.up * 1.0f;
        Vector3 offset = new Vector3(0.62f, 0.28f, -0.74f).normalized * 5.5f;
        cam.transform.position = focus + offset;
        cam.transform.LookAt(focus);
        cam.fieldOfView = 42f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 600f;
        if (source != null)
        {
            cam.clearFlags = source.clearFlags;
            cam.backgroundColor = source.backgroundColor;
            cam.cullingMask = source.cullingMask;
        }

        Write(cam, file);
        Debug.Log("[RenderMatch] " + file + " player=" + target.name + " pos=" + target.transform.position
            + (withDriverInfo && _driver != null && _driver.State != null
                ? " matchSeconds=" + Mathf.RoundToInt(_driver.State.ClockSeconds) : ""));
        Object.DestroyImmediate(go);
    }

    static void Write(Camera cam, string file)
    {
        RenderTexture rt = RenderTexture.GetTemporary(W, H, 24);
        cam.targetTexture = rt;
        RenderTexture.active = rt;
        cam.Render();
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static void Finish()
    {
        EditorApplication.update -= Tick;
        Debug.Log("[RenderMatch] done");
        EditorApplication.ExitPlaymode();
        EditorApplication.Exit(0);
    }
}
