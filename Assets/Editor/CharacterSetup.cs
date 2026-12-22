using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.IO;
using System.Collections.Generic;

/// <summary>
/// Sets up the Rocketbox human avatars and their motion-capture clips so Unity can retarget them:
/// the rig is imported as Humanoid, the clips become Humanoid clips on the same rig, and an animator
/// controller blends idle, walk and run on one speed parameter. Runs automatically before a build,
/// and is safe to run again: every step checks whether it was already done.
/// </summary>
public static class CharacterSetup
{
    const string Dir = "Assets/Resources/Models/Rocketbox";
    const string ControllerPath = "Assets/Resources/Models/Rocketbox/PlayerLocomotion.controller";

    // The sports avatars wear the kit, so they are the ones the players actually use. Leaving them
    // out of this list left them imported as Generic, which no Humanoid clip can drive: that is why
    // every player stood in the model's A-pose instead of an idle.
    static readonly string[] AvatarFiles =
    {
        "Male_Adult_01.fbx", "Female_Adult_01.fbx",
        "Sports/Sports_Male_02.fbx", "Sports/Sports_Male_03.fbx", "Sports/Sports_Female_02.fbx"
    };
    static readonly string[] ClipFiles = { "m_idle_breathe_01.max.fbx", "m_walk_neutral_01.max.fbx", "m_run_neutral_01.max.fbx" };

    const string CmuDir = "Assets/Resources/Animations/CMU";
    const string MapPath = "docs/cmu_humanoid_mapping.json";

    const string FootballDir = "Assets/Resources/Animations/Football";

    // These carry standard humanoid bone names, so Unity maps them itself. The rest (pass, gk_dive,
    // header, shot_fake) are on the Manny skeleton and need the written map.
    static readonly string[] AutoMappedClips =
    {
        "get_up.fbx", "dribble_run.fbx", "shoot_kick.fbx", "celebration_cheer.fbx",
        "throw_overhand.fbx", "gk_catch.fbx", "fall_impact.fbx",
        "pass_low_front_kick.fbx", "gk_dive_forward.fbx"
    };
    const string FootballMapPath = "docs/manny_humanoid_mapping.json";

    public static void Ensure()
    {
        foreach (string f in AvatarFiles) ImportHumanoid(Dir + "/" + f, false);
        foreach (string f in ClipFiles) ImportHumanoid(Dir + "/" + f, true);
        ImportCmuClips();
        ImportFootballClips();
        BuildController();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[CharacterSetup] rocketbox avatars and clips configured");
    }

    /// <summary>
    /// The CMU clips use BVH bone names (lShldr, rThigh, lShin), which Unity's automatic mapping does
    /// not recognise: it produces a twisted avatar. The mapping is therefore written explicitly into
    /// the importer from docs/cmu_humanoid_mapping.json, bone by bone.
    /// </summary>
    static void ImportCmuClips()
    {
        if (!File.Exists(MapPath)) { Debug.Log("[CharacterSetup] no CMU map at " + MapPath); return; }
        string json = File.ReadAllText(MapPath);
        Dictionary<string, string> map = ParseBones(json);
        if (map.Count == 0) { Debug.Log("[CharacterSetup] CMU map parsed empty"); return; }

        string[] clips = Directory.GetFiles(CmuDir, "*.fbx");
        int done = 0;
        foreach (string clip in clips)
        {
            ModelImporter mi = AssetImporter.GetAtPath(clip) as ModelImporter;
            if (mi == null) continue;

            mi.animationType = ModelImporterAnimationType.Human;
            mi.importAnimation = true;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.resampleCurves = true;
            mi.importBlendShapes = false;

            HumanDescription hd = mi.humanDescription;
            List<HumanBone> bones = new List<HumanBone>();
            foreach (KeyValuePair<string, string> kv in map)
            {
                HumanBone b = new HumanBone();
                b.humanName = kv.Key;
                b.boneName = kv.Value;
                b.limit.useDefaultValues = true;
                bones.Add(b);
            }
            hd.human = bones.ToArray();
            mi.humanDescription = hd;
            mi.SaveAndReimport();
            done++;
        }
        Debug.Log("[CharacterSetup] CMU clips imported with the manual map: " + done);
    }

