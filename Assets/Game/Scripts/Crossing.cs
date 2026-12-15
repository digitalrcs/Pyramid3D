using System.Collections.Generic;
using UnityEngine;

// A locked shaft and a single walkable surface exchange places only when the
// last section lands. The local +Z axis points towards the far ledge.
public sealed class Crossing : MonoBehaviour
{
    const float Seconds = 1.35f;
    const int Sections = 16;
    GameObject barrier, latch;
    BoxCollider floor;
    Transform[] segments;
    Transform rig, plank;
    Light wave;
    Mesh knots, ropes;
    float span, width, elapsed;
    internal bool Ready => floor.enabled;

    internal static GameObject Build(Transform corridor, Vector3 dir, Vector3 across, float gap,
                                     float doorWidth, float height, int level, string flag)
    {
        var stop = Shapes.Root("Shaft barrier", corridor, Vector3.zero);
        var hit = stop.AddComponent<BoxCollider>();
        hit.center = Vector3.up * (height * .5f - 2);
        hit.size = across * doorWidth + new Vector3(Mathf.Abs(dir.x), 0, Mathf.Abs(dir.z)) * gap
            + Vector3.up * (height + 4);

        var root = Shapes.Root("Bridge", corridor, Vector3.zero);
        root.transform.localRotation = Quaternion.LookRotation(dir);
        var bridge = root.AddComponent<Crossing>();
        bridge.barrier = stop;
        bridge.span = gap + .4f; // Bear on both stone lips.
        bridge.width = doorWidth - .66f;
        bridge.floor = root.AddComponent<BoxCollider>();
        bridge.floor.enabled = false;
        bridge.floor.center = Vector3.down * .05f;
        bridge.floor.size = new Vector3(bridge.width, .13f, bridge.span);

        // RefreshWorld dispatches the same flag for local play, co-op and saves.
        bridge.latch = Shapes.Root("Crossing latch", root.transform, Vector3.zero);
        var release = bridge.latch.AddComponent<FlagReactor>();
        release.flag = flag;
        release.effect = FlagEffect.Disappear;
        if (level == 1) bridge.RopeBridge();
        else if (level == 4) bridge.LightBridge();
        else bridge.Cedar();
        bridge.Pose(0);
        return stop;
    }

    void Start()
    {
        // Restoring a solved crossing must never push a saved explorer off it.
        if (!latch.activeSelf) Finish();
    }

    void Update()
    {
        if (latch.activeSelf) return;
        if (elapsed == 0) barrier.GetComponent<Interactable>().enabled = false;
        elapsed += Time.deltaTime;
        if (elapsed >= Seconds) Finish();
        else Pose(Mathf.SmoothStep(0, 1, elapsed / Seconds));
    }

    void Finish()
    {
        Pose(1);
        floor.enabled = true;
        barrier.SetActive(false);
        enabled = false;
    }

    void Pose(float t)
    {
        if (plank)
        {
            plank.gameObject.SetActive(t > 0);
            plank.localScale = new Vector3(1, 1, Mathf.Max(.001f, Mathf.Min(1, t * 1.16f)));
            plank.localRotation = Quaternion.Euler(-16 * (1 - t), 0, 0);
            return;
        }
        if (wave)
        {
            wave.enabled = t > 0;
            wave.transform.localPosition = new Vector3(0, .55f, (t - .5f) * span * (1 - Mathf.InverseLerp(.8f, 1, t)));
            for (int i = 0; i < Sections; i++)
            {
                float rise = Mathf.SmoothStep(0, 1, (t * (Sections+3) - i) / 4f);
                var tile = segments[i];
                tile.gameObject.SetActive(rise > 0);
                tile.localPosition = new Vector3(0, -.05f - (1-rise) * .68f, span * ((i+.5f) / Sections - .5f));
                tile.localScale = new Vector3(Mathf.Max(.001f, rise), 1, 1);
            }
            return;
        }

        // The leading slats are already tied down. Wind the remaining length
        // into a shrinking spiral, tangent to the flat deck at the roll.
        float laid = span * Mathf.Lerp(.15f, 1, t);
        float outer = Mathf.Sqrt(.16f * .16f + .047f * (span - laid));
        for (int i = 0; i < Sections; i++)
        {
            float along = (i + .5f) * span / Sections;
            float rolled = Mathf.Max(0, along - laid);
            float radius = Mathf.Sqrt(outer * outer - .047f * rolled);
            float angle = rolled > 0 ? (outer - radius) * (2f / .047f) : 0;
            segments[i].localPosition = new Vector3(0, -.05f + outer - radius * Mathf.Cos(angle),
                Mathf.Min(along, laid) - span * .5f + radius * Mathf.Sin(angle));
            segments[i].localRotation = Quaternion.Euler(-angle * Mathf.Rad2Deg, 0, 0);
        }
        rig.gameObject.SetActive(t > 0);
        rig.localScale = new Vector3(1, 1, laid / span);
    }

    static Transform Board(Transform parent, string name, Vector3 center, Vector3 size, Material material) =>
        Shapes.Part(PrimitiveType.Cube, name, parent, center, size, material).transform;

    void Cedar()
    {
        plank = Shapes.Root("Cedar plank", transform, Vector3.back * (span * .5f)).transform;
        var cedar = Art.Named("w_walnut");
        var centre = new Vector3(0, -.05f, span * .5f);
        Board(plank, "Heartwood", centre, new Vector3(width-.48f, .13f, span), cedar);
        foreach (int side in new[] { -1, 1 })
        {
            Board(plank, "Reinforced edge", centre + Vector3.right * (side * (width * .5f - .12f)),
                new Vector3(.238f, .13f, span), Art.Wood());
            Board(plank, "Bronze shoe", centre + Vector3.forward * (side * (span * .5f - .22f)),
                new Vector3(width+.015f, .14f, .12f), Art.Bronze());
        }
    }

