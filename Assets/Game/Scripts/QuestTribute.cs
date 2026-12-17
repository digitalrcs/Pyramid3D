using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// In one treasury per expedition a framed picture takes the place of the lintel.
// The original chamber, floor plan, pickups, colliders and save keys stay intact.
internal sealed class QuestTribute : MonoBehaviour
{
    internal static QuestTribute Current { get; private set; }
    internal static int Floor(int seed) => new System.Random(seed ^ 0x5b713ca).Next(1, 7);

    internal static SecretPlan Choose(List<SecretPlan> plans, int floor, int seed)
    {
        if (floor != Floor(seed)) return null;
        // When the optional art or music is absent, use the normal treasury.
        if (!Resources.Load<Texture2D>("RoomArt/QuestTribute") ||
            !Resources.Load<AudioClip>("Music/quest_gallery")) return null;
        // Use the finished plan, which can include a chamber off a corridor.
        var rooms = plans.FindAll(p => p.kind == "coins");
        return rooms.Count > 0 ? rooms[new System.Random(seed ^ 0x246dc19).Next(rooms.Count)] : null;
    }

    Bounds interior;
    Material picture;
    Mesh carving;

    internal bool Contains(Vector3 point) => interior.Contains(point);
    void OnEnable() => Current = this;
    void OnDisable() { if (Current == this) Current = null; }
    void OnDestroy()
    {
        if (picture) Destroy(picture);
        if (carving) Destroy(carving);
    }

    internal static void Mount(Transform root, Bounds room, float rearWall)
    {
        var tribute = root.gameObject.AddComponent<QuestTribute>();
        tribute.interior = room;
        tribute.Hang(rearWall);
    }

    const float Width = 2.72f, Centre = 1.94f;

    void Hang(float rearWall)
    {
        var frame = Shapes.Root("Gilded walnut frame", transform, new Vector3(0, Centre, rearWall)).transform;
        var original = Resources.Load<Texture2D>("RoomArt/QuestTribute");
        float height = Width * original.height / original.width;
        // No reflections or additive light on the pixels themselves. The frame,
        // mouldings and plaque still catch the explorer's lamp and the bowl above.
        picture = new Material(Resources.Load<Material>("Materials/BaseUnlit")) { name = "King's Quest I" };
        picture.SetColor("_UnlitColor", Color.white);
        picture.SetTexture("_UnlitColorMap", original);
        var print = Shapes.Part(PrimitiveType.Quad, "King's Quest I", frame,
            Vector3.back * .06f, new Vector3(Width, height, 1), picture).GetComponent<Renderer>();
        print.shadowCastingMode = ShadowCastingMode.Off;

        carving = Frame(Width / 2, height / 2);
        frame.gameObject.AddComponent<MeshFilter>().sharedMesh = carving;
        frame.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[]
        {
            Art.Tinted(Art.Wood(), new Color(.57f, .31f, .18f), "tribute walnut"),
            Art.Named("gilt"), Art.Named("electrum"), Art.Lapis()
        };
        Plaque(frame);
    }

    // Sweep a stepped section around the four mitred corners. Keep the
    // mouldings, raised lozenges and corner rosettes in one four-material mesh.
    static Mesh Frame(float x, float y)
    {
        const int wood = 0, gold = 1, bright = 2, lapis = 3;
        var points = new List<Vector3>();
        var uv = new List<Vector2>();
        var faces = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

        void Point(Vector3 v)
        {
            points.Add(v);
            uv.Add(new Vector2(v.x + v.z, v.y + v.z) * 1.55f);
        }

        void Facet(int surface, Vector3 a, Vector3 b, Vector3 c, Vector3? d = null)
        {
            int start = points.Count;
            var indices = faces[surface];
            Point(a); Point(b); Point(c);
            indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
            if (!d.HasValue) return;
            Point(d.Value);
            indices.Add(start); indices.Add(start + 2); indices.Add(start + 3);
        }

        Vector3 Corner(int i, float width, float depth) =>
            new Vector3(i < 2 ? -x - width : x + width, i == 0 || i == 3 ? -y - width : y + width, -depth);
        float edge = 0, front = .05f;
        void Ring(int surface, float width, float depth)
        {
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Facet(surface, Corner(i, edge, front), Corner(i, width, depth),
                    Corner(j, width, depth), Corner(j, edge, front));
            }
            edge = width;
            front = depth;
        }

