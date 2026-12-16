using System.Collections.Generic;
using UnityEngine;

// A lotus collar and a recessed sun grille. All relief is below the existing
// ceiling, so the dark throat conceals the slab without cutting its collider.
internal static class CeilingVent
{
    static Mesh outlet;

    internal static void Build(Transform parent, Vector3 localMount)
    {
        if (!outlet) outlet = Carve();
        var vent = Shapes.Root("Lotus ceiling vent", parent, localMount);
        vent.AddComponent<MeshFilter>().sharedMesh = outlet;
        var renderer = vent.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.sharedMaterials = new[] { Art.Sandstone(Vector2.one), Art.Bronze(),
            Art.Plain("Cistern bore", new Color(.014f, .012f, .009f), 0f, 0f) };
    }

    static Mesh Carve()
    {
        const int stone = 0, bronze = 1, shade = 2, petals = 12, sides = petals * 8;
        var points = new List<Vector3>();
        var uv = new List<Vector2>();
        var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
        var rays = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float angle = i * (2 * Mathf.PI / sides);
            rays[i] = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
        }

        int Vertex(Vector3 p)
        {
            points.Add(p);
            uv.Add(new Vector2(.5f + .5f * p.x, .5f + .5f * p.z));
            return points.Count - 1;
        }

        void Quad(int finish, int a, int b, int c, int d)
        {
            var f = faces[finish];
            f.Add(a); f.Add(b); f.Add(c);
            f.Add(a); f.Add(c); f.Add(d);
        }

        // Each band starts a fresh set of normals at the adjacent bevel.
        var edge = new Vector3[sides];
        void Disk(int finish, float radius, float depth)
        {
            int hub = Vertex(Vector3.down * depth);
            for (int i = 0; i < sides; i++)
            {
                edge[i] = rays[i] * radius + Vector3.down * depth;
                faces[finish].Add(hub);
                faces[finish].Add(Vertex(edge[i]));
                faces[finish].Add(hub + 1 + (i + 1) % sides);
            }
        }

        void Band(int finish, float radius, float depth, float point = 0)
        {
            int start = points.Count;
            for (int i = 0; i < sides; i++)
            {
                float lobe = 1 - Mathf.Abs(i % 8 - 4) * .25f;
                int a = Vertex(edge[i]);
                edge[i] = rays[i] * (radius + point * lobe) + Vector3.down * depth;
                int b = Vertex(edge[i]);
                int next = start + 2 * ((i + 1) % sides);
                Quad(finish, a, b, next + 1, next);
            }
        }

        Disk(shade, .37f, .008f);
        Band(shade, .414f, .132f);
        Band(bronze, .43f, .158f);
        Band(bronze, .48f, .158f);
        Band(bronze, .5f, .133f);
        Band(stone, .54f, .12f);
        Band(stone, .56f, .143f, .167f);
        Band(bronze, .59f, .145f, .167f);
        Band(stone, .619f, .088f, .167f);
        Band(stone, .8f, .088f);
        Band(bronze, .82f, .11f);
        Band(bronze, .85f, .11f);
        Band(stone, .914f, .055f);
        Band(stone, .93f, -.004f);

        // The sun disk and twelve ridged spokes stand clear of the backing.
        Disk(bronze, .045f, .151f);
        Band(bronze, .088f, .129f);
        Band(bronze, .096f, .079f);
        for (int i = 0; i < sides; i += 8)
        {
            Vector3 ray = rays[i];
            Vector3 across = new Vector3(-ray.z, 0, ray.x);
            int start = points.Count;
            for (int j = -2; j <= 2; j++)
            {
                float depth = j == 0 ? .127f : Mathf.Abs(j) == 1 ? .116f : .084f;
                Vector3 offset = Vector3.down * depth;
                int a = Vertex(ray * .076f + across * (.006f * j) + offset);
                int b = Vertex(ray * .425f + across * (.013f * j) + offset);
                if (a > start) Quad(bronze, a - 2, b - 2, b, a);
            }
        }

        var mesh = new Mesh { name = "Lotus and sun grille" };
        mesh.SetVertices(points);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = faces.Length;
        for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i, false);
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.UploadMeshData(true);
        return mesh;
    }
}
