// Layout.cs
// Plans how a level's rooms are joined, before anything is built.
//
// Rooms can stand anywhere (on diagonals, at different heights), and a wall
// can have several doorways. Each passage is routed through solid rock on a
// grid of 1 m squares, from one doorway to the other, keeping clear of rooms
// and of other passages. Where two rooms are at different heights, the
// passage becomes a stairway.
//
// Sealed passages and trapped passages need a straight stretch (for the door,
// the shaft or the trap). That stretch leaves the first room's doorway; if the
// second room's doorway is directly opposite, the whole passage is straight,
// otherwise a routed passage carries on from the end of the straight stretch.
//
// The planner also remembers which squares are taken, so hidden chambers,
// dungeons and grottos can be placed where they do not cut into anything.

using System.Collections.Generic;
using UnityEngine;

public class Door
{
    public string room, side;
    public float offset;           // Metres along the wall from its centre (always on a half metre).
    public Vector3 face;           // Centre of the doorway on the outer face of the wall, at floor height.
    public Vector3 outward;        // Out of the room.
}

public class Route
{
    public bool DeepStair => exit.to == "x-store" && b.face.y < -4f && a.face.y > b.face.y + 6;
    public ExitData exit;
    public Door a, b;
    public bool straight;                          // A special straight stretch exists.
    public bool straightOnly;                      // The straight stretch reaches the second room.
    public Vector3 straightStart, straightEnd;     // Ends of the straight stretch, at floor height.
    public Door routeStart;                        // Where the routed part begins (doorway or end of the straight stretch).
    public readonly List<Vector2Int> line = new List<Vector2Int>();       // Centre line of the routed part.
    public readonly Dictionary<Vector2Int, float> floor = new Dictionary<Vector2Int, float>();   // Floor squares and their heights.
    public readonly HashSet<Vector2Int> open = new HashSet<Vector2Int>();  // Rock squares left open (doorways).
    public readonly Dictionary<Vector2Int, float> gaps = new Dictionary<Vector2Int, float>();    // Rock squares cut for a hidden chamber: wall only above this height.
    public Vector3 alcove;                         // Floor spot at the end of a side alcove (or zero).
}

public static class Layout
{
    public const float WallThickness = 1f;
    public const int Clearance = 2;      // Squares kept free either side of a passage's centre line.
    const int StubLength = 4;            // Straight squares out of every doorway.
    const float StraightLength = 12f;    // Length of a special straight stretch.
    const int MaxRiserCm = 34;           // Leave clearance below the explorer's 40 cm step limit.

    sealed class Floor
    {
        public readonly List<Route> routes = new();
        public readonly List<SecretPlan> secrets = new();
        public readonly Dictionary<string, List<Door>> doors = new();
        public readonly Dictionary<Door, ExitData> exits = new();
        public readonly HashSet<Vector2Int> occupied = new();
        public float lowest;
    }
    static Floor active = new();
    public static List<Route> Routes => active.routes;
    public static List<SecretPlan> CorridorSecrets => active.secrets;
    static Dictionary<string, List<Door>> doorsBySide => active.doors;
    static HashSet<Vector2Int> taken => active.occupied;
    public static float LowestFloor { get => active.lowest; private set => active.lowest = value; }

    // Synchronous, on the main thread. The chart borrows the route planner only.
    // Keep the live floor's exact references, including its stair and doorway data.
    internal static List<Route> Preview(LevelData level, int layoutSeed)
    {
        Floor live = active;
        active = new Floor();
        try
        {
            Plan(level, FloorSeed(level, layoutSeed));
            return Routes;
        }
        finally { active = live; }
    }
    internal static int FloorSeed(LevelData level, int seed) => seed + level.number * 7919;

    // ----- Queries used by the builders -----

    public static List<Door> DoorsOn(string room, string side) =>
        doorsBySide.TryGetValue(room + ":" + side, out List<Door> list) ? list : new List<Door>();

    public static Route RouteFor(ExitData exit)
    {
        foreach (Route route in Routes) if (route.exit == exit) return route;
        return null;
    }