        Ring(gold, .009f, .082f);
        Ring(bright, .018f, .088f);
        Ring(gold, .029f, .08f);
        Ring(wood, .044f, .068f);
        Ring(wood, .075f, .078f);
        Ring(bright, .081f, .093f);
        Ring(gold, .088f, .093f);
        Ring(lapis, .117f, .093f);
        Ring(bright, .124f, .097f);
        Ring(gold, .131f, .09f);
        Ring(wood, .144f, .115f);
        Ring(wood, .162f, .113f);
        Ring(gold, .17f, .096f);
        Ring(wood, .17f, .003f);

        void Jewel(Vector3 origin, int petals, float radius, float rise, int surface)
        {
            Vector3 Vertex(int i)
            {
                float angle = i * Mathf.PI / petals;
                return origin + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) *
                    (i % 2 == 0 ? radius : radius * .56f);
            }
            for (int i = 0; i < petals * 2; i++)
                Facet(surface, origin + Vector3.back * rise, Vertex(i + 1), Vertex(i));
        }
        for (int side = 0; side < 4; side++)
        {
            Vector3 a = Corner(side, .1025f, .094f);
            Vector3 b = Corner((side + 1) % 4, .1025f, .094f);
            int count = Mathf.RoundToInt(Vector3.Distance(a, b) / .077f);
            for (int k = 2; k < count - 1; k++)
                Jewel(Vector3.Lerp(a, b, k / (float)count), 4, .013f, .009f, bright);
            Jewel(a + Vector3.back * .023f, 8, .073f, .029f, gold);
            Jewel(a + Vector3.back * .052f, 8, .027f, .011f, bright);
            Jewel(a + Vector3.back * .063f, 8, .018f, .012f, lapis);
        }

        var mesh = new Mesh { name = "Gilded moulding and lapis inlay" };
        mesh.SetVertices(points);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = faces.Length;
        for (int i = 0; i < faces.Length; ++i) mesh.SetTriangles(faces[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        return mesh;
    }

    static void Plaque(Transform frame)
    {
        var plaque = Shapes.Root("Dedicatory plaque", frame, new Vector3(0, .92f - Centre, -.131f)).transform;
        var brass = Art.Plain("tribute brass", new Color(.93f, .73f, .4f), .28f, .4f);
        Shapes.Part(PrimitiveType.Cube, "Walnut backing", plaque, Vector3.forward * .049f,
            new Vector3(2.62f, .39f, .126f), Art.Wood());
        Shapes.Part(PrimitiveType.Cube, "Polished rim", plaque, Vector3.back * .02f,
            new Vector3(2.58f, .355f, .019f), Art.Named("electrum"));
        Shapes.Part(PrimitiveType.Cube, "Brushed brass", plaque, Vector3.back * .03f,
            new Vector3(2.546f, .326f, .012f), brass);
        for (int side = -1; side <= 1; side += 2)
        for (int row = -1; row <= 1; row += 2)
            Shapes.Part(PrimitiveType.Sphere, "Pin", plaque, new Vector3(1.226f * side, .115f * row, -.036f),
                new Vector3(.036f, .036f, .019f), Art.Bronze());

        // A physical, depth-tested sign using the game's bundled title font.
        // The lettering follows the wall even when viewed at an oblique angle.
        var canvas = new GameObject("Inscription", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var face = (RectTransform)canvas.transform;
        face.SetParent(plaque, false);
        face.localPosition = Vector3.back * .038f;
        face.localScale = Vector3.one / 600f;
        face.sizeDelta = new Vector2(1400, 190);
        var font = Resources.Load<Font>("Title/CinzelDecorative-Black");
        void Engrave(string words, int size, float centre)
        {
            var label = new GameObject(words, typeof(RectTransform), typeof(UnityEngine.UI.Text))
                .GetComponent<UnityEngine.UI.Text>();
            label.rectTransform.SetParent(face, false);
            label.rectTransform.sizeDelta = new Vector2(1400, 135);
            label.rectTransform.anchoredPosition = Vector2.up * centre;
            label.raycastTarget = false;
            label.font = font;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(.12f, .052f, .015f);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = words;
        }
        Engrave("King's Quest I", 84, 37);
        Engrave("Roberta Williams  ·  Sierra On-Line", 59, -48);
    }
}
