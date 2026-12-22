using System.Collections.Generic;
using UnityEngine;

// The seated crowd, as static geometry.
//
// An empty stand is the fastest way to make a football game read as a prototype, so the bowl is
// filled with spectators baked into meshes when the scene is built. Nothing is drawn per frame,
// nothing is instanced at run time, and the whole crowd is a handful of draw calls: it costs
// triangles, which is what a phone GPU has spare, and no CPU at all.
//
// A spectator is three crossing planes for the body and three for the head, twelve triangles. At the
// 40-80 m the broadcast camera sits at, a person is 20-40 px tall, and at that size the planes read
// as a person. They are placed on the seats that are already in the scene, so a change to the stand
// geometry moves the crowd with it instead of leaving it floating.
public static class CrowdField
{
    public const float Spacing = 0.62f;          // metres between spectators along a row
    public const float EmptySeatChance = 0.07f;  // seats left empty so the bowl is not a solid block
    public const int ColourGroups = 8;
    public const int Bands = 2;                  // lower half and upper half of every stand
    public const int SpectatorsPerMesh = 1500;
    public const int TrianglesPerSpectator = 12;

    public struct Spectator
    {
        public Vector3 position;   // seat surface, in the stand section's local space
        public float height;       // 0.93 - 1.07, so the rows are not a flat wall of heads
        public int group;          // 0 .. ColourGroups-1
        public int band;           // 0 .. Bands-1, lower rows first
    }

    static float Hash(int a, int b, int c)
    {
        unchecked
        {
            int h = a * 73856093 ^ b * 19349663 ^ c * 83492791;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h >> 8) & 0xFFFF) / 65535f;
        }
    }

    // Reads the stand section's seat rows and returns where the people sit.
    public static void Place(Transform section, int seed, List<Spectator> into)
    {
        if (section == null) return;

        List<Transform> rows = new List<Transform>();
        foreach (Transform child in section)
            if (child.name == "SeatRow") rows.Add(child);
        if (rows.Count == 0) return;
        rows.Sort((a, b) => a.localPosition.y.CompareTo(b.localPosition.y));

        for (int r = 0; r < rows.Count; r++)
        {
            Transform row = rows[r];
            Vector3 p = row.localPosition;
            Vector3 s = row.localScale;
            float seatTop = p.y + s.y * 0.5f;
            float usable = Mathf.Max(0.4f, s.x - 0.08f);
            int n = Mathf.Max(1, Mathf.FloorToInt(usable / Spacing));
            float step = usable / n;
            int band = Mathf.Clamp((r * Bands) / Mathf.Max(1, rows.Count), 0, Bands - 1);

            for (int i = 0; i < n; i++)
            {
                int key = r * 977 + i;
                if (Hash(seed, key, 17) < EmptySeatChance) continue;
                Spectator sp;
                sp.position = new Vector3(
                    p.x - usable * 0.5f + step * (i + 0.5f) + (Hash(seed, key, 31) - 0.5f) * 0.06f,
                    seatTop,
                    p.z + (Hash(seed, key, 53) - 0.5f) * 0.05f);
                sp.height = 0.93f + Hash(seed, key, 71) * 0.14f;
                sp.group = Mathf.Clamp((int)(Hash(seed, key, 97) * ColourGroups), 0, ColourGroups - 1);
                sp.band = band;
                into.Add(sp);
            }
        }
    }

    public static Mesh BuildMesh(string name, List<Spectator> people, int first, int count)
    {
        List<Vector3> verts = new List<Vector3>(count * 24);
        List<Vector3> normals = new List<Vector3>(count * 24);
        List<int> tris = new List<int>(count * 36);
        for (int i = first; i < first + count && i < people.Count; i++)
            AddSpectator(verts, normals, tris, people[i]);

        Mesh mesh = new Mesh();
        mesh.name = name;
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0, true);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Body and head, each three vertical planes 60 degrees apart. Every horizontal direction is
    // covered by at least one plane facing it, so the figure is solid from anywhere inside the bowl,
    // with no double-sided triangles and no billboard rotation to keep in sync with the camera.
    static void AddSpectator(List<Vector3> verts, List<Vector3> normals, List<int> tris, Spectator sp)
    {
        Vector3 basePos = sp.position;
        float h = sp.height;
        Vector3 shadeCentre = basePos + new Vector3(0f, 0.40f * h, 0f);
        for (int k = 0; k < 3; k++)
        {
            float ang = k * 60f * Mathf.Deg2Rad;
            Vector3 nrm = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
            // torso: seat surface up to 0.60 m
            AddQuad(verts, normals, tris, nrm, basePos + new Vector3(0f, 0.30f * h, 0f), 0.21f, 0.30f * h, shadeCentre);
            // head: 0.60 m to 0.81 m
            AddQuad(verts, normals, tris, nrm, basePos + new Vector3(0f, 0.705f * h, 0f), 0.095f, 0.105f * h, shadeCentre);
        }
    }

    // One quad standing on the vertical axis, wound so its front faces `nrm`.
    static void AddQuad(List<Vector3> verts, List<Vector3> normals, List<int> tris,
                        Vector3 nrm, Vector3 centre, float halfWidth, float halfHeight, Vector3 shadeCentre)
    {
        Vector3 right = Vector3.Cross(nrm, Vector3.up).normalized * halfWidth;
        Vector3 up = new Vector3(0f, halfHeight, 0f);

        int i0 = verts.Count;
        verts.Add(centre - right - up);
        verts.Add(centre + right - up);
        verts.Add(centre + right + up);
        verts.Add(centre - right + up);

        // Normals come from the body's centre, not from the plane, so the three planes shade as one
        // rounded figure instead of three flat cards with different brightness.
        for (int k = 0; k < 4; k++)
        {
            Vector3 d = verts[i0 + k] - shadeCentre;
            d.y *= 0.35f;
            normals.Add(d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up);
        }

        tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
        tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
    }
}
