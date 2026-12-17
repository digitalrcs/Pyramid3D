using System.Collections.Generic;
using UnityEngine;

// Pairs of leaning roof stones, like the relieving chevrons over a royal chamber.
// The original flat roof and all of the passage's collision stay in place.
internal static class PeakedPassage
{
    const int MaxSpan = 14;
    static readonly Mesh[] roofs = new Mesh[MaxSpan + 1];

    internal static void Build(Route route, Transform parent)
    {
        // Leave trapped and sealed passages, stairways and the side galleries alone.
        if (route.straight || route.line.Count < 3 || Mathf.Abs(route.a.face.y - route.b.face.y) > .01f ||
            route.exit.from is not ("camp" or "hub" or "east" or "west")) return;

        int best = 0, run = 0, last = 0;
        Vector2Int heading = default;
        for (int i = 0; i < route.line.Count; i++)
        {
            var cell = route.line[i];
            var step = i == 0 ? route.line[1] - cell : cell - route.line[i - 1];
            if (step != heading) run = 0;
            heading = step;
            run = Enclosed(route, cell, step) ? run + 1 : 0;
            if (run > best) { best = run; last = i; }
        }
        if (best < 3) return;

        int length = Mathf.Min(best, MaxSpan);
        var first = route.line[last - best + 1];
        var centre = (Layout.CellCentre(first, route.floor[first]) +
            Layout.CellCentre(route.line[last], route.floor[first])) * .5f;
        var forward = route.line[last] - first;
        var roof = Shapes.Root("Peaked passage " + route.exit.from + " to " + route.exit.to, parent, centre);
        roof.transform.localRotation = Quaternion.LookRotation(new Vector3(forward.x, 0, forward.y));
        if (!roofs[length]) roofs[length] = Carve(length);
        roof.AddComponent<MeshFilter>().sharedMesh = roofs[length];
        var renderer = roof.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] {
            Art.Carving(WorldBuilder.PassageSurface == "Aswan" ? "Registry" : "Aswan", Vector2.one),
            Art.Carving("BlueFaience", Vector2.one), Art.Named("gilt")
        };
    }

    // Require all three squares and solid side walls. An alcove, secret seam,
    // doorway or bend breaks the run, even if the centre line itself is straight.
    static bool Enclosed(Route route, Vector2Int cell, Vector2Int step)
    {
        if (step.sqrMagnitude != 1 || !route.floor.TryGetValue(cell, out float floor)) return false;
        var side = new Vector2Int(-step.y, step.x);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var wall = cell + side * (sign * 2);
            if (route.floor.ContainsKey(wall) || route.open.Contains(wall) || route.gaps.ContainsKey(wall) ||
                !route.floor.TryGetValue(cell + side * sign, out float h) || Mathf.Abs(h - floor) > .01f) return false;
        }
        return true;
    }

    // One shared mesh per whole-metre span. The folds in the profile catch
    // light from the existing hanging bowls without extra lights or decals.
    static Mesh Carve(int length)
    {
        const int stone = 0, faience = 1, gold = 2;
        const float half = WorldBuilder.DoorWidth / 2 + .01f;
        const float spring = 2.09f, ridge = Passages.Height - .04f;
        float end = length * .5f - .04f;
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
        void Quad(int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector3 across)
        {
            var tris = faces[material];
            int n = vertices.Count;
            void Add(Vector3 v)
            {
                vertices.Add(v);
                uv.Add(new Vector2(Vector3.Dot(v, across), v.y) * .5f);
            }
            Add(a); Add(b); Add(c); Add(d);
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0;
            tris.Add(n); tris.Add(flip ? n + 3 : n + 1); tris.Add(n + 2);
            tris.Add(n); tris.Add(n + 2); tris.Add(flip ? n + 1 : n + 3);
        }

        int bays = Mathf.Max(2, Mathf.RoundToInt(length / 1.55f));
        float pitch = end * 2 / bays;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var inward = new Vector3(-sign, -1, 0);
            Vector3 Slab(float z, float t, float drop) =>
                new Vector3(sign * half * (1 - t), Mathf.Lerp(spring, ridge, t) - drop, z);
            void Strip(int mat, float a, float b, float low, float high, float left = 0, float right = 0)
            {
                Quad(mat, Slab(a, low, left), Slab(a, high, left), Slab(b, high, right),
                    Slab(b, low, right), inward, Vector3.back * sign);
            }
            for (int i = 0; i <= bays; i++)
            {
                float z = i * pitch - end;
                // Broad bevelled ribs with a glazed centre and narrow gilded edges.
                if (i > 0)
                {
                    float a = z - pitch + .098f, b = z - .098f;
                    Strip(faience, a, b, 0, .11f);
                    Strip(gold, a, b, .11f, .126f);
                    Strip(stone, a, b, .126f, .945f);
                    Strip(gold, a, b, .945f, .958f);
                    Strip(faience, a, b, .958f, 1);
                    Strip(stone, z - .098f, z - .063f, 0, 1, 0, .056f);
                    Strip(gold, z - .063f, z - .041f, 0, 1, .056f, .056f);
                }
                Strip(faience, z - (i == 0 ? 0 : .041f), z + (i == bays ? 0 : .041f), 0, 1, .056f, .056f);
                if (i == bays) break;
                Strip(gold, z + .041f, z + .063f, 0, 1, .056f, .056f);
                Strip(stone, z + .063f, z + .098f, 0, 1, .056f, 0);
            }
            // The cut ends close the triangular pockets between the slabs and flat roof.
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * end;
                var outer = Slab(z, 0, .056f);
                var inner = Slab(z, 1, .056f);
                var normal = Vector3.forward * side;
                Quad(stone, outer, inner, new Vector3(0, Passages.Height, z),
                    new Vector3(outer.x, Passages.Height, z), normal, Vector3.left * side);
            }
        }
        var mesh = new Mesh { name = "Chevrons " + length + " m" };
        mesh.SetVertices(vertices);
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
