using System.Collections.Generic;
using UnityEngine;

// Treat a whole connected passage (including its turns and alcoves) as one
// place. State.room is only the last doorway crossed, never the point of impact.
internal sealed class Natron
{
    sealed class Area
    {
        internal string key;
        internal bool passage, cleared;
        internal readonly Dictionary<Vector2Int, float> floor = new();
    }

    readonly Dictionary<string, Area> places = new();
    readonly Dictionary<Vector2Int, Area> cells = new();
    readonly Transform root;
    readonly string prefix;
    int active;
    internal int Count => active;

    internal Natron(LevelData level, Transform parent)
    {
        root = parent;
        prefix = "natron/" + level.number + "/";
        Area Make(string name, bool passage = false)
        {
            var area = new Area { key = prefix + name, passage = passage };
            places.Add(area.key, area);
            return area;
        }

        foreach (var room in level.rooms)
        {
            var area = Make("room/" + room.id);
            var half = new Vector3(room.width, 0, room.depth) * .5f;
            var centre = WorldBuilder.Center(room);
            Rectangle(area, centre - half, centre + half);
        }
        foreach (var route in Layout.Routes)
        {
            if (route.a == null || route.b == null) continue;
            var area = Make("path/" + route.exit.from + "/" + route.exit.to, true);
            foreach (var pair in route.floor) area.floor[pair.Key] = pair.Value;
            if (route.straight)
            {
                Vector3 side = Vector3.Cross(Vector3.up, route.a.outward) * (WorldBuilder.DoorWidth / 2);
                Rectangle(area, route.straightStart - side, route.straightEnd + side);
            }
            // The opening inside a metre-thick wall belongs to the passage.
            void Doorway(Door door)
            {
                var side = Vector3.Cross(Vector3.up, door.outward) * (WorldBuilder.DoorWidth / 2);
                Rectangle(area, door.face - door.outward * Layout.WallThickness - side, door.face + side);
            }
            Doorway(route.a);
            Doorway(route.b);
        }

        foreach (var secret in WorldBuilder.SecretPlans)
        {
            var name = "side/" + secret.room + "/" + secret.side + "/" + secret.kind + "/" + secret.passageTo;
            var outward = secret.outward;
            var across = Vector3.Cross(Vector3.up, outward);
            void Strip(Area area, float start, float end, float width, float y)
            {
                var centre = secret.origin + Vector3.up * y;
                Rectangle(area, centre + outward * start - across * (width / 2),
                    centre + outward * end + across * (width / 2));
            }
            if (secret.Hidden)
            {
                var chamber = Make(name);
                Strip(chamber, -.5f, .5f, secret.Width, 0);
                Strip(chamber, .5f, .5f + Secrets.Depth, 4, 0);
            }
            else if (secret.kind == "dungeon")
            {
                var stairs = Make(name + "/stairs", true);
                Strip(stairs, -.5f, 2.5f, secret.Width, 0);
                for (int i = 0; i < 10; i++)
                    Strip(stairs, 2.5f + i, 3.5f + i, secret.Width, -.6f * (i + .75f));
                Strip(stairs, 12.5f, 13, secret.Width, -6);
                Strip(Make(name), 13, 27, 14, -6);
            }
            else if (secret.kind == "water")
            {
                Strip(Make(name + "/entry", true), -.5f, 4.5f, secret.Width, 0);
                var basin = Make(name + "/basin");
                Strip(basin, 4.5f, 6.5f, 8, 0);
                Strip(basin, 6.5f, 12.5f, 8, -4);
                Strip(Make(name + "/tunnel", true), 12.5f, 22.5f, 3, -4);
                Strip(Make(name), 22.5f, 30.5f, 8, -4);
            }
        }
        foreach (var place in places.Values)
            foreach (var tile in place.floor.Keys)
                cells[tile] = place;
    }

    static void Rectangle(Area area, Vector3 a, Vector3 b)
    {
        var min = Layout.Cell(Vector3.Min(a, b));
        var max = Layout.Cell(Vector3.Max(a, b));
        for (int z = min.y; z < max.y; z++)
            for (int x = min.x; x < max.x; x++) area.floor[new Vector2Int(x, z)] = a.y;
    }

    internal bool Repels(Vector3 feet) => active != 0 && cells.TryGetValue(Layout.Cell(feet), out var area) && area.cleared;

    // A short-lived blast near a doorway must also respect the boundary.
    internal bool SamePlace(Vector3 impact, Vector3 target) =>
        !cells.TryGetValue(Layout.Cell(impact), out var area) ||
        cells.TryGetValue(Layout.Cell(target), out var other) && area == other;

    internal void Burst(GameController game, Vector3 point)
    {
        if (!cells.TryGetValue(Layout.Cell(point), out var area) || area.cleared) return;
        Apply(game, area, false);
        Coop.Send("FLAG", area.key);
        game.Say(area.passage ? "Green mist seals this passage against scarabs." :
            "Green mist keeps scarabs out of this chamber.", true);
    }

    internal bool Receive(GameController game, string key)
    {
        if (key == null || !places.TryGetValue(key, out var area)) return false;
        if (!area.cleared) Apply(game, area, false);
        return true;
    }

    internal void Restore(GameController game)
    {
        foreach (var area in places.Values)
            if (game.State.fumigated.Contains(area.key) || game.State.flags.Contains(area.key))
                Apply(game, area, true);
    }

    void Apply(GameController game, Area area, bool restored)
    {
        if (area.cleared) return;
        area.cleared = true;
        active++;
        game.State.flags.Add(area.key); // Included in the host's late-join snapshot.
        if (!game.State.fumigated.Contains(area.key)) game.State.fumigated.Add(area.key);
        CisternMist.NatronBank(root, area.floor);
        // Clear the entire nest, even behind pillars beyond the initial cloud.
        // A restored/restarted floor must never pay out for the same nest twice.
        for (int i = Mummy.All.Count - 1; i >= 0; i--)
        {
            var beetle = Mummy.All[i];
            if (!beetle || beetle.kind != EnemyKind.Scarab || beetle.IsDead ||
                !beetle.transform.IsChildOf(root) || !cells.TryGetValue(Layout.Cell(beetle.transform.position), out var here) || here != area) continue;
            if (restored || (Coop.Active && Coop.IsClient)) beetle.gameObject.SetActive(false);
            else beetle.TakeHit(beetle.health + 1000, beetle.transform.position, false, "scarabbomb");
        }
        if (!restored) game.SaveSoon();
    }
}