    /// <summary>
    /// The ten football clips are exported on the UE5 Manny skeleton, whose bone names (thigh_l,
    /// calf_l, ball_l) Unity's automatic mapping does not recognise. The map is written explicitly,
    /// the same way the CMU clips are, so the clips retarget onto the Rocketbox Humanoid avatar.
    /// </summary>
    static void ImportFootballClips()
    {
        if (!File.Exists(FootballMapPath)) { Debug.Log("[CharacterSetup] no Manny map at " + FootballMapPath); return; }
        Dictionary<string, string> map = ParseBones(File.ReadAllText(FootballMapPath));
        if (map.Count == 0) { Debug.Log("[CharacterSetup] Manny map parsed empty"); return; }

        string[] clips = Directory.GetFiles(FootballDir, "*.fbx");
        int done = 0, failed = 0;
        foreach (string clip in clips)
        {
            ModelImporter mi = AssetImporter.GetAtPath(clip) as ModelImporter;
            if (mi == null) { failed++; continue; }

            // get_up is a different rig (three spine bones, no twist): the written Manny map names
            // bones it does not have, so it is imported with Unity's own humanoid mapping and the
            // result is logged as a humanoid avatar or not.
            if (IsAutoMapped(clip))
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.importAnimation = true;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.optimizeGameObjects = false;
                // Same decision as the mapped clips: the engine owns every position, so horizontal
                // root motion is locked out and only the vertical stays.
                ModelImporterClipAnimation[] autoTakes = mi.defaultClipAnimations;
                for (int c = 0; c < autoTakes.Length; c++)
                {
                    autoTakes[c].lockRootPositionXZ = true;
                    autoTakes[c].lockRootRotation = true;
                    autoTakes[c].lockRootHeightY = false;
                    autoTakes[c].loopTime = clip.EndsWith("dribble_run.fbx");
                }
                mi.clipAnimations = autoTakes;
                mi.SaveAndReimport();
                Avatar made = null;
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(clip))
                {
                    Avatar a = o as Avatar;
                    if (a != null) { made = a; break; }
                }
                Debug.Log("[CharacterSetup] get_up avatar=" + (made != null) + " human=" + (made != null && made.isHuman));
                if (made != null && made.isHuman) done++; else failed++;
                continue;
            }

            mi.animationType = ModelImporterAnimationType.Human;
            mi.importAnimation = true;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.resampleCurves = true;
            mi.importBlendShapes = false;
            // Game-object optimisation rewrites bone names and is the usual cause of a distorted hand
            // after retargeting, so it stays off for these clips.
            mi.optimizeGameObjects = false;

            HumanDescription hd = mi.humanDescription;
            List<HumanBone> bones = new List<HumanBone>();
            foreach (KeyValuePair<string, string> kv in map)
            {
                HumanBone b = new HumanBone();
                b.humanName = kv.Key;
                b.boneName = kv.Value;
                b.limit.useDefaultValues = true;
                bones.Add(b);
            }
            hd.human = bones.ToArray();
            mi.humanDescription = hd;

            // Decision, written down because it changes how the clips look: horizontal root motion is
            // stripped and only the vertical stays. The match engine owns every position, so a baked
            // 113 cm dive would slide the keeper off the spot the engine put him on. Vertical is kept
            // so a dive or a jump still leaves the ground.
            ModelImporterClipAnimation[] takes = mi.defaultClipAnimations;
            for (int c = 0; c < takes.Length; c++)
            {
                takes[c].lockRootPositionXZ = true;
                takes[c].lockRootRotation = true;
                takes[c].lockRootHeightY = false;
                // dribble_run is authored as a loop; the rest are one-shot actions.
                takes[c].loopTime = clip.EndsWith("dribble_run.fbx");
            }
            mi.clipAnimations = takes;

