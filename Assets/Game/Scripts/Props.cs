// Props.cs
// Builds the puzzle props for Levels 2 to 6: the sluice wheel, balance
// scales, mirrors, star engine, dials, bell, reed recess, tuning plate,
// veil, stone serpent, ankh mechanism, divine archive, throne and the
// five god niches. Each prop stands in its room facing the room centre
// (local +Z). Visual changes when puzzles are solved use FlagReactor.
//
// Build returns false for kinds it does not know, so WorldBuilder can
// handle the Level 1 props itself.

using UnityEngine;

public static class Props
{
    public static bool Build(HotspotData hotspot, RoomData room, Transform t, BoxCollider collider, string firstFlag, string lastFlag, LevelData level)
    {
        switch (hotspot.kind)
        {
            case "wheel": Wheel(t, lastFlag); Size(collider, 0, 1.4f, -0.4f, 2.6f, 2.8f, 1.2f); return true;
            case "scales": Scales(t, lastFlag); Size(collider, 0, 1.1f, 0, 2f, 2.2f, 0.8f); return true;
            case "ledge": Ledge(t, lastFlag); Size(collider, 0, 0.7f, 0, 1.4f, 1.4f, 0.8f); return true;
            case "mirror": Mirror(t, lastFlag); Size(collider, 0, 1.1f, 0, 1.4f, 2.2f, 0.6f); return true;
            case "engine": Engine(t, firstFlag, lastFlag); Size(collider, 0, 1.2f, 0, 2f, 2.4f, 2f); return true;
            case "dial": Dial(t, lastFlag); Size(collider, 0, 0.6f, 0, 1.2f, 1.2f, 1.2f); return true;
            case "bell": Bell(t); Size(collider, 0, 1.4f, 0, 2.2f, 2.8f, 0.8f); return true;
            case "reed": Reed(t, lastFlag); Size(collider, 0, 1.2f, -0.6f, 1.8f, 2.4f, 0.6f); return true;
            case "plate": Plate(t, lastFlag); Size(collider, 0, 0.5f, 0, 1.4f, 1f, 1.4f); return true;
            case "veil": Veil(t, firstFlag); Size(collider, 0, 1.4f, -0.6f, 2.2f, 2.8f, 0.6f); return true;
            case "serpent": Serpent(t, room, lastFlag); Size(collider, 0, 1.1f, 0, 2f, 2.2f, 2f); return true;
            case "ankhmech": AnkhMechanism(t, lastFlag); Size(collider, 0, 1.4f, 0, 1.8f, 2.8f, 0.8f); return true;
            case "archive": Archive(t, room); Size(collider, 0, 1.2f, -0.4f, 3f, 2.4f, 1f); return true;
            case "throne": Throne(t); Size(collider, 0, 1.2f, 0, 2.4f, 2.4f, 2f); return true;
            case "niche": Niche(t, hotspot); Size(collider, 0, 1.4f, 0, 1.8f, 2.8f, 0.8f); return true;
            // Version 2.4: the challenges in the new rooms.
            case "levers": Levers(t, lastFlag); Size(collider, 0, 1f, 0, 4.4f, 2f, 1.2f); return true;
            case "keyhole": Keyhole(t, lastFlag); Size(collider, 0, 0.8f, 0, 1f, 1.6f, 1f); return true;
            case "weightplate": WeightPlate(t, lastFlag); Size(collider, 0, 0.4f, 0, 1.6f, 0.8f, 1.6f); return true;
            case "sunmirror": SunMirror(t, lastFlag); Size(collider, 0, 1.1f, 0, 1.4f, 2.2f, 0.8f); return true;
        }
        return false;
    }

    static void Size(BoxCollider collider, float x, float y, float z, float w, float h, float d)
    {
        collider.center = new Vector3(x, y, z);
        collider.size = new Vector3(w, h, d);
    }

