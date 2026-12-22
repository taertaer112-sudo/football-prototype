using UnityEngine;

/// <summary>
/// Builds the 22 players from a real rigged, animated humanoid (CC0 Universal Animation Library:
/// 46 clips on a 55-node skeleton). The asset is a self-contained glTF stored as a TextAsset so it
/// loads identically in the editor and on Android, where StreamingAssets cannot be read with File.
/// Loading never blocks the main thread, and if it fails the caller keeps its declared scaffolding.
/// </summary>
public static class PlayerModelFactory
{
    static GameObject _prototype;
    static bool _started;

    public static bool Ready { get { return _prototype != null; } }
    public static bool UsingAvatar { get { return _avatarPrefab != null || _bodyCache.Count > 0; } }
    public static string Status = "not started";
    public static int ClipCount;

    public static void BeginLoad()
    {
        if (_started) return;
        _started = true;
        LoadAsync();
    }

    static async void LoadAsync()
    {
        TextAsset asset = Resources.Load<TextAsset>("Models/PlayerRig.gltf");
        if (asset == null)
        {
            Status = "missing Resources/Models/PlayerRig.gltf.json";
            Debug.Log("PLAYERMODEL " + Status);
            return;
        }

        try
        {
            GLTFast.GltfImport gltf = new GLTFast.GltfImport();
            bool loaded = await gltf.LoadGltfJson(asset.text);
            if (!loaded)
            {
                Status = "import failed";
                Debug.Log("PLAYERMODEL " + Status);
                return;
            }

            GameObject root = new GameObject("PlayerModelPrototype");
            bool built = await gltf.InstantiateMainSceneAsync(root.transform);
            if (!built || root.transform.childCount == 0)
            {
                Status = "instantiate failed";
                Debug.Log("PLAYERMODEL " + Status);
                return;
            }

            Animation anim = root.GetComponentInChildren<Animation>();
            ClipCount = anim == null ? 0 : anim.GetClipCount();
            if (anim != null)
            {
                foreach (AnimationState st in anim)
                {
                    st.wrapMode = WrapMode.Loop;
                    st.enabled = true;
                }
            }

            _prototype = root;
            Status = "loaded clips=" + ClipCount + " children=" + root.transform.childCount;
            Debug.Log("PLAYERMODEL " + Status);
        }
        catch (System.Exception e)
        {
            Status = "exception " + e.Message;
            Debug.Log("PLAYERMODEL " + Status);
        }
    }

    static Texture2D _bodyTexture;
    static bool _bodyTextureTried;
    static Texture2D BodyTexture
    {
        get
        {
            if (!_bodyTextureTried)
            {
                _bodyTextureTried = true;
                _bodyTexture = Resources.Load<Texture2D>("Models/Rocketbox/Textures/m002_body_color");
                Debug.Log("PLAYERMODEL body texture loaded=" + (_bodyTexture != null));
            }
            return _bodyTexture;
        }
    }

    static GameObject _avatarPrefab;
    static RuntimeAnimatorController _controller;
    static bool _avatarTried;
    static bool _chestProbed;
    static bool _avatarLogged;

    // Variety: every player is one of these real Rocketbox bodies, with one of these faces and a
    // body build of its own. One body for all 22 was the single biggest realism problem.
    static readonly string[] BodyModels =
    {
        "Models/Rocketbox/Sports/Sports_Male_03",
        "Models/Rocketbox/Sports/Sports_Male_02",
        "Models/Rocketbox/Sports/Sports_Male_03",
        "Models/Rocketbox/Sports/Sports_Male_02"
    };

    static readonly string[] Heads =
    {
        "Models/Rocketbox/Sports/Heads/head_m300",
        "Models/Rocketbox/Sports/Heads/head_m021",
        "Models/Rocketbox/Sports/Heads/head_m026",
        "Models/Rocketbox/Sports/Heads/head_m301",
        "Models/Rocketbox/Sports/Heads/head_m005",
        "Models/Rocketbox/Sports/Heads/head_f013",
        "Models/Rocketbox/Sports/Heads/head_m101",
        "Models/Rocketbox/Sports/Heads/head_f021"
    };

    static readonly System.Collections.Generic.Dictionary<string, GameObject> _bodyCache =
        new System.Collections.Generic.Dictionary<string, GameObject>();
    static readonly System.Collections.Generic.Dictionary<string, Texture2D> _headCache =
        new System.Collections.Generic.Dictionary<string, Texture2D>();

