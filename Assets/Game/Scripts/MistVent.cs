using System.Collections.Generic;
using UnityEngine;

// A shallow stone rosette over seven bores. The original floor and its
// collider stay intact. The dark bottoms hide the floor through the bores.
internal static class MistVent
{
    static Mesh rosette;

    internal static void Build(Transform parent, Vector3 localCenter, float angle)
    {
        if (!rosette) rosette = Carve();
        var vent = Shapes.Root("Cistern vent", parent, localCenter);
        vent.transform.localRotation = Quaternion.Euler(0, angle, 0);
        vent.AddComponent<MeshFilter>().sharedMesh = rosette;
        var renderer = vent.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.sharedMaterials = new[] { Art.DarkStone(), Art.Bronze(),
            Art.Plain("Cistern bore", new Color(.014f, .012f, .009f), 0f, 0f) };
    }

    static Mesh Carve()
    {
        const int stone = 0, bronze = 1, shade = 2, sides = 36;
        var points = new List<Vector3>();
        var uv = new List<Vector2>();
        var faces = new[] { new List<int>(), new List<int>(), new List<int>() };

        int Vertex(Vector3 p)
        {
            points.Add(p);
            uv.Add(new Vector2(.5f + 2 * p.x, .5f + 2 * p.z));
            return points.Count - 1;
        }

        // Duplicate the edge across each bevel for crisp highlights.
        void Band(Vector3[] inner, Vector3[] outer, int finish)
        {
            int start = points.Count;
            var triangles = faces[finish];
            for (int i = 0; i < outer.Length; i++)
            {
                int a = Vertex(inner[i]), b = Vertex(outer[i]);
                int next = start + 2 * ((i + 1) % outer.Length);
                triangles.Add(a); triangles.Add(b); triangles.Add(next + 1);
                triangles.Add(a); triangles.Add(next + 1); triangles.Add(next);
            }
        }

        // Project each boundary back towards its own hole. The six wedge
        // boundaries and centre ring fit exactly, without overlapping discs.
        void Bore(Vector3 centre, Vector3[] boundary, float radius)
        {
            Vector3[] Ring(float r, float y)
            {
                var ring = new Vector3[boundary.Length];
                for (int i = 0; i < ring.Length; i++)
                {
                    Vector3 ray = boundary[i] - centre;
                    ray.y = 0;
                    ring[i] = centre + ray.normalized * r + Vector3.up * y;
                }
                return ring;
            }
            var bottom = Ring(radius * .8f, .003f);
            var throat = Ring(radius, .013f);
            var lip = Ring(radius + .005f, .018f);
            int c = Vertex(centre + Vector3.up * .003f);
            for (int i = 0; i < bottom.Length; i++)
            {
                faces[shade].Add(c);
                faces[shade].Add(Vertex(bottom[i]));
                faces[shade].Add(c + 1 + (i + 1) % bottom.Length);
            }
            Band(bottom, throat, shade);
            Band(throat, lip, bronze);
            Band(lip, boundary, stone);
        }

        Vector3 Radial(int i)
        {
            float a = (i % sides) * (2 * Mathf.PI / sides);
            return new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
        }
        var hub = new Vector3[sides];
        var field = new Vector3[sides];
        var trim = new Vector3[sides];
        var bevel = new Vector3[sides];
        var edge = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            Vector3 ray = Radial(i);
            float petal = i % 3 == 0 ? .014f : 0;
            float chip = i is 2 or 15 or 16 or 29 ? .009f : 0;
            hub[i] = ray * .050f + Vector3.up * .018f;
            field[i] = ray * (.160f + petal) + Vector3.up * .018f;
            trim[i] = ray * (.167f + petal) + Vector3.up * .021f;
            bevel[i] = ray * (.199f - chip) + Vector3.up * (.018f - .5f * chip);
            edge[i] = ray * (.218f - chip) - Vector3.up * .002f;
        }

        Bore(Vector3.zero, hub, .034f);
        for (int i = 0; i < sides; i += 6)
        {
            int end = (i + 6) % sides;
            var wedge = new Vector3[24];
            for (int j = 0; j < 6; j++)
            {
                wedge[j] = Vector3.Lerp(hub[i], field[i], j / 6f);
                wedge[6 + j] = field[i + j];
                wedge[12 + j] = Vector3.Lerp(field[end], hub[end], j / 6f);
                wedge[18 + j] = hub[(i + 6 - j) % sides];
            }
            Bore(.107f * Radial(i + 3), wedge, .025f);
        }
        Band(field, trim, bronze);
        Band(trim, bevel, stone);
        Band(bevel, edge, stone);

        var mesh = new Mesh { name = "Seven-hole cistern rosette" };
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
