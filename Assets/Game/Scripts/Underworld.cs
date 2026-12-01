// Underworld.cs
// Places below and beyond the main rooms, reached through archways in the
// pyramid's outer walls:
//   Dungeons (Levels 2, 4, 6): stairs lead down to a torchlit vault guarded by
//   skeleton warriors, where a suit of magic armour waits on a stand.
//   Flooded grottos (Levels 1, 3, 5): a pool leads into a fully flooded tunnel.
//   Swim through it (watch your breath) to an air-filled grotto where the
//   Crystal of Thoth floats; it reveals the answer to the level's gate riddle.
//
// Each is built in its own frame: local +Z leads away from the room, X runs
// along the wall, Y is up, and the room floor is at Y = 0.

using System.Collections.Generic;
using UnityEngine;

public static class Underworld
{
    public const float ArchWidth = 3f, ArchHeight = 3.6f;
    public const float WaterLevel = -0.4f;          // Height of the water surface in grottos.

    static readonly List<Bounds> water = new List<Bounds>();

    static readonly List<Bounds> areas = new List<Bounds>();
    public static IReadOnlyList<Bounds> Areas => areas;     // For the developer console's full map.

    public static void Clear() { water.Clear(); areas.Clear(); }

    // True inside a dungeon or grotto (places that lie below the pyramid floor).
    public static bool Below(Vector3 point)
    {
        foreach (Bounds area in areas) if (area.Contains(point)) return true;
        return false;
    }