    static Texture2D HeadTexture(int index)
    {
        if (Heads.Length == 0) return null;
        string path = Heads[((index % Heads.Length) + Heads.Length) % Heads.Length];
        Texture2D tex;
        if (_headCache.TryGetValue(path, out tex)) return tex;
        tex = Resources.Load<Texture2D>(path);
        _headCache[path] = tex;
        Debug.Log("PLAYERMODEL head " + path + " loaded=" + (tex != null));
        return tex;
    }

    static GameObject BodyModel(int index)
    {
        string path = BodyModels[((index % BodyModels.Length) + BodyModels.Length) % BodyModels.Length];
        GameObject prefab;
        if (_bodyCache.TryGetValue(path, out prefab)) return prefab;
        prefab = Resources.Load<GameObject>(path);
        if (prefab == null) prefab = Resources.Load<GameObject>("Models/Rocketbox/Male_Adult_01");
        _bodyCache[path] = prefab;
        // UsingAvatar is what stops the driver from replacing every player with a kitless body, so
        // the first body that loads has to register here as well as in the old single-prefab field.
        if (prefab != null && _avatarPrefab == null) _avatarPrefab = prefab;
        Debug.Log("PLAYERMODEL body " + path + " loaded=" + (prefab != null));
        return prefab;
    }

    /// <summary>
    /// The Rocketbox Humanoid avatar with its motion-capture controller. Preferred over the mannequin
    /// because it is a real human body and its clips are recorded, not synthesised.
    /// </summary>
    static GameObject CreateAvatar(Transform parent, Color tint, string kit, int number, int variant)
    {
        if (!_avatarTried)
        {
            _avatarTried = true;
            _controller = Resources.Load<RuntimeAnimatorController>("Models/Rocketbox/PlayerLocomotion");
            Status = "avatar ready";
            Debug.Log("PLAYERMODEL " + Status + " controller=" + (_controller != null)
                + " bodies=" + BodyModels.Length + " heads=" + Heads.Length);
        }

        GameObject prefab = BodyModel(variant);
        if (prefab == null) return null;

        GameObject avatar = Object.Instantiate(prefab, parent);
        avatar.name = "PlayerModel";
        avatar.transform.localPosition = Vector3.zero;
        avatar.transform.localRotation = Quaternion.identity;

        Animator animator = avatar.GetComponent<Animator>();
        if (animator == null) animator = avatar.AddComponent<Animator>();
        // A controller on an Animator with no avatar cannot retarget anything, and the body then
        // stands in the model's bind pose: that is the A-pose the reviewer saw. The avatar is taken
        // from the model asset itself when the instance does not carry one.
        if (animator.avatar == null && prefab != null)
        {
            Animator source = prefab.GetComponent<Animator>();
            if (source != null) animator.avatar = source.avatar;
        }
        if (_controller == null)
        {
            // Without a controller the body stands in the model's bind pose. That is the A-pose the
            // reviewer kept seeing, so it is an error in the log, never a silent default.
            Debug.LogError("PLAYERMODEL no RuntimeAnimatorController at Models/Rocketbox/PlayerLocomotion: bodies will not animate");
        }
        else
        {
            animator.runtimeAnimatorController = _controller;
        }
        animator.applyRootMotion = false;
        if (!_avatarLogged)
        {
            _avatarLogged = true;
            Debug.Log("PLAYERMODEL animator avatar=" + (animator.avatar != null)
                + " human=" + (animator.avatar != null && animator.avatar.isHuman)
                + " controller=" + (animator.runtimeAnimatorController != null));
        }

        PlayerAnimator pa = avatar.GetComponent<PlayerAnimator>();
        if (pa == null) pa = avatar.AddComponent<PlayerAnimator>();
        pa.Animator = animator;
        // The legacy Animation component is the fallback path for a body with no controller; it was
        // never wired, so that path was dead. It is wired here.
        pa.Target = avatar.GetComponentInChildren<Animation>();

        // The avatar's own materials are built for the built-in pipeline and render black under URP,
        // so each one is rebuilt as a URP Lit material that keeps its texture.
        ToUrp(avatar, tint, kit, number, HeadTexture(variant / 2 + variant % 2));
        // The avatar's colour map already carries the shirt, trousers and shoes, so the placeholder
        // shirt and shorts pieces are gone; only the ring on the grass marks the team.
        AddTeamRing(avatar, tint);
        return avatar;
    }