    void LightBridge()
    {
        segments = new Transform[Sections];
        var core = Art.Glow(new Color(.055f, .4f, .75f), .85f);
        var line = Art.Glow(new Color(.48f, .9f, 1f), 1.6f);
        float step = span / Sections;
        for (int i = 0; i < Sections; i++)
        {
            var tile = segments[i] = Shapes.Root("Resonator", transform, Vector3.zero).transform;
            Board(tile, "Luminous stone", Vector3.zero, new Vector3(width, .13f, step), core);
            Board(tile, "Harmonic", new Vector3(0, .066f, 0), new Vector3(width, .006f, .018f), line);
            for (int side = -1; side <= 1; side += 2)
                Board(tile, "Edge", new Vector3(side * (width * .5f - .08f), .068f, 0),
                    new Vector3(.045f, .01f, step), line);
        }
        wave = Atmosphere.PointLight(Shapes.Root("Resonance", transform, Vector3.zero), new Color(.36f,.8f,1), 5, 1.25f, false);
    }

    void RopeBridge()
    {
        float half = width * .5f;
        var wood = Art.Named("w_walnut");
        var bindings = new Cord();
        var lines = new Cord();
        for (int side = -1; side <= 1; side += 2)
        {
            for (int end = -1; end <= 1; end += 2)
            {
                // The ring hotspot supplies the stone mooring on the near left.
                bool ring = side < 0 && end < 0;
                var foot = ring ? new Vector3(-1.14f, 0, -2.34f) : new Vector3(side * half, 0, end * span * .5f);
                float r = ring ? .153f : .12f;
                if (!ring)
                {
                    Board(transform, "Mooring post", foot + Vector3.up * .55f, new Vector3(.16f, 1.1f, .16f), wood);
                    Board(transform, "Post foot", foot + Vector3.up * .08f, new Vector3(.24f, .16f, .24f), Art.Bronze());
                    Board(transform, "Post cap", foot + Vector3.up * 1.12f, new Vector3(.2f, .06f, .2f), Art.Named("gilt"));
                }
                // Four turns round the post, with a diagonal binding across them.
                bindings.Tube(64, .024f, Vector3.up, t => foot + new Vector3(r * Mathf.Cos(8*Mathf.PI*t),
                    .88f + .18f*t, r * Mathf.Sin(8*Mathf.PI*t)));
                bindings.Tube(12, .019f, Vector3.up, t => foot + new Vector3((r+.03f) * Mathf.Cos(2*Mathf.PI*t),
                    .87f + .2f*t, (r+.03f) * Mathf.Sin(2*Mathf.PI*t)));
            }
            Vector3 Rail(float t) => new(side * half, .97f - .18f * 4*t*(1-t), t * span);
            Vector3 Support(float t) => new(side * (half-.1f), -.12f, t * span);
            lines.Tube(24, .036f, Vector3.right, Rail);
            lines.Tube(1, .052f, Vector3.right, Support);
            for (int i = 1; i < 8; i++)
                lines.Tube(1, .021f, Vector3.forward, t => Vector3.Lerp(Support(i/8f), Rail(i/8f), t));
        }
        knots = bindings.Attach(transform, "Anchor lashings");
        ropes = lines.Attach(transform, "Suspension ropes");
        rig = transform.Find("Suspension ropes");
        rig.localPosition = Vector3.back * (span * .5f);
        segments = new Transform[Sections];
        for (int i = 0; i < Sections; i++)
            segments[i] = Board(transform, "Slat", Vector3.zero, new Vector3(width, .13f, span / Sections - .006f),
                i % 3 == 0 ? Art.Named("w_oldwood") : Art.Wood());
    }

    void OnDestroy()
    {
        if (knots) Destroy(knots);
        if (ropes) Destroy(ropes);
    }

    // Sweep rope along each path, batching the knots and rigging into two draws.
    sealed class Cord
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly List<int> triangles = new();

        internal void Tube(int steps, float radius, Vector3 axis, System.Func<float, Vector3> path)
        {
            const int sides = 8;
            float length = 0;
            for (int i = 0; i <= steps; i++)
            {
                Vector3 centre = path((float)i / steps);
                Vector3 before = path(Mathf.Max(0, i-1) / (float)steps);
                Vector3 after = path(Mathf.Min(steps, i+1) / (float)steps);
                length += (centre - before).magnitude;
                Vector3 tangent = (after - before).normalized;
                Vector3 u = Vector3.Cross(tangent, axis).normalized;
                Vector3 v = Vector3.Cross(tangent, u);
                for (int j = 0; j <= sides; j++)
                {
                    float f = (float)j / sides, angle = 2 * Mathf.PI * f;
                    int n = vertices.Count;
                    vertices.Add(centre + radius * (Mathf.Cos(angle)*u + Mathf.Sin(angle)*v));
                    uv.Add(new Vector2(f, length * 3));
                    if (i == 0 || j == 0) continue;
                    int prev = n - sides - 1;
                    triangles.Add(prev-1); triangles.Add(prev); triangles.Add(n);
                    triangles.Add(prev-1); triangles.Add(n); triangles.Add(n-1);
                }
            }
        }

        internal Mesh Attach(Transform parent, string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            var obj = Shapes.Root(name, parent, Vector3.zero);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = Art.Rope();
            return mesh;
        }
    }
}
