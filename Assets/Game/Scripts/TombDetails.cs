using System.Collections.Generic;
using UnityEngine;

// Shared meshes for small turned objects. Every pair of profile rings is a
// bevel, ledge or cylinder with its own UV span. The profiles are in metres.
// Only the surfaces are decorative. Gameplay colliders and save keys stay on
// the pickup or wall created by WorldBuilder.
internal static class TombDetails
{
    static Mesh stand, bowl, fireBowl, column;
    static readonly Dictionary<int, Material[]> finishes = new Dictionary<int, Material[]>();

    static Mesh Turn(string name, int sides, int surfaces, params (float y, float r, int finish)[] profile)
    {
        var mesh = new Mesh { name = name };
        int pairs = profile.Length - 1, stride = (sides + 1) * 2;
        var positions = new Vector3[pairs * stride];
        var normals = new Vector3[positions.Length];
        var tex = new Vector2[positions.Length];
        var face = new List<int>[surfaces];
        for (int i = 0; i < face.Length; i++) face[i] = new List<int>();
        for (int k = 0; k < pairs; k++)
        {
            var a = profile[k];
            var b = profile[k + 1];
            var triangles = face[b.finish];
            for (int i = 0; i <= sides; i++)
            {
                float u = i / (float)sides, angle = 2f * Mathf.PI * u;
                Vector3 radial = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                int n = k * stride + i * 2;
                positions[n] = radial * a.r + Vector3.up * a.y;
                positions[n + 1] = radial * b.r + Vector3.up * b.y;
                normals[n] = normals[n + 1] = (radial * (b.y - a.y) + Vector3.up * (a.r - b.r)).normalized;
                tex[n] = new Vector2(u, 0);
                tex[n + 1] = new Vector2(u, 1);
                if (i == sides) break;
                if (a.r > 0) { triangles.Add(n); triangles.Add(n + 2); triangles.Add(n + 3); }
                if (b.r > 0) { triangles.Add(n); triangles.Add(n + 3); triangles.Add(n + 1); }
            }
        }
        mesh.vertices = positions;
        mesh.normals = normals;
        mesh.uv = tex;
        mesh.subMeshCount = surfaces;
        for (int i = 0; i < surfaces; i++) mesh.SetTriangles(face[i], i, false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    static GameObject Attach(Transform parent, Mesh mesh, Material[] materials)
    {
        GameObject obj = Shapes.Root(mesh.name, parent, Vector3.zero);
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        obj.AddComponent<MeshRenderer>().sharedMaterials = materials;
        return obj;
    }

    static Material Gilt => Art.Named("gilt");
    static Material Blue => Art.Plain("Nile glaze", new Color(0.05f, 0.32f, 0.39f), 0.24f, 0.62f);

    public static void Pedestal(Transform parent, bool relic, bool starter)
    {
        if (stand == null) stand = Turn("Plinth", 32, 4,
            (0, .345f, 0), (.046f, .345f, 0), (.071f, .315f, 0), (.078f, .315f, 1),
            (.092f, .285f, 0), (.133f, .26f, 0), (.15f, .26f, 1),
            (.462f, .236f, 2), (.482f, .245f, 1), (.51f, .275f, 0),
            (.536f, .323f, 0), (.561f, .323f, 1), (.568f, .313f, 1),
            (.574f, .313f, 3), (.58f, .302f, 3), (.595f, .302f, 0),
            (.609f, .282f, 1), (.609f, .244f, 1), (.61f, 0, 0));
        int key = Art.TextureSet * 4 + (relic ? 2 : starter ? 1 : 0);
        if (!finishes.TryGetValue(key, out Material[] set))
            finishes[key] = set = new[] { Art.DarkStone(), relic || starter ? Gilt : Art.Bronze(),
                Art.Carving(relic ? "glyphs_frieze" : "glyphs_column", new Vector2(relic ? 1 : 9, 1)),
                relic ? Art.Glow(new Color(0.23f, 0.91f, 0.81f), 3f) :
                starter ? Art.Glow(new Color(1f, 0.69f, 0.24f), 2f) : Blue };
        Attach(parent, stand, set);
    }

    public static void Collar(Transform pillar, float height)
    {
        // The pillar mesh has a slight taper and rings at 1.0, 5.6, 5.75 and
        // 6.95 m. Keep its original flutes visible between the carved panels.
        if (column == null) column = Turn("Papyrus column", 36, 5,
            (.38f,.45f,0), (.428f,.489f,1), (.51f,.489f,1), (.55f,.469f,0),
            (.944f,.469f,0), (.982f,.472f,1), (1.018f,.472f,1), (1.54f,.465f,4),
            (1.62f,.479f,1), (1.69f,.479f,1), (1.72f,.444f,0), (1.91f,.442f,0),
            (1.945f,.469f,1), (2.005f,.469f,1), (2.04f,.462f,0), (5.36f,.443f,2),
            (5.395f,.46f,0), (5.455f,.46f,1), (5.49f,.434f,1), (5.81f,.435f,0),
            (5.864f,.45f,1), (5.9f,.434f,0), (6.84f,.432f,3), (6.9f,.45f,1), (6.96f,.42f,0));
        int key = 12 + Art.TextureSet;
        if (!finishes.TryGetValue(key, out var set))
            finishes[key] = set = new[] { Blue, Gilt, Art.Carving("Registry", Vector2.one),
                Art.TempleBand(true, 2.74f, .94f), Art.Lapis() };
        Attach(pillar, column, set).transform.localScale = new Vector3(1, height / 8f, 1);
    }

    public static void Doorway(Transform room, Vector3 normal, Vector3 along, Vector3 centre, float width, float height, bool royal)
    {
        // Each face runs along a world X or Z axis. The relief sits just proud
        // of the old frieze so neither the lintel nor its frame can flicker.
        Vector3 Size(float w, float h, float depth) => along.x > 0.5f ? new Vector3(w, h, depth) : new Vector3(depth, h, w);
        var trim = centre - normal * 0.14f + Vector3.up * height;
        foreach (int side in new[] { -1, 1 })
        {
            var jamb = centre - normal * 0.057f + along * (side * (width * 0.5f + 0.16f));
            Shapes.Part(PrimitiveType.Cube, "Carved jamb", room, jamb + Vector3.up * (height * 0.5f),
                Size(.31f, height, .19f), Art.Carving("glyphs_column", new Vector2(1, 2)));
            Shapes.Part(PrimitiveType.Cube, "Gilt return", room,
                jamb - normal * 0.106f + along * (side * 0.146f) + Vector3.up * (height * .5f),
                Size(.036f, height, .035f), Gilt);
            Shapes.Part(PrimitiveType.Cube, "Basalt foot", room, jamb - normal * .028f + Vector3.up * .168f,
                Size(.37f, .336f, .22f), Art.DarkStone());
        }
        Shapes.Part(PrimitiveType.Cube, "Door architrave", room, trim + Vector3.up * .083f,
            Size(width + .82f, .166f, .37f), Gilt);
        float faceWidth = width + .7f;
        float panelHeight = royal ? faceWidth / 3f : .34f;
        Vector3 middle = trim + Vector3.up * (.166f + .5f * panelHeight);
        Shapes.Part(PrimitiveType.Cube, "Painted lintel", room, middle,
            Size(faceWidth, panelHeight, .255f), royal ? Art.SunLintel() : Blue);
        Shapes.Part(PrimitiveType.Cube, "Cornice", room, middle + Vector3.up * (.057f + .5f * panelHeight),
            Size(width + .92f, .114f, .43f), Gilt);
    }

    static Mesh bell, foot, leftDoor, rightDoor;

    // The bell meets the abacus at its upper edge. Circumference changes
    // around the profile, keeping each chased gold moulding in silhouette.
    public static void Capital(Transform columnRoot, float height, float radius)
    {
        if (!bell) bell = Turn("Lotus capital", 48, 4,
            (0, .974f, 0), (0, 1.077f, 0), (.075f, 1.077f, 0), (.11f, 1.043f, 0),
            (.2f, 1.026f, 1), (.238f, 1.047f, 0), (.34f, 1.052f, 2),
            (.49f, 1.09f, 2), (.68f, 1.155f, 2), (.86f, 1.258f, 2),
            (.99f, 1.375f, 2), (1.073f, 1.469f, 0), (1.11f, 1.484f, 0),
            (1.246f, 1.49f, 3), (1.269f, 1.51f, 0), (1.324f, 1.51f, 0),
            (1.38f, 1.43f, 1), (1.38f, 0f, 0));
        var obj = Attach(columnRoot, bell, new[] { Gilt, Art.Lapis(), Blue,
            Art.Carving("glyphs_frieze", new Vector2(4, 1)) });
        obj.transform.localPosition = Vector3.up * (height - 2.475f);
        obj.transform.localScale = new Vector3(radius, 1, radius);
    }

    public static void CeremonialBrazier(Transform parent)
    {
        if (!foot) foot = Turn("Lotus standard", 36, 4,
            (0f, .468f, 0), (.083f, .468f, 0), (.124f, .444f, 1), (.153f, .392f, 1),
            (.185f, .378f, 2), (.216f, .356f, 0), (.257f, .261f, 0), (.311f, .214f, 1),
            (.352f, .192f, 1), (.386f, .145f, 3), (.494f, .123f, 3), (.52f, .139f, 1),
            (.556f, .139f, 1), (.59f, .095f, 2), (.631f, .107f, 1), (1.2f, .085f, 3),
            (1.234f, .134f, 1), (1.265f, .134f, 2), (1.318f, .113f, 1),
            (1.393f, .123f, 3), (1.515f, .221f, 3), (1.556f, .221f, 1),
            (1.6f, .171f, 2), (1.6f, 0f, 1));
        Attach(parent, foot, new[] { Art.Named("royal_basalt"), Gilt, Blue, Art.Named("w_bronze") });
        var body = Shapes.Root("Oil reservoir", parent, Vector3.up * 1.93f).transform;
        body.localScale = Vector3.one * 2.36f;
        Bowl(body);
        Firelight.Plume(parent, body.localPosition, 1.29f, 1.46f, 1.13f, .88f, 36);
    }

    // One image with two UV windows keeps all four material maps aligned
    // when the doors part. Their outside surface faces local +Z.
    public static void DoorFace(Transform parent, bool left)
    {
        ref Mesh mesh = ref (left ? ref leftDoor : ref rightDoor);
        if (!mesh)
        {
            float u = left ? 0 : .5f;
            mesh = new Mesh
            {
                name = "Door of the two gods",
                vertices = new[] { new Vector3(1, 0, 0), new Vector3(1, 5.6f, 0),
                                   new Vector3(-1, 5.6f, 0), new Vector3(-1, 0, 0) },
                uv = new[] { new Vector2(u, 0), new Vector2(u, 1),
                             new Vector2(u + .5f, 1), new Vector2(u + .5f, 0) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
        }
        var face = Attach(parent, mesh, new[] { Art.Inlay("TwinDoors") });
        face.transform.localPosition = Vector3.forward * .207f;
    }

    public static void Medallion(Transform parent, Vector3 centre, float size)
    {
        Shapes.Part(PrimitiveType.Cube, "Gilded border", parent, centre + Vector3.up * .002f,
            new Vector3(size + .056f, .006f, size + .056f), Gilt);
        var face = Shapes.Part(PrimitiveType.Quad, "Lotus mosaic", parent, centre + Vector3.up * .011f,
            new Vector3(size, size, 1f), Art.Inlay("Lotus"), false, new Vector3(90, 0, 0));
        face.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    public static void Procession(Transform parent, float depth)
    {
        Medallion(parent, Vector3.zero, 4.1f);
        foreach (int sign in new[] { -1, 1 })
        {
            var at = new Vector3(sign * 2.21f, .002f, 0);
            Shapes.Part(PrimitiveType.Cube, "Gold inlay", parent, at,
                new Vector3(.192f, .006f, depth), Gilt);
            Shapes.Part(PrimitiveType.Cube, "Lapis inlay", parent, at + Vector3.up * .005f,
                new Vector3(.134f, .006f, depth), Art.Lapis());
        }
    }

    // Build this assembly at a known local origin. An imported FBX can
    // carry a pre-rotation on the mesh, which tips a child plume sideways.
    static Mesh reflector;
    public static void Sconce(Transform parent, float yaw)
    {
        parent.localRotation = Quaternion.Euler(0, yaw, 0);
        if (!reflector) reflector = Turn("Sunflower back plate", 28, 3,
            (-.02f,0f,0), (-.02f,.28f,0), (.006f,.28f,0), (.016f,.27f,1),
            (.016f,.246f,1), (.006f,.236f,0), (.006f,.18f,2),
            (.021f,.17f,1), (.021f,.157f,1), (.012f,.15f,0), (.044f,0f,0));
        Transform disc = Attach(parent, reflector, new[] { Art.Named("w_bronze"), Gilt, Blue }).transform;
        disc.localRotation = Quaternion.Euler(90, 0, 0);
        disc.localScale = new Vector3(.78f, 1f, 1.43f);
        var support = new Vector3(0, .179f, .492f);
        Vector3 start = new Vector3(0, -.088f, .03f);
        Shapes.Part(PrimitiveType.Cylinder, "Bronze stem", parent, (start + support) / 2,
            new Vector3(.072f, (support - start).magnitude / 2, .072f), Art.Named("w_bronze"), false,
            Quaternion.FromToRotation(Vector3.up, (support - start).normalized).eulerAngles);
        var at = support + Vector3.up * .119f;
        var bowl = Shapes.Root("Torch", parent, at);
        Bowl(bowl.transform);
        Firelight.Plume(parent, at, .565f, .71f, 1.08f, 1.24f, 74);
        foreach (Renderer part in parent.GetComponentsInChildren<Renderer>())
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var glow = Shapes.Root("Flame light", parent, at + new Vector3(0, .188f, .255f));
        var fire = Atmosphere.PointLight(glow, new Color(1f, .704f, .413f), 7.6f, 1.83f, true);
        fire.shapeRadius = .44f;
        glow.AddComponent<Flicker>();
    }

    public static void Bowl(Transform parent)
    {
        if (!fireBowl) fireBowl = Turn("Inlaid fire bowl", 36, 4,
            (-.15f,0,0),(-.15f,.038f,1),(-.134f,.052f,1),(-.113f,.052f,0),(-.092f,.11f,0),
            (-.072f,.167f,0),(-.048f,.192f,1),(-.039f,.20f,2),(-.021f,.212f,2),
            (-.015f,.215f,1),(-.008f,.225f,1),(.004f,.225f,0),(.012f,.217f,1),
            (.012f,.201f,1),(-.012f,.193f,0),(-.022f,.183f,3),(.001f,0,3));
        Attach(parent, fireBowl, new[] { Art.Named("w_bronze"), Gilt, Blue, Art.Glow(new Color(.86f,.22f,.035f), 1.45f) })
            .GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Mesh neck, handle;

    // The lamp is carried, set on a pedestal and seen in reflections. Its wick
    // can go dark independently of the lit metal or the player's light source.
    public static GameObject Lamp(Transform parent)
    {
        if (bowl == null)
        {
            bowl = Turn("Chased bronze", 48, 4, (0,0,0), (0,.074f,0), (.011f,.078f,0),
                (.015f,.078f,1), (.033f,.107f,0), (.044f,.12f,0), (.052f,.126f,1),
                (.077f,.128f,2), (.081f,.127f,1), (.096f,.113f,0), (.104f,.095f,0),
                (.107f,.083f,1), (.111f,.069f,2), (.114f,.053f,1), (.124f,.047f,0),
                (.13f,.05f,1), (.13f,.037f,1), (.115f,.035f,0), (.115f,0,3));
            neck = Turn("Spout", 24, 2, (0,.041f,0), (.079f,.026f,0), (.084f,.029f,1),
                (.106f,.029f,0), (.112f,.031f,1), (.12f,.031f,1), (.121f,0,0));
            handle = Turn("Loop", 36, 1, (-.009f,.047f,0), (-.006f,.056f,0), (.006f,.056f,0),
                (.009f,.047f,0), (.006f,.037f,0), (-.006f,.037f,0), (-.009f,.047f,0));
        }
        var root = Shapes.Root("Model lamp", parent, Vector3.zero);
        var t = root.transform;
        var bronze = Art.Named("w_bronze");
        Attach(t, bowl, new[] { bronze, Gilt, Blue, Art.Basalt() });
        var spout = Attach(t, neck, new[] { bronze, Gilt }).transform;
        spout.localPosition = new Vector3(0, .065f, .091f);
        spout.localEulerAngles = new Vector3(67, 0, 0);
        var loop = Attach(t, handle, new[] { Gilt }).transform;
        loop.localEulerAngles = new Vector3(0, 0, 90);
        loop.localPosition = new Vector3(0, .087f, -.132f);
        var flame = Firelight.Plume(t, new Vector3(0, .111f, .201f), .096f, .137f, .16f, 1.15f, 59f);
        flame.SetActive(false);
        return root;
    }
}
