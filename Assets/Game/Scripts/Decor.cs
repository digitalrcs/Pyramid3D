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
    static readonly string[] Large = { "decor_anubis", "decor_obelisk", "decor_boat", "decor_ruin", "decor_stele" };
    static readonly string[] Small = { "decor_bastet", "decor_canopic", "decor_chest", "decor_offering", "decor_papyrus",
                                       "decor_treasure", "decor_ushabti", "decor_stele" };

    public static void Furnish(LevelData level, RoomData room, int roomIndex, Transform parent, List<Vector3> taken)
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

        int wanted = room.width >= 12f ? 4 : 3;
        int placed = 0;
        foreach (Vector3 spot in spots)
        {
            if (placed >= wanted) break;
            if (Near(spot, taken, 2.2f)) continue;
            bool big = room.width >= 12f && random.NextDouble() < 0.4;
            string[] pool = big ? Large : Small;
            string model = pool[random.Next(pool.Length)];
            Vector3 toCentre = centre - spot;
            toCentre.y = 0;
            float yaw = Quaternion.LookRotation(-toCentre).eulerAngles.y;   // Back to the wall, facing the room.
            Place(model, spot, yaw, parent);
            taken.Add(spot);
            placed++;
        }

        // Two wall torches on the side walls for a little flickering light.
        AddTorch(centre + new Vector3(room.width / 2f - 0.05f, 2.4f, -room.depth * 0.3f), -90f, parent);
        AddTorch(centre + new Vector3(-room.width / 2f + 0.05f, 2.4f, room.depth * 0.3f), 90f, parent);
    }

    static void Place(string model, Vector3 position, float yaw, Transform parent)
    {
        GameObject root = Shapes.Root(model, parent, position);
        GameObject shape = Models.Spawn(model, root.transform, Vector3.zero, 1f, yaw);
        if (shape == null) { Object.Destroy(root); return; }
        // A simple box collider around the whole object so the player cannot walk through it.
        Bounds bounds = new Bounds(position, Vector3.zero);
        foreach (Renderer part in shape.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(part.bounds);
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = bounds.center - position;
        collider.size = bounds.size;
        Breakable.Make(root, false);        // Statues, chests and urns break when struck or shot.
    }

    static void AddTorch(Vector3 position, float yaw, Transform parent)
    {
        GameObject root = Shapes.Root("Wall torch", parent, position);
        GameObject torch = Models.Spawn("decor_torch", root.transform, Vector3.zero, 1.3f, yaw);
        if (torch == null) return;
        // The flame sits inside the bowl; without this the bowl would throw a huge shadow through the fog.
        foreach (Renderer part in torch.GetComponentsInChildren<Renderer>()) part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObject glow = Shapes.Root("Flame light", root.transform, Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0.4f, 0.45f));
        Atmosphere.PointLight(glow, new Color(1f, 0.6f, 0.3f), 8f, 3f, true);
        glow.AddComponent<Flicker>();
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
