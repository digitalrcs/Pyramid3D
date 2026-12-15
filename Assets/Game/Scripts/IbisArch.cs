using System.Collections.Generic;
using UnityEngine;

// Local +Z leads out of the cistern. The masonry stays in the wall opening
// while the solid gate rises into the rock just behind it.
public sealed class IbisArch : MonoBehaviour
{
    static Mesh masonry;
    GameObject seal;
    Vector3 closed;
    float lift, elapsed;
    const float Seconds = 1.45f;

    internal static GameObject Build(Transform parent, Vector3 threshold, Vector3 forward,
                                     float width, float height, string flag)
    {
        var frame = Shapes.Root("Ibis arch", parent, threshold);
        frame.transform.localRotation = Quaternion.LookRotation(forward);
        if (!masonry) masonry = MakeArch(width, height);
        frame.AddComponent<MeshFilter>().sharedMesh = masonry;
        frame.AddComponent<MeshRenderer>().sharedMaterials = new[] {
            Art.Stone(), Art.DarkStone(), Art.Named("gilt"), Art.Named("faience"), Art.Basalt()
        };
        frame.AddComponent<MeshCollider>().sharedMesh = masonry;

        // Preserve the old barrier's collision plane, including for saves beside
        // the threshold. The opaque slab overlaps all four edges by 6 cm.
        var gate = Shapes.Root("Guarded arch", parent, threshold + forward * (Layout.WallThickness + .3f));
        var t = gate.transform;
        t.localRotation = frame.transform.localRotation;
        var hit = gate.AddComponent<BoxCollider>();
        hit.center = Vector3.up * (height * .5f);
        hit.size = new Vector3(width, height, .5f);
        Shapes.Part(PrimitiveType.Cube, "Faience gate", t, hit.center,
            new Vector3(width + .12f, height + .12f, .48f), Art.Carving("BlueFaience", Vector2.one));
        var gilt = Art.Named("gilt");
        for (int side = -1; side <= 1; side += 2)
        {
            Shapes.Part(PrimitiveType.Cube, "Gilded stave", t, new Vector3(side * 1.1f, height * .5f, -.247f),
                new Vector3(.045f, height, .032f), gilt);
            Shapes.Part(PrimitiveType.Cube, "Gilded rail", t, new Vector3(0, 1.18f + side * .93f, -.25f),
                new Vector3(2.15f, .045f, .035f), gilt);
        }
        Shapes.Part(PrimitiveType.Quad, "Winged sun", t, new Vector3(0, 2.49f, -.248f),
            new Vector3(1.95f, .65f, 1), Art.SunLintel());

        var door = gate.AddComponent<IbisArch>();
        door.closed = t.localPosition;
        door.lift = height + .15f;
        door.seal = Shapes.Part(PrimitiveType.Cylinder, "Seal of Thoth", t, new Vector3(0, 1.24f, -.271f),
            new Vector3(.61f, .043f, .61f), gilt, false, new Vector3(90, 0, 0));
        Shapes.Part(PrimitiveType.Sphere, "Lapis", door.seal.transform, new Vector3(0, -1, 0),
            new Vector3(.79f, 2, .79f), Art.Lapis());
        // The same flag notification reaches local play, restored saves and partners.
        var release = door.seal.AddComponent<FlagReactor>();
        release.flag = flag;
        release.effect = FlagEffect.Disappear;
        return gate;
    }

    void Start()
    {
        // RefreshWorld applies saved puzzle flags before this first frame.
        if (!seal.activeSelf) gameObject.SetActive(false);
    }

    void Update()
    {
        if (seal.activeSelf) return;
        if (elapsed == 0) GetComponent<Interactable>().enabled = false;
        elapsed += Time.deltaTime;
        transform.localPosition = closed + Vector3.up * Mathf.SmoothStep(0, lift, elapsed / Seconds);
        if (elapsed >= Seconds) gameObject.SetActive(false);
    }