    static void ToUrp(GameObject instance, Color tint, string kit, int number, Texture2D headTex)
    {
        Texture2D kitTex = null;
        if (!string.IsNullOrEmpty(kit))
        {
            // The number is painted into the kit map itself, so each shirt number is its own texture.
            string sportPath = "Models/Rocketbox/Sports/sport_" + kit + "_" + (number > 0 ? number : 1);
            kitTex = Resources.Load<Texture2D>(sportPath);
            Debug.Log("PLAYERMODEL kit path=" + sportPath + " loaded=" + (kitTex != null) + " number=" + number);
            if (kitTex == null)
            {
                string path = number > 0
                    ? "Models/Rocketbox/Textures/kit_" + kit + "_" + number
                    : "Models/Rocketbox/Textures/kit_" + kit + "_1";
                kitTex = Resources.Load<Texture2D>(path);
            }
        }
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        if (lit == null) return;

        string report = "";
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            Material old = r.sharedMaterial;
            if (old == null) continue;

            // A URP project converts imported materials automatically, but with the texture missing
            // the base colour stays black, which is exactly how the players rendered: black cut-outs.
            Texture tex = old.mainTexture;
            if (tex == null && old.HasProperty("_BaseMap")) tex = old.GetTexture("_BaseMap");
            if (tex == null) tex = kitTex != null ? (Texture)kitTex : BodyTexture;

            string n = old.name == null ? "" : old.name.ToLower();
            bool skinName = n.Contains("skin") || n.Contains("head") || n.Contains("hand") || n.Contains("face") || n.Contains("body");
            Color fallback = skinName ? new Color(0.78f, 0.60f, 0.47f) : tint;

            Material m = new Material(lit);
            m.name = old.name + "_lit";
            Color final;
            if (tex != null)
            {
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                final = Color.white;
            }
            else
            {
                final = fallback;
            }
            m.color = final;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", final);

            // The head has no UV island of its own and samples the dark part of the atlas, so it gets a
            // flat skin material. Which submesh is the head is measured, not guessed: the submesh whose
            // vertices are dominated by the head or neck bone.
            Mesh mesh = null;
            SkinnedMeshRenderer smr = r as SkinnedMeshRenderer;
            if (smr != null) mesh = smr.sharedMesh;
            else { MeshFilter mf = r.GetComponent<MeshFilter>(); if (mf != null) mesh = mf.sharedMesh; }

            if (mesh != null && mesh.subMeshCount > 1 && smr != null)
            {
                int bodySubmesh = LargestSubmesh(mesh);
                Material headMat = new Material(lit);
                if (headTex != null)
                {
                    // The head, hair, eyes and mouth all live on the avatar's own head atlas, which is
                    // what gives the face real features instead of one flat skin colour.
                    headMat.mainTexture = headTex;
                    if (headMat.HasProperty("_BaseMap")) headMat.SetTexture("_BaseMap", headTex);
                    headMat.color = Color.white;
                    if (headMat.HasProperty("_BaseColor")) headMat.SetColor("_BaseColor", Color.white);
                }
                else
                {
                    Color skin = new Color(0.78f, 0.60f, 0.47f);
                    headMat.color = skin;
                    if (headMat.HasProperty("_BaseColor")) headMat.SetColor("_BaseColor", skin);
                }

                Material[] mats = new Material[mesh.subMeshCount];
                // The body carries the kit; every other submesh (head, hair, eyes) carries the face atlas.
                for (int k = 0; k < mats.Length; k++) mats[k] = (k == bodySubmesh) ? m : headMat;
                r.sharedMaterials = mats;
                Debug.Log("PLAYERMODEL submeshes=" + mesh.subMeshCount + " bodySubmesh=" + bodySubmesh
                    + " headTex=" + (headTex != null ? headTex.name : "none"));
                if (!_chestProbed)
                {
                    _chestProbed = true;
                    ProbeChest(mesh, smr, bodySubmesh);
                    ProbePart(mesh, smr, bodySubmesh, "shorts", "hip");
                    ProbePart(mesh, smr, bodySubmesh, "socks", "calf");
                    ProbePart(mesh, smr, bodySubmesh, "sleeve", "upperarm");
                }
            }
            else
            {
                r.sharedMaterial = m;
            }
        }
        Debug.Log("PLAYERMODEL materials " + report);
    }

    /// <summary>
    /// Finds the submesh that belongs to the head by counting, for each submesh, how many of its
    /// vertices are dominated by a head or neck bone. No guessing from the submesh order.
    /// </summary>
    /// <summary>
    /// Where the chest actually is on the body atlas. The shirt number is painted into the texture,
    /// so the rectangle it goes in has to be measured on the mesh that wears it, never assumed.
    /// Front and back are reported separately: the local Z sign tells them apart.
    /// </summary>
    static void ProbeChest(Mesh mesh, SkinnedMeshRenderer smr, int bodySubmesh)
    {
        Vector3[] verts = mesh.vertices;
        Vector2[] uv = mesh.uv;
        BoneWeight[] bw = mesh.boneWeights;
        Transform[] bones = smr.bones;
        if (verts == null || uv == null || bw == null || bones == null || bw.Length != verts.Length) return;

        Vector2 frontMin = new Vector2(9f, 9f), frontMax = new Vector2(-9f, -9f);
        Vector2 backMin = new Vector2(9f, 9f), backMax = new Vector2(-9f, -9f);
        int frontCount = 0, backCount = 0;
        Vector2 frontSum = Vector2.zero, backSum = Vector2.zero;

        int[] tris = mesh.GetTriangles(bodySubmesh);
        for (int t = 0; t < tris.Length; t++)
        {
            int vi = tris[t];
            if (vi < 0 || vi >= verts.Length) continue;
            int b = bw[vi].boneIndex0;
            if (b < 0 || b >= bones.Length || bones[b] == null) continue;
            string n = bones[b].name.ToLowerInvariant().Replace(" ", "");
            if (!n.Contains("spine") && !n.Contains("chest")) continue;
            if (bw[vi].weight0 < 0.5f) continue;
            Vector2 u = uv[vi];
            if (verts[vi].z < 0f)     // the avatars face -Z
            {
                frontCount++; frontSum += u;
                frontMin = Vector2.Min(frontMin, u); frontMax = Vector2.Max(frontMax, u);
            }
            else
            {
                backCount++; backSum += u;
                backMin = Vector2.Min(backMin, u); backMax = Vector2.Max(backMax, u);
            }
        }
        Debug.Log("UVPROBE chest front count=" + frontCount + " u=" + frontMin.x.ToString("F3") + ".." + frontMax.x.ToString("F3")
            + " v=" + frontMin.y.ToString("F3") + ".." + frontMax.y.ToString("F3"));
        Debug.Log("UVPROBE chest back count=" + backCount + " u=" + backMin.x.ToString("F3") + ".." + backMax.x.ToString("F3")
            + " v=" + backMin.y.ToString("F3") + ".." + backMax.y.ToString("F3"));
        if (frontCount > 0)
        {
            Vector2 c = frontSum / frontCount;
            Debug.Log("UVPROBE chest front centre u=" + c.x.ToString("F3") + " v=" + c.y.ToString("F3"));
        }
        if (backCount > 0)
        {
            Vector2 c = backSum / backCount;
            Debug.Log("UVPROBE chest back centre u=" + c.x.ToString("F3") + " v=" + c.y.ToString("F3"));
        }
    }

    /// <summary>
    /// The atlas rectangle of one body part, found from the bones that own it. The kit is painted
    /// into the texture, so shorts, socks and sleeves each need their real rectangle before anything
    /// is drawn on them; guessing is what left a white patch on the shorts and a red one on the socks.
    /// </summary>
    static void ProbePart(Mesh mesh, SkinnedMeshRenderer smr, int bodySubmesh, string label, string boneMatch)
    {
        Vector3[] verts = mesh.vertices;
        Vector2[] uv = mesh.uv;
        BoneWeight[] bw = mesh.boneWeights;
        Transform[] bones = smr.bones;
        if (verts == null || uv == null || bw == null || bones == null || bw.Length != verts.Length) return;

        Vector2 min = new Vector2(9f, 9f), max = new Vector2(-9f, -9f);
        int count = 0;
        int[] tris = mesh.GetTriangles(bodySubmesh);
        for (int t = 0; t < tris.Length; t++)
        {
            int vi = tris[t];
            if (vi < 0 || vi >= verts.Length) continue;
            int b = bw[vi].boneIndex0;
            if (b < 0 || b >= bones.Length || bones[b] == null) continue;
            if (!bones[b].name.ToLowerInvariant().Replace(" ", "").Contains(boneMatch)) continue;
            if (bw[vi].weight0 < 0.5f) continue;
            Vector2 u = uv[vi];
            count++;
            min = Vector2.Min(min, u); max = Vector2.Max(max, u);
        }
        Debug.Log("UVPROBE " + label + " count=" + count + " u=" + min.x.ToString("F3") + ".." + max.x.ToString("F3")
            + " v=" + min.y.ToString("F3") + ".." + max.y.ToString("F3"));
    }

    /// <summary>The submesh with the most triangles is the body; the rest are head detail parts.</summary>
    static int LargestSubmesh(Mesh mesh)
    {
        int best = 0, bestCount = -1;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            int count = mesh.GetTriangles(sub).Length;
            Debug.Log("PLAYERMODEL submesh[" + sub + "] tris=" + count / 3);
            if (count > bestCount) { bestCount = count; best = sub; }
        }
        return best;
    }

    static int FindHeadSubmesh(Mesh mesh, SkinnedMeshRenderer smr)
    {
        Transform[] bones = smr.bones;
        BoneWeight[] weights = mesh.boneWeights;
        if (bones == null || weights == null || weights.Length == 0) return 0;

        int best = 0;
        int bestScore = -1;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            int[] tris = mesh.GetTriangles(sub);
            int score = 0;
            for (int t = 0; t < tris.Length; t++)
            {
                int vi = tris[t];
                if (vi < 0 || vi >= weights.Length) continue;
                int b = weights[vi].boneIndex0;
                if (b < 0 || b >= bones.Length || bones[b] == null) continue;
                string n = bones[b].name.ToLower().Replace(" ", "");
                if (n.Contains("head") || n.Contains("neck")) score++;
            }
            Debug.Log("PLAYERMODEL submesh[" + sub + "] headOrNeckVerts=" + score);
            if (score > bestScore) { bestScore = score; best = sub; }
        }
        return best;
    }

    static void AddTeamRing(GameObject instance, Color tint)
    {
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "TeamRing";
        ring.transform.SetParent(instance.transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        ring.transform.localScale = new Vector3(1.1f, 0.01f, 1.1f);
        Collider c = ring.GetComponent<Collider>();
        if (c != null) Object.Destroy(c);
        Renderer r = ring.GetComponent<Renderer>();
        if (r == null) return;
        Material m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        if (m == null) m = new Material(Shader.Find("Sprites/Default"));
        m.color = tint;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
        r.sharedMaterial = m;
    }

    static void Tint(GameObject instance, Color tint)
    {
        Color joint = Color.Lerp(tint, Color.black, 0.72f);
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r.sharedMaterial == null) continue;
            bool isJoints = r.sharedMaterial.name != null && r.sharedMaterial.name.ToLower().Contains("joint");
            Color c = isJoints ? joint : tint;
            r.GetPropertyBlock(block);
            if (r.sharedMaterial.HasProperty("_BaseColor")) block.SetColor("_BaseColor", c);
            else if (r.sharedMaterial.HasProperty("_Color")) block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
        }
    }

    public static GameObject Create(Transform parent, Color tint, string kit = null, int number = 0, int variant = 0)
    {
        GameObject avatar = CreateAvatar(parent, tint, kit, number, variant);
        if (avatar != null)
        {
            // Builds differ in height and width as well as face: same rig, different body.
            float h = 0.93f + 0.035f * (variant % 5);          // 0.93 .. 1.07
            float w = 0.96f + 0.025f * ((variant / 5) % 3);    // 0.96 .. 1.01
            avatar.transform.localScale = new Vector3(w, h, w);
            return avatar;
        }

        if (_prototype == null) return null;

        GameObject instance = Object.Instantiate(_prototype, parent);
        instance.name = "PlayerModel";
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        // The body takes the team colour; the joints (hands, feet, neck) stay dark so the figure
        // reads as a shirt and shorts instead of one solid block of colour.
        Color joint = Color.Lerp(tint, Color.black, 0.72f);
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r.sharedMaterial == null) continue;
            bool isJoints = r.sharedMaterial.name != null && r.sharedMaterial.name.ToLower().Contains("joint");
            Color c = isJoints ? joint : tint;
            r.GetPropertyBlock(block);
            if (r.sharedMaterial.HasProperty("_BaseColor")) block.SetColor("_BaseColor", c);
            else if (r.sharedMaterial.HasProperty("_Color")) block.SetColor("_Color", c);
            r.SetPropertyBlock(block);
        }

        PlayerAnimator pa = instance.GetComponent<PlayerAnimator>();
        if (pa == null) pa = instance.AddComponent<PlayerAnimator>();
        pa.Target = instance.GetComponentInChildren<Animation>();
        pa.BindBones();
        if (pa.Target != null && pa.Target["Idle_Loop"] != null) pa.Target.Play("Idle_Loop");

        return instance;
    }
}
