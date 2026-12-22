using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEditor.Build;
using System.IO;
using System.Collections.Generic;

// Builds the phase-1 football prototype scene procedurally and exports players.
// Deliberately free of URP type references so it still compiles if URP is absent;
// shaders are resolved by name at runtime.
public static class FootballBuilder
{
    const string SceneDir = "Assets/Scenes";
    const string ScenePath = "Assets/Scenes/Stadium.unity";
    const string TexDir = "Assets/Textures";

    static Material grassMat, lineMat, postMat, netMat, standMat, seatMat, ballMat, roofMat, concreteMat;
    static Material seatMat2, seatMat3, ledMat, lampMat, apronMat, steelMat, hoardMat, hoardWordMat;

    // ---------------------------------------------------------------- helpers
    static Shader LitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        return s;
    }

    static Material Mat(string name, Color c, float smooth = 0.2f, float metal = 0f)
    {
        Material m = new Material(LitShader());
        m.name = name;
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        return m;
    }

    static float Hash01(int x, int y)
    {
        unchecked
        {
            int h = (x * 73856093) ^ (y * 19349663) ^ unchecked((int)0x9e3779b9);
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h >> 8) & 0xFFFF) / 65535f;
        }
    }

    static float ValueNoise(float x, float y)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float xf = x - xi, yf = y - yi;
        float u = xf * xf * (3f - 2f * xf), v = yf * yf * (3f - 2f * yf);
        float a = Hash01(xi, yi), b = Hash01(xi + 1, yi), c = Hash01(xi, yi + 1), d = Hash01(xi + 1, yi + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
    }

    static Texture2D SaveNormalTexture(Texture2D tex, string fileName)
    {
        Directory.CreateDirectory(TexDir);
        string path = TexDir + "/" + fileName;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.NormalMap;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 8;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D SaveTexture(Texture2D tex, string fileName)
    {
        Directory.CreateDirectory(TexDir);
        string path = TexDir + "/" + fileName;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.filterMode = FilterMode.Trilinear;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 4;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // The whole pitch surface is one texture: mowing stripes plus the painted markings.
    // Lines are part of the grass, so they are exactly 12 cm wide, flat, and never z-fight.
    const float SlabX = L + 6f, SlabZ = W + 6f;

    static void Stroke(Texture2D t, float x0, float z0, float x1, float z1, float widthM, Color col)
    {
        int W = t.width, H = t.height;
        float pxX = W / SlabX, pxZ = H / SlabZ;
        Vector2 a = new Vector2((x0 + SlabX * 0.5f) * pxX, (z0 + SlabZ * 0.5f) * pxZ);
        Vector2 b = new Vector2((x1 + SlabX * 0.5f) * pxX, (z1 + SlabZ * 0.5f) * pxZ);
        float half = Mathf.Max(1f, widthM * 0.5f * Mathf.Min(pxX, pxZ));
        int steps = Mathf.CeilToInt(Vector2.Distance(a, b)) + 1;
        int r = Mathf.CeilToInt(half);
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
            int cx = Mathf.RoundToInt(p.x), cy = Mathf.RoundToInt(p.y);
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy > half * half + 0.5f) continue;
                    int px = cx + dx, py = cy + dy;
                    if (px >= 0 && px < W && py >= 0 && py < H) t.SetPixel(px, py, col);
                }
        }
    }

    static void Arc(Texture2D t, float cx, float cz, float radius, float a0, float a1, float widthM, Color col)
    {
        int seg = 96;
        Vector2 prev = Vector2.zero;
        for (int i = 0; i <= seg; i++)
        {
            float a = Mathf.Lerp(a0, a1, i / (float)seg);
            Vector2 p = new Vector2(cx + Mathf.Cos(a) * radius, cz + Mathf.Sin(a) * radius);
            if (i > 0) Stroke(t, prev.x, prev.y, p.x, p.y, widthM, col);
            prev = p;
        }
    }

    // The pitch surface is one texture: mowing stripes plus every painted marking.
    // Lines are part of the grass, so they are exactly 12 cm wide, flat and never z-fight.
    
    static Texture2D GrassTexture()
    {
        const int TW = 2560, TH = 1707;
        Texture2D t = new Texture2D(TW, TH, TextureFormat.RGBA32, true);
        Color dark = new Color(0.15f, 0.36f, 0.15f);
        Color light = new Color(0.24f, 0.50f, 0.21f);
        float[,] height = new float[TH, TW];
        for (int y = 0; y < TH; y++)
        {
            float zMetres = (y / (float)TH) * SlabZ - SlabZ * 0.5f;
            bool lightBand = (Mathf.FloorToInt((zMetres + 60f) / 6.5f) % 2) == 0;
            for (int x = 0; x < TW; x++)
            {
                // grass has two scales: broad patches of slightly different tone, then blades
                float patch = ValueNoise(x * 0.045f, y * 0.045f);
                float blades = ValueNoise(x * 0.75f, y * 0.75f);
                float grain = ValueNoise(x * 2.1f, y * 2.1f);
                height[y, x] = blades * 0.6f + grain * 0.4f;
                Color c = lightBand ? light : dark;
                float tone = 1f + (patch - 0.5f) * 0.28f + (blades - 0.5f) * 0.22f + (grain - 0.5f) * 0.12f;
                t.SetPixel(x, y, new Color(c.r * tone, c.g * tone, c.b * tone));
            }
        }

        Color white = new Color(0.94f, 0.95f, 0.93f);
        const float lw = 0.12f;
        Stroke(t, -HL, -HW, HL, -HW, lw, white);
        Stroke(t, -HL, HW, HL, HW, lw, white);
        Stroke(t, -HL, -HW, -HL, HW, lw, white);
        Stroke(t, HL, -HW, HL, HW, lw, white);
        Stroke(t, 0, -HW, 0, HW, lw, white);
        Arc(t, 0, 0, 9.15f, 0, Mathf.PI * 2f, lw, white);
        Arc(t, 0, 0, 0.12f, 0, Mathf.PI * 2f, 0.24f, white);
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            float gx = sgn * HL;
            float pa = 16.5f, paW = 40.32f * 0.5f;
            Stroke(t, gx - sgn * pa, -paW, gx - sgn * pa, paW, lw, white);
            Stroke(t, gx - sgn * pa, paW, gx, paW, lw, white);
            Stroke(t, gx - sgn * pa, -paW, gx, -paW, lw, white);
            float ga = 5.5f, gaW = 18.32f * 0.5f;
            Stroke(t, gx - sgn * ga, -gaW, gx - sgn * ga, gaW, lw, white);
            Stroke(t, gx - sgn * ga, gaW, gx, gaW, lw, white);
            Stroke(t, gx - sgn * ga, -gaW, gx, -gaW, lw, white);
            float px = gx - sgn * 11f;
            Arc(t, px, 0, 0.12f, 0, Mathf.PI * 2f, 0.24f, white);
            Arc(t, px, 0, 9.15f, sgn > 0 ? Mathf.PI * 0.68f : -Mathf.PI * 0.32f,
                               sgn > 0 ? Mathf.PI * 1.32f : Mathf.PI * 0.32f, lw, white);
            for (int cz = -1; cz <= 1; cz += 2)
                Arc(t, gx, cz * HW, 1f,
                    cz > 0 ? (sgn > 0 ? Mathf.PI : Mathf.PI * 0.5f) : (sgn > 0 ? -Mathf.PI * 0.5f : 0f),
                    cz > 0 ? (sgn > 0 ? Mathf.PI * 1.5f : Mathf.PI) : (sgn > 0 ? 0f : Mathf.PI * 0.5f),
                    lw, white);
        }
        t.Apply();
        Texture2D nrm = new Texture2D(TW, TH, TextureFormat.RGBA32, true);
        for (int y = 0; y < TH; y++)
            for (int x = 0; x < TW; x++)
            {
                float hl = height[y, Mathf.Max(0, x - 1)], hr = height[y, Mathf.Min(TW - 1, x + 1)];
                float hd = height[Mathf.Max(0, y - 1), x], hu = height[Mathf.Min(TH - 1, y + 1), x];
                Vector3 n = new Vector3((hl - hr) * 3.2f, (hd - hu) * 3.2f, 1f).normalized;
                nrm.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f));
            }
        nrm.Apply();
        SaveNormalTexture(nrm, "grass_n.png");
        return SaveTexture(t, "grass.png");
    }

    static void FillRect(Texture2D t, int x0, int y0, int x1, int y1, Color c)
    {
        for (int y = Mathf.Max(0, y0); y < Mathf.Min(t.height, y1); y++)
            for (int x = Mathf.Max(0, x0); x < Mathf.Min(t.width, x1); x++)
                t.SetPixel(x, y, c);
    }

    static Texture2D HoardingTexture()
    {
        // Panel background only: gold frame + royal field. The word is a separate slab
        // (HoardingWordTexture) so it can never be cut by a panel edge.
        const int W = 768, H = 128;
        Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, true);
        Color navy = new Color(0.05f, 0.09f, 0.20f);
        Color royal = new Color(0.10f, 0.32f, 0.68f);
        Color gold = new Color(0.83f, 0.68f, 0.24f);
        FillRect(t, 0, 0, W, H, navy);
        FillRect(t, 0, 0, W, 8, gold);
        FillRect(t, 0, H - 8, W, H, gold);
        FillRect(t, 0, 0, 8, H, gold);
        FillRect(t, W - 8, 0, W, H, gold);
        FillRect(t, 30, 30, W - 30, H - 30, royal);
        t.Apply();
        return SaveTexture(t, "hoarding.png");
    }

    // The IOEF word on its own slab: royal background identical to the panel so the slab
    // disappears into it. Pure white glyphs with a gold outline, centred by construction.
    static void DrawWord(Texture2D t, Color c, int grow)
    {
        int W = t.width, H = t.height;
        int left = (int)(W * 0.15f), right = W - left;
        int gh = (int)(H * 0.60f), y = (H - gh) / 2;
        int st = (int)(gh * 0.17f);          // stroke ~17% of the glyph height
        int g = grow;
        int span = right - left;
        int gap = (int)(span * 0.055f);
        int wi = (int)(span * 0.040f);
        int wo = (int)(span * 0.275f);
        int we = (int)(span * 0.240f);
        int wf = (int)(span * 0.215f);
        int mid = y + gh / 2;
        int x = left;
        // I
        FillRect(t, x - g, y - g, x + wi + g, y + gh + g, c); x += wi + gap;
        // O
        FillRect(t, x - g, y - g, x + wo + g, y + st + g, c);
        FillRect(t, x - g, y + gh - st - g, x + wo + g, y + gh + g, c);
        FillRect(t, x - g, y - g, x + st + g, y + gh + g, c);
        FillRect(t, x + wo - st - g, y - g, x + wo + g, y + gh + g, c);
        x += wo + gap;
        // E: top, middle, bottom bars of equal length
        FillRect(t, x - g, y - g, x + st + g, y + gh + g, c);
        FillRect(t, x - g, y - g, x + we + g, y + st + g, c);
        FillRect(t, x - g, mid - st / 2 - g, x + we + g, mid + st / 2 + g, c);
        FillRect(t, x - g, y + gh - st - g, x + we + g, y + gh + g, c);
        x += we + gap;
        // F: top bar full, middle bar slightly shorter, clear gap between them
        FillRect(t, x - g, y - g, x + st + g, y + gh + g, c);
        FillRect(t, x - g, y + gh - st - g, x + wf + g, y + gh + g, c);
        FillRect(t, x - g, mid - st / 2 - g, x + (int)(wf * 0.82f) + g, mid + st / 2 + g, c);
    }

    static Texture2D HoardingWordTexture()
    {
        const int W = 2048, H = 300;
        Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, true);
        Color royal = new Color(0.10f, 0.32f, 0.68f);
        Color white = new Color(1f, 1f, 1f);
        Color gold = new Color(0.83f, 0.68f, 0.24f);
        FillRect(t, 0, 0, W, H, royal);
        DrawWord(t, gold, 14);   // gold outline
        DrawWord(t, white, 0);   // crisp white face
        t.Apply();
        return SaveTexture(t, "hoarding_word.png");
    }

    static Texture2D SeatTexture()
    {
        const int TW = 256, TH = 64;
        Texture2D t = new Texture2D(TW, TH, TextureFormat.RGBA32, true);
        Color gap = new Color(0.35f, 0.35f, 0.36f);
        for (int y = 0; y < TH; y++)
            for (int x = 0; x < TW; x++)
            {
                int cell = x % 32;
                float u = (cell - 16f) / 16f;
                float v = (y - TH * 0.5f) / (TH * 0.5f);
                bool inSeat = Mathf.Abs(u) < 0.78f && v > -0.55f;
                float shade = inSeat ? 1f - 0.28f * (u * u) : 1f;
                t.SetPixel(x, y, inSeat ? new Color(shade, shade, shade) : gap);
            }
        t.Apply();
        return SaveTexture(t, "seat.png");
    }

    static Texture2D BallTexture()
    {
        // Classic football: white ball with twelve black pentagon panels placed at the
        // icosahedron vertices, so the pattern is geometric instead of hand-painted blobs.
        const int S = 512;
        Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
        Vector3[] verts = new Vector3[12];
        verts[0] = new Vector3(-1, g, 0); verts[1] = new Vector3(1, g, 0);
        verts[2] = new Vector3(-1, -g, 0); verts[3] = new Vector3(1, -g, 0);
        verts[4] = new Vector3(0, -1, g); verts[5] = new Vector3(0, 1, g);
        verts[6] = new Vector3(0, -1, -g); verts[7] = new Vector3(0, 1, -g);
        verts[8] = new Vector3(g, 0, -1); verts[9] = new Vector3(g, 0, 1);
        verts[10] = new Vector3(-g, 0, -1); verts[11] = new Vector3(-g, 0, 1);
        for (int i = 0; i < 12; i++)
        {
            float m = Mathf.Sqrt(verts[i].x * verts[i].x + verts[i].y * verts[i].y + verts[i].z * verts[i].z);
            verts[i] = new Vector3(verts[i].x / m, verts[i].y / m, verts[i].z / m);
        }

        Color white = new Color(0.96f, 0.96f, 0.95f, 1f);
        Color black = new Color(0.07f, 0.07f, 0.08f, 1f);
        for (int y = 0; y < S; y++)
        {
            float theta = (y + 0.5f) / S * Mathf.PI;
            float st = Mathf.Sin(theta), ct = Mathf.Cos(theta);
            for (int x = 0; x < S; x++)
            {
                float phi = (x + 0.5f) / S * Mathf.PI * 2f;
                float dx = st * Mathf.Cos(phi), dy = ct, dz = st * Mathf.Sin(phi);
                float best = 999f;
                for (int i = 0; i < 12; i++)
                {
                    float dot = dx * verts[i].x + dy * verts[i].y + dz * verts[i].z;
                    if (dot > 1f) dot = 1f;
                    if (dot < -1f) dot = -1f;
                    float ang = Mathf.Acos(dot) * Mathf.Rad2Deg;
                    if (ang < best) best = ang;
                }
                t.SetPixel(x, y, best < 19f ? black : white);
            }
        }
        t.Apply();
        return SaveTexture(t, "ball.png");
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Cyl(string name, Transform parent, Vector3 pos, Vector3 rot, float radius, float height, Material mat, bool collider = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(rot);
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // Pitch markings are painted on the grass: a flat quad-thin slab with shadows off,
    // so they never read as a raised strip and never cast a shadow.
    static GameObject Mark(string name, Transform parent, Vector3 pos, Vector3 size, float rotY = 0f)
    {
        GameObject go = Box(name, parent, new Vector3(pos.x, 0.012f, pos.z), new Vector3(size.x, 0.004f, size.z), lineMat);
        go.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        var r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    static void FlatDisc(string name, Transform parent, Vector3 pos, float radius)
    {
        Cyl(name, parent, new Vector3(pos.x, 0.012f, pos.z), Vector3.zero, radius, 0.004f, lineMat);
        var r = parent.Find(name);
        if (r != null)
        {
            var mr = r.GetComponent<Renderer>();
            if (mr != null) { mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; }
        }
    }

    static void Line(Transform parent, Vector3 pos, Vector3 size)
    {
        Mark("Line", parent, pos, size);
    }

    // ---------------------------------------------------------------- pitch
    const float L = 105f, W = 68f;     // FIFA standard, metres
    const float HL = L / 2f, HW = W / 2f;

    static void BuildPitch(Transform root)
    {
        GameObject pitch = new GameObject("Pitch");
        pitch.transform.SetParent(root, false);

        Box("Apron", pitch.transform, new Vector3(0, -0.14f, 0), new Vector3(132f, 0.24f, 96f), apronMat, true);

        GameObject grass = Box("Grass", pitch.transform, new Vector3(0, -0.05f, 0), new Vector3(SlabX, 0.1f, SlabZ), grassMat, true);
        Material gm = grass.GetComponent<Renderer>().sharedMaterial;
        gm.mainTexture = GrassTexture();
        gm.mainTextureScale = Vector2.one;
        Texture2D gn = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/grass_n.png");
        if (gn != null)
        {
            gm.SetTexture("_BumpMap", gn);
            gm.SetFloat("_BumpScale", 1.1f);
            gm.EnableKeyword("_NORMALMAP");
        }
    }

    static void BuildGoal(Transform root, float side)
    {
        GameObject goal = new GameObject("Goal_" + (side > 0 ? "East" : "West"));
        goal.transform.SetParent(root, false);
        float x = side * HL;
        float halfGoal = 7.32f / 2f, height = 2.44f, postR = 0.06f;

        Cyl("PostNear", goal.transform, new Vector3(x, height / 2f, -halfGoal), Vector3.zero, postR, height, postMat, true);
        Cyl("PostFar", goal.transform, new Vector3(x, height / 2f, halfGoal), Vector3.zero, postR, height, postMat, true);
        Cyl("Crossbar", goal.transform, new Vector3(x, height, 0), new Vector3(90, 0, 0), postR, halfGoal * 2f + postR * 2f, postMat, true);

        // net: back plane grid + side grids, thin bars with a translucent material
        float depth = 2f;
        float backX = x + side * depth;
        for (int i = 0; i <= 28; i++)
        {
            float z = -halfGoal + (i / 28f) * halfGoal * 2f;
            Box("NetBackV", goal.transform, new Vector3(backX, height / 2f, z), new Vector3(0.012f, height, 0.012f), netMat);
        }
        for (int i = 0; i <= 14; i++)
        {
            float y = (i / 14f) * height;
            Box("NetBackH", goal.transform, new Vector3(backX, y, 0), new Vector3(0.012f, 0.012f, halfGoal * 2f), netMat);
        }
        for (int s2 = -1; s2 <= 1; s2 += 2)
        {
            for (int i = 0; i <= 14; i++)
            {
                float y = (i / 14f) * height;
                Box("NetSideH", goal.transform, new Vector3(x + side * depth / 2f, y, s2 * halfGoal), new Vector3(depth, 0.012f, 0.012f), netMat);
            }
            for (int i = 0; i <= 6; i++)
            {
                float t = i / 6f;
                Box("NetSideV", goal.transform, new Vector3(x + side * depth * t, height / 2f, s2 * halfGoal), new Vector3(0.012f, height, 0.012f), netMat);
            }
        }
        Box("NetTop", goal.transform, new Vector3(x + side * depth / 2f, height, 0), new Vector3(depth, 0.02f, halfGoal * 2f), netMat);
    }

    static void BuildStands(Transform root)
    {
        GameObject stands = new GameObject("Stands");
        stands.transform.SetParent(root, false);

        const int rows = 16;
        const float rowH = 0.62f, rowD = 0.86f, baseH = 1.2f;

        // Octagonal bowl: four main stands plus four 45-degree corner sections, so the
        // seating runs continuously round the pitch with no floating slabs or gaps.
        BuildStandSection(stands.transform, "StandSouth", new Vector3(0, 0, -39f), new Vector3(0, 0, 1), 96f, rows, rowH, rowD, baseH);
        BuildStandSection(stands.transform, "StandNorth", new Vector3(0, 0, 39f), new Vector3(0, 0, -1), 96f, rows, rowH, rowD, baseH);
        BuildStandSection(stands.transform, "StandEast", new Vector3(56f, 0, 0), new Vector3(-1, 0, 0), 62f, rows, rowH, rowD, baseH);
        BuildStandSection(stands.transform, "StandWest", new Vector3(-56f, 0, 0), new Vector3(1, 0, 0), 62f, rows, rowH, rowD, baseH);
        const float cornerLen = 26.0f;   // overlaps its neighbours so the bowl closes with no sky gaps
        BuildStandSection(stands.transform, "CornerNE", new Vector3(52f, 0, 35f), new Vector3(-0.7071f, 0, -0.7071f), cornerLen, rows, rowH, rowD, baseH);
        BuildStandSection(stands.transform, "CornerSE", new Vector3(52f, 0, -35f), new Vector3(-0.7071f, 0, 0.7071f), cornerLen, rows, rowH, rowD, baseH);
        BuildStandSection(stands.transform, "CornerNW", new Vector3(-52f, 0, 35f), new Vector3(0.7071f, 0, -0.7071f), cornerLen, rows, rowH, rowD, baseH);
        BuildStandSection(stands.transform, "CornerSW", new Vector3(-52f, 0, -35f), new Vector3(0.7071f, 0, 0.7071f), cornerLen, rows, rowH, rowD, baseH);
        stands.AddComponent<StandsLod>();
    }

    // One straight stand: its front line is centred on frontCentre and it faces `facing`.
    // Built in local space where -Z is the direction the stand recedes.
    static void BuildStandSection(Transform parent, string name, Vector3 frontCentre, Vector3 facing, float length,
                                  int rows, float rowH, float rowD, float baseH)
    {
        GameObject sec = new GameObject(name);
        sec.transform.SetParent(parent, false);
        sec.transform.position = frontCentre;
        sec.transform.rotation = Quaternion.LookRotation(-facing.normalized, Vector3.up);
        Transform t = sec.transform;

        float top = baseH + rows * rowH;
        float backZ = 0.5f + rows * rowD;

        // front wall with an advertising band along the touchline
        // The bright grey band across every shot was this wall; it is the run-off colour now
        Box("FrontWall", t, new Vector3(0, baseH * 0.5f, -0.2f), new Vector3(length, baseH, 0.6f), apronMat, true);
        int panels = Mathf.Max(1, Mathf.RoundToInt(length / 6f));
        float pw = length / panels;
        for (int i = 0; i < panels; i++)
        {
            float px = -length * 0.5f + (i + 0.5f) * pw;
            GameObject hp = Box("HoardingPanel", t, new Vector3(px, baseH + 0.55f, -0.10f), new Vector3(pw - 0.06f, 1.0f, 0.08f), hoardMat);
            hp.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            // the word rides on its own 4.6 m slab, one per panel, so it can never be cut
            GameObject wq = Box("HoardingWord", t, new Vector3(px, baseH + 0.55f, -0.15f), new Vector3(5.2f, 0.66f, 0.02f), hoardWordMat);
            wq.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }
        Box("HoardingRail", t, new Vector3(0, baseH + 1.12f, -0.10f), new Vector3(length, 0.10f, 0.16f), steelMat);

        // stepped concrete rake, one continuous seat band per row (no holes between rows)
        int blocks = Mathf.Max(4, Mathf.RoundToInt(length / 12f));
        float bw = (length - 0.8f) / blocks;
        for (int r = 0; r < rows; r++)
        {
            float y = baseH + r * rowH;
            float z = 0.5f + r * rowD;
            Box("Rake", t, new Vector3(0, y + rowH * 0.5f, z + rowD * 0.5f), new Vector3(length, rowH, rowD + 0.02f), concreteMat);
            for (int b = 0; b < blocks; b++)
            {
                float x = -(length - 0.8f) * 0.5f + (b + 0.5f) * bw;
                Material m = ((r / 3 + b / 2) % 4 == 0) ? seatMat2 : (((r + b / 3) % 3 == 0) ? seatMat3 : seatMat);
                Box("SeatRow", t, new Vector3(x, y + rowH + 0.19f, z + rowD * 0.42f), new Vector3(bw * 0.96f, 0.38f, rowD * 0.66f), m);
            }
        }

        // back wall, cantilevered roof resting on the back wall, and its columns
        float roofY = top + 3.4f;
        // the back wall runs all the way up to the roof, so no sky shows through the stand
        Box("BackWall", t, new Vector3(0, roofY * 0.5f, backZ + 0.35f), new Vector3(length + 0.5f, roofY, 0.7f), concreteMat, true);
        Box("Roof", t, new Vector3(0, roofY, backZ * 0.5f), new Vector3(length + 4.5f, 0.3f, backZ + 1.6f), roofMat);
        Box("RoofFascia", t, new Vector3(0, roofY - 0.9f, -0.45f), new Vector3(length + 4.5f, 1.6f, 0.3f), concreteMat);
        Box("RoofBeam", t, new Vector3(0, roofY - 0.35f, -0.15f), new Vector3(length + 1.0f, 0.5f, 0.5f), steelMat);
        // outer wall: sits behind the back wall and overlaps the neighbouring section,
        // so no sky can show through where two sections meet
        Box("OuterWall", t, new Vector3(0, (roofY + 0.6f) * 0.5f, backZ + 1.1f), new Vector3(length + 10f, roofY + 0.6f, 0.9f), concreteMat, true);
        Box("RoofSoffit", t, new Vector3(0, roofY - 0.24f, backZ * 0.5f), new Vector3(length + 1.0f, 0.1f, backZ + 1.0f), concreteMat);
        int cols = Mathf.Max(2, Mathf.RoundToInt(length / 12f));
        for (int i = 0; i < cols; i++)
        {
            float x = -length * 0.5f + (i + 0.5f) * (length / cols);
            Cyl("RoofColumn", t, new Vector3(x, roofY * 0.5f, backZ + 0.1f), Vector3.zero, 0.24f, roofY, concreteMat, true);
        }

        // static batching: every stand mesh is static, so Unity merges them into a few draw calls
        foreach (var mr in sec.GetComponentsInChildren<MeshRenderer>(true))
            GameObjectUtility.SetStaticEditorFlags(mr.gameObject, StaticEditorFlags.BatchingStatic);
    }

    static void BuildLights(Transform root)
    {
        GameObject lights = new GameObject("Floodlights");
        lights.transform.SetParent(root, false);
        Vector3[] corners = {
            new Vector3(64f, 0, 48f), new Vector3(64f, 0, -48f),
            new Vector3(-64f, 0, 48f), new Vector3(-64f, 0, -48f) };
        foreach (Vector3 c in corners)
        {
            // tapered pylon standing on the ground outside the bowl
            Cyl("MastBase", lights.transform, new Vector3(c.x, 9f, c.z), Vector3.zero, 0.62f, 18f, concreteMat, true);
            Cyl("MastTop", lights.transform, new Vector3(c.x, 26.5f, c.z), Vector3.zero, 0.34f, 17f, concreteMat, true);

            GameObject head = new GameObject("LampHead");
            head.transform.SetParent(lights.transform, false);
            head.transform.position = new Vector3(c.x, 35.6f, c.z);
            head.transform.LookAt(Vector3.zero);
            Box("HeadRailTop", head.transform, new Vector3(0, 1.35f, 0f), new Vector3(6.6f, 0.12f, 0.12f), steelMat);
            Box("HeadRailBot", head.transform, new Vector3(0, -1.35f, 0f), new Vector3(6.6f, 0.12f, 0.12f), steelMat);
            for (int m = -3; m <= 3; m++)
                Box("HeadMullion", head.transform, new Vector3(m * 1.1f, 0f, 0f), new Vector3(0.10f, 2.8f, 0.10f), steelMat);
            for (int r = 0; r < 2; r++)
                for (int k = 0; k < 4; k++)
                {
                    float lx = (k - 1.5f) * 1.55f;
                    float ly = 0.62f - r * 1.24f;
                    GameObject lamp = Box("Lamp", head.transform, new Vector3(lx, ly, 0.12f),
                                          new Vector3(1.3f, 0.95f, 0.30f), lampMat);
                    lamp.transform.localRotation = Quaternion.Euler(-12f + r * 10f, (k - 1.5f) * 7f, 0f);
                }

            GameObject l = new GameObject("Floodlight");
            l.transform.SetParent(lights.transform, false);
            l.transform.position = new Vector3(c.x, 35.2f, c.z);
            l.transform.LookAt(Vector3.zero);
            Light sl = l.AddComponent<Light>();
            sl.type = LightType.Spot;
            sl.range = 160f;
            sl.spotAngle = 100f;
            sl.intensity = 2.2f;
            sl.color = new Color(1f, 0.98f, 0.92f);
            sl.shadows = LightShadows.None;   // keep mobile cost down; sun carries the shadows
        }
    }

    static void BuildBall(Transform root)
    {
        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.SetParent(root, false);
        ball.transform.localPosition = new Vector3(0, 0.11f, 0);
        ball.transform.localScale = Vector3.one * 0.22f;   // 22 cm diameter
        Renderer r = ball.GetComponent<Renderer>();
        r.sharedMaterial = ballMat;
        Texture2D realBall = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/ball_real.png");
        r.sharedMaterial.mainTexture = realBall != null ? realBall : BallTexture();
        Rigidbody rb = ball.AddComponent<Rigidbody>();
        rb.mass = 0.43f;
        rb.drag = 0.12f;
        rb.angularDrag = 0.06f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        ball.GetComponent<SphereCollider>().radius = 0.5f;
    }

    static void BuildCameraAndUI(Transform root)
    {
        GameObject camGo = new GameObject("MatchCamera");
        camGo.transform.SetParent(root, false);
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(0, 13f, -34f);
        camGo.transform.LookAt(new Vector3(0, 2.5f, 4f));
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.fieldOfView = 40f;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 400f;
        BroadcastCamera bc = camGo.AddComponent<BroadcastCamera>();
        GameObject target = new GameObject("CameraTarget");
        target.transform.SetParent(root, false);
        target.transform.position = new Vector3(0, 1f, 0);
        bc.lookTarget = target.transform;
        bc.baseHeight = 13f;
        bc.baseDistance = 0f;
        camGo.AddComponent<AudioListener>();

        // UI
        GameObject canvasGo = new GameObject("MatchHUD");
        canvasGo.transform.SetParent(root, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasGo.AddComponent<SettingsMenu>();

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        Text home = MakeText(canvasGo.transform, "Home", "IOEF UNITED", font, 34, new Vector2(70, -46), TextAnchor.UpperLeft);
        Text away = MakeText(canvasGo.transform, "Away", "ALEXANDRIA FC", font, 34, new Vector2(-70, -46), TextAnchor.UpperRight);
        Text score = MakeText(canvasGo.transform, "Score", "0  -  0", font, 64, new Vector2(0, -40), TextAnchor.UpperCenter);
        Text clock = MakeText(canvasGo.transform, "Clock", "00:00", font, 40, new Vector2(0, -118), TextAnchor.UpperCenter);
        Text fps = MakeText(canvasGo.transform, "Fps", "-- FPS", font, 26, new Vector2(60, 46), TextAnchor.LowerLeft);
        GameObject fpsGo = new GameObject("FpsCounter");
        fpsGo.transform.SetParent(canvasGo.transform, false);
        FpsCounter fc = fpsGo.AddComponent<FpsCounter>();
        fc.label = fps;

        GameObject qualityGo = new GameObject("QualitySelector");
        qualityGo.transform.SetParent(root, false);
        qualityGo.AddComponent<QualitySelector>();
        qualityGo.AddComponent<RuntimeProbe>();

        GameObject clockGo = new GameObject("MatchClock");
        clockGo.transform.SetParent(root, false);
        MatchClock mc = clockGo.AddComponent<MatchClock>();
        mc.scoreText = score;
        mc.clockText = clock;
    }

    static Text MakeText(Transform parent, string name, string content, Font font, int size, Vector2 offset, TextAnchor anchor)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = font;
        t.text = content;
        t.fontSize = size;
        t.color = Color.white;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        RectTransform rt = go.GetComponent<RectTransform>();
        Vector2 a;
        switch (anchor)
        {
            case TextAnchor.UpperLeft:   a = new Vector2(0, 1); break;
            case TextAnchor.UpperRight:  a = new Vector2(1, 1); break;
            case TextAnchor.UpperCenter: a = new Vector2(0.5f, 1); break;
            case TextAnchor.LowerLeft:   a = new Vector2(0, 0); break;
            default:                     a = new Vector2(0.5f, 0.5f); break;
        }
        rt.anchorMin = a; rt.anchorMax = a; rt.pivot = a;
        rt.sizeDelta = new Vector2(620, 120);
        rt.anchoredPosition = offset;
        Outline o = go.AddComponent<Outline>();
        o.effectColor = new Color(0, 0, 0, 0.75f);
        o.effectDistance = new Vector2(2, -2);
        return t;
    }

    // ---------------------------------------------------------------- build
    static void RenameQualityLevels()
    {
        var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
        if (qs == null || qs.Length == 0) { Debug.LogWarning("[FootballBuilder] QualitySettings asset not found"); return; }
        var so = new SerializedObject(qs[0]);
        var arr = so.FindProperty("m_QualitySettings");
        if (arr == null || arr.arraySize < 2) return;
        for (int i = 0; i < arr.arraySize; i++)
        {
            var nm = arr.GetArrayElementAtIndex(i).FindPropertyRelative("name");
            if (nm == null) continue;
            if (i == 0) nm.stringValue = "Mobile";
            else if (i == arr.arraySize - 1) nm.stringValue = "High";
            else nm.stringValue = "Balanced " + i;
        }
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("[FootballBuilder] quality levels: " + string.Join(", ", QualitySettings.names));
    }

    public static void BuildScene()
    {
        Directory.CreateDirectory(SceneDir);
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        grassMat = Mat("GrassMat", new Color(0.2f, 0.45f, 0.2f), 0.05f);
        Texture2D grassDetail = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/grass_detail.png");
        if (grassDetail != null)
        {
            grassMat.EnableKeyword("_DETAIL_MULX2");
            grassMat.SetTexture("_DetailAlbedoMap", grassDetail);
            grassMat.SetTextureScale("_DetailAlbedoMap", new Vector2(68f, 105f));
            grassMat.SetTextureOffset("_DetailAlbedoMap", Vector2.zero);
            grassMat.SetFloat("_DetailAlbedoMapScale", 0.5f);
        }
        lineMat = Mat("LineMat", new Color(0.97f, 0.97f, 0.97f), 0.1f);
        postMat = Mat("PostMat", new Color(0.95f, 0.95f, 0.96f), 0.55f, 0.1f);
        netMat = Mat("NetMat", new Color(0.9f, 0.92f, 0.95f, 0.55f), 0.1f);
        standMat = Mat("StandMat", new Color(0.28f, 0.30f, 0.34f), 0.15f);
        seatMat = Mat("SeatMat", new Color(0.10f, 0.32f, 0.62f), 0.3f);
        roofMat = Mat("RoofMat", new Color(0.16f, 0.17f, 0.19f), 0.25f);
        concreteMat = Mat("ConcreteMat", new Color(0.55f, 0.56f, 0.58f), 0.1f);
        ballMat = Mat("BallMat", Color.white, 0.45f);
        seatMat2 = Mat("SeatMat2", new Color(0.82f, 0.84f, 0.88f), 0.25f);
        seatMat3 = Mat("SeatMat3", new Color(0.16f, 0.20f, 0.42f), 0.22f);
        Texture2D seats = SeatTexture();
        foreach (Material sm in new[] { seatMat, seatMat2, seatMat3 })
        {
            sm.mainTexture = seats;
            sm.mainTextureScale = new Vector2(14f, 1f);
        }
        ledMat = Mat("LedMat", new Color(0.10f, 0.42f, 0.90f), 0.6f);
        lampMat = Mat("LampMat", new Color(1.0f, 0.99f, 0.95f), 0.9f);
        // A green run-off, not a grey concrete apron: the grey band across the frame was the apron
        apronMat = Mat("ApronMat", new Color(0.16f, 0.30f, 0.13f), 0.08f);
        steelMat = Mat("SteelMat", new Color(0.40f, 0.42f, 0.45f), 0.45f, 0.35f);
        hoardMat = Mat("HoardingMat", Color.white, 0.35f);
        hoardMat.mainTexture = HoardingTexture();
        hoardWordMat = Mat("HoardingWordMat", Color.white, 0.30f);
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlit != null) { hoardWordMat.shader = unlit; hoardMat.shader = unlit; }
        hoardWordMat.mainTexture = HoardingWordTexture();
        hoardWordMat.mainTextureScale = Vector2.one;
        hoardWordMat.mainTextureOffset = Vector2.zero;
        hoardMat.mainTextureScale = Vector2.one;
        hoardMat.mainTextureOffset = Vector2.zero;

        // materials as assets so the scene references survive a domain reload
        Directory.CreateDirectory("Assets/Materials");
        foreach (Material m in new[] { grassMat, lineMat, postMat, netMat, standMat, seatMat, roofMat, concreteMat, ballMat, seatMat2, seatMat3, ledMat, lampMat, apronMat, steelMat, hoardMat, hoardWordMat })
        {
            string p = "Assets/Materials/" + m.name + ".mat";
            AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(m, p);
        }

        GameObject root = new GameObject("Stadium");

        GameObject sunGo = new GameObject("Sun");
        sunGo.transform.SetParent(root.transform, false);
        sunGo.transform.rotation = Quaternion.Euler(44f, -54f, 0f);
        Light sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.35f;
        sun.color = new Color(1f, 0.96f, 0.9f);
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.62f;
        RenderSettings.sun = sun;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.62f, 0.72f, 0.85f);
        RenderSettings.fogStartDistance = 130f;
        RenderSettings.fogEndDistance = 460f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.50f, 0.60f, 0.74f);
        RenderSettings.ambientEquatorColor = new Color(0.38f, 0.42f, 0.36f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.23f, 0.20f);

        Material sky = new Material(Shader.Find("Skybox/Procedural"));
        sky.SetFloat("_SunSize", 0.045f);
        sky.SetFloat("_SunSizeConvergence", 6f);
        sky.SetColor("_SkyTint", new Color(0.42f, 0.58f, 0.80f));
        sky.SetColor("_GroundColor", new Color(0.56f, 0.62f, 0.68f));
        sky.SetFloat("_AtmosphereThickness", 0.55f);
        sky.SetFloat("_Exposure", 1.35f);
        AssetDatabase.CreateAsset(sky, "Assets/Materials/Skybox.mat");
        RenderSettings.skybox = sky;

        BuildPitch(root.transform);
        foreach (var mr in root.transform.Find("Pitch").GetComponentsInChildren<MeshRenderer>(true))
            GameObjectUtility.SetStaticEditorFlags(mr.gameObject, StaticEditorFlags.BatchingStatic);
        BuildGoal(root.transform, 1f);
        BuildGoal(root.transform, -1f);
        BuildStands(root.transform);
        BuildLights(root.transform);
        BuildBall(root.transform);
        BuildCameraAndUI(root.transform);

        // The presentation layer is applied to the generated scene here, so every rebuild of the
        // stadium carries the lighting, post-processing, crowd and pitch detail with it, in the
        // capture and in the APK alike. It only reads what the builder above produced.
        StadiumPresentationBuilder.Apply(root);

        RenameQualityLevels();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[FootballBuilder] scene saved: " + ScenePath);
    }

    static void ApplyQualityForMobile()
    {
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = 2;
        QualitySettings.shadowDistance = 60f;
        QualitySettings.shadowCascades = 1;
        QualitySettings.pixelLightCount = 1;
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1 > 0 ? 0 : 0);
    }

    public static void ConfigurePlayerSettings()
    {
        PlayerSettings.companyName = "IOEF";
        PlayerSettings.productName = "Football Prototype";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.ioef.footballproto");
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.Mono2x);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7;
        PlayerSettings.Android.forceInternetPermission = true;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        ApplyQualityForMobile();
    }

    public static void BuildLinux()
    {
        ApplyQualityForMobile();
        string outDir = "/tmp/proj/out/linux";
        Directory.CreateDirectory(outDir);
        BuildPlayerOptions o = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outDir + "/Football.x86_64",
            target = BuildTarget.StandaloneLinux64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(o);
        Debug.Log("[FootballBuilder] linux build: " + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors);
    }

    public static void BuildAndroid()
    {
        ConfigurePlayerSettings();
        string outDir = "/tmp/proj/out/android";
        Directory.CreateDirectory(outDir);
        BuildPlayerOptions o = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outDir + "/FootballPrototype.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(o);
        Debug.Log("[FootballBuilder] android build: " + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors);
    }

    // entry points used from the command line

    // Two-step Android path: export a Gradle project, then run Gradle separately so the
    // editor and the Gradle JVM never compete for this box's RAM.
    public static void BuildAndroidProjectOnly()
    {
        ConfigurePlayerSettings();
        EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
        string outDir = "/tmp/proj/out/androidproj";
        Directory.CreateDirectory(outDir);
        BuildPlayerOptions o = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outDir,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(o);
        Debug.Log("[FootballBuilder] android project export: " + report.summary.result + " errors=" + report.summary.totalErrors);
    }

    public static void BuildSceneOnly() { BuildScene(); }
    public static void BuildLinuxOnly() { BuildLinux(); }
    public static void BuildAndroidOnly() { BuildAndroid(); }

    // Entry point for CI: the real device configuration (IL2CPP + ARM64) and an output path
    // that the GitHub Actions workflow uploads.
    public static void BuildAndroidCi()
    {
        // The scene is generated, not hand-edited, so the APK is built from a fresh one: otherwise
        // a change to the stadium or presentation code only reaches the screenshots and never the
        // build the device runs.
        BuildScene();
        CharacterSetup.Ensure();
        ConfigurePlayerSettings();
        // version reported by the APK; bump per published build
        // version comes from the CI environment so the APK reports the version it is released as
        string appVer = System.Environment.GetEnvironmentVariable("APP_VERSION");
        if (string.IsNullOrEmpty(appVer)) appVer = "0.1.1";
        PlayerSettings.bundleVersion = appVer;
        string appCode = System.Environment.GetEnvironmentVariable("APP_VERSION_CODE");
        int vc = 2;
        if (!string.IsNullOrEmpty(appCode)) int.TryParse(appCode, out vc);
        PlayerSettings.Android.bundleVersionCode = vc;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        string outDir = "build/Android";
        Directory.CreateDirectory(outDir);
        BuildPlayerOptions o = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outDir + "/FootballPrototype.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(o);
        Debug.Log("[FootballBuilder] CI android build: " + report.summary.result
                  + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors);
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
