using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The look of the stadium: sun, sky, ambient, fog, floodlights and the post-processing stack.
//
// The numbers here are a broadcast afternoon, not a game engine default. A real match is lit by one
// hard sun with a cool sky filling the shadows, a warm-white balance, and a camera that is graded
// rather than raw: filmic tonemapping, a little bloom off the white shirts and the floodlight heads,
// and a vignette that keeps the eye on the pitch. Everything is a named preset so the same code
// produces the day, dusk and night shots the capture renders.
public static class StadiumLook
{
    public enum TimeOfDay { Day, Dusk, Night }

    public const string VolumeName = "PostProcessVolume";
    public const string SunName = "Sun";
    public const string FloodlightsName = "Floodlights";
    public const string CameraName = "MatchCamera";

    // ------------------------------------------------------------------ lighting

    public static void ApplyLighting(GameObject root, TimeOfDay timeOfDay)
    {
        if (root == null) return;
        Transform sunT = root.transform.Find(SunName);
        Light sun = sunT != null ? sunT.GetComponent<Light>() : null;
        Material sky = RenderSettings.skybox;

        switch (timeOfDay)
        {
            case TimeOfDay.Day:
                // 52 degrees of elevation, late afternoon: long enough shadows to read the stand
                // structure on the pitch, high enough that the whole bowl is lit.
                if (sunT != null) sunT.rotation = Quaternion.Euler(52f, -38f, 0f);
                if (sun != null)
                {
                    sun.intensity = 1.55f;
                    sun.color = new Color(1f, 0.965f, 0.915f);
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.88f;
                }
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1.15f;
                SetFog(new Color(0.66f, 0.74f, 0.86f), 200f, 700f);
                SetSky(sky, 0.62f, 1.12f, new Color(0.44f, 0.58f, 0.80f), new Color(0.52f, 0.55f, 0.50f), 0.03f);
                SetFloodlights(root, 0.12f);
                break;

            case TimeOfDay.Dusk:
                if (sunT != null) sunT.rotation = Quaternion.Euler(9f, -30f, 0f);
                if (sun != null)
                {
                    sun.intensity = 0.85f;
                    sun.color = new Color(1f, 0.72f, 0.48f);
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.80f;
                }
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 0.75f;
                SetFog(new Color(0.58f, 0.50f, 0.50f), 160f, 620f);
                SetSky(sky, 1.05f, 0.95f, new Color(0.55f, 0.45f, 0.55f), new Color(0.30f, 0.28f, 0.32f), 0.05f);
                SetFloodlights(root, 4.5f);
                break;

            case TimeOfDay.Night:
                // A floodlit pitch is a bright, slightly cool pool of light with dark stands around
                // it. The directional light carries the illumination so the night look survives on the
                // mobile tier, where URP allows no additional lights per object and the four lamp
                // spots cannot reach the grass.
                if (sunT != null) sunT.rotation = Quaternion.Euler(62f, -30f, 0f);
                if (sun != null)
                {
                    sun.intensity = 1.15f;
                    sun.color = new Color(0.80f, 0.88f, 1f);
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.70f;
                }
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.06f, 0.08f, 0.14f);
                RenderSettings.ambientEquatorColor = new Color(0.05f, 0.06f, 0.09f);
                RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.04f);
                SetFog(new Color(0.03f, 0.04f, 0.07f), 120f, 520f);
                SetSky(sky, 1.8f, 0.10f, new Color(0.06f, 0.08f, 0.16f), new Color(0.02f, 0.02f, 0.03f), 0.02f);
                SetFloodlights(root, 7f);
                break;
        }
        Debug.Log("[Presentation] lighting=" + timeOfDay
                  + " sun=" + (sun != null ? sun.intensity.ToString("F2") : "none")
                  + " ambient=" + RenderSettings.ambientMode
                  + " fog=" + (RenderSettings.fog ? "on" : "off"));
    }

    static void SetFog(Color color, float start, float end)
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = color;
        RenderSettings.fogStartDistance = start;
        RenderSettings.fogEndDistance = end;
    }

    static void SetSky(Material sky, float atmosphere, float exposure, Color tint, Color ground, float sunSize)
    {
        if (sky == null) return;
        if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", atmosphere);
        if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", exposure);
        if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", tint);
        if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", ground);
        if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", sunSize);
        RenderSettings.skybox = sky;
    }

    static void SetFloodlights(GameObject root, float intensity)
    {
        Transform flood = root.transform.Find(FloodlightsName);
        if (flood == null) return;
        Light[] lights = flood.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            lights[i].intensity = intensity;
            lights[i].color = new Color(1f, 0.97f, 0.92f);
            lights[i].shadows = LightShadows.None;   // the sun carries the shadows; four shadowed spots would cost more than they show
        }
    }

    // ------------------------------------------------------------------ post-processing

    public static VolumeProfile BuildProfile()
    {
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "IOEF-PostProcess";
        ConfigureProfile(profile);
        return profile;
    }

    public static void ConfigureProfile(VolumeProfile profile)
    {
        if (profile == null) return;

        Tonemapping tonemapping = GetOrAdd<Tonemapping>(profile);
        tonemapping.mode.Override(TonemappingMode.ACES);   // the filmic curve broadcast grading uses

        ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
        color.postExposure.Override(0.12f);
        color.contrast.Override(12f);
        color.saturation.Override(6f);
        color.colorFilter.Override(new Color(1f, 0.995f, 0.975f));

        WhiteBalance balance = GetOrAdd<WhiteBalance>(profile);
        balance.temperature.Override(4f);
        balance.tint.Override(0f);

        Bloom bloom = GetOrAdd<Bloom>(profile);
        bloom.threshold.Override(1.05f);      // only the floodlight heads and white kits
        bloom.intensity.Override(0.28f);
        bloom.scatter.Override(0.62f);
        bloom.tint.Override(new Color(1f, 0.98f, 0.95f));
        bloom.highQualityFiltering.Override(false);

        Vignette vignette = GetOrAdd<Vignette>(profile);
        vignette.color.Override(new Color(0f, 0f, 0f));
        vignette.intensity.Override(0.22f);
        vignette.smoothness.Override(0.45f);
        vignette.rounded.Override(false);

        // Depth of field is off for gameplay: a football game you are playing must never blur the
        // pitch. A broadcast camera preset switches it on for the shot, where a long lens really does
        // throw the far stand out of focus.
        DepthOfField depth = GetOrAdd<DepthOfField>(profile);
        depth.mode.Override(DepthOfFieldMode.Gaussian);
        depth.gaussianStart.Override(45f);
        depth.gaussianEnd.Override(170f);
        depth.gaussianMaxRadius.Override(1.4f);
        depth.highQualitySampling.Override(false);
        depth.active = false;

        Debug.Log("[Presentation] post-process profile components=" + profile.components.Count
                  + " tonemap=ACES bloom=" + bloom.intensity.value.ToString("F2")
                  + " vignette=" + vignette.intensity.value.ToString("F2")
                  + " dof=" + depth.active);
    }

    static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component;
        if (profile.TryGet(out component))
        {
            component.SetAllOverridesTo(true);
            return component;
        }
        return profile.Add<T>(true);
    }

    public static Volume AttachVolume(GameObject root, VolumeProfile profile)
    {
        if (root == null) return null;
        Transform existing = root.transform.Find(VolumeName);
        GameObject go = existing != null ? existing.gameObject : new GameObject(VolumeName);
        if (existing == null) go.transform.SetParent(root.transform, false);
        Volume volume = go.GetComponent<Volume>();
        if (volume == null) volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        if (profile != null) volume.sharedProfile = profile;
        return volume;
    }

    // Used by the camera presets: a broadcast shot is the only place depth of field belongs.
    public static void SetDepthOfField(bool on)
    {
        Volume volume = Object.FindFirstObjectByType<Volume>();
        if (volume == null) return;
        VolumeProfile profile = volume.profile;   // in play mode this is the instance, never the asset
        if (profile == null) return;
        DepthOfField depth;
        if (profile.TryGet(out depth)) depth.active = on;
    }

    // ------------------------------------------------------------------ camera and pipeline

    public static void ApplyCamera(GameObject root)
    {
        if (root == null) return;
        Transform camT = root.transform.Find(CameraName);
        Camera cam = camT != null ? camT.GetComponent<Camera>() : Camera.main;
        if (cam == null) return;

        cam.fieldOfView = 36f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 600f;
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        if (data != null)
        {
            data.renderPostProcessing = true;
            data.renderShadows = true;
        }

        // The live camera keeps the scene's own pan; only its height and lens change, so the bowl and
        // the crowd are in frame instead of the pitch alone.
        BroadcastCamera pan = cam.GetComponent<BroadcastCamera>();
        if (pan != null)
        {
            cam.transform.position = new Vector3(0f, 15f, -36f);
            cam.transform.LookAt(new Vector3(0f, 2.5f, 4f));
            pan.baseHeight = 15f;
            pan.panAmplitude = 7f;
            pan.panSpeed = 0.06f;
        }
        Debug.Log("[Presentation] camera fov=" + cam.fieldOfView + " post=" + (data != null && data.renderPostProcessing));
    }

    // Sets the pipeline features the look depends on. Called for both tiers when the scene is built.
    public static void ConfigurePipeline(UniversalRenderPipelineAsset asset, bool softShadows, int msaa,
                                         bool hdr, float shadowDistance, int cascades, int additionalLights)
    {
        if (asset == null) return;
        asset.supportsSoftShadows = softShadows;
        asset.msaaSampleCount = msaa;
        asset.supportsHDR = hdr;
        asset.shadowDistance = shadowDistance;
        asset.shadowCascadeCount = cascades;
        asset.additionalLightsPerObjectLimit = additionalLights;
        Debug.Log("[Presentation] pipeline " + asset.name + " hdr=" + asset.supportsHDR + " msaa=" + asset.msaaSampleCount
                  + " softShadows=" + asset.supportsSoftShadows + " shadowDistance=" + asset.shadowDistance
                  + " cascades=" + asset.shadowCascadeCount + " additionalLights=" + asset.additionalLightsPerObjectLimit);
    }
}