    static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material, Vector3 rotation = default)
        => Shapes.Part(type, name, parent, position, scale, material, false, rotation);

    // Carved gold lettering (models made by ArtSource/build_labels.py).
    // "size" is the letter height in metres. Returns the label object.
    public static GameObject Label(Transform parent, string text, Vector3 position, float size, Color colour)
    {
        GameObject holder = Shapes.Root("Label " + text, parent, position);
        Material material = colour.b > 0.6f ? Art.Glow(colour, 0.6f) : Art.Gold();
        GameObject letters = Models.Spawn("label_" + text.Replace(" ", ""), holder.transform, Vector3.zero, size, 0f, material);
        if (letters == null) Object.Destroy(holder);
        return holder;
    }

    static readonly Color GoldText = new Color(1f, 0.8f, 0.35f);

    // Version 1.9: detailed Blender models (ArtSource/build_props_a.py and _b.py) replace
    // the simple shapes. Each builder tries the model first and keeps the old shapes as
    // a fallback. Model() places it; Child() finds a named part inside it.
    public static GameObject Model(string name, Transform t) => Models.Spawn(name, t, Vector3.zero);
    public static GameObject Child(GameObject model, string name)
    {
        if (model == null) return null;
        foreach (Transform part in model.GetComponentsInChildren<Transform>(true)) if (part.name == name) return part.gameObject;
        return null;
    }

    // ----- Level 2: The Drowned Archive -----

    static void Wheel(Transform t, string turnedFlag)
    {
        if (Model("prop_sluice", t) != null) { WheelOnly(t, turnedFlag); return; }
        Part(PrimitiveType.Cube, "Housing", t, new Vector3(0, 1.4f, -0.9f), new Vector3(3f, 2.8f, 0.6f), Art.DarkStone());
        Part(PrimitiveType.Cube, "Channel", t, new Vector3(0, 0.2f, -0.3f), new Vector3(2.6f, 0.4f, 1f), Art.DarkStone());
        Part(PrimitiveType.Cube, "Water", t, new Vector3(0, 0.38f, -0.3f), new Vector3(2.4f, 0.04f, 0.8f), Art.Water());
        WheelOnly(t, turnedFlag);
    }

    static void WheelOnly(Transform t, string turnedFlag)
    {
        GameObject wheel = Models.Spawn("wheel", t, new Vector3(0, 1.5f, -0.4f));
        if (wheel == null) wheel = Part(PrimitiveType.Cylinder, "Wheel", t, new Vector3(0, 1.5f, -0.4f), new Vector3(2f, 0.1f, 2f), Art.Bronze(), new Vector3(90, 0, 0));
        FlagReactor spin = wheel.AddComponent<FlagReactor>();
        spin.flag = turnedFlag;
        spin.effect = FlagEffect.Spin;
        spin.spinAxis = Vector3.forward;
        spin.spinSeconds = 6f;
    }

    static void Scales(Transform t, string balancedFlag)
    {
        Part(PrimitiveType.Cube, "Bench", t, new Vector3(0, 0.25f, 0), new Vector3(2f, 0.5f, 0.8f), Art.Stone());
        GameObject scales = Models.Spawn("scales", t, new Vector3(0, 0.5f, 0));
        if (scales == null) return;
        Transform beam = scales.transform.Find("Beam");
        if (beam == null) return;
        beam.localRotation = Quaternion.Euler(0, 0, 14f);   // Unbalanced until the puzzle is solved.
        FlagReactor level = beam.gameObject.AddComponent<FlagReactor>();
        level.flag = balancedFlag;
        level.effect = FlagEffect.Tilt;
        level.tiltTo = Vector3.zero;
    }

    static void Ledge(Transform t, string bridgedFlag)
    {
        GameObject ledge = Model("prop_ledge", t);
        if (ledge != null) { WorldBuilder.Hide(Child(ledge, "Plank"), bridgedFlag); return; }
        Part(PrimitiveType.Cube, "Marker", t, new Vector3(0, 0.7f, 0), new Vector3(1.2f, 1.4f, 0.4f), Art.Sandstone(Vector2.one));
        Part(PrimitiveType.Cube, "Recess", t, new Vector3(0, 0.75f, 0.21f), new Vector3(0.9f, 0.18f, 0.02f), Art.Black());
        Part(PrimitiveType.Cube, "Cap", t, new Vector3(0, 1.45f, 0), new Vector3(1.3f, 0.1f, 0.5f), Art.Gold());
        GameObject plank = Part(PrimitiveType.Cube, "Plank shown", t, new Vector3(0, 0.75f, 0.23f), new Vector3(0.88f, 0.16f, 0.03f), Art.Wood());
        WorldBuilder.Hide(plank, bridgedFlag);
    }

    // ----- Level 3: The Observatory -----

    static void Mirror(Transform t, string polishedFlag)
    {
        GameObject mirror = Model("prop_mirror", t);
        if (mirror != null)
        {
            WorldBuilder.Hide(Child(mirror, "Polished"), polishedFlag);
            GameObject light = Shapes.Root("Moonlight", t, new Vector3(0, 1.6f, 0.6f));
            WorldBuilder.AddGlow(light.transform, new Color(0.7f, 0.8f, 1f), 8f);
            WorldBuilder.Hide(light, polishedFlag);
            return;
        }
        Part(PrimitiveType.Cylinder, "Post", t, new Vector3(0, 0.6f, 0), new Vector3(0.12f, 0.6f, 0.12f), Art.Bronze());
        Part(PrimitiveType.Cylinder, "Foot", t, new Vector3(0, 0.08f, 0), new Vector3(0.7f, 0.08f, 0.7f), Art.Basalt());
        Part(PrimitiveType.Cylinder, "Tarnish", t, new Vector3(0, 1.6f, 0), new Vector3(1.1f, 0.04f, 1.3f), Art.Named("iron"), new Vector3(90, 0, 0));
        GameObject shine = Part(PrimitiveType.Cylinder, "Polished", t, new Vector3(0, 1.6f, 0.03f), new Vector3(1.05f, 0.02f, 1.25f), Art.Plain("mirror", new Color(0.92f, 0.94f, 0.97f), 1f, 0.98f), new Vector3(90, 0, 0));   // A true mirror with ray-traced reflections.
        WorldBuilder.Hide(shine, polishedFlag);
        GameObject glow = Shapes.Root("Moonlight", t, new Vector3(0, 1.6f, 0.6f));
        WorldBuilder.AddGlow(glow.transform, new Color(0.7f, 0.8f, 1f), 8f);
        WorldBuilder.Hide(glow, polishedFlag);
    }

    static void Engine(Transform t, string cogFlag, string turnedFlag)
    {
        Part(PrimitiveType.Cylinder, "Plinth", t, new Vector3(0, 0.15f, 0), new Vector3(2f, 0.15f, 2f), Art.Basalt());
        GameObject orrery = Models.Spawn("orrery", t, new Vector3(0, 0.3f, 0));
        if (orrery != null)
        {
            FlagReactor spin = orrery.AddComponent<FlagReactor>();
            spin.flag = turnedFlag;
            spin.effect = FlagEffect.Spin;
            spin.spinAxis = Vector3.up;
            spin.spinSeconds = 8f;
        }
        Part(PrimitiveType.Cube, "Socket", t, new Vector3(0, 0.6f, 0.6f), new Vector3(0.4f, 0.4f, 0.1f), Art.DarkStone());
        GameObject cog = Models.Spawn("brass_cog", t, new Vector3(0, 0.6f, 0.68f));
        if (cog != null)
        {
            cog.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            WorldBuilder.Hide(cog, cogFlag);
        }
    }

    static void Dial(Transform t, string setFlag)
    {
        GameObject dial = Model("prop_dial", t);
        if (dial != null)
        {
            GameObject needle = Child(dial, "Pointer");
            if (needle != null)
            {
                FlagReactor turnNeedle = needle.AddComponent<FlagReactor>();
                turnNeedle.flag = setFlag;
                turnNeedle.effect = FlagEffect.Tilt;
                turnNeedle.tiltTo = needle.transform.localEulerAngles + new Vector3(0, 90, 0);
            }
            DialMarks(t, setFlag);
            return;
        }
        Part(PrimitiveType.Cylinder, "Pedestal", t, new Vector3(0, 0.5f, 0), new Vector3(0.7f, 0.5f, 0.7f), Art.Sandstone(Vector2.one));
        Part(PrimitiveType.Cylinder, "Face", t, new Vector3(0, 1.02f, 0), new Vector3(0.9f, 0.03f, 0.9f), Art.Bronze());
        GameObject pointer = Shapes.Root("Pointer", t, new Vector3(0, 1.07f, 0));
        Part(PrimitiveType.Cube, "Needle", pointer.transform, new Vector3(0, 0, 0.22f), new Vector3(0.06f, 0.03f, 0.44f), Art.Gold());
        FlagReactor turn = pointer.AddComponent<FlagReactor>();
        turn.flag = setFlag;
        turn.effect = FlagEffect.Tilt;
        turn.tiltTo = new Vector3(0, 90, 0);
        DialMarks(t, setFlag);
    }

    static void DialMarks(Transform t, string setFlag)
    {
        string[] marks = { "N", "E", "S", "W" };
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f * Mathf.Deg2Rad;
            GameObject mark = Label(t, marks[i], new Vector3(Mathf.Sin(a) * 0.36f, 1.07f, Mathf.Cos(a) * 0.36f), 0.12f, GoldText);
            mark.transform.localRotation = Quaternion.Euler(90, 0, 0);  // Lying flat on the dial.
        }
        GameObject beam = Shapes.Root("Sunbeam", t, new Vector3(0, 2.5f, 0));
        Atmosphere.SpotLight(beam, new Color(1f, 0.85f, 0.55f), 14f, 30f, 40f, true);
        beam.transform.localRotation = Quaternion.Euler(30, 90, 0);
        WorldBuilder.Hide(beam, setFlag);
    }

    // ----- Level 4: The Halls of Echoes -----

    static void Bell(Transform t)
    {
        if (Model("prop_bell_frame", t) == null)
        {
            Part(PrimitiveType.Cube, "PostL", t, new Vector3(-1f, 1.4f, 0), new Vector3(0.2f, 2.8f, 0.2f), Art.Wood());
            Part(PrimitiveType.Cube, "PostR", t, new Vector3(1f, 1.4f, 0), new Vector3(0.2f, 2.8f, 0.2f), Art.Wood());
            Part(PrimitiveType.Cube, "Beam", t, new Vector3(0, 2.8f, 0), new Vector3(2.4f, 0.22f, 0.25f), Art.Wood());
            Part(PrimitiveType.Cylinder, "Hanger", t, new Vector3(0, 2.55f, 0), new Vector3(0.05f, 0.2f, 0.05f), Art.Bronze());
        }
        if (Models.Spawn("bell", t, new Vector3(0, 1.45f, 0), 1.1f) == null)
            Part(PrimitiveType.Sphere, "Bell", t, new Vector3(0, 1.9f, 0), new Vector3(0.9f, 1f, 0.9f), Art.Bronze());
        Label(t, "SUN   RIVER   MOON", new Vector3(0, 0.9f, 0.5f), 0.14f, GoldText);
    }

    static void Reed(Transform t, string openFlag)
    {
        GameObject panel = Model("prop_reed", t);
        if (panel != null)
        {
            GameObject flute = Child(panel, "Reed");
            WorldBuilder.Hide(flute, openFlag);
            GameObject shine = Shapes.Root("Reed glow", t, new Vector3(0, 1.3f, -0.4f));
            WorldBuilder.AddGlow(shine.transform, new Color(1f, 0.8f, 0.35f), 3f);
            WorldBuilder.Hide(shine, openFlag);
            return;
        }
        Part(PrimitiveType.Cube, "Panel", t, new Vector3(0, 1.2f, -0.8f), new Vector3(1.8f, 2.4f, 0.3f), Art.DarkStone());
        Part(PrimitiveType.Cube, "Recess", t, new Vector3(0, 1.3f, -0.64f), new Vector3(0.14f, 1.4f, 0.02f), Art.Black());
        Part(PrimitiveType.Cube, "Frame", t, new Vector3(0, 2.45f, -0.75f), new Vector3(2f, 0.12f, 0.4f), Art.Gold());
        Part(PrimitiveType.Cube, "Tray", t, new Vector3(0.6f, 0.9f, -0.45f), new Vector3(0.5f, 0.06f, 0.3f), Art.Named("velvet"));
        GameObject reed = Part(PrimitiveType.Cylinder, "Glowing reed", t, new Vector3(0, 1.3f, -0.62f), new Vector3(0.08f, 0.7f, 0.08f), Art.Glow(new Color(1f, 0.8f, 0.35f), 3f));
        WorldBuilder.Hide(reed, openFlag);
    }

    static void Plate(Transform t, string soundedFlag)
    {
        if (Model("prop_tuning_plate", t) != null)
        {
            GameObject sound = Shapes.Root("Hum", t, new Vector3(0, 0.6f, 0));
            WorldBuilder.AddGlow(sound.transform, new Color(0.55f, 0.85f, 1f), 5f);
            WorldBuilder.Hide(sound, soundedFlag);
            return;
        }
        Part(PrimitiveType.Cylinder, "Plate", t, new Vector3(0, 0.05f, 0), new Vector3(1.3f, 0.05f, 1.3f), Art.Stone());
        Part(PrimitiveType.Cube, "Fork handle", t, new Vector3(0, 0.11f, -0.25f), new Vector3(0.06f, 0.02f, 0.4f), Art.Gold());
        Part(PrimitiveType.Cube, "Fork prong A", t, new Vector3(-0.1f, 0.11f, 0.2f), new Vector3(0.05f, 0.02f, 0.5f), Art.Gold());
        Part(PrimitiveType.Cube, "Fork prong B", t, new Vector3(0.1f, 0.11f, 0.2f), new Vector3(0.05f, 0.02f, 0.5f), Art.Gold());
        Part(PrimitiveType.Cube, "Fork bridge", t, new Vector3(0, 0.11f, -0.05f), new Vector3(0.25f, 0.02f, 0.05f), Art.Gold());
        GameObject hum = Shapes.Root("Hum", t, new Vector3(0, 0.6f, 0));
        WorldBuilder.AddGlow(hum.transform, new Color(0.55f, 0.85f, 1f), 5f);
        WorldBuilder.Hide(hum, soundedFlag);
    }

    // ----- Level 5: The Hall of Judgment -----

    static void Veil(Transform t, string seenFlag)
    {
        if (Model("prop_veil_door", t) == null)
        {
            Part(PrimitiveType.Cube, "Frame", t, new Vector3(0, 1.4f, -0.8f), new Vector3(2.2f, 2.8f, 0.3f), Art.Sandstone(Vector2.one));
            Part(PrimitiveType.Cube, "Veil", t, new Vector3(0, 1.3f, -0.64f), new Vector3(1.6f, 2.2f, 0.04f), Art.Named("velvet"));
        }
        Label(t, "NEMA", new Vector3(0, 2.6f, -0.62f), 0.3f, GoldText);
        GameObject reflected = Label(t, "AMEN", new Vector3(0, 1.6f, -0.58f), 0.3f, new Color(0.7f, 0.9f, 1f));
        WorldBuilder.Hide(reflected, seenFlag);
    }

    static void Serpent(Transform t, RoomData room, string passFlag)
    {
        GameObject serpent = Models.Spawn("serpent", t, Vector3.zero, 1.1f);
        t.gameObject.AddComponent<VoiceTrigger>().line = "serpent_greet";
        if (serpent == null) serpent = Part(PrimitiveType.Capsule, "Serpent", t, new Vector3(0, 1f, 0), new Vector3(1f, 1f, 1f), Art.Stone());
        // When it sees itself, it turns its gaze inward and slides aside.
        FlagReactor move = t.gameObject.AddComponent<FlagReactor>();
        move.flag = passFlag;
        move.effect = FlagEffect.MoveTo;
        move.target = t.position + t.right * 2.6f;
        move.speed = 0.8f;
    }

    // ----- Level 6: Chamber of the Gods -----

    static void AnkhMechanism(Transform t, string fittedFlag)
    {
        if (Model("prop_ankh_base", t) == null) Part(PrimitiveType.Cube, "Base", t, new Vector3(0, 0.2f, 0), new Vector3(1.6f, 0.4f, 0.8f), Art.Basalt());
        if (Models.Spawn("ankh", t, new Vector3(0, 0.4f, 0), 4.5f) == null)
            Shapes.Ankh(t, 2.2f);
        GameObject rod = Part(PrimitiveType.Cylinder, "Conductor", t, new Vector3(0, 1.15f, 0.12f), new Vector3(0.1f, 0.6f, 0.1f), Art.Named("copper"));
        WorldBuilder.Hide(rod, fittedFlag);
        GameObject spark = Shapes.Root("Spark", t, new Vector3(0, 1.6f, 0.4f));
        WorldBuilder.AddGlow(spark.transform, new Color(1f, 0.75f, 0.35f), 7f);
        WorldBuilder.Hide(spark, fittedFlag);
    }

    static void Archive(Transform t, RoomData room)
    {
        if (Model("prop_archive", t) != null)
        {
            Part(PrimitiveType.Cube, "Tablet", t, new Vector3(0, 1.1f, 0.15f), new Vector3(1.4f, 0.5f, 0.06f), Art.Frieze(room.art, 1));
            return;
        }
        for (int shelf = 0; shelf < 3; shelf++)
        {
            float y = 0.5f + shelf * 0.7f;
            Part(PrimitiveType.Cube, "Shelf", t, new Vector3(0, y, -0.5f), new Vector3(3f, 0.08f, 0.6f), Art.Wood());
            for (int i = 0; i < 8; i++)
                Part(PrimitiveType.Cylinder, "Scroll", t, new Vector3(-1.3f + i * 0.37f, y + 0.12f, -0.45f), new Vector3(0.14f, 0.22f, 0.14f), Art.Named("papyrus"), new Vector3(0, 0, 90));
        }
        Part(PrimitiveType.Cube, "Back", t, new Vector3(0, 1.2f, -0.82f), new Vector3(3.2f, 2.4f, 0.1f), Art.Wood());
        Part(PrimitiveType.Cube, "Tablet", t, new Vector3(0, 1.1f, 0.15f), new Vector3(1.4f, 0.5f, 0.06f), Art.Frieze(room.art, 1));
    }

    static void Throne(Transform t)
    {
        if (Models.Spawn("throne", t, Vector3.zero, 1.2f, 180f) == null)
            Part(PrimitiveType.Cube, "Throne", t, new Vector3(0, 1f, 0), new Vector3(1.2f, 2f, 1f), Art.Gold());
        Shapes.Brazier(t, new Vector3(-2f, 0, 0.6f), 10f);
        Shapes.Brazier(t, new Vector3(2f, 0, 0.6f), 10f);
    }

    static void Niche(Transform t, HotspotData hotspot)
    {
        int number = int.Parse(hotspot.id.Substring(5));
        if (Model("prop_niche", t) == null)
        {
            Part(PrimitiveType.Cube, "Back", t, new Vector3(0, 1.5f, -0.35f), new Vector3(1.8f, 3f, 0.1f), Art.Lapis());
            Part(PrimitiveType.Cube, "Post L", t, new Vector3(-0.9f, 1.5f, -0.1f), new Vector3(0.16f, 3f, 0.4f), Art.Gold());
            Part(PrimitiveType.Cube, "Post R", t, new Vector3(0.9f, 1.5f, -0.1f), new Vector3(0.16f, 3f, 0.4f), Art.Gold());
            Part(PrimitiveType.Cube, "Lintel", t, new Vector3(0, 3.05f, -0.1f), new Vector3(2f, 0.2f, 0.45f), Art.Gold());
        }
        Label(t, number.ToString(), new Vector3(0, 3.05f, 0.25f), 0.16f, GoldText);

        NicheView view = t.gameObject.AddComponent<NicheView>();
        view.number = number;
        view.statue = Models.Spawn("statue", t, new Vector3(0, 0, 0), 1.1f, 180f);
        if (view.statue == null) view.statue = Part(PrimitiveType.Capsule, "Statue", t, new Vector3(0, 1f, 0), new Vector3(0.6f, 1f, 0.6f), Art.Gold());
        foreach (string god in GameController.GodNames)
            view.names[god] = Label(t, god, new Vector3(0, 0.45f, 0.45f), 0.16f, GoldText);
        view.Show("");
    }
    // ----- Version 2.4: lever hall, keyhole, pressure plate and sun mirror -----

    // Three bronze levers on a stone base (west, middle, east, seen from the room).
    // When the right order is pulled, all three swing down.
    static void Levers(Transform t, string openFlag)
    {
        Part(PrimitiveType.Cube, "Base", t, new Vector3(0, 0.3f, 0), new Vector3(4.2f, 0.6f, 0.9f), Art.Sandstone(Vector2.one));
        Part(PrimitiveType.Cube, "Trim", t, new Vector3(0, 0.62f, 0), new Vector3(4.3f, 0.06f, 1f), Art.Gold());
        string[] names = { "East", "Middle", "West" };   // The base faces the room, so its left is the room's east.
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 1.4f;
            Part(PrimitiveType.Cylinder, "Socket " + names[i], t, new Vector3(x, 0.68f, 0), new Vector3(0.36f, 0.06f, 0.36f), Art.Basalt());
            GameObject pivot = Shapes.Root("Lever " + names[i], t, new Vector3(x, 0.7f, 0));
            pivot.transform.localRotation = Quaternion.Euler(-35, 0, 0);
            Part(PrimitiveType.Cylinder, "Handle", pivot.transform, new Vector3(0, 0.55f, 0), new Vector3(0.09f, 0.55f, 0.09f), Art.Bronze());
            Part(PrimitiveType.Sphere, "Knob", pivot.transform, new Vector3(0, 1.12f, 0), new Vector3(0.22f, 0.22f, 0.22f), Art.Gold());
            FlagReactor pull = pivot.AddComponent<FlagReactor>();
            pull.flag = openFlag;
            pull.effect = FlagEffect.Tilt;
            pull.tiltTo = new Vector3(35, 0, 0);
            Label(t, names[i].ToUpper(), new Vector3(x, 0.32f, 0.47f), 0.12f, GoldText);
        }
    }

    // A squat stone post with a bronze lock plate; a key appears in it once turned.
    static void Keyhole(Transform t, string openFlag)
    {
        Part(PrimitiveType.Cube, "Post", t, new Vector3(0, 0.7f, 0), new Vector3(0.8f, 1.4f, 0.8f), Art.Sandstone(Vector2.one));
        Part(PrimitiveType.Cube, "Cap", t, new Vector3(0, 1.43f, 0), new Vector3(0.9f, 0.08f, 0.9f), Art.Gold());
        Part(PrimitiveType.Cube, "Lock plate", t, new Vector3(0, 1.05f, 0.41f), new Vector3(0.36f, 0.46f, 0.03f), Art.Bronze());
        Part(PrimitiveType.Cylinder, "Keyhole", t, new Vector3(0, 1.1f, 0.43f), new Vector3(0.07f, 0.01f, 0.07f), Art.Black(), new Vector3(90, 0, 0));
        Part(PrimitiveType.Cube, "Keyhole slot", t, new Vector3(0, 1.03f, 0.43f), new Vector3(0.03f, 0.1f, 0.01f), Art.Black());
        GameObject key = Shapes.Root("Key", t, new Vector3(0, 1.1f, 0.5f));
        Part(PrimitiveType.Cylinder, "Shaft", key.transform, new Vector3(0, 0, 0.06f), new Vector3(0.04f, 0.08f, 0.04f), Art.Bronze(), new Vector3(90, 0, 0));
        Part(PrimitiveType.Cylinder, "Bow", key.transform, new Vector3(0, 0, 0.16f), new Vector3(0.16f, 0.015f, 0.16f), Art.Bronze(), new Vector3(0, 0, 90));
        WorldBuilder.Hide(key, openFlag);
    }

    // A square stone plate set into the floor; a stone weight appears on it and it sinks a little.
    static void WeightPlate(Transform t, string pressedFlag)
    {
        Part(PrimitiveType.Cube, "Rim", t, new Vector3(0, 0.03f, 0), new Vector3(1.7f, 0.06f, 1.7f), Art.DarkStone());
        GameObject plate = Shapes.Root("Plate", t, Vector3.zero);
        Part(PrimitiveType.Cube, "Slab", plate.transform, new Vector3(0, 0.1f, 0), new Vector3(1.4f, 0.12f, 1.4f), Art.Stone());
        Part(PrimitiveType.Cube, "Glyph", plate.transform, new Vector3(0, 0.165f, 0), new Vector3(0.5f, 0.01f, 0.5f), Art.Gold(), new Vector3(0, 45, 0));
        GameObject weight = Part(PrimitiveType.Cube, "Weight", plate.transform, new Vector3(0, 0.42f, 0), new Vector3(0.5f, 0.5f, 0.5f), Art.Basalt());
        WorldBuilder.Hide(weight, pressedFlag);
        FlagReactor sink = plate.AddComponent<FlagReactor>();
        sink.flag = pressedFlag;
        sink.effect = FlagEffect.Sink;
        sink.sinkDepth = 0.08f;
        sink.speed = 0.1f;
    }

    // A bronze mirror on a turning post. Turned the right way, it throws a beam of sunlight.
    static void SunMirror(Transform t, string litFlag)
    {
        GameObject turn = Shapes.Root("Turning post", t, Vector3.zero);
        if (Model("prop_mirror", turn.transform) == null)
        {
            Part(PrimitiveType.Cylinder, "Post", turn.transform, new Vector3(0, 0.6f, 0), new Vector3(0.12f, 0.6f, 0.12f), Art.Bronze());
            Part(PrimitiveType.Cylinder, "Disc", turn.transform, new Vector3(0, 1.6f, 0), new Vector3(1.05f, 0.02f, 1.25f), Art.Plain("mirror", new Color(0.92f, 0.94f, 0.97f), 1f, 0.98f), new Vector3(90, 0, 0));
        }
        Part(PrimitiveType.Cylinder, "Turntable", t, new Vector3(0, 0.05f, 0), new Vector3(1.1f, 0.05f, 1.1f), Art.Basalt());
        FlagReactor spin = turn.AddComponent<FlagReactor>();
        spin.flag = litFlag;
        spin.effect = FlagEffect.Tilt;
        spin.tiltTo = new Vector3(0, 60, 0);
        GameObject beam = Part(PrimitiveType.Cylinder, "Sunbeam", t, new Vector3(0, 1.6f, 3f), new Vector3(0.25f, 3f, 0.25f), Art.Glow(new Color(1f, 0.85f, 0.45f), 3f), new Vector3(90, 0, 0));
        WorldBuilder.Hide(beam, litFlag);
        GameObject glow = Shapes.Root("Sunlight", t, new Vector3(0, 1.6f, 0.6f));
        WorldBuilder.AddGlow(glow.transform, new Color(1f, 0.85f, 0.5f), 10f);
        WorldBuilder.Hide(glow, litFlag);
    }

}

// Shows which god stands in a niche of the final chamber.
public class NicheView : MonoBehaviour
{
    public int number;
    public GameObject statue;
    public readonly System.Collections.Generic.Dictionary<string, GameObject> names = new System.Collections.Generic.Dictionary<string, GameObject>();

    public void Show(string god)
    {
        statue.SetActive(!string.IsNullOrEmpty(god));
        foreach (var pair in names) if (pair.Value != null) pair.Value.SetActive(pair.Key == god);
    }

}