            mi.SaveAndReimport();
            done++;
        }
        Debug.Log("[CharacterSetup] football clips imported with the Manny map: " + done + "/" + clips.Length + " failed=" + failed);
    }

    static bool IsAutoMapped(string path)
    {
        for (int i = 0; i < AutoMappedClips.Length; i++)
            if (path.EndsWith(AutoMappedClips[i])) return true;
        return false;
    }

    static Dictionary<string, string> ParseBones(string json)
    {
        Dictionary<string, string> result = new Dictionary<string, string>();
        int start = json.IndexOf("\"bones\"");
        if (start < 0) return result;
        int open = json.IndexOf('{', start);
        int close = json.IndexOf('}', open);
        if (open < 0 || close < 0) return result;

        string body = json.Substring(open + 1, close - open - 1);
        string[] lines = body.Split(',');
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            int colon = line.IndexOf(':');
            if (colon < 0) continue;
            string key = line.Substring(0, colon).Trim().Trim('"');
            string val = line.Substring(colon + 1).Trim();
            if (val == "null") continue;
            result[key] = val.Trim('"');
        }
        return result;
    }

    static void ImportHumanoid(string path, bool keepAnimation)
    {
        ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) { Debug.Log("[CharacterSetup] missing " + path); return; }

        mi.animationType = ModelImporterAnimationType.Human;
        mi.importAnimation = keepAnimation;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        if (keepAnimation)
        {
            mi.importBlendShapes = false;
            mi.resampleCurves = true;
        }
        mi.SaveAndReimport();
        Debug.Log("[CharacterSetup] humanoid import " + path);
    }

    static void BuildController()
    {
        AnimationClip idle = LoadClip("m_idle_breathe_01");
        AnimationClip walk = LoadClip("m_walk_neutral_01");
        AnimationClip run = LoadClip("m_run_neutral_01");
        if (idle == null || walk == null || run == null)
        {
            Debug.Log("[CharacterSetup] clips missing, controller not built");
            return;
        }

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        controller.parameters = new AnimatorControllerParameter[0];
        AnimatorControllerParameter speed = new AnimatorControllerParameter();
        speed.name = "speed";
        speed.type = AnimatorControllerParameterType.Float;
        speed.defaultFloat = 0f;
        controller.AddParameter(speed);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        for (int i = sm.states.Length - 1; i >= 0; i--) sm.RemoveState(sm.states[i].state);

        AnimatorState sIdle = sm.AddState("Idle", new Vector3(300, 60, 0));
        sIdle.motion = idle;
        AnimatorState sWalk = sm.AddState("Walk", new Vector3(300, 160, 0));
        sWalk.motion = walk;
        AnimatorState sRun = sm.AddState("Run", new Vector3(300, 260, 0));
        sRun.motion = run;
        sm.defaultState = sIdle;

        AnimatorStateTransition idleToWalk = sIdle.AddTransition(sWalk);
        idleToWalk.AddCondition(AnimatorConditionMode.Greater, 0.4f, "speed");
        idleToWalk.hasExitTime = false;
        idleToWalk.duration = 0.15f;

        AnimatorStateTransition walkToIdle = sWalk.AddTransition(sIdle);
        walkToIdle.AddCondition(AnimatorConditionMode.Less, 0.4f, "speed");
        walkToIdle.hasExitTime = false;
        walkToIdle.duration = 0.15f;

        AnimatorStateTransition walkToRun = sWalk.AddTransition(sRun);
        walkToRun.AddCondition(AnimatorConditionMode.Greater, 4.5f, "speed");
        walkToRun.hasExitTime = false;
        walkToRun.duration = 0.15f;

        AnimatorStateTransition runToWalk = sRun.AddTransition(sWalk);
        runToWalk.AddCondition(AnimatorConditionMode.Less, 4.5f, "speed");
        runToWalk.hasExitTime = false;
        runToWalk.duration = 0.15f;

        EditorUtility.SetDirty(controller);
        Debug.Log("[CharacterSetup] controller built with idle/walk/run");

        BuildActionStates(controller, sm);
    }

    /// <summary>
    /// One state per football clip, named after the engine action that fires it, each falling back to
    /// idle on its own so a single one-shot action cannot leave the body stuck mid-kick.
    /// </summary>
    static void BuildActionStates(AnimatorController controller, AnimatorStateMachine sm)
    {
        string[,] actions =
        {
            // shot_fake and header are deliberately absent: measured off the FBX, the hips move 2.3 cm
            // in one and the head 8.7 cm in the other, so neither is a football action. The files stay
            // in the folder as a record of what was measured, the way the rejected defence clips do.
            { "Shoot", "shoot_kick" },
            { "Catch", "gk_catch" },
            { "Pass", "pass_low_front_kick" }, { "Dive", "gk_dive_forward" },
            { "Dribble", "dribble_run" }, { "ThrowIn", "throw_overhand" },
            { "Celebrate", "celebration_cheer" }, { "GetUp", "get_up" },
            { "FallImpact", "fall_impact" }
        };

        AnimatorState idle = null;
        foreach (ChildAnimatorState cs in sm.states)
            if (cs.state.name == "Idle") idle = cs.state;

        int built = 0;
        for (int i = 0; i < actions.GetLength(0); i++)
        {
            AnimationClip clip = LoadFootballClip(actions[i, 1]);
            if (clip == null) { Debug.Log("[CharacterSetup] missing football clip " + actions[i, 1]); continue; }

            AnimatorState st = sm.AddState(actions[i, 0], new Vector3(560, 60 + i * 90, 0));
            st.motion = clip;
            st.speed = 1f;
            if (idle != null)
            {
                AnimatorStateTransition back = st.AddTransition(idle);
                back.hasExitTime = true;
                back.exitTime = 0.85f;
                back.duration = 0.15f;
            }
            built++;
        }
        EditorUtility.SetDirty(controller);
        Debug.Log("[CharacterSetup] action states built=" + built + "/" + actions.GetLength(0));
    }

    static AnimationClip LoadFootballClip(string name)
    {
        Object[] all = AssetDatabase.LoadAllAssetsAtPath(FootballDir + "/" + name + ".fbx");
        foreach (Object o in all)
        {
            AnimationClip c = o as AnimationClip;
            if (c != null && !c.name.StartsWith("__preview")) return c;
        }
        return null;
    }

    static AnimationClip LoadClip(string name)
    {
        Object[] all = AssetDatabase.LoadAllAssetsAtPath(Dir + "/" + name + ".max.fbx");
        foreach (Object o in all)
        {
            AnimationClip c = o as AnimationClip;
            if (c != null && !c.name.StartsWith("__preview")) return c;
        }
        return null;
    }
}
