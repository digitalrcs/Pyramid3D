// Decor.cs
// Furnishes each room with a different selection of Egyptian objects:
// Anubis and Bastet statues, canopic jars, obelisks, treasure chests,
// offering tables, papyrus plants, stelae, a solar boat, gold, a fallen
// column and ushabti figures, plus wall torches. The choice depends on
// the level and room, so every chamber looks different but the same each
// time it is played. Objects stand along the walls, clear of doorways,
// puzzle props, items and Mummies.

using System.Collections.Generic;
using UnityEngine;

public static class Decor
{
    // Large pieces need a room at least 12 m wide.
    // Version 2.17: the gold coffin, the gold mask on its pedestal, the balance of judgement and
    // Ammit (ArtSource/build_sanctum.py). Steles are no longer random decor: every stele is a
    // history stone (HistoryStones.cs), placed below.
    static readonly string[] Large = { "decor_anubis", "decor_obelisk", "decor_boat", "decor_ruin", "decor_judgement", "decor_ammit" };
    static readonly string[] Small = { "decor_bastet", "decor_canopic", "decor_chest", "decor_offering", "decor_papyrus",
                                       "decor_treasure", "decor_ushabti", "decor_coffin", "decor_mask" };

    static bool jackal, ammit;
    static int alternate;

    internal static void BeginFloor(int floor)
    {
        jackal = ammit = false;
        alternate = floor;
    }

    static string Display(string original, RoomData room)
    {
        // A single votive guardian and a single Ammit per floor at most.
        // Keep the ordered decorative rolls, net IDs and saved destruction
        // keys identical for old expeditions. The great hall is ceremonial.
        if (original is not ("decor_anubis" or "decor_ammit")) return original;
        bool guardian = original == "decor_anubis";
        if (room.id is not ("camp" or "gate" or "throne") && !(guardian ? jackal : ammit))
        {
            if (guardian) jackal = true; else ammit = true;
            return guardian ? "Sanctum/Guardian" : "decor_ammit";
        }
        return (alternate++ % 5) switch {
            0 => "decor_obelisk", 1 => "decor_boat", 2 => "decor_offering",
            3 => "decor_papyrus", _ => "decor_mask"
        };
    }

