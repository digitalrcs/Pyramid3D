using UnityEngine;

// The film and the playable tomb share the same sculpted stonework, reliefs,
// bronze burners and jackal. These objects have no gameplay interactions.
internal static class FilmSet
{
    static GameObject Block(Transform t, string name, Vector3 centre, Vector3 size, Material surface) =>
        Shapes.Part(PrimitiveType.Cube, name, t, centre, size, surface);

    public static void Porch(Transform set)
    {
        // Matches the height and battered face of ArtSource/build_intro.py.
        const float front = -150f + 70f * (1f - 15f / 90f) + 2.5f;
        Transform porch = Shapes.Root("North porch", set, new Vector3(0, 15, front)).transform;
        Material relief = Art.Carving("glyphs_column", new Vector2(1, 2));
        Material slab = Art.Carving("Aswan", new Vector2(2,.67f));
        Material border = Art.Carving("BlueFaience", new Vector2(2,.32f));
        // Let the porch grow out of the lower courses. Two returns follow the
        // angle of the pyramid. The sill is a continuous landing for the ending.
        for (int row = 0; row < 4; row++)
        {
            int n = 8 + row;
            float z = .83f + row*.76f;
            for (int i = 0; i < n; ++i)
                Block(porch, "Porch footing", new Vector3((i - .5f*(n-1))*2.42f,-.41f-row*.91f,z-1.67f),
                    new Vector3(2.395f,.89f,3.34f), (i+row)%3 == 0 ? Art.Named("marl") : Art.Named("honey"));
        }
        Block(porch, "Landing", new Vector3(0,.006f,.53f), new Vector3(18.49f,.16f,1.35f),slab);
        Block(porch, "Lintel cornice", new Vector3(0,8.87f,.07f),new Vector3(18.63f,.35f,1.11f),slab);
        Block(porch, "Upper frieze", new Vector3(0,8.34f,.06f),new Vector3(18.12f,.74f,.25f),Art.TempleBand(false,18,.74f));
        foreach (int side in new[] { -1, 1 })
        {
            float s = side;
            // Matching registers surround the two cartouches. The erased and
            // intact name plates still stand clear of the incised background.
            Block(porch,"Incised panel",new Vector3(s*5.54f,3.86f,.032f),new Vector3(4.86f,7.67f,.062f),
                Art.Tinted(Art.Carving("Registry",new Vector2(1,1.5f)),new Color(.64f,.72f,.78f),"porch"));
            foreach (float x in new[] { 2.91f,8.26f })
            {
                Block(porch,"Inscribed jamb",new Vector3(s*x,3.94f,.19f),new Vector3(.83f,7.86f,.53f),relief);
                Block(porch,"Jamb foot",new Vector3(s*x,.48f,.26f),new Vector3(1.04f,.79f,.75f),slab);
                Block(porch,"Jamb collar",new Vector3(s*x,7.48f,.26f),new Vector3(1.05f,.42f,.79f),border);
                Block(porch,"Jamb trim",new Vector3(s*x,7.77f,.26f),new Vector3(1.19f,.14f,.83f),Art.Bronze());
            }
            Block(porch,"Low frieze",new Vector3(s*5.54f,.44f,.085f),new Vector3(4.56f,.64f,.18f),Art.TempleBand(true,4.56f,.64f));
            Block(porch,"Upper stones",new Vector3(s*5.54f,7.58f,.094f),new Vector3(4.64f,.38f,.21f),slab);
            Block(porch, "Carved doorpost", new Vector3(side * 2.08f, 2.28f, .16f),
                new Vector3(.56f, 4.32f, .41f), relief);
            Block(porch, "Inner reveal", new Vector3(side * 1.82f, 2.28f, .39f),
                new Vector3(.074f, 4.32f, .065f), Art.Bronze());
        }
        Block(porch, "North lintel", new Vector3(0, 5f, .78f), new Vector3(4.89f, .93f, .095f), Art.SunLintel());
        Models.Spawn("Sanctum/Akh", porch, new Vector3(0, 6.08f, .34f), .45f);
    }

