using UnityEngine;
using UnityEngine.Rendering.Universal;

// Camera framings that match how television covers a match, in the same metres the pitch is built
// in. The main broadcast camera in a real stadium sits at the back of the main stand on the halfway
// line with a long lens: 18-22 m above the pitch, 55-70 m from the far touchline, a vertical field of
// view around 25 degrees, which is why a television wide shot shows roughly half the pitch and the
// rest of the bowl around it. The presets below are those numbers plus the lower touchline camera and
// the behind-goal camera a director cuts to.
//
// This is framing data, not camera behaviour: the live camera keeps its own BroadcastCamera pan, and
// these presets are applied by the capture so a picture can be judged against a real broadcast angle.
public static class BroadcastFraming
{
    public struct Preset
    {
        public readonly string name;
        public readonly Vector3 position;
        public readonly Vector3 target;
        public readonly float fieldOfView;
        public readonly bool depthOfField;

        public Preset(string name, Vector3 position, Vector3 target, float fieldOfView, bool depthOfField)
        {
            this.name = name;
            this.position = position;
            this.target = target;
            this.fieldOfView = fieldOfView;
            this.depthOfField = depthOfField;
        }
    }

    // x runs along the touchline (pitch length 105 m), z across it (width 68 m), y up.
    public static readonly Preset[] Presets =
    {
        // Long lens from the back of the main stand on the halfway line: the shot a broadcast opens on.
        new Preset("broadcast_main", new Vector3(0f, 20f, -60f), new Vector3(0f, 1.5f, 0f), 25f, true),
        // The same camera pulled wide enough to show the whole bowl, for judging the stands.
        new Preset("broadcast_wide", new Vector3(0f, 26f, -78f), new Vector3(0f, 2f, 0f), 32f, false),
        // Low touchline camera: the angle that shows the pitch surface and the players' size.
        new Preset("touchline_low", new Vector3(0f, 5.5f, -26f), new Vector3(0f, 1.2f, 8f), 33f, true),
        // Behind the west goal, the height a goal-line camera sits at.
        new Preset("behind_goal", new Vector3(-62f, 15f, 0f), new Vector3(0f, 1f, 0f), 27f, true),
        // High tactical angle, the one a broadcast uses for shape and pressing.
        new Preset("high_tactical", new Vector3(0f, 40f, -82f), new Vector3(0f, 0f, 2f), 30f, false),
        // Looks up into the south stand: the shot that shows whether the crowd reads as a crowd.
        new Preset("crowd_detail", new Vector3(0f, 9f, -28f), new Vector3(0f, 10f, -48f), 38f, false)
    };

    public static Preset Find(string name)
    {
        for (int i = 0; i < Presets.Length; i++)
            if (Presets[i].name == name) return Presets[i];
        return Presets[0];
    }

    public static void Apply(Camera cam, Preset preset)
    {
        if (cam == null) return;
        cam.transform.position = preset.position;
        cam.transform.LookAt(preset.target);
        cam.fieldOfView = preset.fieldOfView;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 600f;
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        if (data != null)
        {
            data.renderPostProcessing = true;
            data.renderShadows = true;
        }
        StadiumLook.SetDepthOfField(preset.depthOfField);
    }
}
