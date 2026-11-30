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

    // Gold lettering floating just in front of a surface.
    public static TextMesh Label(Transform parent, string text, Vector3 position, float size, Color colour)
    {
        GameObject holder = Shapes.Root("Label " + text, parent, position);
        holder.transform.localRotation = Quaternion.Euler(0, 180, 0); // Readable from the room side.
        TextMesh label = holder.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.font = font;
        holder.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        label.text = text;
        label.fontSize = 64;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = colour;
        return label;
    }

    static readonly Color GoldText = new Color(1f, 0.8f, 0.35f);

    // ----- Level 2: The Drowned Archive -----

    static void Wheel(Transform t, string turnedFlag)
    {
        Part(PrimitiveType.Cube, "Housing", t, new Vector3(0, 1.4f, -0.9f), new Vector3(3f, 2.8f, 0.6f), Art.DarkStone());
        Part(PrimitiveType.Cube, "Channel", t, new Vector3(0, 0.2f, -0.3f), new Vector3(2.6f, 0.4f, 1f), Art.DarkStone());
        Part(PrimitiveType.Cube, "Water", t, new Vector3(0, 0.38f, -0.3f), new Vector3(2.4f, 0.04f, 0.8f), Art.Water());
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
        Part(PrimitiveType.Cube, "Marker", t, new Vector3(0, 0.7f, 0), new Vector3(1.2f, 1.4f, 0.4f), Art.Sandstone(Vector2.one));
        Part(PrimitiveType.Cube, "Recess", t, new Vector3(0, 0.75f, 0.21f), new Vector3(0.9f, 0.18f, 0.02f), Art.Black());
        Part(PrimitiveType.Cube, "Cap", t, new Vector3(0, 1.45f, 0), new Vector3(1.3f, 0.1f, 0.5f), Art.Gold());
        GameObject plank = Part(PrimitiveType.Cube, "Plank shown", t, new Vector3(0, 0.75f, 0.23f), new Vector3(0.88f, 0.16f, 0.03f), Art.Wood());
        WorldBuilder.Hide(plank, bridgedFlag);
    }

    // ----- Level 3: The Observatory -----

    static void Mirror(Transform t, string polishedFlag)
    {
        Part(PrimitiveType.Cylinder, "Post", t, new Vector3(0, 0.6f, 0), new Vector3(0.12f, 0.6f, 0.12f), Art.Bronze());
        Part(PrimitiveType.Cylinder, "Foot", t, new Vector3(0, 0.08f, 0), new Vector3(0.7f, 0.08f, 0.7f), Art.Basalt());
        Part(PrimitiveType.Cylinder, "Tarnish", t, new Vector3(0, 1.6f, 0), new Vector3(1.1f, 0.04f, 1.3f), Art.Named("iron"), new Vector3(90, 0, 0));
        GameObject shine = Part(PrimitiveType.Cylinder, "Polished", t, new Vector3(0, 1.6f, 0.03f), new Vector3(1.05f, 0.02f, 1.25f), Art.Glow(new Color(0.85f, 0.9f, 1f), 1.2f), new Vector3(90, 0, 0));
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
        Part(PrimitiveType.Cylinder, "Pedestal", t, new Vector3(0, 0.5f, 0), new Vector3(0.7f, 0.5f, 0.7f), Art.Sandstone(Vector2.one));
        Part(PrimitiveType.Cylinder, "Face", t, new Vector3(0, 1.02f, 0), new Vector3(0.9f, 0.03f, 0.9f), Art.Bronze());
        GameObject pointer = Shapes.Root("Pointer", t, new Vector3(0, 1.07f, 0));
        Part(PrimitiveType.Cube, "Needle", pointer.transform, new Vector3(0, 0, 0.22f), new Vector3(0.06f, 0.03f, 0.44f), Art.Gold());
        FlagReactor turn = pointer.AddComponent<FlagReactor>();
        turn.flag = setFlag;
        turn.effect = FlagEffect.Tilt;
        turn.tiltTo = new Vector3(0, 90, 0);
        string[] marks = { "N", "E", "S", "W" };
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f * Mathf.Deg2Rad;
            TextMesh mark = Label(t, marks[i], new Vector3(Mathf.Sin(a) * 0.36f, 1.06f, Mathf.Cos(a) * 0.36f), 0.012f, GoldText);
            mark.transform.localRotation = Quaternion.Euler(90, 0, 0);
        }
        GameObject beam = Shapes.Root("Sunbeam", t, new Vector3(0, 2.5f, 0));
        Light sun = beam.AddComponent<Light>();
        sun.type = LightType.Spot;
        sun.spotAngle = 30f;
        sun.range = 14f;
        sun.intensity = 40f;
        sun.color = new Color(1f, 0.85f, 0.55f);
        beam.transform.localRotation = Quaternion.Euler(30, 90, 0);
        WorldBuilder.Hide(beam, setFlag);
    }

    // ----- Level 4: The Halls of Echoes -----

    static void Bell(Transform t)
    {
        Part(PrimitiveType.Cube, "PostL", t, new Vector3(-1f, 1.4f, 0), new Vector3(0.2f, 2.8f, 0.2f), Art.Wood());
        Part(PrimitiveType.Cube, "PostR", t, new Vector3(1f, 1.4f, 0), new Vector3(0.2f, 2.8f, 0.2f), Art.Wood());
        Part(PrimitiveType.Cube, "Beam", t, new Vector3(0, 2.8f, 0), new Vector3(2.4f, 0.22f, 0.25f), Art.Wood());
        Part(PrimitiveType.Cylinder, "Hanger", t, new Vector3(0, 2.55f, 0), new Vector3(0.05f, 0.2f, 0.05f), Art.Bronze());
        if (Models.Spawn("bell", t, new Vector3(0, 1.45f, 0), 1.1f) == null)
            Part(PrimitiveType.Sphere, "Bell", t, new Vector3(0, 1.9f, 0), new Vector3(0.9f, 1f, 0.9f), Art.Bronze());
        Label(t, "SUN   RIVER   MOON", new Vector3(0, 0.9f, 0.5f), 0.01f, GoldText);
    }

    static void Reed(Transform t, string openFlag)
    {
        Part(PrimitiveType.Cube, "Panel", t, new Vector3(0, 1.2f, -0.8f), new Vector3(1.8f, 2.4f, 0.3f), Art.DarkStone());
        Part(PrimitiveType.Cube, "Recess", t, new Vector3(0, 1.3f, -0.64f), new Vector3(0.14f, 1.4f, 0.02f), Art.Black());
        Part(PrimitiveType.Cube, "Frame", t, new Vector3(0, 2.45f, -0.75f), new Vector3(2f, 0.12f, 0.4f), Art.Gold());
        Part(PrimitiveType.Cube, "Tray", t, new Vector3(0.6f, 0.9f, -0.45f), new Vector3(0.5f, 0.06f, 0.3f), Art.Named("velvet"));
        GameObject reed = Part(PrimitiveType.Cylinder, "Glowing reed", t, new Vector3(0, 1.3f, -0.62f), new Vector3(0.08f, 0.7f, 0.08f), Art.Glow(new Color(1f, 0.8f, 0.35f), 3f));
        WorldBuilder.Hide(reed, openFlag);
    }

    static void Plate(Transform t, string soundedFlag)
    {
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
        Part(PrimitiveType.Cube, "Frame", t, new Vector3(0, 1.4f, -0.8f), new Vector3(2.2f, 2.8f, 0.3f), Art.Sandstone(Vector2.one));
        Part(PrimitiveType.Cube, "Veil", t, new Vector3(0, 1.3f, -0.64f), new Vector3(1.6f, 2.2f, 0.04f), Art.Named("velvet"));
        Label(t, "NEMA", new Vector3(0, 2.6f, -0.62f), 0.035f, GoldText);
        TextMesh reflected = Label(t, "AMEN", new Vector3(0, 1.6f, -0.6f), 0.035f, new Color(0.7f, 0.9f, 1f));
        WorldBuilder.Hide(reflected.gameObject, seenFlag);
    }

    static void Serpent(Transform t, RoomData room, string passFlag)
    {
        GameObject serpent = Models.Spawn("serpent", t, Vector3.zero, 1.1f);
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
        Part(PrimitiveType.Cube, "Base", t, new Vector3(0, 0.2f, 0), new Vector3(1.6f, 0.4f, 0.8f), Art.Basalt());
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
        Part(PrimitiveType.Cube, "Back", t, new Vector3(0, 1.5f, -0.35f), new Vector3(1.8f, 3f, 0.1f), Art.Lapis());
        Part(PrimitiveType.Cube, "Post L", t, new Vector3(-0.9f, 1.5f, -0.1f), new Vector3(0.16f, 3f, 0.4f), Art.Gold());
        Part(PrimitiveType.Cube, "Post R", t, new Vector3(0.9f, 1.5f, -0.1f), new Vector3(0.16f, 3f, 0.4f), Art.Gold());
        Part(PrimitiveType.Cube, "Lintel", t, new Vector3(0, 3.05f, -0.1f), new Vector3(2f, 0.2f, 0.45f), Art.Gold());
        Label(t, number.ToString(), new Vector3(0, 3.05f, 0.14f), 0.02f, new Color(0.1f, 0.15f, 0.4f));

        NicheView view = t.gameObject.AddComponent<NicheView>();
        view.number = number;
        view.statue = Models.Spawn("statue", t, new Vector3(0, 0, 0), 1.1f, 180f);
        if (view.statue == null) view.statue = Part(PrimitiveType.Capsule, "Statue", t, new Vector3(0, 1f, 0), new Vector3(0.6f, 1f, 0.6f), Art.Gold());
        view.nameplate = Label(t, "", new Vector3(0, 0.45f, 0.4f), 0.016f, GoldText);
        view.Show("");
    }
}

// Shows which god stands in a niche of the final chamber.
public class NicheView : MonoBehaviour
{
    public int number;
    public GameObject statue;
    public TextMesh nameplate;

    public void Show(string god)
    {
        bool filled = !string.IsNullOrEmpty(god);
        statue.SetActive(filled);
        nameplate.text = filled ? god : "empty";
    }
}