    // A single shared mesh for the wedge stones, recessed spandrels, piers
    // and curved inlay. Each course is solid, including the underside.
    static Mesh MakeArch(float width, float height)
    {
        const int stone = 0, dark = 1, gold = 2, blue = 3, joint = 4;
        var points = new List<Vector3>();
        var uv = new List<Vector2>();
        var faces = new List<int>[5];
        for (int i = 0; i < faces.Length; i++) faces[i] = new List<int>();

        void Quad(int surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int n = points.Count;
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            var indices = faces[surface];
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
            Vector3 normal = Vector3.Cross(b-a, d-a).normalized;
            Vector3 u = Mathf.Abs(normal.x) > .7f ? Vector3.forward : Vector3.right;
            Vector3 v = Vector3.Cross(u, normal).normalized;
            Vector2 UV(Vector3 p) => new(Vector3.Dot(p,u), Vector3.Dot(p,v));
            uv.Add(UV(a)); uv.Add(UV(b)); uv.Add(UV(c)); uv.Add(UV(d));
        }

        // Clockwise around the room-facing (-Z) surface, then return along +Z.
        void Block(int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float front, float back)
        {
            Vector3 f = Vector3.forward * front, r = Vector3.forward * back;
            Quad(material, a+f, b+f, c+f, d+f);
            Quad(material, d+r, c+r, b+r, a+r);
            Quad(material, a+f, a+r, b+r, b+f);
            Quad(material, b+f, b+r, c+r, c+f);
            Quad(material, c+f, c+r, d+r, d+f);
            Quad(material, d+f, d+r, a+r, a+f);
        }

        float outside = width * .5f + .01f, radius = outside - .27f;
        float spring = height - outside - .02f, rear = Layout.WallThickness;
        const int stones = 19;
        Vector3 Arc(float r, float angle) => new(r * Mathf.Cos(angle), spring + r * Mathf.Sin(angle), 0);
        for (int i = 0; i < stones; i++)
        {
            float a = i * Mathf.PI / stones, b = (i+1) * Mathf.PI / stones;
            var l = Arc(outside, a);
            var r = Arc(outside, b);
            Block(dark, l, r, new Vector3(r.x,height+.01f,0), new Vector3(l.x,height+.01f,0), -.065f, rear);
            void Band(int face, float inner, float outer, float inset, float z, float end) =>
                Block(face, Arc(inner,a+inset), Arc(inner,b-inset), Arc(outer,b-inset), Arc(outer,a+inset), z, end);
            Band(joint, radius+.012f, outside, 0, -.13f, rear);
            bool key = i == stones/2;
            float front = key ? -.27f : -.21f + (i % 3) * .005f;
            Band(key ? gold : stone, radius, outside-.004f, .003f, front, rear+.022f);
            Band(gold, radius+.045f, radius+.158f, .004f, front-.014f, front+.005f);
            Band(blue, radius+.068f, radius+.135f, .009f, front-.021f, front-.01f);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            void Pier(int face, float inner, float outer, float low, float high, float front, float end)
            {
                float x = side < 0 ? -outer : inner, y = side < 0 ? -inner : outer;
                Block(face, new Vector3(x,low,0), new Vector3(x,high,0),
                    new Vector3(y,high,0), new Vector3(y,low,0), front, end);
            }
            Pier(stone, radius, outside, .26f, spring-.1f, -.21f, rear+.022f);
            Pier(dark, radius-.04f, outside, 0, .26f, -.25f, rear+.024f);
            Pier(gold, radius-.02f, outside, spring-.1f, spring, -.24f, rear+.024f);
            Pier(gold, radius+.045f, radius+.158f, .26f, spring-.1f, -.224f, -.205f);
            Pier(blue, radius+.068f, radius+.135f, .26f, spring-.1f, -.231f, -.22f);
        }
        var mesh = new Mesh { name = "Ibis sanctuary masonry", subMeshCount = faces.Length };
        mesh.SetVertices(points);
        mesh.SetUVs(0, uv);
        for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i, false);
        mesh.RecalculateBounds();
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        return mesh;
    }
}
