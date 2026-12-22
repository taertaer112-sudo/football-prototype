using UnityEngine;
using UnityEditor;
using System;
using System.Linq;
using System.Reflection;

// Installs URP and creates a mobile-friendly pipeline asset.
// Uses reflection so this file compiles even before the URP package exists.
public static class UrpSetup
{
    const string SettingsDir = "Assets/Settings";

    static Type FindType(string fullName)
    {
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = a.GetType(fullName);
            if (t != null) return t;
        }
        return null;
    }

    public static void EnsureUrp()
    {
        Type pipelineAssetType = FindType("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset");
        if (pipelineAssetType == null)
        {
            Debug.Log("[UrpSetup] URP not present, installing package...");
            var req = UnityEditor.PackageManager.Client.Add("com.unity.render-pipelines.universal");
            float t0 = Time.realtimeSinceStartup;
            while (!req.IsCompleted && Time.realtimeSinceStartup - t0 < 300f)
                System.Threading.Thread.Sleep(250);
            Debug.Log("[UrpSetup] package add status: " + req.Status + " err=" + (req.Error != null ? req.Error.message : "-"));
            AssetDatabase.Refresh();
            pipelineAssetType = FindType("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset");
        }
        if (pipelineAssetType == null)
        {
            Debug.LogError("[UrpSetup] URP still missing; scene will render with the built-in pipeline");
            return;
        }

        Directory_Create(SettingsDir);

        // renderer data
        Type rendererType = FindType("UnityEngine.Rendering.Universal.UniversalRendererData");
        if (rendererType == null) rendererType = FindType("UnityEngine.Rendering.Universal.ForwardRendererData");
        ScriptableObject rendererData = ScriptableObject.CreateInstance(rendererType);
        rendererData.name = "URP-Renderer";
        string rendererPath = SettingsDir + "/URP-Renderer.asset";
        AssetDatabase.DeleteAsset(rendererPath);
        AssetDatabase.CreateAsset(rendererData, rendererPath);

        // pipeline asset via the public static Create(ScriptableRendererData)
        MethodInfo create = pipelineAssetType.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "Create" && m.GetParameters().Length == 1);
        ScriptableObject urp = null;
        if (create != null) urp = create.Invoke(null, new object[] { rendererData }) as ScriptableObject;
        if (urp == null) urp = ScriptableObject.CreateInstance(pipelineAssetType);
        urp.name = "URP-Mobile";
        string urpPath = SettingsDir + "/URP-Mobile.asset";
        AssetDatabase.DeleteAsset(urpPath);
        AssetDatabase.CreateAsset(urp, urpPath);

        // Two render tiers: High for strong devices, Mobile for everything else.
        // Same scene and same materials; only pipeline cost changes.
        ScriptableObject mobile = MakeTier(pipelineAssetType, rendererData, "URP-Mobile",
            false, 2, 95f, 2, 0, 2048);
        ScriptableObject high = MakeTier(pipelineAssetType, rendererData, "URP-High",
            true, 4, 160f, 4, 4, 4096);

        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = mobile as UnityEngine.Rendering.RenderPipelineAsset;
        int levels = QualitySettings.names.Length;
        for (int i = 0; i < levels; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = mobile as UnityEngine.Rendering.RenderPipelineAsset;
        }
        QualitySettings.SetQualityLevel(0, false);
        Debug.Log("[UrpSetup] URP configured: High + Mobile tiers in Assets/Settings/Resources");
    }


    static ScriptableObject MakeTier(Type pipelineAssetType, ScriptableObject rendererData, string name,
        bool hdr, int msaa, float shadowDistance, int cascades, int additionalLights, int shadowRes)
    {
        MethodInfo create = pipelineAssetType.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "Create" && m.GetParameters().Length == 1);
        ScriptableObject urp = create != null
            ? create.Invoke(null, new object[] { rendererData }) as ScriptableObject
            : ScriptableObject.CreateInstance(pipelineAssetType);
        urp.name = name;
        SetProp(urp, "supportsHDR", hdr);
        SetProp(urp, "msaaSampleCount", msaa);
        SetProp(urp, "renderScale", 1.0f);
        SetProp(urp, "supportsMainLightShadows", true);
        SetProp(urp, "shadowDistance", shadowDistance);
        SetProp(urp, "shadowCascadeCount", cascades);
        SetProp(urp, "mainLightShadowmapResolution", shadowRes);
        SetProp(urp, "shadowDepthBias", 1.0f);
        SetProp(urp, "shadowNormalBias", 0.4f);
        SetProp(urp, "maxAdditionalLightsCount", additionalLights);
        SetProp(urp, "supportsCameraDepthTexture", false);
        SetProp(urp, "supportsCameraOpaqueTexture", false);
        EditorUtility.SetDirty(urp);
        Directory_Create(SettingsDir + "/Resources");
        string path = SettingsDir + "/Resources/" + name + ".asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(urp, path);
        return urp;
    }

    static void SetProp(object o, string name, object value)
    {
        PropertyInfo p = o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        if (p != null && p.CanWrite) { p.SetValue(o, value); return; }
        FieldInfo f = o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
        if (f != null) f.SetValue(o, value);
    }

    static void Directory_Create(string rel)
    {
        if (!System.IO.Directory.Exists(rel)) System.IO.Directory.CreateDirectory(rel);
    }
}