    public static void Furnish(LevelData level, RoomData room, int roomIndex, Transform parent, List<Vector3> taken, Light fill)
    {
        Vector3 centre = WorldBuilder.Center(room);
        System.Random random = new System.Random(level.number * 1000 + roomIndex * 37 + 11);

        // Candidate spots: two on each wall, between the doorway and the corners.
        List<Vector3> spots = new List<Vector3>();
        float x = room.width / 2f - 1.1f, z = room.depth / 2f - 1.1f;
        foreach (float side in new[] { -1f, 1f })
        {
            spots.Add(centre + new Vector3(side * room.width * 0.22f, 0, z));
            spots.Add(centre + new Vector3(side * room.width * 0.22f, 0, -z));
            spots.Add(centre + new Vector3(x, 0, side * room.depth * 0.22f));
            spots.Add(centre + new Vector3(-x, 0, side * room.depth * 0.22f));
        }
        Shuffle(spots, random);

        // Version 2.17: a painted mural on the north or south wall, then this room's history stones
        // (at least four per level, never in the camp). The stones take the first free wall spots.
        Murals.Hang(level, room, roomIndex, parent);
        foreach (int stone in HistoryStones.StonesIn(level, roomIndex))
        {
            // Prefer the north and south walls (the torches hang on the east and west walls),
            // then any other free spot. Fallback: the middle of the north wall, else the south
            // wall, else beside the east wall - never in a doorway.
            Vector3? chosen = null;
            foreach (Vector3 spot in spots)
                if (Mathf.Abs(spot.z - centre.z) > Mathf.Abs(spot.x - centre.x) && !Near(spot, taken, 2.2f) && !NearDoor(room, spot)) { chosen = spot; break; }
            if (chosen == null)
                foreach (Vector3 spot in spots)
                    if (!Near(spot, taken, 2.2f) && !NearDoor(room, spot)) { chosen = spot; break; }
            if (chosen == null)
            {
                Vector3 north = centre + new Vector3(0, 0, room.depth / 2f - 1.1f);
                Vector3 south = centre + new Vector3(0, 0, -(room.depth / 2f - 1.1f));
                chosen = !NearDoor(room, north) ? north : !NearDoor(room, south) ? south : centre + new Vector3(room.width / 2f - 1.1f, 0, 0);
            }
            Vector3 place = chosen.Value;
            Vector3 facing = centre - place;
            facing.y = 0;
            HistoryStones.Build(level.number, stone, place, Quaternion.LookRotation(facing).eulerAngles.y, parent);
            taken.Add(place);
        }

        int wanted = room.width >= 12f ? 4 : 3;
        int placed = 0;
        foreach (Vector3 spot in spots)
        {
            if (placed >= wanted) break;
            if (Near(spot, taken, 2.2f) || NearDoor(room, spot)) continue;   // Version 2.17: never in a doorway (a chest blocked the way into the level 4 hub).
            bool big = room.width >= 12f && random.NextDouble() < 0.4;
            string[] pool = big ? Large : Small;
            string model = pool[random.Next(pool.Length)];
            Vector3 toCentre = centre - spot;
            toCentre.y = 0;
            // Back to the wall, facing the room. The models are built with their carved or
            // painted front on the side that arrives in Unity as +Z, so +Z must point at the
            // room centre (version 2.6.2: it pointed at the wall, hiding the stelae faces).
            float yaw = Quaternion.LookRotation(toCentre).eulerAngles.y;
            Place(room, model, spot, yaw, parent);
            taken.Add(spot);
            placed++;
        }

        // Version 2.4: clusters of clay jars in the corners to smash for coins. The store
        // rooms are crowded with them. Version 2.14.1: none in the starting room, which
        // holds only the lamp and the first weapon.
        int jars = roomIndex == 0 || room.chamfered ? 0 : room.id == "x-store" ? 14 : room.width >= 10f ? 3 : 2;
        List<Vector3> corners = new List<Vector3>();
        float cx = room.width / 2f - 0.8f, cz = room.depth / 2f - 0.8f;
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                corners.Add(centre + new Vector3(sx * cx, 0, sz * cz));
        Shuffle(corners, random);
        for (int i = 0; i < jars; i++)
        {
            // Fill the corners first, then a second and third row along the walls.
            Vector3 corner = corners[i % 4];
            int row = i / 4;
            Vector3 along = new Vector3(-Mathf.Sign(corner.x - centre.x) * row * 0.9f, 0, row % 2 == 1 ? -Mathf.Sign(corner.z - centre.z) * 0.4f : 0);
            Vector3 spot = corner + along;
            if (Near(spot, taken, 1.4f) || NearDoor(room, spot)) continue;
            Shapes.Jar(parent, spot, 0.75f + (float)random.NextDouble() * 0.4f);
        }

        // Preserve the old east/west keys. A blocked wall can borrow an unused
        // north or south mounting, including rooms with very wide doorways.
        bool cold = !WallTorch.Prelit(level,room);
        bool east = PlaceTorch(room, centre, "east", parent, cold, fill);
        bool west = PlaceTorch(room, centre, "west", parent, cold, fill);
        if (cold && !(east && west))
        {
            bool north = PlaceTorch(room, centre, "north", parent, true, fill);
            if (!north || !(east || west)) PlaceTorch(room, centre, "south", parent, true, fill);
        }
    }

