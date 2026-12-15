using UnityEngine;

// Set dressing only. Both walls use X along the wall and +Z into the chamber.
// Keep every fitting within 43 cm of the stone and leave the back relief visible.
internal static class HiddenRoomArt
{
    internal static void Dress(Transform root, string kind)
    {
        Transform Wall(int side)
        {
            var wall = Shapes.Root(kind + " furnishings", root, new Vector3(side * 1.995f, 0, 3)).transform;
            wall.localRotation = Quaternion.Euler(0, -90 * side, 0);
            return wall;
        }

        switch (kind)
        {
            case "healer": Apothecary(Wall(-1), Wall(1)); break;
            case "scribe": Archive(Wall(-1), Wall(1)); break;
            case "jeweller":
                Showcase(Wall(-1), "obsidian_eye", Art.Named("w_redlinen"));
                Showcase(Wall(1), "amber_mask", Art.Named("canopy"));
                break;
            case "outfitter": Clothier(Wall(-1), Wall(1)); break;
        }
    }

    static void Apothecary(Transform left, Transform right)
    {
        var gilt = Art.Named("gilt");
        Model(left, "decor_papyrus", -1.87f, 0, .015f, .87f, 1.82f, .39f);
        Shelf(left, .92f);
        Model(left, "decor_canopic", -.34f, .92f, .025f, 1.47f, .93f, .37f);
        Model(left, "bottle", .68f, .92f, .09f, .32f, .62f, .3f);
        Model(left, "bottle", 1.03f, .92f, .16f, .21f, .39f, .21f);
        Box(left, "Lotus inlay", new Vector3(-.34f, 2.12f, .025f), new Vector3(.72f, .72f, .045f), Art.Inlay("Lotus"));

        // Dried herb bundles hang stem up from a cedar rail.
        Rail(right, 2.22f, .11f, .068f, 2.12f, Art.Wood());
        for (int i = -1; i <= 1; i++)
        {
            float x = i * .74f, length = i == 0 ? 1.06f : .87f;
            Box(right, "Binding", new Vector3(x, 2.125f, .116f), new Vector3(.03f, .245f, .027f), gilt);
            Model(right, "healing_herbs", x, 2.12f-length, .028f, .69f, length, .36f, 0, -90);
        }
        Model(right, "decor_offering", 0, 0, .012f, 1.48f, 1.04f, .40f);
    }

    static void Archive(Transform left, Transform right)
    {
        Model(left, "prop_archive", 0, 0, .006f, 3.26f, 2.61f, .405f);
        Model(right, "decor_stele", 1.86f, 0, .012f, .78f, 2.07f, .37f);
        // A register unfurled between two wooden rollers above the writing ledge.
        Box(right, "Register", new Vector3(0, 1.86f, .043f), new Vector3(2.28f, 1.22f, .024f),
            Art.Carving("Registry", Vector2.one));
        foreach (float y in new[] { 1.25f, 2.47f })
        {
            Rail(right, y, .064f, .102f, 2.39f, Art.Named("papyrus"));
            Rail(right, y, .064f, .058f, 2.61f, Art.Named("gilt"));
        }
        Shelf(right, .83f);
        Model(right, "papyrus_scroll", -.55f, .83f, .04f, .97f, .31f, .33f);
        Model(right, "lapis_tablet", .56f, .83f, .04f, .78f, .37f, .33f);
    }

