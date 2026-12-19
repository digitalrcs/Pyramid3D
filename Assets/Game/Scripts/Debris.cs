// Debris.cs
// Version 2.5: when something breaks, it falls apart into pieces of what it
// was, not plain blocks. Each kind of stuff has its own piece shape, made in
// code (no outside assets):
//   Clay    curved shards of pot wall, with ragged edges
//   Stone   rough, many-sided chunks
//   Wood    long splinters with a pointed end
//   Metal   thin bent plates
//   Bone    bone shafts with knobbed ends
//   Linen   thin, long strips of bandage
//   Chitin  small curved shell plates (scarabs and scorpions)
// The pieces keep the materials of the thing that broke, tumble with real
// physics and vanish after a few seconds.

using System.Collections.Generic;
using UnityEngine;

public enum Stuff { Clay, Stone, Wood, Metal, Bone, Linen, Chitin }

public static class Debris
{
    // Meshes are made once per shape variant and shared.
    static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

    // Guesses what a breakable thing is made of from its name.
    public static Stuff StuffOf(string name)
    {
        name = name.ToLowerInvariant();
        if (name.Contains("jar") || name.Contains("canopic") || name.Contains("urn") || name.Contains("pot")) return Stuff.Clay;
        if (name.Contains("chest") || name.Contains("boat") || name.Contains("offering") || name.Contains("papyrus") || name.Contains("treasure") || name.Contains("table") || name.Contains("basket")) return Stuff.Wood;
        if (name.Contains("brazier") || name.Contains("torch")) return Stuff.Metal;
        return Stuff.Stone;
    }