    public static Vector2Int Cell(Vector3 point) => new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));
    public static Vector3 CellCentre(Vector2Int cell, float height) => new Vector3(cell.x + 0.5f, height, cell.y + 0.5f);

    // True when no square in the rectangle between two corners (inclusive) is taken.
    public static bool Free(Vector3 cornerA, Vector3 cornerB)
    {
        Vector2Int a = Cell(Vector3.Min(cornerA, cornerB)), b = Cell(Vector3.Max(cornerA, cornerB) - new Vector3(0.001f, 0, 0.001f));
        for (int x = a.x; x <= b.x; x++)
            for (int z = a.y; z <= b.y; z++)
                if (taken.Contains(new Vector2Int(x, z))) return false;
        return true;
    }

    public static void Reserve(Vector3 cornerA, Vector3 cornerB)
    {
        Vector2Int a = Cell(Vector3.Min(cornerA, cornerB)), b = Cell(Vector3.Max(cornerA, cornerB) - new Vector3(0.001f, 0, 0.001f));
        for (int x = a.x; x <= b.x; x++)
            for (int z = a.y; z <= b.y; z++)
                taken.Add(new Vector2Int(x, z));
    }

    public static Vector3 Out(string side) => side == "north" ? Vector3.forward : side == "south" ? Vector3.back : side == "east" ? Vector3.right : Vector3.left;
    public static Vector3 Along(string side) => side == "north" || side == "south" ? Vector3.right : Vector3.forward;
    public static string Opposite(string side) => side == "north" ? "south" : side == "south" ? "north" : side == "east" ? "west" : "east";
    static float Inner(RoomData room, string side) => side == "north" || side == "south" ? room.depth / 2f : room.width / 2f;
    static float WallLength(RoomData room, string side) => side == "north" || side == "south" ? room.width : room.depth;

    // ----- Planning -----

    public static void Plan(LevelData level, int seed)
    {
        Routes.Clear();
        CorridorSecrets.Clear();
        doorsBySide.Clear();
        doorExit.Clear();
        taken.Clear();
        LowestFloor = 0f;

        // Rooms and a one-square margin around their walls are taken.
        foreach (RoomData room in level.rooms)
        {
            Vector3 c = WorldBuilder.Center(room);
            LowestFloor = Mathf.Min(LowestFloor, room.floor);
            Vector3 half = new Vector3(room.width / 2f + WallThickness + 1f, 0, room.depth / 2f + WallThickness + 1f);
            Reserve(c - half, c + half);
        }

        // The stair hall to the portal, behind each gate.
        foreach (RoomData room in level.rooms)
        {
            string side = Portal.SideFor(level, room.id);
            if (side == null || LevelLoader.Load(level.number + 1) == null) continue;
            Vector3 outward = Out(side), along = Along(side);
            Vector3 face = WorldBuilder.Center(room) + outward * (Inner(room, side) + WallThickness);
            Reserve(face - along * 5f, face + outward * Portal.Reach + along * 5f);
        }

        PlaceDoors(level);

        // Special straight stretches first, so routed passages keep clear of them.
        foreach (ExitData exit in level.exits)
        {
            Route route = new Route { exit = exit };
            route.a = FindDoor(exit.from, exit.direction, exit);
            route.b = FindDoor(exit.to, ToSide(exit), exit);
            Routes.Add(route);
            if (!NeedsStraight(level, exit)) { route.routeStart = route.a; continue; }

            route.straight = true;
            route.straightStart = route.a.face;
            Vector3 across = new Vector3(Mathf.Abs(route.a.outward.z), 0, Mathf.Abs(route.a.outward.x));
            bool facing = ToSide(exit) == Opposite(exit.direction)
                          && Mathf.Abs(Vector3.Dot(route.b.face - route.a.face, across)) < 0.01f
                          && Mathf.Abs(route.b.face.y - route.a.face.y) < 0.01f;
            float gap = Vector3.Dot(route.b.face - route.a.face, route.a.outward);
            if (facing && gap > 2f)
            {
                route.straightOnly = true;
                route.straightEnd = route.b.face;
            }
            else
            {
                route.straightEnd = route.a.face + route.a.outward * StraightLength;
                route.routeStart = new Door { room = "", side = exit.direction, face = route.straightEnd, outward = route.a.outward };
            }
            Vector3 width = across * (Clearance + 0.5f);
            Reserve(route.straightStart - width, route.straightEnd + width);
        }

        System.Random random = new System.Random(seed);
        foreach (Route route in Routes)
            if (!route.straightOnly) RoutePassage(route, random);
        foreach (Route route in Routes)
            if (!route.straightOnly) AddAlcove(route);
        // Version 2.14.2: never in a passage that touches the starting room, so the hidden
        // chamber lies farther from camp.
        foreach (Route route in Routes)
            if (!route.straightOnly && CorridorSecrets.Count < 1 && !TouchesStart(level, route)) FindCorridorSecret(route);
    }

    // True when a passage leads into or out of the level's first room.
    static bool TouchesStart(LevelData level, Route route) =>
        route.exit != null && (route.exit.from == level.rooms[0].id || route.exit.to == level.rooms[0].id);

    static string ToSide(ExitData exit) => string.IsNullOrEmpty(exit.toSide) ? Opposite(exit.direction) : exit.toSide;

    static bool NeedsStraight(LevelData level, ExitData exit)
    {
        if (!string.IsNullOrEmpty(exit.requiresFlag)) return true;
        foreach (TrapData trap in level.traps)
            if (!string.IsNullOrEmpty(trap.from) && ((trap.from == exit.from && trap.to == exit.to) || (trap.from == exit.to && trap.to == exit.from))) return true;
        return false;
    }

    // Gives each wall its doorways, spread along the wall in the order of where they lead.
    static void PlaceDoors(LevelData level)
    {
        Dictionary<string, List<(ExitData exit, Vector3 toward)>> wanted = new Dictionary<string, List<(ExitData, Vector3)>>();
        void Want(string room, string side, ExitData exit, string other)
        {
            string key = room + ":" + side;
            if (!wanted.TryGetValue(key, out var list)) { list = new List<(ExitData, Vector3)>(); wanted[key] = list; }
            list.Add((exit, WorldBuilder.Center(LevelLoader.FindRoom(level, other))));
        }
        foreach (ExitData exit in level.exits)
        {
            Want(exit.from, exit.direction, exit, exit.to);
            Want(exit.to, ToSide(exit), exit, exit.from);
        }
        foreach (var pair in wanted)
        {
            string[] parts = pair.Key.Split(':');
            RoomData room = LevelLoader.FindRoom(level, parts[0]);
            string side = parts[1];
            Vector3 along = Along(side), outward = Out(side);
            var list = pair.Value;
            list.Sort((p, q) => Vector3.Dot(p.toward, along).CompareTo(Vector3.Dot(q.toward, along)));
            float length = WallLength(room, side);
            bool centreTaken = HotspotFacing(level, room.id, side);
            List<Door> doors = new List<Door>();
            for (int i = 0; i < list.Count; i++)
            {
                float offset = list.Count == 1 ? (centreTaken ? length / 4f : 0f) : -length / 2f + length * (i + 1) / (list.Count + 1);
                offset = Mathf.Floor(offset) + 0.5f;     // Doorways sit on the half metre so passages line up with the grid.
                Vector3 face = WorldBuilder.Center(room) + outward * (Inner(room, side) + WallThickness) + along * offset;
                doors.Add(new Door { room = room.id, side = side, offset = offset, face = face, outward = outward });
                doorExit[doors[i]] = list[i].exit;
            }
            doorsBySide[pair.Key] = doors;
        }
    }

    static Dictionary<Door, ExitData> doorExit => active.exits;

    static Door FindDoor(string room, string side, ExitData exit)
    {
        foreach (Door door in DoorsOn(room, side))
            if (doorExit.TryGetValue(door, out ExitData owner) && owner == exit) return door;
        return null;
    }

    // A puzzle prop standing against the middle of this wall would block a central doorway.
    static bool HotspotFacing(LevelData level, string room, string side)
    {
        string slot = side.Substring(0, 1);
        foreach (HotspotData hotspot in level.hotspots)
            if (hotspot.room == room && hotspot.slot == slot) return true;
        return false;
    }

    // ----- Routing -----

    static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    static Vector2Int Dir(Vector3 v) => new Vector2Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.z));

    // The stub of squares straight out of a doorway, centre line only (from the wall outward).
    static List<Vector2Int> Stub(Door door)
    {
        List<Vector2Int> cells = new List<Vector2Int>();
        for (int i = 0; i < StubLength; i++)
            cells.Add(Cell(door.face + door.outward * (i + 0.5f)));
        return cells;
    }

    static bool Clear(Vector2Int cell, HashSet<Vector2Int> allowed)
    {
        for (int dx = -Clearance; dx <= Clearance; dx++)
            for (int dz = -Clearance; dz <= Clearance; dz++)
            {
                Vector2Int c = new Vector2Int(cell.x + dx, cell.y + dz);
                if (taken.Contains(c) && !allowed.Contains(c)) return false;
            }
        return true;
    }

    static void RoutePassage(Route route, System.Random random)
    {
        Door a = route.routeStart, b = route.b;
        List<Vector2Int> stubA = Stub(a), stubB = Stub(b);
        Vector2Int start = stubA[stubA.Count - 1], goal = stubB[stubB.Count - 1];

        // Squares the stubs themselves may touch (the doorway margins).
        HashSet<Vector2Int> allowed = new HashSet<Vector2Int>();
        foreach (Vector2Int c in stubA) for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++) allowed.Add(c + new Vector2Int(dx, dz));
        foreach (Vector2Int c in stubB) for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++) allowed.Add(c + new Vector2Int(dx, dz));

        List<Vector2Int> path = Search(start, goal, Dir(a.outward), allowed, random);
        if (path == null)
        {
            Debug.LogWarning("[Layout] No clear route for " + route.exit.from + " to " + route.exit.to + "; using a direct passage.");
            path = Direct(start, goal);
        }

        route.line.AddRange(stubA);
        for (int i = 1; i < path.Count; i++) route.line.Add(path[i]);
        for (int i = stubB.Count - 2; i >= 0; i--) route.line.Add(stubB[i]);

        // The 3x3 floor squares overlap at bends, so one physical step can
        // span several height increments. Keep the original landings unless
        // the resulting stairs need more run, as in the final gallery.
        if (route.DeepStair) LayDeepStair(route);
        else LayFloor(route, StubLength - 1, route.line.Count - StubLength);
        if (a.face.y != b.face.y && SteepStep(route, out _))
        {
            route.floor.Clear();
            // The final cell is already painted by the penultimate square.
            LayFloor(route, 1, route.line.Count - 2);
            if (SteepStep(route, out int cm))
                Debug.LogWarning("[Layout] " + cm + " cm step between " + route.exit.from + " and " + route.exit.to);
        }

        // The doorways: the squares inside each wall stay open (the room's floor and
        // doorway are there), so they are neither passage floor nor passage wall.
        foreach (Door door in new[] { a, b })
        {
            Vector2Int inside = Cell(door.face - door.outward * 0.5f);
            Vector2Int across = Dir(new Vector3(Mathf.Abs(door.outward.z), 0, Mathf.Abs(door.outward.x)));
            for (int k = -2; k <= 2; k++)
            {
                route.open.Add(inside + across * k);
                route.floor.Remove(inside + across * k);
            }
        }

        foreach (var pair in route.floor)
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    taken.Add(pair.Key + new Vector2Int(dx, dz));
    }

    // A bend can otherwise place three overlapping advances in a single
    // riser. Map each full tread to one westward column. Leave the door stubs
    // and the full width of every north/south landing at one elevation.
    static void LayDeepStair(Route route)
    {
        int near = route.line[0].x - 2, far = route.line[^1].x + 2;
        var flats = new HashSet<int>();
        for (int i=1; i<route.line.Count; ++i)
            if (route.line[i-1].y != route.line[i].y)
                for (int x=-2; x<=2; ++x) flats.Add(route.line[i].x+x);
        int run = 0;
        for (int x=near; x>far; --x) if (!flats.Contains(x)) run++;
        if (run < 28) { flats.Clear(); run = near-far; }
        var steps = new float[near-far+1];
        int tread = 0;
        for (int x=near; x>far; --x)
        {
            if (!flats.Contains(x)) tread++;
            steps[near-x+1] = Mathf.Round(Mathf.Lerp(route.a.face.y, route.b.face.y, (float)tread/run)*100f)/100f;
        }
        foreach (var cell in route.line)
            for (int x=-1; x<=1; x++)
                for (int z=-1; z<=1; z++)
                {
                    var c = cell + new Vector2Int(x,z);
                    route.floor[c] = steps[Mathf.Clamp(near-c.x,0,steps.Length-1)];
                }
    }

    static void LayFloor(Route route, int first, int last)
    {
        float hA = route.routeStart.face.y, hB = route.b.face.y;
        int steps = Mathf.Max(1, last - first);
        for (int i = 0; i < route.line.Count; i++)
        {
            float t = Mathf.Clamp01((i - first) / (float)steps);
            float h = Mathf.Abs(hB - hA) < 0.01f ? hA : hA + (hB - hA) * t;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    Vector2Int c = route.line[i] + new Vector2Int(dx, dz);
                    if (!route.floor.ContainsKey(c)) route.floor[c] = h;
                }
        }
    }

    // Passages.Build rounds floor boxes to centimetres. Check both walking
    // directions, including the thresholds, before lifting the test capsule.
    static bool SteepStep(Route route, out int cm)
    {
        int previous = Mathf.RoundToInt(route.a.face.y * 100f);
        foreach (Vector2Int cell in route.line)
        {
            if (!route.floor.TryGetValue(cell, out float height)) continue;
            int current = Mathf.RoundToInt(height * 100f);
            cm = Mathf.Abs(current - previous);
            if (cm > MaxRiserCm) return true;
            previous = current;
        }
        cm = Mathf.Abs(Mathf.RoundToInt(route.b.face.y * 100f) - previous);
        return cm > MaxRiserCm;
    }

    // Test aid: walks a capsule the size of the explorer through every open passage,
    // from inside one room to inside the other, and lists anything that blocks it.
    public static List<string> CheckWalkable()
    {
        List<string> problems = new List<string>();
        foreach (Route route in Routes)
        {
            if (SteepStep(route, out int cm))
                problems.Add(route.exit.from + " to " + route.exit.to + ": step too high (" + cm + " cm)");
            List<Vector3> points = new List<Vector3>();
            bool sealedStretch = route.straight && !string.IsNullOrEmpty(route.exit.requiresFlag);
            if (!route.straight || !sealedStretch) points.Add(route.a.face - route.a.outward * 2.5f);
            if (route.straight && !sealedStretch) points.Add(route.straightEnd - route.a.outward * 0.5f);
            if (route.straight && sealedStretch) points.Add(route.straightEnd - route.a.outward * 1f);
            if (!route.straightOnly)
                foreach (Vector2Int cell in route.line) points.Add(CellCentre(cell, route.floor.TryGetValue(cell, out float h) ? h : route.a.face.y));
            points.Add(route.b.face - route.b.outward * 2.5f);
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vector3 from = points[i], to = points[i + 1];
                Vector3 step = to - from;
                step.y = 0;
                if (step.magnitude < 0.01f) continue;
                float rise = Mathf.Max(0f, to.y - from.y);
                Vector3 bottom = from + Vector3.up * (0.5f + rise), top = from + Vector3.up * 1.6f;
                if (Physics.CapsuleCast(bottom, top, 0.3f, step.normalized, out RaycastHit hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<Mummy>() == null)
                {
                    problems.Add(route.exit.from + " to " + route.exit.to + ": blocked by '" + hit.collider.name + "' near " + hit.point.ToString("F1"));
                    break;
                }
            }
        }
        return problems;
    }

    // A* search for a passage centre line with room either side, preferring few turns.
    static List<Vector2Int> Search(Vector2Int start, Vector2Int goal, Vector2Int firstDir, HashSet<Vector2Int> allowed, System.Random random)
    {
        int Heuristic(Vector2Int c) => Mathf.Abs(c.x - goal.x) + Mathf.Abs(c.y - goal.y);
        var open = new SortedSet<(int f, int id)>();
        var nodes = new Dictionary<int, (Vector2Int cell, int dir)>();
        var best = new Dictionary<(Vector2Int, int), int>();
        var came = new Dictionary<(Vector2Int, int), (Vector2Int, int)>();
        int counter = 0;
        int startDir = System.Array.IndexOf(Steps, firstDir);
        nodes[counter] = (start, startDir);
        open.Add((Heuristic(start), counter++));
        best[(start, startDir)] = 0;
        Dictionary<Vector2Int, int> noise = new Dictionary<Vector2Int, int>();
        int expanded = 0;
        while (open.Count > 0 && expanded < 60000)
        {
            var top = open.Min;
            open.Remove(top);
            var current = nodes[top.id];
            expanded++;
            if (current.cell == goal)
            {
                List<Vector2Int> path = new List<Vector2Int>();
                var key = (current.cell, current.dir);
                path.Add(key.Item1);
                while (came.ContainsKey(key)) { key = came[key]; path.Add(key.Item1); }
                path.Reverse();
                return path;
            }
            int g = best[(current.cell, current.dir)];
            for (int d = 0; d < 4; d++)
            {
                if (current.dir >= 0 && d == (current.dir + 2) % 4) continue;
                Vector2Int next = current.cell + Steps[d];
                if (next != goal && !Clear(next, allowed)) continue;
                if (!noise.TryGetValue(next, out int extra)) { extra = random.Next(3); noise[next] = extra; }
                int cost = g + 1 + extra + (current.dir >= 0 && d != current.dir ? 6 : 0);
                if (best.TryGetValue((next, d), out int known) && known <= cost) continue;
                best[(next, d)] = cost;
                came[(next, d)] = (current.cell, current.dir);
                nodes[counter] = (next, d);
                open.Add((cost + Heuristic(next) * 2, counter++));
            }
        }
        return null;
    }

    // An L-shaped centre line (used only when no clear route exists).
    static List<Vector2Int> Direct(Vector2Int start, Vector2Int goal)
    {
        List<Vector2Int> path = new List<Vector2Int> { start };
        Vector2Int c = start;
        while (c.x != goal.x) { c.x += System.Math.Sign(goal.x - c.x); path.Add(c); }
        while (c.y != goal.y) { c.y += System.Math.Sign(goal.y - c.y); path.Add(c); }
        return path;
    }

    // A short dead-end nook off the middle of a passage, where there is room.
    static void AddAlcove(Route route)
    {
        int n = route.line.Count;
        if (n < 12) return;
        for (int offset = 0; offset < n / 3; offset++)
        {
            int i = n / 2 + (offset % 2 == 0 ? offset / 2 : -(offset / 2 + 1));
            if (i <= 0 || i >= n - 1) continue;
            Vector2Int along = route.line[i + 1] - route.line[i - 1];
            if (along.x != 0 && along.y != 0) continue;          // A corner.
            Vector2Int side = new Vector2Int(along.y, -along.x);
            side = new Vector2Int(System.Math.Sign(side.x), System.Math.Sign(side.y));
            foreach (int sign in new[] { 1, -1 })
            {
                Vector2Int dir = side * sign;
                bool free = true;
                for (int depth = 2; depth <= 6 && free; depth++)
                    for (int k = -2; k <= 2 && free; k++)
                    {
                        Vector2Int c = route.line[i] + dir * depth + new Vector2Int(dir.y, dir.x) * k;
                        if (taken.Contains(c) && !route.floor.ContainsKey(c)) free = false;
                    }
                if (!free) continue;
                float h = route.floor[route.line[i]];
                for (int depth = 2; depth <= 4; depth++)
                    for (int k = -1; k <= 1; k++)
                        route.floor[route.line[i] + dir * depth + new Vector2Int(dir.y, dir.x) * k] = h;
                for (int depth = 1; depth <= 5; depth++)
                    for (int k = -2; k <= 2; k++)
                        taken.Add(route.line[i] + dir * depth + new Vector2Int(dir.y, dir.x) * k);
                route.alcove = CellCentre(route.line[i] + dir * 4, h);
                return;
            }
        }
    }

    // A hidden coin chamber behind a passage wall, on a straight, level stretch with rock behind it.
    static void FindCorridorSecret(Route route)
    {
        int n = route.line.Count;
        for (int i = StubLength + 3; i < n - StubLength - 3; i++)
        {
            Vector2Int before = route.line[i - 2], after = route.line[i + 2];
            Vector2Int along = route.line[i + 1] - route.line[i];
            if ((after - before) != along * 4) continue;                       // Not straight here.
            float h = route.floor[route.line[i]];
            if (Mathf.Abs(route.floor[before] - h) > 0.01f || Mathf.Abs(route.floor[after] - h) > 0.01f) continue;
            Vector2Int side = new Vector2Int(along.y, -along.x);
            foreach (int sign in new[] { 1, -1 })
            {
                Vector2Int dir = side * sign;
                // The chamber: 7 squares deep and 7 wide beyond the wall, all solid rock.
                bool free = true;
                for (int depth = 3; depth <= 9 && free; depth++)
                    for (int k = -3; k <= 3 && free; k++)
                        if (taken.Contains(route.line[i] + dir * depth + along * k)) free = false;
                for (int k = -1; k <= 2 && free; k++)
                    if (route.floor.ContainsKey(route.line[i] + dir * 2 + along * k)) free = false;   // Wall squares must be rock.
                if (!free) continue;

                // The doorway gap: the two rock squares at the wall (i and i+1).
                Vector2Int gapA = route.line[i] + dir * 2, gapB = route.line[i + 1] + dir * 2;
                route.gaps[gapA] = h + Secrets.OpeningHeight;
                route.gaps[gapB] = h + Secrets.OpeningHeight;
                Vector3 middle = (CellCentre(gapA, h) + CellCentre(gapB, h)) / 2f;
                Vector3 outward = new Vector3(dir.x, 0, dir.y);
                CorridorSecrets.Add(new SecretPlan { room = route.exit.from, passageTo = route.exit.to, side = "", kind = "coins", inCorridor = true, origin = middle, outward = outward });
                for (int depth = 3; depth <= 9; depth++)
                    for (int k = -3; k <= 3; k++)
                        taken.Add(route.line[i] + dir * depth + along * k);
                return;
            }
        }
    }
}