    static void Place(RoomData room, string model, Vector3 position, float yaw, Transform parent)
    {
        GameObject root = Shapes.Root(model, parent, position);
        GameObject shape = Models.Spawn(Display(model,room), root.transform, Vector3.zero, 1f, yaw);
        if (shape == null) { Object.Destroy(root); return; }
        // A simple box collider around the whole object so the player cannot walk through it.
        Bounds bounds = new Bounds(position, Vector3.zero);
        foreach (Renderer part in shape.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(part.bounds);
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = bounds.center - position;
        collider.size = bounds.size;
        // A rotated statue or a fallen column can reach through the doorway
        // even when its pivot is clear. Fit the whole prop (including its
        // collider) without changing the sequence or identity of saved objects.
        float scale = 1f;
        foreach (string side in new[] { "north", "south", "east", "west" })
            foreach (Door door in Layout.DoorsOn(room.id, side))
            {
                Vector3 along = Layout.Along(side);
                float depth = Vector3.Dot(door.face - bounds.center, door.outward);
                if (depth - Mathf.Abs(Vector3.Dot(bounds.extents, door.outward)) > 2.5f) continue;
                float offset = Vector3.Dot(door.face - position, along);
                float reach = Mathf.Abs(Vector3.Dot(bounds.extents, along)) +
                    Mathf.Sign(offset) * Vector3.Dot(bounds.center - position, along);
                if (reach > 0f)
                    scale = Mathf.Min(scale, (Mathf.Abs(offset) - .85f) / reach);
            }
        root.transform.localScale = Vector3.one * Mathf.Clamp(scale, .35f, 1f);
        Breakable.Make(root, false);        // Statues, chests and urns break when struck or shot.
    }

    static readonly float[] TorchSlots = { -.3f, .3f, 0f, -.16f, .16f, -.23f, .23f, -.38f, .38f };

    static bool PlaceTorch(RoomData room, Vector3 centre, string side, Transform parent, bool cold, Light fill)
    {
        Vector3 outward = Layout.Out(side);
        float half = side == "east" || side == "west" ? room.width / 2f : room.depth / 2f;
        float length = side == "east" || side == "west" ? room.depth : room.width;
        var secret = Secrets.Find(WorldBuilder.SecretPlans, room.id, side);
        Physics.SyncTransforms();   // So the walls built a moment ago can be found.
        var rotation = Quaternion.LookRotation(-outward);
        foreach (float share in TorchSlots)
        {
            float along = share * length * (side == "east" ? 1 : -1);
            if (Mathf.Abs(along) > length * .5f - .75f ||
                secret != null && !secret.inCorridor && Mathf.Abs(secret.offset - along) < secret.Width * .5f + .65f) continue;
            bool clear = true;
            foreach (Door door in Layout.DoorsOn(room.id, side))
                if (Mathf.Abs(door.offset - along) < 2.6f) clear = false;     // Half a doorway plus the torch.
            Vector3 spot = centre + outward * (half - 0.05f) + Layout.Along(side) * along + Vector3.up * (cold ? 1.76f : 2.4f);
            if (!clear) continue;
            // Look from inside the room so an angled relief cannot hide the
            // bowl even when the original side wall is directly behind it.
            Vector3 inside = spot - outward * 1.65f;
            if (!Physics.Raycast(inside, outward, out RaycastHit wall, 1.95f, ~0, QueryTriggerInteraction.Ignore) ||
                wall.distance < 1.58f || Vector3.Dot(wall.normal, -outward) < .98f ||
                wall.collider.GetComponentInParent<HiddenWall>()) continue;
            if (Physics.CheckBox(spot - outward * .45f + Vector3.up * .4f, new Vector3(.32f, .69f, .39f),
                rotation, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (cold && Physics.CheckCapsule(spot - outward * 1.58f - Vector3.up * 1.32f,
                spot - outward * 1.58f - Vector3.up * .16f, .32f, ~0, QueryTriggerInteraction.Ignore)) continue;
            GameObject root = Shapes.Root("Wall torch", parent, spot);
            TombDetails.Sconce(root.transform, rotation.eulerAngles.y,
                cold ? WallTorch.Key(room.id, side) : null);
            if (cold) root.GetComponent<WallTorch>().Reflected = fill;
            return true;
        }
        return false;
    }

    // True when a spot is close to one of the room's doorways (keeps jars out of the way).
    static bool NearDoor(RoomData room, Vector3 spot)
    {
        foreach (string side in new[] { "north", "south", "east", "west" })
            foreach (Door door in Layout.DoorsOn(room.id, side))
            {
                Vector3 gap = door.face - spot;
                gap.y = 0;
                if (gap.magnitude < 3.2f) return true;
            }
        return false;
    }

    static bool Near(Vector3 spot, List<Vector3> taken, float distance)
    {
        foreach (Vector3 other in taken)
        {
            Vector3 gap = other - spot;
            gap.y = 0;
            if (gap.magnitude < distance) return true;
        }
        return false;
    }

    static void Shuffle(List<Vector3> list, System.Random random)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