    // Remembers the space a dungeon or grotto fills.
    static void Register(Transform root)
    {
        Renderer[] parts = root.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) return;
        Bounds area = parts[0].bounds;
        foreach (Renderer part in parts) area.Encapsulate(part.bounds);
        areas.Add(area);
    }

    // True when a point is under water.
    public static bool InWater(Vector3 point)
    {
        foreach (Bounds pool in water) if (pool.Contains(point)) return true;
        return false;
    }

    static Transform Frame(RoomData room, SecretPlan plan, Transform parent, float wallThickness, out Vector3 outward)
    {
        outward = plan.side == "north" ? Vector3.forward : plan.side == "south" ? Vector3.back : plan.side == "east" ? Vector3.right : Vector3.left;
        Vector3 along = new Vector3(Mathf.Abs(outward.z), 0, Mathf.Abs(outward.x));
        float inner = plan.side == "north" || plan.side == "south" ? room.depth / 2f : room.width / 2f;
        Vector3 origin = WorldBuilder.Center(room) + outward * (inner + wallThickness / 2f) + along * plan.offset;
        Transform root = Shapes.Root(plan.kind == "dungeon" ? "Dungeon" : "Flooded grotto", parent, origin).transform;
        root.rotation = Quaternion.LookRotation(outward);
        return root;
    }

    // A solid block given by its lower and upper corners in the local frame.
    static GameObject Solid(Transform root, string name, Vector3 min, Vector3 max, Material material)
    {
        GameObject block = Shapes.Part(PrimitiveType.Cube, name, root, (min + max) / 2f, max - min, material, true);
        return block;
    }

    // Walls on both sides and a roof over a straight stretch (x half-width w, from z0 to z1).
    static void Tunnel(Transform root, float w, float z0, float z1, float floor, float roof, Material walls, Material ceiling)
    {
        Solid(root, "Side", new Vector3(-w - 1f, floor - 0.5f, z0), new Vector3(-w, roof, z1), walls);
        Solid(root, "Side", new Vector3(w, floor - 0.5f, z0), new Vector3(w + 1f, roof, z1), walls);
        Solid(root, "Roof", new Vector3(-w - 1f, roof, z0), new Vector3(w + 1f, roof + 0.5f, z1), ceiling);
    }

    // ----- Dungeon -----

    public static void BuildDungeon(LevelData level, RoomData room, SecretPlan plan, Transform parent, float wallThickness)
    {
        Transform root = Frame(room, plan, parent, wallThickness, out Vector3 outward);
        Material stone = Art.Sandstone(new Vector2(2, 2)), dark = Art.DarkStone(), floor = Art.Floor(new Vector2(2, 2));
        Material ceiling = Art.Ceiling(new Vector2(2, 2));
        float half = ArchWidth / 2f, start = wallThickness / 2f;

        // Landing, then twenty steps down six metres.
        Solid(root, "Landing", new Vector3(-half, -0.5f, start), new Vector3(half, 0, start + 2f), floor);
        const int steps = 20;
        const float rise = 0.3f, run = 0.5f;
        float stairStart = start + 2f;
        for (int i = 0; i < steps; i++)
        {
            float stepZ = stairStart + i * run;
            Solid(root, "Step", new Vector3(-half, -6.5f, stepZ), new Vector3(half, -rise * (i + 1), stepZ + run), stone);
        }
        float stairEnd = stairStart + steps * run;
        // Side walls and a roof that steps down with the stairs.
        Solid(root, "Side", new Vector3(-half - 1f, -6.5f, start), new Vector3(-half, ArchHeight, stairEnd + 0.5f), stone);
        Solid(root, "Side", new Vector3(half, -6.5f, start), new Vector3(half + 1f, ArchHeight, stairEnd + 0.5f), stone);
        for (int k = 0; k < 5; k++)
        {
            float z0 = k == 0 ? start : stairStart + k * 2f, z1 = stairStart + (k + 1) * 2f;
            float roof = ArchHeight - 1.2f * k;
            Solid(root, "Roof", new Vector3(-half - 1f, roof, z0), new Vector3(half + 1f, roof + 1.3f, z1), ceiling);
        }
        Solid(root, "Stair foot", new Vector3(-half, -6.5f, stairEnd), new Vector3(half, -6f, stairEnd + 0.5f), floor);

        // The vault: 14 m square, 5 m high, its floor six metres below the room.
        float y = -6f, z = stairEnd + 0.5f, depth = 14f, width = 14f, height = 5f;
        Solid(root, "Vault floor", new Vector3(-width / 2f - 1f, y - 0.5f, z), new Vector3(width / 2f + 1f, y, z + depth + 1f), floor);
        Solid(root, "Vault roof", new Vector3(-width / 2f - 1f, y + height, z), new Vector3(width / 2f + 1f, y + height + 0.5f, z + depth + 1f), ceiling);
        Solid(root, "Vault back", new Vector3(-width / 2f - 1f, y, z + depth), new Vector3(width / 2f + 1f, y + height, z + depth + 1f), Art.Carving("glyphs_painted", new Vector2(3, 1)));
        Solid(root, "Vault left", new Vector3(-width / 2f - 1f, y, z), new Vector3(-width / 2f, y + height, z + depth), Art.Carving("glyphs_wall", new Vector2(3, 1)));
        Solid(root, "Vault right", new Vector3(width / 2f, y, z), new Vector3(width / 2f + 1f, y + height, z + depth), Art.Carving("glyphs_wall", new Vector2(3, 1)));
        Solid(root, "Vault front", new Vector3(-width / 2f - 1f, y, z - 0.5f), new Vector3(-half, y + height, z + 0.01f), stone);
        Solid(root, "Vault front", new Vector3(half, y, z - 0.5f), new Vector3(width / 2f + 1f, y + height, z + 0.01f), stone);
        Solid(root, "Vault lintel", new Vector3(-half, y + ArchHeight, z - 0.5f), new Vector3(half, y + height, z + 0.01f), stone);

        Vector3 centre = new Vector3(0, y, z + depth / 2f);
        foreach (Vector3 corner in new[] { new Vector3(-4, 0, -4), new Vector3(4, 0, -4), new Vector3(-4, 0, 4), new Vector3(4, 0, 4) })
            Shapes.Pillar(root, centre + corner, height);
        foreach (Vector3 spot in new[] { new Vector3(-6.4f, 3f, 0), new Vector3(6.4f, 3f, 0), new Vector3(0, 3.2f, -4) })
        {
            GameObject torch = Shapes.Root("Dungeon torch", root, centre + spot);
            Atmosphere.PointLight(torch, new Color(1f, 0.55f, 0.25f), 9f, 3.5f, true);
            torch.AddComponent<Flicker>();
            Shapes.Part(PrimitiveType.Sphere, "Flame", torch.transform, Vector3.zero, Vector3.one * 0.18f, Art.Glow(new Color(1f, 0.5f, 0.15f), 5f));
        }
        Shapes.Jar(root, centre + new Vector3(-5.5f, 0, 5.5f), 1f);
        Shapes.Jar(root, centre + new Vector3(5.5f, 0, 5.5f), 0.9f);
        Shapes.Sarcophagus(root, centre + new Vector3(-5.2f, 0, -2f), 0f);

        // The armour on its stand by the far wall, with a soft blue glow.
        Vector3 standLocal = centre + new Vector3(0, 0, 5.2f);
        GameObject armour = WorldBuilder.PlaceItemAt("magic armor", root.TransformPoint(standLocal), parent);
        armour.transform.rotation = Quaternion.LookRotation(-outward);
        GameObject glow = Shapes.Root("Armour glow", root, standLocal + Vector3.up * 2f);
        Atmosphere.PointLight(glow, new Color(0.4f, 0.8f, 1f), 6f, 3f, false);
        WorldBuilder.PlaceItemAt("healing potion", root.TransformPoint(centre + new Vector3(5f, 0, -5f)), parent);

        // Skeleton guards (never Mummies down here).
        foreach (Vector3 guard in new[] { new Vector3(-2.5f, 0, 1f), new Vector3(2.5f, 0, 1f), new Vector3(0, 0, 3.5f) })
            Mummy.Spawn(root.TransformPoint(centre + guard), parent, "dungeon", level.mummyStrength, EnemyKind.Skeleton);

        Register(root);
        AddNotice(root, centre + Vector3.up * 2.5f, new Vector3(width, height, depth), "THE DUNGEON BENEATH " + room.name.ToUpperInvariant(), "Bones stir in the torchlight.");
    }

    // ----- Flooded grotto -----

    public static void BuildGrotto(LevelData level, RoomData room, SecretPlan plan, Transform parent, float wallThickness)
    {
        Transform root = Frame(room, plan, parent, wallThickness, out Vector3 outward);
        Material stone = Art.Sandstone(new Vector2(2, 2)), dark = Art.DarkStone(), floor = Art.Floor(new Vector2(2, 2));
        Material ceiling = Art.Ceiling(new Vector2(2, 2)), wet = Art.Water();
        float half = ArchWidth / 2f, start = wallThickness / 2f;

        // A short passage to the pool hall.
        Solid(root, "Passage floor", new Vector3(-half, -0.5f, start), new Vector3(half, 0, start + 4f), floor);
        Tunnel(root, half, start, start + 4f, 0f, ArchHeight, stone, ceiling);

        // Pool hall: a walkway along the near side, then the pool, 4 m deep.
        float hall0 = start + 4f, hall1 = hall0 + 8f, w = 4f;
        Solid(root, "Walkway", new Vector3(-w, -4.5f, hall0), new Vector3(w, 0, hall0 + 2f), floor);
        Solid(root, "Pool floor", new Vector3(-w, -4.5f, hall0 + 2f), new Vector3(w, -4f, hall1), dark);
        Solid(root, "Hall left", new Vector3(-w - 1f, -4.5f, hall0), new Vector3(-w, 5f, hall1), Art.Carving("glyphs_wall", new Vector2(2, 1)));
        Solid(root, "Hall right", new Vector3(w, -4.5f, hall0), new Vector3(w + 1f, 5f, hall1), Art.Carving("glyphs_wall", new Vector2(2, 1)));
        Solid(root, "Hall near", new Vector3(-w - 1f, 0f, hall0 - 0.5f), new Vector3(-half, 5f, hall0), stone);
        Solid(root, "Hall near", new Vector3(half, 0f, hall0 - 0.5f), new Vector3(w + 1f, 5f, hall0), stone);
        Solid(root, "Hall near top", new Vector3(-half, ArchHeight, hall0 - 0.5f), new Vector3(half, 5f, hall0), stone);
        Solid(root, "Hall roof", new Vector3(-w - 1f, 5f, hall0 - 0.5f), new Vector3(w + 1f, 5.5f, hall1 + 1f), ceiling);
        // Far wall of the hall, open below the water where the tunnel leaves.
        Solid(root, "Hall far", new Vector3(-w - 1f, -1.2f, hall1), new Vector3(w + 1f, 5f, hall1 + 1f), Art.Carving("glyphs_painted", new Vector2(2, 1)));
        Solid(root, "Hall far", new Vector3(-w - 1f, -4.5f, hall1), new Vector3(-1.5f, -1.2f, hall1 + 1f), dark);
        Solid(root, "Hall far", new Vector3(1.5f, -4.5f, hall1), new Vector3(w + 1f, -1.2f, hall1 + 1f), dark);

        // The flooded tunnel: 10 m long, its roof below the water line.
        float t0 = hall1, t1 = t0 + 10f;
        Solid(root, "Tunnel floor", new Vector3(-1.5f, -4.5f, t0), new Vector3(1.5f, -4f, t1), dark);
        Tunnel(root, 1.5f, t0 + 1f, t1, -4f, -1.2f, dark, dark);

        // The grotto: air above the water, the crystal floating over the pool.
        float g0 = t1, g1 = g0 + 8f;
        Solid(root, "Grotto floor", new Vector3(-w, -4.5f, g0), new Vector3(w, -4f, g1), dark);
        Solid(root, "Grotto left", new Vector3(-w - 1f, -4.5f, g0), new Vector3(-w, 3.5f, g1), Art.Carving("glyphs_painted", new Vector2(2, 1)));
        Solid(root, "Grotto right", new Vector3(w, -4.5f, g0), new Vector3(w + 1f, 3.5f, g1), Art.Carving("glyphs_painted", new Vector2(2, 1)));
        Solid(root, "Grotto back", new Vector3(-w - 1f, -4.5f, g1), new Vector3(w + 1f, 3.5f, g1 + 1f), Art.Carving("glyphs_painted", new Vector2(2, 1)));
        Solid(root, "Grotto near", new Vector3(-w - 1f, -1.2f, g0 - 0.01f), new Vector3(w + 1f, 3.5f, g0 + 0.5f), dark);
        Solid(root, "Grotto near", new Vector3(-w - 1f, -4.5f, g0 - 0.01f), new Vector3(-1.5f, -1.2f, g0 + 0.5f), dark);
        Solid(root, "Grotto near", new Vector3(1.5f, -4.5f, g0 - 0.01f), new Vector3(w + 1f, -1.2f, g0 + 0.5f), dark);
        Solid(root, "Grotto roof", new Vector3(-w - 1f, 3.5f, g0), new Vector3(w + 1f, 4f, g1 + 1f), ceiling);
        Solid(root, "Rock", new Vector3(-0.6f, -4f, g0 + 3.4f), new Vector3(0.6f, -0.9f, g0 + 4.6f), dark);

        // Water surfaces you see from above (no collision, so you can dive through).
        GameObject poolTop = Shapes.Part(PrimitiveType.Cube, "Pool water", root, new Vector3(0, WaterLevel, (hall0 + 2f + hall1) / 2f), new Vector3(2 * w, 0.02f, hall1 - hall0 - 2f), wet);
        GameObject grottoTop = Shapes.Part(PrimitiveType.Cube, "Grotto water", root, new Vector3(0, WaterLevel, (g0 + g1) / 2f), new Vector3(2 * w, 0.02f, g1 - g0), wet);

        // Where the water is, for swimming and breath.
        AddWater(root, new Vector3(-w, -4f, hall0 + 2f), new Vector3(w, WaterLevel, hall1));
        AddWater(root, new Vector3(-1.5f, -4f, t0 - 0.1f), new Vector3(1.5f, WaterLevel, t1 + 0.1f));
        AddWater(root, new Vector3(-w, -4f, g0), new Vector3(w, WaterLevel, g1));

        // The Crystal of Thoth above the rock, glowing.
        Vector3 crystalLocal = new Vector3(0, 0.1f, g0 + 4f);
        GameObject crystal = WorldBuilder.PlaceItemAt("crystal of thoth", root.TransformPoint(crystalLocal + Vector3.down * 0.5f), parent);
        GameObject glow = Shapes.Root("Crystal glow", root, crystalLocal + Vector3.up * 1f);
        Atmosphere.PointLight(glow, new Color(0.35f, 0.95f, 1f), 10f, 5f, false);
        GameObject hallGlow = Shapes.Root("Pool glow", root, new Vector3(0, 3f, hall0 + 4f));
        Atmosphere.PointLight(hallGlow, new Color(0.4f, 0.75f, 0.9f), 9f, 2f, false);

        Register(root);
        AddNotice(root, new Vector3(0, 1f, hall0 + 4f), new Vector3(2 * w, 6f, 8f), "THE FLOODED GROTTO", "Still water fills the hall. Something glimmers far below the surface. (Swim: W to swim where you look, Space up, C down.)");
    }

    static void AddWater(Transform root, Vector3 min, Vector3 max)
    {
        Bounds bounds = new Bounds(root.TransformPoint((min + max) / 2f), Vector3.zero);
        for (int i = 0; i < 8; i++)
            bounds.Encapsulate(root.TransformPoint(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z)));
        water.Add(bounds);
    }

    // An invisible area that announces the place the first time the player walks in.
    static void AddNotice(Transform root, Vector3 centre, Vector3 size, string title, string text)
    {
        GameObject zone = Shapes.Root("Notice", root, centre);
        zone.layer = 2;
        BoxCollider trigger = zone.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = size;
        PlaceNotice notice = zone.AddComponent<PlaceNotice>();
        notice.title = title;
        notice.text = text;
    }
}

public class PlaceNotice : MonoBehaviour
{
    public string title, text;
    bool shown;

    void OnTriggerEnter(Collider other)
    {
        if (shown || other.GetComponent<PlayerController>() == null) return;
        shown = true;
        GameController.Instance.Say(title, true);
        GameController.Instance.Say(text);
    }
}
