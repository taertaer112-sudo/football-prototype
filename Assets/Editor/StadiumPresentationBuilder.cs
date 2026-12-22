using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Builds the presentation layer of the stadium into the generated scene: the lighting preset, the
// post-processing volume, the broadcast camera, the seated crowd and the pitch details.
//
// Nothing here touches the match, the players or the animation. It only reads the scene the stadium
// builder produced (the seat rows, the stand sections, the materials) and dresses it, so a change to
// the stand geometry moves the crowd with it instead of leaving it floating.
public static class StadiumPresentationBuilder
{
    const string ScenePath = "Assets/Scenes/Stadium.unity";
    const string ProfilePath = "Assets/Settings/Resources/IOEF-PostProcess.asset";
    const string CrowdDir = "Assets/Generated/Crowd";
    const string MaterialDir = "Assets/Materials";
    const string HighAssetPath = "Assets/Settings/Resources/URP-High.asset";
    const string MobileAssetPath = "Assets/Settings/Resources/URP-Mobile.asset";

    static readonly string[] StandSections =
    {
        "StandSouth", "StandNorth", "StandEast", "StandWest",
        "CornerNE", "CornerSE", "CornerNW", "CornerSW"
    };

    // A crowd is mostly dark clothing with the two teams' colours scattered through it, so the groups
    // are weighted that way instead of being eight equal slices of the colour wheel.
    static readonly Color[] CrowdPalette =
    {
        new Color(0.11f, 0.12f, 0.15f),   // dark jacket
        new Color(0.10f, 0.24f, 0.55f),   // home royal blue
        new Color(0.62f, 0.63f, 0.64f),   // pale grey
        new Color(0.13f, 0.14f, 0.19f),   // navy
        new Color(0.58f, 0.10f, 0.12f),   // away red
        new Color(0.38f, 0.37f, 0.35f),   // brown grey
        new Color(0.74f, 0.75f, 0.76f),   // white shirt
        new Color(0.66f, 0.50f, 0.18f)    // ochre
    };