    // Throws "count" pieces of the given stuff out of a box, away from "from".
    // "size" is the size of the whole thing in metres; "looks" are its materials.
    public static void Scatter(Stuff stuff, Bounds bounds, Vector3 from, int count, float size, List<Material> looks, float speed = 1f, float life = 7f)
    {
        if (looks == null || looks.Count == 0) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 spot = new Vector3(Random.Range(bounds.min.x, bounds.max.x), Random.Range(bounds.min.y, bounds.max.y), Random.Range(bounds.min.z, bounds.max.z));
            GameObject piece = Piece(stuff, size, looks[i % looks.Count]);
            piece.transform.position = spot;
            piece.transform.rotation = Random.rotation;
            piece.layer = 2;   // Ignore Raycast: pieces never block shots or the explorer's view.
            Rigidbody body = piece.AddComponent<Rigidbody>();
            body.mass = stuff == Stuff.Stone ? 0.8f : 0.3f;
            Vector3 away = spot - from;
            away.y = 0;
            body.linearVelocity = (away.normalized * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(1.2f, 3f)) * speed;
            body.angularVelocity = Random.insideUnitSphere * (stuff == Stuff.Stone ? 6f : 12f);
            Object.Destroy(piece, life * Random.Range(0.8f, 1.2f));
        }
    }

    // One piece, sized for a thing of the given size.
    public static GameObject Piece(Stuff stuff, float size, Material material)
    {
        GameObject piece = new GameObject(stuff + " piece");
        float s = Mathf.Clamp(size, 0.3f, 3f);
        Mesh mesh;
        Vector3 scale;
        switch (stuff)
        {
            case Stuff.Clay:
                mesh = Shared("clay" + Random.Range(0, 6), () => Shell(0.5f, Random.Range(0.6f, 1.1f), 0.06f, 0.9f, 0.35f));
                scale = Vector3.one * s * Random.Range(0.35f, 0.6f);
                break;
            case Stuff.Chitin:
                mesh = Shared("chitin" + Random.Range(0, 4), () => Shell(0.5f, Random.Range(0.8f, 1.3f), 0.04f, 0.7f, 0.15f));
                scale = Vector3.one * s * Random.Range(0.25f, 0.4f);
                break;
            case Stuff.Metal:
                mesh = Shared("metal" + Random.Range(0, 4), () => Shell(1.2f, Random.Range(0.3f, 0.6f), 0.015f, 0.5f, 0.1f));
                scale = Vector3.one * s * Random.Range(0.25f, 0.45f);
                break;
            case Stuff.Wood:
                mesh = Shared("wood" + Random.Range(0, 4), () => Splinter(Random.Range(0.05f, 0.1f), Random.Range(0.025f, 0.05f)));
                scale = Vector3.one * s * Random.Range(0.4f, 0.8f);
                break;
            case Stuff.Linen:
                mesh = Shared("linen" + Random.Range(0, 3), () => Strip(Random.Range(0.06f, 0.1f)));
                scale = Vector3.one * s * Random.Range(0.25f, 0.45f);
                break;
            case Stuff.Bone:
                mesh = Shared("bone" + Random.Range(0, 3), () => Bone(Random.Range(0.025f, 0.04f)));
                scale = Vector3.one * s * Random.Range(0.12f, 0.25f);
                break;
            default:
                mesh = Shared("stone" + Random.Range(0, 6), Rock);
                scale = Vector3.one * s * Random.Range(0.12f, 0.24f);
                break;
        }
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = piece.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        if (stuff == Stuff.Clay) PaintedJar.Shard(renderer, material);
        piece.transform.localScale = scale;
        BoxCollider box = piece.AddComponent<BoxCollider>();
        box.center = mesh.bounds.center;
        box.size = Vector3.Max(mesh.bounds.size, Vector3.one * 0.05f);
        return piece;
    }

    static Mesh Shared(string key, System.Func<Mesh> make)
    {
        if (!cache.TryGetValue(key, out Mesh mesh) || mesh == null) { mesh = make(); mesh.name = key; cache[key] = mesh; }
        return mesh;
    }

    // ----- Shapes -----

    // A curved piece of a thin-walled cylinder (pot wall, shell plate, bent sheet).
    // arc: angle in radians; height: in units of the radius; thickness: wall thickness;
    // ragged: how uneven the broken top and bottom edges are; bulge: outward curve top to bottom.
    static Mesh Shell(float arc, float height, float thickness, float radiusScale, float ragged)
    {
        const int across = 6, up = 4;
        float radius = 0.5f * radiusScale + 0.3f;
        List<Vector3> v = new List<Vector3>();
        List<int> t = new List<int>();
        float[] topCut = new float[across + 1], bottomCut = new float[across + 1];
        for (int i = 0; i <= across; i++) { topCut[i] = Random.Range(-ragged, ragged) * height * 0.3f; bottomCut[i] = Random.Range(-ragged, ragged) * height * 0.3f; }
        for (int layer = 0; layer < 2; layer++)        // 0: outside, 1: inside.
        {
            float r = radius - layer * thickness;
            for (int j = 0; j <= up; j++)
                for (int i = 0; i <= across; i++)
                {
                    float a = (i / (float)across - 0.5f) * arc;
                    float f = j / (float)up;
                    float y = Mathf.Lerp(-height / 2f + bottomCut[i], height / 2f + topCut[i], f);
                    float bulge = 1f + Mathf.Sin(f * Mathf.PI) * 0.08f;
                    v.Add(new Vector3(Mathf.Sin(a) * r * bulge, y, Mathf.Cos(a) * r * bulge - radius));
                }
        }
        int row = across + 1, half = row * (up + 1);
        for (int j = 0; j < up; j++)
            for (int i = 0; i < across; i++)
            {
                int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                t.AddRange(new[] { a, c, b, b, c, d });                               // Outside.
                t.AddRange(new[] { half + a, half + b, half + c, half + b, half + d, half + c }); // Inside.
            }
        // Close the four broken edges between outside and inside.
        for (int i = 0; i < across; i++)
        {
            Quad(t, i, i + 1, half + i + 1, half + i);                                         // Bottom.
            int top = up * row;
            Quad(t, top + i + 1, top + i, half + top + i, half + top + i + 1);                 // Top.
        }
        for (int j = 0; j < up; j++)
        {
            Quad(t, (j + 1) * row, j * row, half + j * row, half + (j + 1) * row);            // Left side.
            int r2 = across;
            Quad(t, j * row + r2, (j + 1) * row + r2, half + (j + 1) * row + r2, half + j * row + r2); // Right side.
        }
        return Finish(v, t);
    }

    // A long thin box with a pointed, split end.
    static Mesh Splinter(float width, float depth)
    {
        float w = width / 2f, d = depth / 2f, back = -0.5f, front = 0.5f;
        float tip = Random.Range(-w * 0.6f, w * 0.6f);
        Vector3[] corners =
        {
            new Vector3(-w, -d, back), new Vector3(w, -d, back), new Vector3(w, d, back), new Vector3(-w, d, back),
            new Vector3(tip - w * 0.1f, -d * 0.2f, front), new Vector3(tip + w * 0.1f, -d * 0.2f, front * Random.Range(0.85f, 1f)),
            new Vector3(tip + w * 0.1f, d * 0.2f, front), new Vector3(tip - w * 0.1f, d * 0.2f, front * Random.Range(0.85f, 1f)),
        };
        return Box(corners);
    }

    // A flat, slightly twisted strip of cloth.
    static Mesh Strip(float width)
    {
        float w = width / 2f, d = 0.006f, twist = Random.Range(-0.4f, 0.4f);
        Vector3 Twist(Vector3 p) => Quaternion.Euler(0, 0, p.z * twist * 90f) * p;
        Vector3[] corners =
        {
            Twist(new Vector3(-w, -d, -0.5f)), Twist(new Vector3(w, -d, -0.5f)), Twist(new Vector3(w, d, -0.5f)), Twist(new Vector3(-w, d, -0.5f)),
            Twist(new Vector3(-w * 0.8f, -d, 0.5f)), Twist(new Vector3(w * 0.9f, -d, 0.5f)), Twist(new Vector3(w * 0.9f, d, 0.5f)), Twist(new Vector3(-w * 0.8f, d, 0.5f)),
        };
        return Box(corners);
    }

    // A bone: a narrow shaft with a knob at each end.
    static Mesh Bone(float shaft)
    {
        const int sides = 8;
        // Rings along the bone: (position along, radius).
        float knob = shaft * 2.2f;
        Vector2[] rings = { new Vector2(-0.5f, 0.001f), new Vector2(-0.47f, knob), new Vector2(-0.4f, knob), new Vector2(-0.33f, shaft),
                            new Vector2(0.33f, shaft), new Vector2(0.4f, knob * 0.9f), new Vector2(0.47f, knob * 0.9f), new Vector2(0.5f, 0.001f) };
        List<Vector3> v = new List<Vector3>();
        List<int> t = new List<int>();
        foreach (Vector2 ring in rings)
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float lump = 1f + (ring.y > shaft ? Mathf.Abs(Mathf.Sin(a * 2f)) * 0.3f : 0f);   // Knobby ends.
                v.Add(new Vector3(Mathf.Cos(a) * ring.y * lump, Mathf.Sin(a) * ring.y * lump, ring.x));
            }
        for (int r = 0; r < rings.Length - 1; r++)
            for (int i = 0; i < sides; i++)
            {
                int a = r * sides + i, b = r * sides + (i + 1) % sides, c = a + sides, d = b + sides;
                t.AddRange(new[] { a, b, c, b, d, c });
            }
        return Finish(v, t);
    }

    // A rough stone chunk: a twelve-cornered ball with its corners pushed in and out.
    static Mesh Rock()
    {
        float g = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] p =
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
        };
        int[] faces = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                        3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        Vector3 stretch = new Vector3(Random.Range(0.7f, 1.3f), Random.Range(0.5f, 1f), Random.Range(0.7f, 1.3f));
        List<Vector3> corners = new List<Vector3>();
        foreach (Vector3 c in p) corners.Add(Vector3.Scale(c.normalized * Random.Range(0.7f, 1.15f), stretch) * 0.5f);
        // Flat-shaded: each face gets its own corners, so the facets look chipped.
        List<Vector3> v = new List<Vector3>();
        List<int> t = new List<int>();
        for (int i = 0; i < faces.Length; i++) { v.Add(corners[faces[i]]); t.Add(i); }
        return Finish(v, t);
    }

    // A six-sided solid from eight corners (back face 0-3, front face 4-7), flat-shaded.
    static Mesh Box(Vector3[] c)
    {
        int[][] sides = { new[] { 0, 1, 2, 3 }, new[] { 5, 4, 7, 6 }, new[] { 4, 0, 3, 7 }, new[] { 1, 5, 6, 2 }, new[] { 3, 2, 6, 7 }, new[] { 4, 5, 1, 0 } };
        List<Vector3> v = new List<Vector3>();
        List<int> t = new List<int>();
        foreach (int[] s in sides)
        {
            int start = v.Count;
            foreach (int k in s) v.Add(c[k]);
            t.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }
        return Finish(v, t);
    }

    static void Quad(List<int> t, int a, int b, int c, int d) => t.AddRange(new[] { a, b, c, a, c, d });

    static Mesh Finish(List<Vector3> v, List<int> t)
    {
        Mesh mesh = new Mesh();
        // Draw both sides of every face, so a piece never looks hollow from any angle.
        // The back faces get their own copy of the corners, so their lighting is right.
        int count = v.Count;
        List<Vector3> all = new List<Vector3>(v);
        all.AddRange(v);
        List<int> both = new List<int>(t);
        for (int i = 0; i < t.Count; i += 3) both.AddRange(new[] { t[i] + count, t[i + 2] + count, t[i + 1] + count });
        v = all;
        mesh.SetVertices(v);
        mesh.SetTriangles(both, 0);
        // Simple box-projected texture coordinates, so textured materials show their grain.
        List<Vector2> uv = new List<Vector2>();
        foreach (Vector3 p in v) uv.Add(new Vector2(p.x + p.z, p.y + p.z * 0.5f));
        mesh.SetUVs(0, uv);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
