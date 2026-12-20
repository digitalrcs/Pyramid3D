// Raised wall scenes with the original painted papyri available as fallbacks.
// One of each scene per floor at most, on solid walls away from the torch mountings.

using UnityEngine;

public static class Murals
{
    static readonly string[] Names = { "Weighing", "Coronation", "Procession", "Firmament", "SolarBarge" };
    static readonly string[] Fallback = { "mural_judgement", "mural_royal", "mural_offering", "mural_sky", "mural_sunboat" };

    const float Width = 3.6f, Height = 1.8f, Bottom = 1.15f;

    internal static void Plan(LevelData level)
    {
        // Divide the ordinary rooms into groups rather than placing the same
        // offering every fifth chamber. The phase advances on the next floor.
        int ordinal = 0;
        foreach (var room in level.rooms)
        {
            room.mural = -1;
            room.wallStyle = (ordinal * 5 + level.number) % 6;
            if (WallTorch.Prelit(level,room)) continue;
            int phase = (level.number - 1 + ordinal / 3) % 3;
            if (ordinal / 3 < Names.Length && ordinal % 3 == phase)
                room.mural = (level.number + ordinal / 3) % Names.Length;
            ordinal++;
        }
    }

    public static void Hang(LevelData level, RoomData room, int roomIndex, Transform parent)
    {
        if (room.width < 6f && room.depth < 6f) return;            // Too small for a 3.6 m painting.
        if (room.mural < 0) return;
        string name = Names[room.mural];
        Vector3 centre = WorldBuilder.Center(room);
        string first = (level.number + roomIndex) % 2 == 0 ? "north" : "south";
        string second = first == "north" ? "south" : "north";
        Physics.SyncTransforms();      // So the walls built a moment ago can be found.
        var portal = level.number < 6 ? Portal.SideFor(level, room.id) : null;
        if (TryWall(room, centre, first, name, parent, portal == first)) return;
        TryWall(room, centre, second, name, parent, portal == second);
    }

    // Sampling the middle and two inset corners misses thin overlaps.
    // Leave at least 25 cm for the raised frame and doorway surround.
    internal static bool Clears(float panel, float opening, float width) =>
        Mathf.Abs(panel - opening) >= (Width + width) * .5f + .25f;

    static bool TryWall(RoomData room, Vector3 centre, string side, string name, Transform parent, bool portal)
    {
        Vector3 outward = Layout.Out(side);
        Vector3 along = Layout.Along(side);
        float half = side == "east" || side == "west" ? room.width / 2f : room.depth / 2f;
        float length = side == "east" || side == "west" ? room.depth : room.width;
        if (length < Width + 1.2f) return false;
        var secret = Secrets.Find(WorldBuilder.SecretPlans, room.id, side);
        foreach (float share in new[] { 0f, -0.22f, 0.22f })
        {
            float offset = share * length;
            if (Mathf.Abs(offset) + Width / 2f > length / 2f - 0.4f) continue;
            if (portal && !Clears(offset, 0, Portal.OpeningWidth + .93f)) continue;
            if (secret != null && !secret.inCorridor && !Clears(offset, secret.offset, secret.Width)) continue;
            bool clear = true;
            foreach (Door door in Layout.DoorsOn(room.id, side))
                if (!Clears(offset, door.offset, WorldBuilder.DoorWidth + .4f)) clear = false;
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
        var finish = Resources.Load<Texture2D>("Textures/" + name)
            ? Art.Inlay(name) : Art.Carving(Fallback[System.Array.IndexOf(Names, name)], Vector2.one);
        Shapes.Part(PrimitiveType.Quad, "Painting", t, new Vector3(0, 0, -.02f),
            new Vector3(Width, Height, 1), finish);
        // A slim carved stone border around it.
        Material stone = Art.Named("gilt");
        Shapes.Part(PrimitiveType.Cube, "Border top", t, new Vector3(0, Height / 2f + 0.06f, 0), new Vector3(Width + 0.24f, 0.12f, 0.08f), stone);
        Shapes.Part(PrimitiveType.Cube, "Border bottom", t, new Vector3(0, -Height / 2f - 0.06f, 0), new Vector3(Width + 0.24f, 0.12f, 0.08f), stone);
        Shapes.Part(PrimitiveType.Cube, "Border left", t, new Vector3(-Width / 2f - 0.06f, 0, 0), new Vector3(0.12f, Height, 0.08f), stone);
        Shapes.Part(PrimitiveType.Cube, "Border right", t, new Vector3(Width / 2f + 0.06f, 0, 0), new Vector3(0.12f, Height, 0.08f), stone);
    }
}