    [MenuItem("IOEF/Presentation/Apply to open scene")]
    public static void ApplyMenu()
    {
        GameObject root = GameObject.Find("Stadium");
        if (root == null)
        {
            Debug.LogError("[Presentation] open " + ScenePath + " first");
            return;
        }
        Apply(root);
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Presentation] saved " + root.scene.name);
    }

    // Command line entry point: -executeMethod StadiumPresentationBuilder.ApplyToScene
    public static void ApplyToScene()
    {
        EditorSceneManager.OpenScene(ScenePath);
        GameObject root = GameObject.Find("Stadium");
        if (root == null)
        {
            Debug.LogError("[Presentation] no Stadium root in " + ScenePath);
            return;
        }
        Apply(root);
        EditorSceneManager.SaveScene(root.scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[Presentation] saved " + ScenePath);
    }

    public static void Apply(GameObject root)
    {
        if (root == null) return;
        // The presentation must never be able to stop the match from being built: if any of it
        // throws, the stadium is left undressed and the log says so, and the build carries on.
        try
        {
            StadiumLook.ApplyLighting(root, StadiumLook.TimeOfDay.Day);
            VolumeProfile profile = EnsureProfile();
            StadiumLook.AttachVolume(root, profile);
            StadiumLook.ApplyCamera(root);
            int spectators = BuildCrowd(root);
            ApplyPitchDetails(root);
            ApplyPipeline();

            long triangles = 0;
            MeshFilter[] filters = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
            for (int i = 0; i < filters.Length; i++)
                if (filters[i].sharedMesh != null) triangles += filters[i].sharedMesh.GetIndexCount(0) / 3;

            Debug.Log("[Presentation] applied spectators=" + spectators
                      + " crowdTriangles=" + (spectators * CrowdField.TrianglesPerSpectator)
                      + " sceneTriangles=" + triangles
                      + " profile=" + (profile != null ? profile.name : "none"));
        }
        catch (System.Exception error)
        {
            Debug.LogError("[Presentation] FAILED, stadium left undressed: " + error);
        }
    }

    // ------------------------------------------------------------------ post-processing asset

    static VolumeProfile EnsureProfile()
    {
        Directory.CreateDirectory("Assets/Settings/Resources");
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }

        StadiumLook.ConfigureProfile(profile);

        // Every override is a sub-asset of the profile, so the profile stays one self-contained file
        // instead of pointing at components that live only in memory.
        for (int i = 0; i < profile.components.Count; i++)
        {
            VolumeComponent component = profile.components[i];
            if (component != null && !AssetDatabase.IsSubAsset(component))
                AssetDatabase.AddObjectToAsset(component, profile);
        }
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    // ------------------------------------------------------------------ crowd

    static int BuildCrowd(GameObject root)
    {
        Transform stands = root.transform.Find("Stands");
        if (stands == null)
        {
            Debug.LogWarning("[Presentation] no Stands object; crowd skipped");
            return 0;
        }

        // A rebuild must not stack a second crowd on top of the first.
        List<GameObject> previous = new List<GameObject>();
        Transform[] all = stands.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && all[i].name == "Crowd") previous.Add(all[i].gameObject);
        for (int i = 0; i < previous.Count; i++) Object.DestroyImmediate(previous[i]);

        Directory.CreateDirectory(CrowdDir);
        string[] stale = Directory.GetFiles(CrowdDir, "*.asset");
        for (int i = 0; i < stale.Length; i++) AssetDatabase.DeleteAsset(stale[i].Replace('\\', '/'));

        Material[] materials = EnsureCrowdMaterials();
        List<GameObject> highOnly = new List<GameObject>();
        int total = 0;

        for (int s = 0; s < StandSections.Length; s++)
        {
            Transform section = stands.Find(StandSections[s]);
            if (section == null) continue;

            List<CrowdField.Spectator> people = new List<CrowdField.Spectator>();
            CrowdField.Place(section, 7717 + s * 131, people);
            if (people.Count == 0)
            {
                Debug.LogWarning("[Presentation] no seat rows in " + StandSections[s] + "; crowd skipped there");
                continue;
            }

            GameObject crowdRoot = new GameObject("Crowd");
            crowdRoot.transform.SetParent(section, false);
            bool corner = StandSections[s].StartsWith("Corner");

            for (int band = 0; band < CrowdField.Bands; band++)
            {
                for (int g = 0; g < CrowdField.ColourGroups; g++)
                {
                    List<CrowdField.Spectator> group = new List<CrowdField.Spectator>();
                    for (int i = 0; i < people.Count; i++)
                        if (people[i].band == band && people[i].group == g) group.Add(people[i]);
                    if (group.Count == 0) continue;

                    for (int first = 0; first < group.Count; first += CrowdField.SpectatorsPerMesh)
                    {
                        int count = Mathf.Min(CrowdField.SpectatorsPerMesh, group.Count - first);
                        string meshName = "Crowd_" + StandSections[s] + "_b" + band + "_g" + g
                                          + "_" + (first / CrowdField.SpectatorsPerMesh);
                        Mesh mesh = CrowdField.BuildMesh(meshName, group, first, count);
                        AssetDatabase.CreateAsset(mesh, CrowdDir + "/" + meshName + ".asset");

                        GameObject go = new GameObject(meshName);
                        go.transform.SetParent(crowdRoot.transform, false);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial = materials[g];
                        renderer.shadowCastingMode = ShadowCastingMode.Off;   // a crowd casting shadows costs more than it shows
                        renderer.receiveShadows = true;
                        renderer.lightProbeUsage = LightProbeUsage.Off;
                        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                        GameObjectUtility.SetStaticEditorFlags(go,
                            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

                        if (corner && band > 0) highOnly.Add(go);
                        total += count;
                    }
                }
            }
        }

        CrowdQuality quality = stands.GetComponent<CrowdQuality>();
        if (quality == null) quality = stands.gameObject.AddComponent<CrowdQuality>();
        quality.extraWhenHigh = highOnly.ToArray();

        Debug.Log("[Presentation] crowd spectators=" + total + " groups=" + highOnly.Count
                  + " triangles=" + (total * CrowdField.TrianglesPerSpectator));
        return total;
    }

    static Material[] EnsureCrowdMaterials()
    {
        Directory.CreateDirectory(MaterialDir);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");

        Material[] materials = new Material[CrowdField.ColourGroups];
        for (int i = 0; i < materials.Length; i++)
        {
            string path = MaterialDir + "/Crowd_" + i + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(lit);
                AssetDatabase.CreateAsset(material, path);
            }
            material.name = "Crowd_" + i;
            material.color = CrowdPalette[i];
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", CrowdPalette[i]);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.05f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            materials[i] = material;
        }
        return materials;
    }

    // ------------------------------------------------------------------ pitch details

    static void ApplyPitchDetails(GameObject root)
    {
        Transform pitch = root.transform.Find("Pitch");
        if (pitch != null)
        {
            Transform old = pitch.Find("CornerFlags");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            GameObject flags = new GameObject("CornerFlags");
            flags.transform.SetParent(pitch, false);
            Material pole = MaterialAsset("FlagPole", new Color(0.94f, 0.94f, 0.95f), 0.25f);
            Material cloth = MaterialAsset("FlagCloth", new Color(0.82f, 0.12f, 0.14f), 0.15f);
            const float hl = 52.5f, hw = 34f;   // the corner arc centres

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    GameObject mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    mast.name = "FlagPole";
                    mast.transform.SetParent(flags.transform, false);
                    mast.transform.localPosition = new Vector3(sx * hl, 0.75f, sz * hw);
                    mast.transform.localScale = new Vector3(0.05f, 0.75f, 0.05f);
                    mast.GetComponent<Renderer>().sharedMaterial = pole;
                    Object.DestroyImmediate(mast.GetComponent<Collider>());

                    GameObject flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    flag.name = "Flag";
                    flag.transform.SetParent(flags.transform, false);
                    flag.transform.localPosition = new Vector3(sx * hl, 1.33f, sz * hw - sz * 0.20f);
                    flag.transform.localScale = new Vector3(0.02f, 0.34f, 0.40f);
                    flag.GetComponent<Renderer>().sharedMaterial = cloth;
                    Object.DestroyImmediate(flag.GetComponent<Collider>());

                    GameObjectUtility.SetStaticEditorFlags(mast, StaticEditorFlags.BatchingStatic);
                    GameObjectUtility.SetStaticEditorFlags(flag, StaticEditorFlags.BatchingStatic);
                }
            }
        }

        // A goal net is a mesh you can see through. Rendered opaque, the net's hundred thin bars read
        // as a white cage, which is one of the cheapest-looking things in the frame.
        Material net = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/NetMat.mat");
        if (net != null) MakeTransparent(net, 0.42f);

        // Grass is not matte: a real pitch carries a faint sheen that separates it from the lines.
        Material grass = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/GrassMat.mat");
        if (grass != null)
        {
            if (grass.HasProperty("_Smoothness")) grass.SetFloat("_Smoothness", 0.22f);
            if (grass.HasProperty("_SpecColor")) grass.SetColor("_SpecColor", new Color(0.30f, 0.34f, 0.28f));
            EditorUtility.SetDirty(grass);
        }

        // Floodlight heads have to glow on their own, or the night preset shows dark boxes on pylons.
        Material lamp = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/LampMat.mat");
        if (lamp != null)
        {
            lamp.EnableKeyword("_EMISSION");
            if (lamp.HasProperty("_EmissionColor")) lamp.SetColor("_EmissionColor", new Color(1f, 0.96f, 0.88f) * 2.2f);
            lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(lamp);
        }

        AssetDatabase.SaveAssets();
    }

    static Material MaterialAsset(string name, Color color, float smoothness)
    {
        string path = MaterialDir + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            material = new Material(lit);
            AssetDatabase.CreateAsset(material, path);
        }
        material.name = name;
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    static void MakeTransparent(Material material, float alpha)
    {
        Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
        color.a = alpha;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        material.color = color;
        material.SetOverrideTag("RenderType", "Transparent");
        material.SetFloat("_Surface", 1f);       // URP Lit: 0 opaque, 1 transparent
        material.SetFloat("_Blend", 0f);         // alpha blend
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_AlphaClip", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetShaderPassEnabled("ShadowCaster", false);
        EditorUtility.SetDirty(material);
    }

    // ------------------------------------------------------------------ pipeline assets

    static void ApplyPipeline()
    {
        UniversalRenderPipelineAsset high = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HighAssetPath);
        UniversalRenderPipelineAsset mobile = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobileAssetPath);

        // Hard shadow edges and a low dynamic range are the two clearest "cheap engine" tells in the
        // frame: soft shadows on both tiers, and HDR so ACES and bloom have something to work with.
        // Mobile keeps its 2x MSAA, its shorter shadow distance and no extra lights per object.
        StadiumLook.ConfigurePipeline(high, true, 4, true, 160f, 4, 4);
        StadiumLook.ConfigurePipeline(mobile, true, 2, true, 95f, 2, 0);

        if (high != null) EditorUtility.SetDirty(high);
        if (mobile != null) EditorUtility.SetDirty(mobile);
        AssetDatabase.SaveAssets();

        // URP falls back to the package's own post-process data when the renderer has none; if this
        // ever prints a warning, post-processing is the first thing to check when a shot looks flat.
        if (high != null && high.scriptableRendererData != null)
        {
            SerializedObject serialized = new SerializedObject(high.scriptableRendererData);
            SerializedProperty data = serialized.FindProperty("postProcessData");
            if (data != null && data.objectReferenceValue == null)
                Debug.Log("[Presentation] renderer postProcessData is empty; URP should use the package default");
        }
    }
}