    static void Showcase(Transform wall, string model, Material lining)
    {
        var gilt = Art.Named("gilt");
        Box(wall, "Bezel", new Vector3(0, 1.6f, .046f), new Vector3(1.72f, 1.88f, .09f), gilt);
        Box(wall, "Linen lining", new Vector3(0, 1.6f, .088f), new Vector3(1.62f, 1.78f, .042f), lining);
        Model(wall, model, 0, 1.04f, .105f, 1.29f, 1.23f, .31f);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 1.1f;
            Box(wall, "Pendant chain", new Vector3(x, 1.865f, .043f), new Vector3(.024f, 1.33f, .023f), gilt);
            Shapes.Part(PrimitiveType.Cube, "Pendant", wall, new Vector3(x, 1.16f, .072f),
                new Vector3(.248f, .248f, .064f), gilt, false, new Vector3(0, 0, 45));
            Shapes.Part(PrimitiveType.Cube, "Cloisonné", wall, new Vector3(x, 1.16f, .109f),
                new Vector3(.19f, .19f, .04f), Art.Named("turquoise"), false, new Vector3(0, 0, 45));
        }
    }

    static void Clothier(Transform left, Transform right)
    {
        var gilt = Art.Named("gilt");
        var cloth = new[] { Art.Named("w_redlinen"), Art.Named("w_linen"), Art.Named("canopy") };
        Rail(left, 2.44f, .095f, .082f, 2.8f, gilt);
        for (int i = 0; i < cloth.Length; i++)
        {
            float x = (i-1)*.855f, length = 1.41f + .205f*i;
            Box(left, "Linen drop", new Vector3(x, 2.44f-length*.5f, .122f), new Vector3(.739f, length, .068f), cloth[i]);
            Box(left, "Woven hem", new Vector3(x, 2.53f-length, .16f), new Vector3(.74f, .038f, .011f), gilt);
            Shapes.Part(PrimitiveType.Cylinder, "Fold", left, new Vector3(x, 2.44f, .095f),
                new Vector3(.135f, .37f, .135f), cloth[i], false, new Vector3(0, 0, 90));
        }
        Shelf(right, .87f);
        Model(right, "rope", -.735f, .87f, .045f, .68f, .33f, .35f);
        for (int i = 0; i < cloth.Length; i++)
            Box(right, "Folded bolt", new Vector3(.36f, .942f+i*.143f, .213f),
                new Vector3(1.15f-i*.085f, .144f, .352f-i*.02f), cloth[2-i]);
        Box(right, "Leather tie", new Vector3(.36f, 1.09f, .214f), new Vector3(.09f, .46f, .37f), Art.Named("w_leather"));
        Box(right, "Coil peg", new Vector3(0, 2.345f, .16f), new Vector3(.088f, .088f, .32f), Art.Wood());
        Model(right, "rope", 0, 1.58f, .01f, .89f, .89f, .388f, 90);
    }

    static void Shelf(Transform wall, float y)
    {
        Box(wall, "Walnut ledge", new Vector3(0, y-.05f, .21f), new Vector3(2.46f, .1f, .42f), Art.Named("w_walnut"));
        for (int side = -1; side <= 1; side += 2)
            Box(wall, "Bronze corbel", new Vector3(side*.945f, y-.248f, .139f), new Vector3(.102f, .31f, .256f), Art.Bronze());
    }

    static void Box(Transform wall, string label, Vector3 centre, Vector3 size, Material material) =>
        Shapes.Part(PrimitiveType.Cube, label, wall, centre, size, material);

    static void Rail(Transform wall, float y, float z, float diameter, float length, Material finish)
    {
        Shapes.Part(PrimitiveType.Cylinder, "Rail", wall, new Vector3(0, y, z),
            new Vector3(diameter, length*.5f, diameter), finish, false, new Vector3(0, 0, 90));
        for (int side = -1; side <= 1; side += 2)
            Box(wall, "Rail peg", new Vector3(side*(length*.5f-.055f), y, z*.5f),
                new Vector3(.065f, .057f, z+.012f), Art.Bronze());
    }

    // Imported models use different origins and sometimes several child meshes.
    // Fit their silhouettes in wall space; compress only depth to clear the aisle.
    static void Model(Transform wall, string asset, float x, float bottom, float back,
        float width, float height, float depth, float pitch = 0, float roll = 0)
    {
        var model = Models.Spawn(asset, wall, Vector3.zero);
        if (!model) return;
        model.transform.localRotation = Quaternion.Euler(pitch, 0, roll);
        Bounds bounds = default;
        bool first = true;
        foreach (var part in model.GetComponentsInChildren<Renderer>())
        {
            var matrix = wall.worldToLocalMatrix * part.localToWorldMatrix;
            var box = part.localBounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var p = matrix.MultiplyPoint3x4(new Vector3((corner & 1) == 0 ? box.min.x : box.max.x,
                    (corner & 2) == 0 ? box.min.y : box.max.y, (corner & 4) == 0 ? box.min.z : box.max.z));
                if (first) { bounds = new Bounds(p, Vector3.zero); first = false; }
                else bounds.Encapsulate(p);
            }
        }
        if (first || bounds.size.x <= 0 || bounds.size.y <= 0) { Object.Destroy(model); return; }
        var frame = Shapes.Root("Mount", wall, new Vector3(x, bottom, back)).transform;
        model.transform.SetParent(frame, false);
        model.transform.localPosition = -new Vector3(bounds.center.x, bounds.min.y, bounds.min.z);
        float scale = Mathf.Min(width / bounds.size.x, height / bounds.size.y);
        frame.localScale = new Vector3(scale, scale, Mathf.Min(scale, depth / Mathf.Max(.001f, bounds.size.z)));
    }
}
