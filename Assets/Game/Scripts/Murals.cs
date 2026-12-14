// Murals.cs
// Version 2.17: painted wall murals in the style of New Kingdom tombs and papyri
// (textures from ArtSource/make_murals.py, all original drawings):
//   mural_judgement  the weighing of the heart before Osiris (papyrus)
//   mural_royal      a king in the blue crown before a goddess (painted relief)
//   mural_offering   a procession of offering bearers (painted relief)
//   mural_sky        Nut arched over Geb, lifted by Shu (painted plaster)
//   mural_sunboat    the sun boat of Ra, with baboons greeting the dawn
// Each room gets one mural on a stretch of solid north or south wall (the torches use
// the east and west walls), chosen by level and room so it is the same every visit.

using UnityEngine;

public static class Murals
{
    static readonly string[] Names = { "mural_judgement", "mural_royal", "mural_offering", "mural_sky", "mural_sunboat" };

    const float Width = 3.6f, Height = 1.8f, Bottom = 1.15f;

    public static void Hang(LevelData level, RoomData room, int roomIndex, Transform parent)
    {
        if (room.width < 6f && room.depth < 6f) return;            // Too small for a 3.6 m painting.
        string name = Names[(level.number * 7 + roomIndex * 3) % Names.Length];
        Vector3 centre = WorldBuilder.Center(room);
        string first = (level.number + roomIndex) % 2 == 0 ? "north" : "south";
        string second = first == "north" ? "south" : "north";
        Physics.SyncTransforms();      // So the walls built a moment ago can be found.
        if (TryWall(room, centre, first, name, parent)) return;
        TryWall(room, centre, second, name, parent);
    }

    static bool TryWall(RoomData room, Vector3 centre, string side, string name, Transform parent)
    {
        Vector3 outward = Layout.Out(side);
        Vector3 along = Layout.Along(side);
        float half = side == "east" || side == "west" ? room.width / 2f : room.depth / 2f;
        float length = side == "east" || side == "west" ? room.depth : room.width;
        if (length < Width + 1.2f) return false;
        foreach (float share in new[] { 0f, -0.22f, 0.22f })
        {
            float offset = share * length;
            if (Mathf.Abs(offset) + Width / 2f > length / 2f - 0.4f) continue;
            bool clear = true;
            foreach (Door door in Layout.DoorsOn(room.id, side))
                if (Mathf.Abs(door.offset - offset) < Width / 2f + 1.8f) clear = false;     // Half the painting plus half a doorway.
            if (!clear) continue;
            // Solid, ordinary wall must stand behind the whole painting (never a hidden wall).
            foreach (float across in new[] { -Width / 2f + 0.2f, 0f, Width / 2f - 0.2f })
            {
                Vector3 inside = centre + outward * (half - 0.5f) + along * (offset + across) + Vector3.up * (Bottom + Height / 2f);
                // The wall face is 0.5 m away; anything nearer is a prop standing in front of the wall.
                if (!Physics.Raycast(inside, outward, out RaycastHit wall, 1.2f, ~0, QueryTriggerInteraction.Ignore)
                    || wall.distance < 0.35f || wall.collider.GetComponentInParent<HiddenWall>() != null) { clear = false; break; }
            }
            if (!clear) continue;
            Vector3 spot = centre + outward * (half - 0.04f) + along * offset + Vector3.up * (Bottom + Height / 2f);
            Build(name, spot, outward, parent);
            return true;
        }
        return false;
    }

    static void Build(string name, Vector3 spot, Vector3 outward, Transform parent)
    {
        GameObject root = Shapes.Root("Mural " + name, parent, spot);
        root.transform.rotation = Quaternion.LookRotation(outward);       // +Z into the wall, so the painted face looks into the room.
        Transform t = root.transform;
        // The painting itself. A quad's visible face looks along its -Z, which here is into the room,
        // and its texture runs left to right as seen by the player.
        Shapes.Part(PrimitiveType.Quad, "Painting", t, new Vector3(0, 0, -0.02f), new Vector3(Width, Height, 1f), Art.Carving(name, new Vector2(1, 1)));
        // A slim carved stone border around it.
        Material stone = Art.Carving("glyphs_column", new Vector2(1, 1));
        Shapes.Part(PrimitiveType.Cube, "Border top", t, new Vector3(0, Height / 2f + 0.06f, 0), new Vector3(Width + 0.24f, 0.12f, 0.08f), stone);
        Shapes.Part(PrimitiveType.Cube, "Border bottom", t, new Vector3(0, -Height / 2f - 0.06f, 0), new Vector3(Width + 0.24f, 0.12f, 0.08f), stone);
        Shapes.Part(PrimitiveType.Cube, "Border left", t, new Vector3(-Width / 2f - 0.06f, 0, 0), new Vector3(0.12f, Height, 0.08f), stone);
        Shapes.Part(PrimitiveType.Cube, "Border right", t, new Vector3(Width / 2f + 0.06f, 0, 0), new Vector3(0.12f, Height, 0.08f), stone);
    }
}