    public static void Treasury(Transform t)
    {
        var gold = Art.Named("gilt");
        var blue = Art.Lapis();
        var black = Art.Basalt();
        Block(t, "Sanctuary", new Vector3(0, 2.95f, -2.72f), new Vector3(7.2f, 5.9f, .68f), black);
        Block(t, "Coronation", new Vector3(0, 1.71f, -2.36f), new Vector3(6.96f, 3.02f, .08f), Art.Inlay("Coronation"));
        Block(t, "Vault", new Vector3(0, 4.73f, -2.36f), new Vector3(6.96f, 2.52f, .08f), Art.Inlay("Firmament"));
        Block(t, "Stepped lintel", new Vector3(0, 3.36f, -2.29f), new Vector3(7.27f, .24f, .32f), blue);
        foreach (float y in new[] { .17f, 3.2f, 3.50f })
            Block(t, "Moulding", new Vector3(0, y, -2.23f), new Vector3(7.23f, .073f, .28f), gold);
        Models.Spawn("Sanctum/Akh", t, new Vector3(0, 3.4f, -2.02f), .89f);

        foreach (int side in new[] { -1, 1 })
        {
            var pillar = Shapes.Root("Hathor column", t, new Vector3(side * 3.61f, 0, -2.10f)).transform;
            Shapes.Part(PrimitiveType.Cylinder, "Shaft", pillar, Vector3.up * 3,
                new Vector3(.82f, 3, .82f), Art.Carving("glyphs_column", new Vector2(3, 2)));
            foreach (float y in new[] { .24f, 3.12f, 3.55f, 4.96f })
            {
                Shapes.Part(PrimitiveType.Cylinder, "Lapis", pillar, Vector3.up * y, new Vector3(.87f, .074f, .87f), blue);
                foreach (int edge in new[] { -1, 1 })
                    Shapes.Part(PrimitiveType.Cylinder, "Gold", pillar, Vector3.up * (y + .089f * edge),
                        new Vector3(.89f,.018f,.89f), gold);
            }
            TombDetails.Capital(pillar, 6.18f, .41f);
            Block(pillar, "Abacus", new Vector3(0, 5.61f, 0), new Vector3(1.24f, .78f, 1.24f), black);

            var flame = Shapes.Root("Door light", t, new Vector3(side * 3.36f, 0, .48f)).transform;
            flame.localScale = Vector3.one * .78f;
            TombDetails.CeremonialBrazier(flame);
            Glow(flame, new Vector3(0, 2.17f, 0), new Color(1f, .71f, .41f), 11f, 10f);
        }
        var altar = Shapes.Root("Guardian altar", t, new Vector3(-2.08f, 0, -1.30f)).transform;
        altar.localRotation = Quaternion.Euler(0, 18, 0);
        Block(altar, "Dais", new Vector3(0,.16f,0), new Vector3(1.42f,.32f,1.64f), black);
        Block(altar, "Band", new Vector3(0,.26f,0), new Vector3(1.43f,.047f,1.65f), gold);
        Block(altar, "Cap", new Vector3(0,.37f,0), new Vector3(1.33f,.10f,1.55f), blue);
        Models.Spawn("Sanctum/Guardian", altar, Vector3.up * .42f, 1.15f);
        Atmosphere.Bounce(t, new Vector3(1.24f, 3.6f, .1f), new Color(1, .92f, .76f), 9f, 10.6f);
        Atmosphere.Bounce(t, new Vector3(-2.75f, 2.91f, -1.94f), new Color(.53f,.73f,1f), 5f, 6.8f);
        Atmosphere.Bounce(t, new Vector3(-.5f, 1.88f, 1.8f), new Color(1f,.89f,.71f), 7f, 4.5f);
    }

    static void Glow(Transform t, Vector3 spot, Color color, float range, float intensity)
    {
        var obj = Shapes.Root("Flame light", t, spot);
        var light = Atmosphere.PointLight(obj, color, range, intensity, true);
        light.shapeRadius = .34f;
        obj.AddComponent<Flicker>().amount = .56f;
    }

    public static GameObject CampLight(Transform camp)
    {
        var lighting = Shapes.Root("Light on canvas", camp, Vector3.zero);
        var t = lighting.transform;
        Glow(t, new Vector3(0, .74f, 3.2f), new Color(1f,.61f,.33f), 16f, 172f);
        Atmosphere.Bounce(t, new Vector3(-1.84f, 1.26f, -.44f), new Color(1f,.79f,.55f), 6f, 71f);
        Atmosphere.Bounce(t, new Vector3(3.35f, 3.94f, 1.42f), new Color(.6f,.75f,1f), 10f, 78f);
        return lighting;
    }
}
