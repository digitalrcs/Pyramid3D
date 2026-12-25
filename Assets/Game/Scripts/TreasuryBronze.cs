using System.Collections.Generic;
using UnityEngine;

// Cross sections are spun about local Z. The bevels have their own normals
// so a moving lantern runs around the lip and catches each individual tooth.
internal static class TreasuryBronze
{
    static readonly Dictionary<(int,int,int), Mesh> dies = new();
    internal static Mesh Die(int sides, float bore, int teeth = 0)
    {
        var key = (sides, Mathf.RoundToInt(bore * 1000), teeth);
        if (dies.TryGetValue(key, out var old) && old) return old;
        const int bands = 8;
        int count = teeth == 0 ? sides : teeth * 8;
        var verts = new Vector3[(count + 1) * bands];
        var uv = new Vector2[verts.Length];
        var tri = new int[6 * count * bands];
        for (int i = 0; i <= count; i++)
        {
            float a = Mathf.PI * 2 * i / count;
            float r = teeth == 0 ? 1 : (i % 8) switch { 2 or 5 => .965f, 3 or 4 => 1, _ => .842f };
            float b = Mathf.Min(.036f, (r - bore) * .24f);
            for (int j = 0; j < bands; j++)
            {
                float radius = j switch { 0 or 5 => bore + b, 6 or 7 => bore, 1 or 4 => r - b, _ => r };
                float z = j switch { 0 or 1 => -.5f, 2 or 7 => -.31f, 3 or 6 => .31f, _ => .5f };
                int k = i * bands + j;
                verts[k] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, z);
                uv[k] = new Vector2((float)i / count * 4, j * .25f);
                if (i == count) continue;
                int next = i * bands + (j + 1) % bands, t = 6 * k;
                tri[t] = k; tri[t+1] = k+bands; tri[t+2] = next;
                tri[t+3] = next; tri[t+4] = k+bands; tri[t+5] = next+bands;
            }
        }
        var mesh = new Mesh { name = "Bevelled bronze die", vertices = verts, uv = uv, triangles = tri };
        mesh.RecalculateNormals();
        var normals = mesh.normals;
        for (int j = 0; j < bands; ++j)
            normals[j] = normals[j + count * bands] = (normals[j] + normals[j + count * bands]).normalized;
        mesh.normals = normals;
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return dies[key] = mesh;
    }

    // Static mouldings, tesserae and screws collapse into one draw per finish.
    // The caller owns the transient meshes and releases them on floor change.
    internal static void Bake(Transform group, List<Mesh> owned)
    {
        var jobs = new Dictionary<Material, List<CombineInstance>>();
        foreach (var mesh in group.GetComponentsInChildren<MeshFilter>())
        {
            var surface = mesh.GetComponent<MeshRenderer>();
            if (!surface || !surface.sharedMaterial || !mesh.sharedMesh) continue;
            if (!jobs.TryGetValue(surface.sharedMaterial, out var list))
                jobs[surface.sharedMaterial] = list = new List<CombineInstance>();
            list.Add(new CombineInstance { mesh = mesh.sharedMesh, transform = group.worldToLocalMatrix * mesh.transform.localToWorldMatrix });
        }
        for (int i = group.childCount - 1; i >= 0; i--)
        {
            var part = group.GetChild(i).gameObject;
            part.SetActive(false);
            Object.Destroy(part);
        }
        foreach (var job in jobs)
        {
            var mesh = new Mesh { name = "Treasury inlay", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(job.Value.ToArray());
            owned.Add(mesh);
            var part = Shapes.Root("Inlaid stone", group, Vector3.zero);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = job.Key;
        }
    }
}
