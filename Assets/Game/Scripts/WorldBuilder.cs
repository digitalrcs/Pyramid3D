// WorldBuilder.cs
// Turns a LevelData file into 3D chambers. Each room sits on a grid cell;
// exits become corridors cut through the walls. Sealed exits get a stone
// door, a guarded arch or a shaft that needs a bridge.
// Hotspots, items, ankhs and Mummies are then placed inside the rooms.
//
// Coordinates: X runs east, Z runs north, Y is up. One unit is one metre.

using System.Collections.Generic;
using UnityEngine;

// What the game needs to remember about a built level.
public class LevelView
{
    public SurveySupplies supplies;
    internal TrickStone trick;
    internal LeverBank levers;
    internal TreasuryMechanism mechanism;
    internal Mummy mikhail;
    internal WineBottle vintage;
    internal AnubisGate arena;
    internal RoyalHaunting haunting;
    internal Natron natron;
    internal ExpeditionCache[] caches;
    internal SerpentGuardian serpent;
    internal IbisCompanion ibis;
    internal Projectile feedFlight;
    internal float feedRequestedUntil;
    internal TempleCat cat;
    internal RoomCats roomCats;
    internal WallTorch[] torches;
    internal Shallows shallows;
    internal FloodTreasury treasury;
    internal GoldenSummit summit;
    internal SunMirrorLight sun;
    public Transform root;
    public Vector3 playerStart;
    public Transform altarSlots;                        // Banked relics are shown here.
    public Transform gateLeft, gateRight;               // The two gate leaves, which slide open.
    internal readonly List<OfferingSeal> offerings = new();
}

public static class WorldBuilder
{
    public const float CellSize = 26f;   // Distance between room centres (room for winding passages).
    const float WallThickness = 1f;
    internal const float DoorWidth = 3f;
    const float DoorHeight = 3.6f;       // Also the corridor height.

    static readonly Dictionary<string, int> spotsUsed = new Dictionary<string, int>();
    static readonly Dictionary<string, List<Vector3>> taken = new Dictionary<string, List<Vector3>>(); // Occupied floor spots per room.
    static readonly List<Vector3> alcoves = new List<Vector3>();   // Dead-end nooks in the winding passages.
    static readonly List<ExitData> alcoveExits = new List<ExitData>(); // The passage each alcove belongs to (same order).
    static int layoutSeed;
    static List<SecretPlan> secrets = new List<SecretPlan>();
    public static List<SecretPlan> SecretPlans => secrets;        // Read by the dev console's camp check.

    // "seed" changes from one expedition to the next, so tools turn up in new places.
    public static LevelView Build(LevelData level, int seed = 0)
    {
        spotsUsed.Clear();
        taken.Clear();
        alcoves.Clear();
        alcoveExits.Clear();
        layoutSeed = Layout.FloorSeed(level, seed);
        PaintedJar.Begin(layoutSeed);
        Decor.BeginFloor(level.number);
        PassageSurface = level.number switch
        {
            1 => "RoughBlocks", 2 => "BlueFaience", 3 => "Aswan",
            4 => "Ashlar", 5 => "Registry", _ => "RoughBlocks"
        };
        Murals.Plan(level);
        NetIds.Reset();
        WorldKeys.Begin(level.number);
        NetIds.Building = true;          // Things made now get the same numbers on both PCs (co-op).
        Mummy.NextNet = 0;
        Layout.Plan(level, layoutSeed);
        secrets = Secrets.Plan(level, layoutSeed);
        var tribute = QuestTribute.Choose(secrets, level.number, seed);
        Underworld.Clear();
        LevelView view = new LevelView();
        view.root = new GameObject("Level " + level.number).transform;
        var reflected = new Dictionary<string,Light>();

        foreach (RoomData room in level.rooms)
        {
            WorldKeys.Area = "room/" + room.id;
            reflected[room.id] = BuildRoom(level, room, view.root);
        }
        foreach (ExitData exit in level.exits)
        {
            WorldKeys.Area = "passage/" + exit.from + "/" + exit.to;
            BuildCorridor(level, exit, view.root);
        }
        foreach (SecretPlan secret in secrets)
        {
            if (secret.Collection) continue; // Built last to preserve earlier network and legacy save IDs.
            WorldKeys.Area = "secret/" + secret.kind + "/" + secret.room + "/" + secret.side + "/" + secret.passageTo;
            RoomData room = LevelLoader.FindRoom(level, secret.room);
            if (secret.kind == "dungeon") Underworld.BuildDungeon(level, room, secret, view.root, WallThickness);
            else if (secret.kind == "summit") view.summit = GoldenSummit.Build(secret,view.root);
            else if (secret.kind == "water") view.treasury = Underworld.BuildGrotto(level, room, secret, view.root, WallThickness);
            else Secrets.BuildChamber(room, secret, view.root, WallThickness, secret == tribute);
            if (!secret.inCorridor) Taken(room.id).Add(secret.origin - secret.outward * 1.5f);
        }
        foreach (HotspotData hotspot in level.hotspots)
        {
            WorldKeys.Area = "hotspot/" + hotspot.id;
            BuildHotspot(level, hotspot, view);
        }

        PlaceItems(level, view.root);

        // Enemies: on easier settings some spawns are left out (never the gate's guardian).
        int spawnIndex = 0;
        bool placedScarabBombs = false;
        HashSet<string> newKinds = new HashSet<string>();
        foreach (SpawnData spawn in level.spawns)
        {
            WorldKeys.Area = "spawn/" + spawn.room + "/" + spawn.kind;
            RoomData room = LevelLoader.FindRoom(level, spawn.room);
            if (room == null) continue;
            if (spawn.kind == "ankh") { PlaceAnkh(room, view.root); continue; }
            // The boss, and the first of each new kind of enemy, always appear.
            // The key-carrying guardian always appears: the vault cannot open without its key.
            bool firstOfKind = spawn.kind == "keyguard" || (spawn.kind == "cobras" || spawn.kind == "bats" || spawn.kind == "scorpion" || spawn.kind == "wraith" || spawn.kind == "priest") && newKinds.Add(spawn.kind);
            if (spawn.kind != "boss" && !firstOfKind && !Difficulty.Keep(spawnIndex++, layoutSeed)) continue;
            float power = level.mummyStrength;
            if (spawn.kind == "cobras")
                for (int i = 0; i < 2; i++) Mummy.Spawn(NextSpot(room), view.root, room.id, power, EnemyKind.Cobra);
            if (spawn.kind == "bats")
                for (int i = 0; i < (Difficulty.MaxAttackers > 1 ? 3 : 2); i++) Mummy.Spawn(NextSpot(room), view.root, room.id, power, EnemyKind.Bat);
            if (spawn.kind == "scorpion") Mummy.Spawn(NextSpot(room), view.root, room.id, power, EnemyKind.Scorpion);
            if (spawn.kind == "wraith") Mummy.Spawn(NextSpot(room), view.root, room.id, power, EnemyKind.Wraith);
            if (spawn.kind == "priest") Mummy.Spawn(NextSpot(room), view.root, room.id, power, EnemyKind.Priest);
            if (spawn.kind == "mummy") PlaceMummy(room, view.root, level.mummyStrength);
            if (spawn.kind == "keyguard") Mummy.Spawn(NextSpot(room), view.root, room.id, level.mummyStrength, EnemyKind.Guardian).carriesKey = true;
            if (spawn.kind == "guardian") Mummy.Spawn(NextSpot(room), view.root, room.id, level.mummyStrength, EnemyKind.Guardian);
            // Version 2.13: Anubis waits unseen on the dais of his hall until the explorers are ready.
            if (spawn.kind == "boss")
            {
                bool hall = GrandHall.Is(level, room);
                Mummy boss = Mummy.Spawn(hall ? GrandHall.BossSpot(level, room) : NextSpot(room), view.root, room.id, level.mummyStrength, EnemyKind.Boss);
                if (hall) boss.transform.rotation = Quaternion.LookRotation(Vector3.back);    // Facing down the hall.
                boss.Seal();
                if (hall) view.arena = AnubisGate.Build(view.root,room,boss);
            }
            if (spawn.kind == "skeletons" && !MummiesIn(level, room.id))
                for (int i = 0; i < (Difficulty.MaxAttackers > 1 ? 2 : 1); i++)
                    Mummy.Spawn(NextSpot(room), view.root, room.id, level.mummyStrength, EnemyKind.Skeleton);
            if (spawn.kind == "scarabs")
            {
                // Version 2.17: the first swarm's room on each level also holds a pair of scarab bombs.
                if (!placedScarabBombs && room != level.rooms[0])
                {
                    placedScarabBombs = true;
                    NetIds.TagExtra(PlaceUntagged("scarab bombs", NextSpot(room), view.root));
                }
                Vector3 nest = NextSpot(room);
                int swarm = Difficulty.MaxAttackers + 1;
                for (int i = 0; i < swarm; i++)
                    Mummy.Spawn(nest + Quaternion.Euler(0, i * 360f / swarm, 0) * Vector3.forward * 0.7f, view.root, room.id, level.mummyStrength, EnemyKind.Scarab);
            }
        }

        // Shrines of Ra: a checkpoint in the central hall and the gallery.
        WorldKeys.Area = "shrines";
        foreach (RoomData room in level.rooms)
        {
            if (room.id != "hub" && room.id != "gallery") continue;
            if (level.number == 5 && room.id == "hub")
            {
                // Reserve both the pedestal and the revival point, well across the
                // aisle from the thrones. Keep the normal placement sequence intact.
                var spot = WitnessHall.ShrineSpot(Center(room));
                var shrine = Shrine.Build(NextSpot(room, spot), view.root);
                shrine.transform.localRotation = Quaternion.Euler(0, 67, 0);
                Taken(room.id).Add(shrine.RevivalPoint);
            }
            else Shrine.Build(NextSpot(room), view.root);
        }

        foreach (TrapData trap in level.traps)
        {
            WorldKeys.Area = "trap/" + trap.kind + "/" + trap.room + "/" + trap.from + "/" + trap.to;
            Trap.Build(trap, level, view.root);
            if (!string.IsNullOrEmpty(trap.room)) Taken(trap.room).Add(Center(LevelLoader.FindRoom(level, trap.room)));
        }

        // Version 2.8: the trader's stall in the camp, where coins buy weapons and supplies.
        WorldKeys.Area = "shop";
        Shop.BuildStall(level.rooms[0], view.root, Taken(level.rooms[0].id));

        // Furnishings go in last, so they keep clear of everything placed above.
        for (int i = 0; i < level.rooms.Length; i++)
        {
            RoomData room = level.rooms[i];
            List<Vector3> occupied = Taken(room.id);
            if(level.number==5 && room.id=="hub")
                for(int j=-1;j<=1;j++)
                {
                    var toe=Center(room)+WitnessHall.Seat(j);
                    occupied.Add(toe);
                    occupied.Add(toe+Vector3.right*1.3f);
                    occupied.Add(toe-Vector3.right*1.1f);
                }
            if (i == 0) occupied.Add(Center(room) + new Vector3(0, 0, -room.depth / 2f + 2.5f)); // The player's starting spot.
            WorldKeys.Area = "decor/" + room.id;
            Decor.Furnish(level, room, i, view.root, occupied, reflected[room.id]);
        }

        foreach (SecretPlan secret in secrets)
        {
            if (!secret.Collection) continue;
            WorldKeys.Area = "secret/" + secret.kind + "/" + secret.room + "/" + secret.side + "/";
            Secrets.BuildChamber(LevelLoader.FindRoom(level, secret.room), secret, view.root, WallThickness);
            Taken(secret.room).Add(secret.origin - secret.outward * 1.5f);
        }
        if (view.mechanism)
        {
            var vault = LevelLoader.FindRoom(level, "x-treasury");
            var (at, rotation) = SurveySupplies.Place(vault, Taken(vault.id), false);
            view.mechanism.Prize(view.root, at, rotation);
            Taken(vault.id).Add(at);
        }
        view.torches = view.root.GetComponentsInChildren<WallTorch>();
        view.trick = TrickStone.Build(level, view.root, seed, Taken);
        view.supplies = new SurveySupplies(level, view.root, Taken);
        ExtraEncounters.Build(level, view.root, layoutSeed);
        view.treasury?.Stock(view.root,level.number);
        WitnessHall.Build(level,view.root);
        RoomWatch.Build(level, view.root, layoutSeed, view.supplies, Taken);
        RoyalTour.Install(level,view,layoutSeed);
        NetIds.Building = false;
        ExpeditionCache.Build(level, view, layoutSeed, Taken);
        if (reflected.TryGetValue("x-store",out var storeLight))
            view.shallows = Shallows.Install(level,view.root,view.torches,storeLight,view.supplies);
        view.natron = new Natron(level, view.root);
        ScarabRoaming.Install(level, view.root);
        view.cat = TempleCat.Install(view.root, layoutSeed);
        view.roomCats = RoomCats.Install(view.root, layoutSeed);
        CisternMist.Build(level, view.root);
        if (!GameController.Instance.State.peaceful)
            view.haunting = RoyalHaunting.Install(level, view.root);
        RoomData start = level.rooms[0];
        view.playerStart = Center(start) + new Vector3(0, 0.2f, -start.depth / 2f + 2.5f);
        return view;
    }

    // ----- Positions -----

    public static Vector3 Center(RoomData room) => new Vector3(room.gridX * CellSize + room.offsetX, room.floor, room.gridZ * CellSize + room.offsetZ);

    static Vector3 Direction(string direction)
    {
        switch (direction)
        {
            case "north": return Vector3.forward;
            case "south": return Vector3.back;
            case "east": return Vector3.right;
            default: return Vector3.left;
        }
    }

    static string Opposite(string direction)
    {
        switch (direction)
        {
            case "north": return "south";
            case "south": return "north";
            case "east": return "west";
            default: return "east";
        }
    }

    // Offset from the room centre for a named slot, 1.6 m in from the walls.
    internal static Vector3 SlotOffset(RoomData room, string slot)
    {
        float x = room.width / 2f - 1.6f, z = room.depth / 2f - 1.6f;
        switch (slot)
        {
            case "n": return new Vector3(0, 0, z);
            case "s": return new Vector3(0, 0, -z);
            case "e": return new Vector3(x, 0, 0);
            case "w": return new Vector3(-x, 0, 0);
            case "ne": return new Vector3(x, 0, z);
            case "nw": return new Vector3(-x, 0, z);
            case "se": return new Vector3(x, 0, -z);
            case "sw": return new Vector3(-x, 0, -z);
            default: return Vector3.zero;
        }
    }

    // Free floor positions on a ring around the room centre, handed out in turn.
    static Vector3 NextSpot(RoomData room, Vector3? reserved = null)
    {
        spotsUsed.TryGetValue(room.id, out int index);
        spotsUsed[room.id] = index + 1;
        float angle = (45f + index * 97f) * Mathf.Deg2Rad;
        float radius = 0.27f * Mathf.Min(room.width, room.depth);
        Vector3 spot = reserved ?? (Center(room) + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius);
        Taken(room.id).Add(spot);
        return spot;
    }

    static List<Vector3> Taken(string roomId)
    {
        if (!taken.TryGetValue(roomId, out List<Vector3> list)) { list = new List<Vector3>(); taken[roomId] = list; }
        return list;
    }

    // Size of a box that runs "length" along the given axis.
    static Vector3 AlongSize(Vector3 axis, float length, float across, float height)
    {
        return Mathf.Abs(axis.x) > 0.5f ? new Vector3(length, height, across) : new Vector3(across, height, length);
    }

    static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material)
    {
        return Shapes.Part(PrimitiveType.Cube, name, parent, position, size, material, true);
    }

    // ----- Rooms -----

    static Light BuildRoom(LevelData level, RoomData room, Transform parent)
    {
        float w = room.width, d = room.depth, h = room.height;
        GameObject roomObject = Shapes.Root(room.name, parent, Center(room));
        Transform r = roomObject.transform;
        float span = Mathf.Min(w, d);
        // Keep enough cool reflected light for silhouettes. A burning lamp is local.
        // Lit sconces progressively warm this same fill without adding room lights.
        bool prelit = WallTorch.Prelit(level, room);
        var fill = Atmosphere.Bounce(r, new Vector3(0, Mathf.Min(h - .7f, 4.4f), .07f * d),
            prelit ? new Color(.58f,.78f,1f) : WallTorch.Cold,
            Mathf.Clamp(span, 8, 17), room.lit ? 10f : prelit ? 2.55f : WallTorch.Dark);

        // Floor and ceiling extend under and over the walls.
        Material floor = room.lit ? Art.Sand(new Vector2(w / 4f, d / 4f)) : Art.Floor(new Vector2(w / 4f, d / 4f));
        Box("Floor", r, new Vector3(0, -0.25f, 0), new Vector3(w + 2, 0.5f, d + 2), floor);
        if (room.lit)
        {
            TombDetails.Procession(r, d);
            BuildOpenCeiling(room, r);
        }
        else Box("Ceiling", r, new Vector3(0, h + 0.25f, 0), new Vector3(w + 2, 0.5f, d + 2), Art.Carving("Nut", new Vector2((w + 2) / 5f, (d + 2) / 5f)));

        // Walls, with their doorways (several per wall where passages lead different ways).
        string portalSide = level.number < 6 ? Portal.SideFor(level, room.id) : null;
        foreach (string side in new[] { "north", "south", "east", "west" })
            BuildWall(room, r, side, Layout.DoorsOn(room.id, side), Secrets.Find(secrets, room.id, side), side == portalSide);
        if (portalSide != null) Portal.Build(room, portalSide, parent);

        // Version 2.13: the gate's room (and level 6's throne room) is the great hall of Anubis.
        bool grand = GrandHall.Is(level, room);
        if (grand)
        {
            List<(string side, float offset)> openings = new List<(string, float)>();
            foreach (string side in new[] { "north", "south", "east", "west" })
            {
                foreach (Door door in Layout.DoorsOn(room.id, side)) openings.Add((side, door.offset));
                SecretPlan secret = Secrets.Find(secrets, room.id, side);
                if (secret != null && !secret.inCorridor) openings.Add((side, secret.offset));
            }
            GrandHall.Build(level, room, r, openings, Taken(room.id));
        }

        if (room.chamfered) BevelCorners(room, r);
        bool aisles = !grand && room.id is "hub" or "gallery" or "camp";
        // Reserve the whole approach and the side of the doorway the
        // guardian retreats along. The other half keeps its screened aisle.
        Vector3 guardedSide = Vector3.zero;
        if (aisles)
            foreach (var spot in level.hotspots)
                if (spot.room == room.id && spot.kind == "serpent" && SerpentGuardian.DoorFor(level, spot) is Door door)
                    guardedSide = door.outward;
        bool witnesses=level.number==5 && room.id=="hub";
        if (aisles)
            foreach (Vector3 corner in new[] { new Vector3(1, 0, 1), new Vector3(-1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1) })
                if (Vector3.Dot(corner, guardedSide) <= 0 && !(witnesses && corner.x>0 && corner.z<0))
                    Shapes.Pillar(r, new Vector3(corner.x * w * 0.3f, 0, corner.z * d * 0.3f), h);
        // Large halls are split into aisles by carved screen walls, with gaps to walk through.
        if (aisles)
            foreach (float sideX in new[] { -1f, 1f })
                foreach (float sideZ in new[] { -1f, 1f })
                {
                    if (sideX * guardedSide.x + sideZ * guardedSide.z > 0) continue;
                    // The three thrones replace the southeast screen and its column.
                    if (witnesses && sideX>0 && sideZ<0) continue;
                    float length = d * 0.3f - 1.4f;
                    Vector3 middle = new Vector3(sideX * w * 0.3f, 1.4f, sideZ * (1.4f + length / 2f));
                    CarvedStone.Block("Screen wall",r,middle,new Vector3(.6f,2.8f,length),WallSurface(room,"west"),true);
                    Shapes.Part(PrimitiveType.Cube, "Screen cap", r, middle + Vector3.up * 1.45f, new Vector3(.75f, .1f, length + .1f), Art.Gold());
                    CarvedStone.Block("Painted dado",r,middle-Vector3.up*1.21f,new Vector3(.66f,.38f,length+.08f),"glyphs_frieze");
                }
        HashSet<string> usedSlots = new HashSet<string>();
        foreach (HotspotData hotspot in level.hotspots) if (hotspot.room == room.id) usedSlots.Add(hotspot.slot);
        // Pairs of clay jars in some corners. Version 2.14.1: none in the starting room.
        foreach (string corner in new[] { "ne", "nw", "se", "sw" })
        {
            if (room == level.rooms[0] || room.chamfered) break;
            if (witnesses && corner=="se") continue;
            if (usedSlots.Contains(corner) || (room.id.Length + corner[1]) % 2 == 0) continue;
            Vector3 offset = SlotOffset(room, corner) * 1.1f;
            Shapes.Jar(r, offset, 1.1f);
            Shapes.Jar(r, offset + new Vector3(-Mathf.Sign(offset.x) * 0.8f, 0, 0), 0.8f);
        }

        // Invisible box that tells the game which room the player is in.
        GameObject zone = Shapes.Root("Zone " + room.id, r, new Vector3(0, h / 2f, 0));
        zone.layer = 2; // "Ignore Raycast", so the player's look ray passes through it.
        BoxCollider trigger = zone.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(w, h, d);
        zone.AddComponent<RoomZone>().roomId = room.id;
        return fill;
    }

    // Four angled reliefs give the shrine an octagonal footprint. Shorten
    // an individual facet where a doorway or a hidden threshold needs room.
    static void BevelCorners(RoomData room, Transform parent)
    {
        foreach (int x in new[] { -1, 1 })
        foreach (int z in new[] { -1, 1 })
        {
            float cut = 3.55f;
            void Allow(string side, float end)
            {
                foreach (var door in Layout.DoorsOn(room.id, side))
                    cut = Mathf.Min(cut, Mathf.Abs(end - door.offset) - DoorWidth * .5f - .45f);
                var secret = Secrets.Find(secrets, room.id, side);
                if (secret != null) cut = Mathf.Min(cut, Mathf.Abs(end - secret.offset) - secret.Width * .5f - .45f);
            }
            Allow(x > 0 ? "east" : "west", z * room.depth * .5f);
            Allow(z > 0 ? "north" : "south", x * room.width * .5f);
            if (cut < 1.2f) continue;
            var inward = new Vector3(-x, 0, -z).normalized;
            var face = new Vector3(x * (room.width - cut) * .5f, 0, z * (room.depth - cut) * .5f);
            var mount = Shapes.Root("Angled shrine wall", parent, face).transform;
            mount.localRotation = Quaternion.LookRotation(inward);
            float length = cut * Mathf.Sqrt(2) + .08f;
            CarvedStone.Block("Relief",mount,new Vector3(0,room.height*.5f,-.22f),
                new Vector3(length,room.height,.44f),WallSurface(room,x>0 ? "east" : "west"),true);
            foreach (float y in new[] { .54f, room.height - 1.1f })
            {
                CarvedStone.Block("Faience border",mount,new Vector3(0,y,.02f),
                    new Vector3(length,.51f,.06f),"glyphs_frieze");
                Shapes.Part(PrimitiveType.Cube, "Gilt seam", mount, new Vector3(0, y + .28f, .05f),
                    new Vector3(length, .045f, .065f), Art.Gold());
            }
        }
    }

    internal static string PassageSurface { get; private set; } = "Registry";

    // Plan whole chambers. A moving secret door and a trick stone always use the
    // exact finish of their parent wall so a different material never gives them away.
    internal static string WallSurface(RoomData room, string side)
    {
        bool axial = side == "north" || side == "south";
        if (room.id is "throne" or "gate") return axial ? "Aswan" : "Registry";
        if (room.id == "camp") return axial ? "Registry" : "BlueFaience";
        if (room.id == "x-store" && room.floor < -4) return "RoughBlocks";
        return room.wallStyle switch
        {
            0 => "Ashlar",
            1 => "RoughBlocks",
            2 => axial ? "BlueFaience" : "Ashlar",
            3 => axial ? "RoughBlocks" : "Aswan",
            4 => axial ? "Registry" : "Ashlar",
            _ => axial ? "BlueFaience" : "RoughBlocks"
        };
    }

    // One wall, split around its doorways and any hidden opening, with the gold frieze on its inner face.
    static void BuildWall(RoomData room, Transform r, string side, List<Door> doors, SecretPlan secret = null, bool portal = false)
    {
        float w = room.width, d = room.depth, h = room.height;
        Vector3 outward = Direction(side);
        Vector3 along = new Vector3(Mathf.Abs(outward.z), 0, Mathf.Abs(outward.x));
        bool runsAlongX = along.x > 0.5f;
        float innerLength = runsAlongX ? w : d;
        float length = runsAlongX ? w + 2 * WallThickness : d;
        float inner = runsAlongX ? d / 2f : w / 2f;

        // Openings along the wall, left to right: (offset, width, height, doorway?).
        List<(float offset, float width, float height, bool door)> openings = new List<(float, float, float, bool)>();
        foreach (Door door in doors) openings.Add((door.offset, DoorWidth, DoorHeight, true));
        if (secret != null && !secret.inCorridor) openings.Add((secret.offset, secret.Width, secret.Height, false));
        if (portal) openings.Add((0f, Portal.OpeningWidth, Portal.OpeningHeight, false));     // Behind the gate: the stair to the portal.
        openings.Sort((p, q) => p.offset.CompareTo(q.offset));

        var stone = new PassageStone.Builder(Shapes.Root("Masonry " + side, r, Vector3.zero).transform, WallSurface(room, side));
        float cursor = -length / 2f;
        void Piece(float from, float to, float bottom, float top)
        {
            if (to - from < 0.02f || top - bottom < 0.02f) return;
            Vector3 middle = outward * (inner + WallThickness / 2f) + Vector3.up * ((bottom + top) / 2f) + along * ((from + to) / 2f);
            // The old drainage courses survive in ordinary chambers only.
            bool drain = room.id != "camp" && room.id != "gate" && room.id != "throne" &&
                secret == null && (room.id == "hub" || side == "north" || side == "south");
            stone.Wall(middle, AlongSize(along, to - from, WallThickness, top - bottom), 0,
                burrow: drain ? -outward : Vector3.zero);
        }
        foreach (var opening in openings)
        {
            float left = opening.offset - opening.width / 2f, right = opening.offset + opening.width / 2f;
            Piece(cursor, left, 0, h);
            Piece(left, right, opening.height, h);
            if (opening.door)
            {
                TombDetails.Doorway(r, outward, along, outward * inner + along * opening.offset,
                    DoorWidth, DoorHeight, h >= 5.2f && (room.lit || room.id == "gate" || room.id == "throne"));
            }
            cursor = right;
        }
        Piece(cursor, length / 2f, 0, h);
        stone.Finish();

        // The inside of a Unity Quad faces its local -Z. Orient each panel
        // into the room, with +Y up on all four walls. Never span the stair.
        // Reserve full-width picture bands for ceremonial halls. Elsewhere a
        // single accent wall is enough, and a framed scene has no competing band.
        if (room.id is not ("gate" or "camp" or "throne") &&
            (room.mural >= 0 || room.wallStyle < 3 || side != (room.wallStyle == 4 ? "north" : "east"))) return;
        bool marsh = room.lit || room.id == "study" || room.id == "west" || room.id == "west-shrine" ||
            room.id == "hub" || room.id == "x-store" || room.id == "x-chamber";
        void Band(float offset, float width)
        {
            if (width < .4f) return;
            var middle = outward * (inner - .05f) + Vector3.up * 4.4f + along * offset;
            var panel = Shapes.Part(PrimitiveType.Quad, "Frieze " + side, r, middle,
                new Vector3(width, 1.2f, 1), Art.TempleBand(marsh, width, 1.2f));
            panel.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
            panel.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (float y in new[] { -.65f, .65f })
                Shapes.Part(PrimitiveType.Cube, "Gilt border", r, middle + Vector3.up * y,
                    AlongSize(along, width, .11f, .1f), Art.Named("gilt"));
        }
        if (portal)
        {
            const float gap = Portal.OpeningWidth + .93f;
            float end = (innerLength + gap) / 4;
            Band(-end, (innerLength - gap) / 2);
            Band(end, (innerLength - gap) / 2);
        }
        else Band(0, innerLength);
    }

    // The threshold has a broken seal overhead: daylight falls through a square opening.
    static void BuildOpenCeiling(RoomData room, Transform r)
    {
        float w = room.width + 2, d = room.depth + 2, h = room.height, hole = 4f;
        Material ceiling = Art.Carving("Nut", new Vector2(w / 5f, (d - hole) / 10f));
        float strip = (d - hole) / 2f;
        Box("Ceiling N", r, new Vector3(0, h + 0.25f, hole / 2f + strip / 2f), new Vector3(w, 0.5f, strip), ceiling);
        Box("Ceiling S", r, new Vector3(0, h + 0.25f, -hole / 2f - strip / 2f), new Vector3(w, 0.5f, strip), ceiling);
        float side = (w - hole) / 2f;
        Box("Ceiling E", r, new Vector3(hole / 2f + side / 2f, h + 0.25f, 0), new Vector3(side, 0.5f, hole), ceiling);
        Box("Ceiling W", r, new Vector3(-hole / 2f - side / 2f, h + 0.25f, 0), new Vector3(side, 0.5f, hole), ceiling);
        // A bright patch of sky above the opening.
        Shapes.Part(PrimitiveType.Cube, "Sky", r, new Vector3(0, h + 4f, 0), new Vector3(8, 0.1f, 8), Art.Glow(new Color(1f, 0.92f, 0.75f), 2.5f));

        GameObject sun = Shapes.Root("Sunlight", r, new Vector3(0, h + 3f, 0));
        sun.transform.localEulerAngles = new Vector3(90, 0, 0);
        Atmosphere.SpotLight(sun, new Color(1f, 0.91f, 0.76f), h + 12f, 85f, 32f, true);
    }

    // ----- Corridors -----

    static void BuildCorridor(LevelData level, ExitData exit, Transform parent)
    {
        Route route = Layout.RouteFor(exit);
        if (route == null || route.a == null || route.b == null) return;

        // The routed part (all of an ordinary passage, or what follows a straight stretch).
        if (!route.straightOnly)
        {
            Passages.Build(route, parent);
            PeakedPassage.Build(route, parent);
            if (route.alcove != Vector3.zero) { alcoves.Add(route.alcove); alcoveExits.Add(exit); }
        }
        if (!route.straight) return;

        // The straight stretch: sealed door, shaft or trap.
        Vector3 dir = route.a.outward;
        Vector3 start = route.straightStart;
        Vector3 end = route.straightEnd;
        float length = Vector3.Dot(end - start, dir);
        Vector3 mid = (start + end) / 2f;
        Vector3 across = new Vector3(Mathf.Abs(dir.z), 0, Mathf.Abs(dir.x));

        GameObject corridor = Shapes.Root("Corridor " + exit.from + " to " + exit.to, parent, mid);
        Transform c = corridor.transform;
        bool collapsing = HasCorridorTrap(level, "floor", exit);
        bool chasm = exit.block == "chasm" || collapsing;
        float gap = 4f;

        // Floor (split around the shaft if there is one).
        var stone = new PassageStone.Builder(c);
        if (!chasm)
        {
            stone.Course("Floor", new Vector3(0, -.25f, 0), AlongSize(dir, length, DoorWidth + 2, .5f), false);
        }
        else
        {
            float piece = (length - gap) / 2f;
            stone.Course("Floor A", -dir * (gap / 2 + piece / 2) + Vector3.down * .25f, AlongSize(dir, piece, DoorWidth + 2, .5f), false);
            stone.Course("Floor B", dir * (gap / 2 + piece / 2) + Vector3.down * .25f, AlongSize(dir, piece, DoorWidth + 2, .5f), false);
            Box("Shaft bottom", c, new Vector3(0, -10f, 0), AlongSize(dir, gap, DoorWidth, 0.5f), Art.Basalt());
            Material dark = Art.DarkStone();
            Box("Shaft wall A", c, across * (DoorWidth / 2f + 0.5f) + Vector3.down * 5f, AlongSize(dir, gap, 1f, 10f), dark);
            Box("Shaft wall B", c, -across * (DoorWidth / 2f + 0.5f) + Vector3.down * 5f, AlongSize(dir, gap, 1f, 10f), dark);
            Box("Shaft end A", c, -dir * (gap / 2f + 0.25f) + Vector3.down * 5.25f, AlongSize(dir, 0.5f, DoorWidth, 9.5f), dark);
            Box("Shaft end B", c, dir * (gap / 2f + 0.25f) + Vector3.down * 5.25f, AlongSize(dir, 0.5f, DoorWidth, 9.5f), dark);
        }
        stone.Course("Ceiling", Vector3.up * (DoorHeight + .25f), AlongSize(dir, length, DoorWidth + 2, .5f), true);
        stone.Wall(across * (DoorWidth / 2 + .5f) + Vector3.up * (DoorHeight / 2), AlongSize(dir, length, 1, DoorHeight), 0,
            burrow: !chasm && length > 6 && string.IsNullOrEmpty(exit.requiresFlag) ? -across : Vector3.zero);
        stone.Wall(-across * (DoorWidth / 2 + .5f) + Vector3.up * (DoorHeight / 2), AlongSize(dir, length, 1, DoorHeight), 0);
        stone.Finish();

        if (string.IsNullOrEmpty(exit.requiresFlag))
        {
            if (!chasm && length > 7f && !HasAnyCorridorTrap(level, exit)) Passages.LightWay(c, Vector3.zero, false, exit, -1);
            return;
        }

        // Sealed passages.
        if (exit.block == "door")
        {
            GameObject door = Shapes.Root("Sealed door", c, Vector3.zero);
            BoxCollider collider = door.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, DoorHeight / 2f, 0);
            collider.size = AlongSize(dir, 0.6f, DoorWidth, DoorHeight);
            Shapes.Part(PrimitiveType.Cube, "Slab", door.transform, new Vector3(0, DoorHeight / 2f, 0), AlongSize(dir, 0.6f, DoorWidth, DoorHeight), Art.Sandstone(new Vector2(1, 1)));
            Shapes.Part(PrimitiveType.Cube, "Seal", door.transform, new Vector3(0, DoorHeight * 0.55f, 0), AlongSize(dir, 0.7f, 0.9f, 0.9f), Art.Gold());
            AddSealed(door, "Sealed door", exit.blockedText);
            FlagReactor reactor = door.AddComponent<FlagReactor>();
            reactor.flag = exit.requiresFlag;
            reactor.effect = FlagEffect.Sink;
            reactor.sinkDepth = DoorHeight + 0.3f;
        }
        else if (exit.block == "chasm")
        {
            var barrier = Crossing.Build(c, dir, across, gap, DoorWidth, DoorHeight, level.number, exit.requiresFlag);
            AddSealed(barrier, "Deep shaft", exit.blockedText);
        }
        else if (exit.block == "ibis")
        {
            var gate = IbisArch.Build(c, -dir * (length / 2f + WallThickness), dir, DoorWidth, DoorHeight, exit.requiresFlag);
            AddSealed(gate, "Guarded arch", exit.blockedText);
        }
        else
        {
            // Other guards keep their original invisible barrier.
            GameObject barrier = Shapes.Root("Guarded arch", c, -dir * (length / 2f - 0.3f));
            BoxCollider collider = barrier.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, DoorHeight / 2f, 0);
            collider.size = AlongSize(dir, 0.5f, DoorWidth, DoorHeight);
            AddSealed(barrier, "Guarded arch", exit.blockedText);
            FlagReactor open = barrier.AddComponent<FlagReactor>();
            open.flag = exit.requiresFlag;
            open.effect = FlagEffect.Disappear;
        }
    }

    // Skeletons and Mummies never share a room.
    static bool MummiesIn(LevelData level, string roomId)
    {
        foreach (SpawnData spawn in level.spawns)
            if (spawn.room == roomId && (spawn.kind == "mummy" || spawn.kind == "guardian" || spawn.kind == "boss")) return true;
        return false;
    }

    static bool HasAnyCorridorTrap(LevelData level, ExitData exit)
    {
        foreach (TrapData trap in level.traps)
            if ((trap.from == exit.from && trap.to == exit.to) || (trap.from == exit.to && trap.to == exit.from)) return true;
        return false;
    }

    // Puzzle tools are scattered through the open rooms and passage alcoves, in a
    // different arrangement each expedition and never in the room where they are used.
    // Version 2.14.1: the starting room holds only the lamp and the first weapon. Every
    // other item listed for it is moved out, and no scattered tool may land there.
    // Only rooms and alcoves the player can reach from the start without solving a
    // puzzle are used, so every tool can be reached before it is needed.
    static void PlaceItems(LevelData level, Transform parent)
    {
        RoomData start = level.rooms[0];
        HashSet<string> tools = new HashSet<string>();
        var usedIn = new Dictionary<string, HashSet<string>>();
        foreach (PuzzleData puzzle in level.puzzles)
            foreach (string need in puzzle.needs)
            {
                tools.Add(need);
                if (!usedIn.TryGetValue(need, out var rooms)) usedIn[need] = rooms = new HashSet<string>();
                foreach (HotspotData hotspot in level.hotspots) if (hotspot.id == puzzle.hotspot) rooms.Add(hotspot.room);
            }
        HashSet<string> reachable = ReachableRooms(level);

        // Places an item may go: reachable rooms other than the start (as rooms) and
        // alcoves in open passages between reachable rooms (as positions).
        List<object> places = new List<object>();
        foreach (RoomData room in level.rooms) if (room != start && reachable.Contains(room.id)) places.Add(room);
        for (int i = 0; i < alcoves.Count; i++)
            if (IsOpenPassage(alcoveExits[i], reachable)) { places.Add(alcoves[i]); places.Add(alcoves[i]); } // Alcoves are favoured.
        System.Random random = new System.Random(layoutSeed);
        string startWeapon = FirstWeapon(start);
        // Reserve every fixed quest location before the first random draw, including
        // the guard's key (which is only dropped later) and the sealed treasury.
        var reserved = new HashSet<string>();
        foreach (var spawn in level.spawns)
            if (spawn.kind == "keyguard") reserved.Add(spawn.room);
        foreach (var room in level.rooms)
            foreach (var item in room.items)
                if (QuestItems.Required(level, item) && !ShouldScatter(item, room, start, startWeapon, tools))
                    reserved.Add(room.id);

        foreach (RoomData room in level.rooms)
            foreach (string item in room.items)
            {
                WorldKeys.Area = "items/" + room.id;
                if (!ShouldScatter(item, room, start, startWeapon, tools))
                {
                    GameObject pickup = PlaceItem(item, room, parent);
                    // Reserve its original number for older saves, even on a restart with a lamp.
                    if (item == "lamp" && GameController.Instance.State.Has(item))
                    {
                        SaveGame.NotePersonal(NetIds.IdOf(pickup));
                        pickup.SetActive(false);
                    }
                    continue;
                }
                usedIn.TryGetValue(item, out var uses);
                var available = uses == null ? places : places.FindAll(candidate => candidate is not RoomData r ||
                    (!reserved.Contains(r.id) && !uses.Contains(r.id)));
                object place = PickPlace(level, available, random, room.id, uses);
                if (place is RoomData target)
                {
                    if (uses != null) reserved.Add(target.id);
                    PlaceItem(item, target, parent);
                }
                else
                {
                    Vector3 spot = (Vector3)place;
                    PlaceItemAt(item, spot, parent);
                    places.RemoveAll(p => p is Vector3 v && v == spot);   // One item per alcove.
                }
            }
        // Leftover alcoves get a healing ankh (version 2.17: sealed in a jar, see HideAnkhInJar).
        WorldKeys.Area = "alcove";
        foreach (object place in places)
            if (place is Vector3 spot && random.NextDouble() < 0.5) { HideAnkhInJar(spot, parent); places.RemoveAll(p => p is Vector3 v && v == spot); break; }
    }

    // True when an item must be placed somewhere other than the room the level file lists.
    // In the starting room that is everything but the lamp and the first weapon; elsewhere
    // it is the puzzle tools, unless the room keeps its items (a reward behind a seal).
    static bool ShouldScatter(string item, RoomData room, RoomData start, string startWeapon, HashSet<string> tools)
    {
        if (room == start) return item != "lamp" && item != startWeapon;
        return tools.Contains(item) && item != "lamp" && !room.keepItems;
    }

    // The first real weapon listed for a room (the khopesh on Level 1), or null.
    static string FirstWeapon(RoomData room)
    {
        foreach (string item in room.items) if (Weapons.FromItem(item) != null) return item;
        return null;
    }

    // Version 2.4: tools are scattered farther from where they are used. Of a few random
    // places, the one farthest from the room that needs the tool wins. The tool's own
    // listed room is avoided for the first tries, and the room that uses it always.
    static object PickPlace(LevelData level, List<object> places, System.Random random, string listedRoom, HashSet<string> uses)
    {
        if (places.Count == 0) throw new System.InvalidOperationException("No free reachable tool location on level " + level.number);
        object place = null;
        float farthest = -1f;
        int found = 0;
        for (int tries = 0; tries < 30 && found < 3; tries++)
        {
            object candidate = places[random.Next(places.Count)];
            if (candidate is RoomData r && r.id == listedRoom && tries < 10) continue;
            found++;
            Vector3 spot = candidate is RoomData cr ? Center(cr) : (Vector3)candidate;
            float distance = 0f;
            if (uses != null)
            {
                distance = float.MaxValue;
                foreach (string use in uses)
                    distance = Mathf.Min(distance, Vector3.Distance(spot, Center(LevelLoader.FindRoom(level, use))));
            }
            if (distance > farthest) { farthest = distance; place = candidate; }
        }
        return place;
    }

    // Rooms the player can walk to from the start without opening any sealed passage.
    public static HashSet<string> ReachableRooms(LevelData level)
    {
        HashSet<string> reached = new HashSet<string> { level.rooms[0].id };
        Queue<string> queue = new Queue<string>();
        queue.Enqueue(level.rooms[0].id);
        while (queue.Count > 0)
        {
            string room = queue.Dequeue();
            foreach (ExitData exit in level.exits)
            {
                if (!string.IsNullOrEmpty(exit.requiresFlag)) continue;
                string next = exit.from == room ? exit.to : exit.to == room ? exit.from : null;
                if (next != null && reached.Add(next)) queue.Enqueue(next);
            }
        }
        return reached;
    }

    // An alcove can be used when its passage is never sealed and joins two reachable rooms.
    static bool IsOpenPassage(ExitData exit, HashSet<string> reachable) =>
        exit != null && string.IsNullOrEmpty(exit.requiresFlag) && reachable.Contains(exit.from) && reachable.Contains(exit.to);

    static bool HasCorridorTrap(LevelData level, string kind, ExitData exit)
    {
        foreach (TrapData trap in level.traps)
            if (trap.kind == kind && ((trap.from == exit.from && trap.to == exit.to) || (trap.from == exit.to && trap.to == exit.from))) return true;
        return false;
    }

    // The two ends of the corridor joining rooms "from" and "to" (at floor level).
    public static bool CorridorSpan(LevelData level, string from, string to, out Vector3 start, out Vector3 end)
    {
        start = end = Vector3.zero;
        foreach (ExitData exit in level.exits)
        {
            bool forward = exit.from == from && exit.to == to;
            bool backward = exit.from == to && exit.to == from;
            if (!forward && !backward) continue;
            Route route = Layout.RouteFor(exit);
            if (route == null || !route.straight) return false;
            start = forward ? route.straightStart : route.straightEnd;
            end = forward ? route.straightEnd : route.straightStart;
            return true;
        }
        return false;
    }

    static void AddSealed(GameObject target, string label, string message)
    {
        Interactable info = target.AddComponent<Interactable>();
        info.kind = InteractKind.Sealed;
        info.label = label;
        info.message = string.IsNullOrEmpty(message) ? "The way is sealed. Examine the mechanism and the objects around you." : message;
    }

    // ----- Hotspots -----

    static void BuildHotspot(LevelData level, HotspotData hotspot, LevelView view)
    {
        RoomData room = LevelLoader.FindRoom(level, hotspot.room);
        if (room == null) return;
        Vector3 offset = SlotOffset(room, hotspot.slot);
        var guarded = hotspot.kind == "serpent" ? SerpentGuardian.DoorFor(level, hotspot) : null;
        if (guarded != null)
            offset = guarded.face - guarded.outward * (Layout.WallThickness + SerpentGuardian.Setback) - Center(room);
        // Put the mirror on the open side of the southwest colonnade.
        // From the corner the column and its screen intersect the reflected ray.
        if (hotspot.kind == "mechanism") offset = (level.number == 2 ? Vector3.left : Vector3.forward) * 1.75f;
        if (hotspot.kind == "sunmirror") offset.x = 1.48f - room.width * .3f;
        if (hotspot.kind == "niche")
        {
            int number = int.Parse(hotspot.id.Substring(5));   // "niche3" -> 3
            offset = new Vector3((number - 3) * 2.4f, 0, room.depth / 2f - 0.9f);
        }
        // Operate the mechanism from the approach lip with the crossing in view.
        if (hotspot.kind is "ring" or "ledge" or "plate")
        {
            var bridge = view.root.GetComponentInChildren<Crossing>();
            if (bridge)
            {
                var frame = bridge.transform;
                offset = frame.position - frame.forward * 2.34f - frame.right * 1.14f - Center(room);
            }
        }
        GameObject root = Shapes.Root("Hotspot " + hotspot.id, view.root, Center(room) + offset);
        Taken(room.id).Add(Center(room) + offset);
        if (hotspot.kind == "niche") offset = new Vector3(0, 0, 1);  // Face south, into the room.
        if (offset.sqrMagnitude > 0.01f) root.transform.rotation = Quaternion.LookRotation(-new Vector3(offset.x, 0, offset.z));
        if (guarded != null) root.transform.rotation = Quaternion.LookRotation(-guarded.outward);
        if (hotspot.kind == "levers") root.transform.rotation = Quaternion.identity;
        if (hotspot.kind is "ring" or "ledge" or "plate") root.transform.localScale = Vector3.one * .89f;
        Transform t = root.transform;

        Interactable use = root.AddComponent<Interactable>();
        use.kind = InteractKind.Hotspot;
        use.hotspotId = hotspot.id;
        use.label = hotspot.label;
        BoxCollider collider = root.AddComponent<BoxCollider>();

        // Flag set by the first puzzle at this hotspot; used for visual changes.
        string flag = "", firstFlag = "";
        foreach (PuzzleData puzzle in level.puzzles)
            if (puzzle.hotspot == hotspot.id)
            {
                if (firstFlag == "") firstFlag = puzzle.flag;
                flag = puzzle.flag;
            }

        if (hotspot.kind == "mechanism")
        {
            t.rotation = Quaternion.Euler(0, level.number == 2 ? -90 : 0, 0);
            // Keep the approach, controls and sight lines free of jars and posts.
            for (int x = -2; x <= 2; ++x)
                for (int z = -4; z <= 0; z += 2)
                    Taken(room.id).Add(t.TransformPoint(x, 0, z));
            view.mechanism = root.AddComponent<TreasuryMechanism>();
            view.mechanism.Build(level, collider, hotspot.label);
            return;
        }
        if (Props.Build(hotspot, room, t, collider, firstFlag, flag, level))
        {
            if (guarded != null) view.serpent = t.GetComponent<SerpentGuardian>();
            if (hotspot.kind == "throne")
            {
                // Face the same direction as the seat (-Z), clear of the five walk-up niches.
                var canopy = Shapes.Root("Throne canopy",t,Vector3.zero).transform;
                canopy.localRotation = Quaternion.Euler(0,180,0);
                for (int i=0; i<level.relics.Length; ++i)
                {
                    var spot = new Vector3((1-i)*1.1f,i==1 ? 3.88f : 3.38f,-.66f);
                    Shapes.Part(PrimitiveType.Cylinder,"Standard",canopy,new Vector3(spot.x,spot.y*.5f,-.79f),
                        new Vector3(.074f,spot.y*.5f,.074f),Art.Bronze());
                    view.offerings.Add(new OfferingSeal(canopy,level.relics[i],spot,1.14f));
                }
            }
            if (hotspot.kind == "levers") view.levers = t.GetComponent<LeverBank>();
            if (hotspot.kind == "sunmirror") view.sun = t.GetComponentInChildren<SunMirrorLight>();
            return;
        }

        switch (hotspot.kind)
        {
            case "altar":
                if (Props.Model("prop_altar", t) != null)
                    Shapes.Part(PrimitiveType.Cube, "Front", t, new Vector3(0, 0.48f, 0.576f), new Vector3(2.3f, 0.56f, 0.01f), Art.Frieze(room.art, 1));
                else
                {
                    Shapes.Part(PrimitiveType.Cube, "Block", t, new Vector3(0, 0.5f, 0), new Vector3(2.6f, 1f, 1.2f), Art.Stone());
                    Shapes.Part(PrimitiveType.Cube, "Top", t, new Vector3(0, 1.03f, 0), new Vector3(2.7f, 0.08f, 1.3f), Art.Gold());
                    Shapes.Part(PrimitiveType.Cube, "Front", t, new Vector3(0, 0.55f, 0.61f), new Vector3(2.4f, 0.8f, 0.02f), Art.Frieze(room.art, 1));
                }
                view.altarSlots = Shapes.Root("Slots", t, new Vector3(0, 1.08f, 0)).transform;
                collider.center = new Vector3(0, 0.6f, 0);
                collider.size = new Vector3(2.7f, 1.2f, 1.3f);
                break;

            case "basin":
            {
                GameObject basin = Props.Model("prop_basin", t);
                if (basin != null)
                {
                    GameObject hanging = Props.Child(basin, "Bowl");
                    Hide(Props.Child(basin, "Water"), flag);
                    if (hanging != null)
                    {
                        FlagReactor lower = hanging.AddComponent<FlagReactor>();
                        lower.flag = flag;
                        lower.effect = FlagEffect.MoveTo;
                        lower.target = hanging.transform.position + Vector3.down * 0.7f;
                        lower.speed = 0.4f;
                        GameObject surface = Props.Child(basin, "Water");
                        if (surface != null) surface.transform.SetParent(hanging.transform, true);
                    }
                    collider.center = new Vector3(0, 1f, 0);
                    collider.size = new Vector3(1.6f, 2f, 1.6f);
                    break;
                }
                GameObject bowl = Shapes.Root("Bowl", t, Vector3.zero);
                Shapes.Part(PrimitiveType.Cylinder, "Chain", bowl.transform, new Vector3(0, 3.5f, 0), new Vector3(0.06f, 2f, 0.06f), Art.Bronze());
                Shapes.Part(PrimitiveType.Cylinder, "Basin", bowl.transform, new Vector3(0, 1.4f, 0), new Vector3(1.5f, 0.2f, 1.5f), Art.Stone());
                GameObject water = Shapes.Part(PrimitiveType.Cylinder, "Water", bowl.transform, new Vector3(0, 1.62f, 0), new Vector3(1.3f, 0.02f, 1.3f), Art.Water());
                Hide(water, flag);
                FlagReactor sink = bowl.AddComponent<FlagReactor>();
                sink.flag = flag;
                sink.effect = FlagEffect.MoveTo;
                sink.target = bowl.transform.position + Vector3.down * 0.7f;
                sink.speed = 0.4f;
                Shapes.Part(PrimitiveType.Cube, "Counterweight", t, new Vector3(1.4f, 2.2f, -0.4f), new Vector3(0.6f, 0.8f, 0.6f), Art.DarkStone());
                Shapes.Part(PrimitiveType.Cylinder, "Weight chain", t, new Vector3(1.4f, 4.1f, -0.4f), new Vector3(0.05f, 1.5f, 0.05f), Art.Bronze());
                collider.center = new Vector3(0, 1f, 0);
                collider.size = new Vector3(1.6f, 2f, 1.6f);
                break;
            }

            case "cistern":
                if (Props.Model("prop_cistern", t) != null)
                {
                    collider.center = new Vector3(0, 0.5f, 0);
                    collider.size = new Vector3(3f, 1f, 3f);
                    break;
                }
                Shapes.Part(PrimitiveType.Cylinder, "Rim", t, new Vector3(0, 0.25f, 0), new Vector3(3f, 0.25f, 3f), Art.Stone());
                Shapes.Part(PrimitiveType.Cylinder, "Water", t, new Vector3(0, 0.5f, 0), new Vector3(2.7f, 0.02f, 2.7f), Art.Water());
                Shapes.Part(PrimitiveType.Cube, "Plinth", t, new Vector3(0, 0.6f, -1.3f), new Vector3(1f, 1.2f, 0.6f), Art.Stone());
                GameObject carving = Shapes.Root("Ibis carving", t, new Vector3(0, 1.2f, -1.3f));
                if (Models.Spawn("ibis", carving.transform, Vector3.zero, 1.1f, 0f, Art.Sandstone(Vector2.one)) == null)
                    Shapes.Ibis(carving.transform, 1.4f, Art.Sandstone(Vector2.one));
                collider.center = new Vector3(0, 0.5f, 0);
                collider.size = new Vector3(3f, 1f, 3f);
                break;

            case "ibis":
            {
                view.ibis = IbisCompanion.Build(root, true);
                root.AddComponent<VoiceTrigger>().line = "ibis_greet";
                GameObject bowl = Shapes.Root("Feeding bowl", view.root, Center(room) + offset + new Vector3(-1.4f, 0, -0.4f));
                GameObject dish = Props.Model("prop_feeding_bowl", bowl.transform);
                if (dish != null) Hide(Props.Child(dish, "Grain"), flag);
                else
                {
                    Shapes.Part(PrimitiveType.Cylinder, "Bowl", bowl.transform, new Vector3(0, 0.12f, 0), new Vector3(0.7f, 0.12f, 0.7f), Art.Stone());
                    GameObject grain = Shapes.Part(PrimitiveType.Sphere, "Grain", bowl.transform, new Vector3(0, 0.22f, 0), new Vector3(0.55f, 0.12f, 0.55f), Art.Grain());
                    Hide(grain, flag);
                }
                collider.center = new Vector3(0, 0.8f, 0);
                collider.size = new Vector3(0.9f, 1.6f, 1.2f);
                break;
            }

            case "ring":
            {
                GameObject post = Props.Model("prop_ring", t);
                if (post != null)
                {
                    Hide(Props.Child(post, "Rope"), flag);
                    collider.center = new Vector3(0, 0.9f, 0);
                    collider.size = new Vector3(0.8f, 1.8f, 0.8f);
                    break;
                }
                Shapes.Part(PrimitiveType.Cube, "Post", t, new Vector3(0, 0.8f, 0), new Vector3(0.4f, 1.6f, 0.4f), Art.Stone());
                Shapes.Part(PrimitiveType.Cylinder, "Ring", t, new Vector3(0, 1.4f, 0.25f), new Vector3(0.45f, 0.03f, 0.45f), Art.Bronze(), false, new Vector3(90, 0, 0));
                GameObject coil = Shapes.Root("Tied rope", t, new Vector3(0, 0, 0.5f));
                for (int i = 0; i < 4; i++)
                    Shapes.Part(PrimitiveType.Cylinder, "Coil", coil.transform, new Vector3(0, 0.03f + i * 0.05f, 0), new Vector3(0.5f, 0.025f, 0.5f), Art.Rope());
                Shapes.Part(PrimitiveType.Cylinder, "Line", coil.transform, new Vector3(0, 0.8f, -0.12f), new Vector3(0.04f, 0.65f, 0.04f), Art.Rope(), false, new Vector3(-20, 0, 0));
                Hide(coil, flag);
                collider.center = new Vector3(0, 0.9f, 0);
                collider.size = new Vector3(0.8f, 1.8f, 0.8f);
                break;
            }

            case "tablet":
                if (Props.Model("prop_tablet", t) != null)
                    Shapes.Part(PrimitiveType.Cube, "Inscription", t, new Vector3(0, 1.1f, 0.165f), new Vector3(1.8f, 0.6f, 0.02f), Art.Frieze(room.art, 1));
                else
                {
                    Shapes.Part(PrimitiveType.Cube, "Slab", t, new Vector3(0, 1.1f, 0), new Vector3(2f, 1.8f, 0.3f), Art.DarkStone());
                    Shapes.Part(PrimitiveType.Cube, "Inscription", t, new Vector3(0, 1.1f, 0.16f), new Vector3(1.8f, 0.6f, 0.02f), Art.Frieze(room.art, 1));
                    Shapes.Part(PrimitiveType.Cube, "Cap", t, new Vector3(0, 2.05f, 0), new Vector3(2.2f, 0.12f, 0.4f), Art.Gold());
                    Shapes.Part(PrimitiveType.Cube, "Foot", t, new Vector3(0, 0.1f, 0), new Vector3(2.4f, 0.2f, 0.6f), Art.Stone());
                }
                collider.center = new Vector3(0, 1.1f, 0);
                collider.size = new Vector3(2.2f, 2.2f, 0.6f);
                break;

            case "gate":
                // Light beyond the gate, hidden until the leaves slide apart.
                if (LevelLoader.Load(level.number + 1) == null)
                    Shapes.Part(PrimitiveType.Cube, "Light beyond", t, new Vector3(0, 2.8f, -1.75f), new Vector3(3.8f, 5.4f, 0.1f), Art.Glow(new Color(1f, 0.85f, 0.55f), 3f));
                view.gateLeft = GateLeaf("Gate left", t, new Vector3(-1f, 0, -1.5f));
                view.gateRight = GateLeaf("Gate right", t, new Vector3(1f, 0, -1.5f));
                TombDetails.Doorway(t, Vector3.back, Vector3.right, new Vector3(0, 0, -1.36f), 4f, 5.6f, false);
                for (int i = 0; i < level.relics.Length; i++)
                {
                    Vector3 spot = i == 1 ? new Vector3(0, 0, 4.5f) : new Vector3(i == 0 ? -3.6f : 3.6f, 0, .8f);
                    var plinth = Shapes.Root("Hollow " + i, t, spot);
                    TombDetails.Pedestal(plinth.transform, false, false);
                    plinth.transform.localScale = new Vector3(1.08f, 1.48f, 1.08f);
                    var block = plinth.AddComponent<BoxCollider>();
                    block.center = Vector3.up * .305f;
                    block.size = new Vector3(.53f, .61f, .53f);
                    view.offerings.Add(new OfferingSeal(t,level.relics[i],spot + Vector3.up * 1.317f,1f));
                }
                Shapes.Brazier(t, new Vector3(-2.6f, 0, 0.3f), 12f);
                Shapes.Brazier(t, new Vector3(2.6f, 0, 0.3f), 12f);
                collider.center = new Vector3(0, 2.8f, -1.5f);
                collider.size = new Vector3(4.4f, 5.6f, 0.6f);
                break;
        }
    }

    // Both leaves slide behind the wall when the gate opens.
    static Transform GateLeaf(string name, Transform parent, Vector3 position)
    {
        GameObject leaf = Shapes.Root(name, parent, position);
        Shapes.Part(PrimitiveType.Cube, "Slab", leaf.transform, new Vector3(0, 2.8f, 0), new Vector3(2f, 5.6f, 0.4f), Art.DarkStone());
        TombDetails.DoorFace(leaf.transform, position.x > 0f);
        return leaf.transform;
    }

    // Hides an object until a flag is set.
    public static void Hide(GameObject target, string flag)
    {
        if (target == null) return;
        FlagReactor reactor = target.AddComponent<FlagReactor>();
        reactor.flag = flag;
        reactor.effect = FlagEffect.Appear;
        reactor.SetVisible(false);
    }

    // ----- Items, ankhs and Mummies -----

    static bool IsRelic(string item, LevelData level) => System.Array.IndexOf(level.relics, item) >= 0;

    public static GameObject PlaceItem(string item, RoomData room, Transform parent) => PlaceItemAt(item, NextSpot(room), parent);

    // "plinth": items placed in the level stand on a small stone plinth; things that
    // spill from a broken jar lie on the floor.
    public static GameObject PlaceItemAt(string item, Vector3 position, Transform parent, bool plinth = true)
    {
        GameObject root = Shapes.Root("Item " + item, parent, position);
        bool relic = GameController.Instance != null && GameController.Instance.Level != null && IsRelic(item, GameController.Instance.Level);
        bool starter = item == "lamp" || item == "bronze khopesh";
        if (plinth) TombDetails.Pedestal(root.transform, relic, starter);
        GameObject model = Shapes.ItemModel(item, root.transform);
        model.transform.localPosition = new Vector3(0, plinth ? .63f :
            item=="coin chest" ? .002f : item=="golden idol" ? .03f : .15f, 0);
        if (plinth && (relic || item == "lamp")) model.transform.localScale *= 1.32f;
        model.AddComponent<Hover>().FaceExplorer = relic;
        if (relic)
            foreach (var piece in model.GetComponentsInChildren<Renderer>(true))
                piece.renderingLayerMask = Atmosphere.RelicLayer;

        NetIds.Tag(root);
        Interactable pickup = root.AddComponent<Interactable>();
        pickup.kind = InteractKind.Item;
        pickup.itemName = item;
        pickup.label = Capitalise(item);
        BoxCollider collider = root.AddComponent<BoxCollider>();
        bool chest=item=="coin chest";
        collider.center = new Vector3(0, chest ? .32f : .6f, 0);
        collider.size = chest ? new Vector3(.88f,.64f,.55f) : new Vector3(.7f,1.2f,.7f);

        // A faint golden glow helps the player spot relics in the dark.
        if (relic)
            Atmosphere.Bounce(root.transform, new Vector3(-0.28f, 1.25f, -0.22f), new Color(1f, 0.81f, 0.47f), 2.3f, 0.18f);
        else if (plinth && starter)
            Atmosphere.Bounce(root.transform, new Vector3(.21f, 1.4f, -.22f), new Color(1f, .77f, .37f), 2.7f, .35f);
        else if (plinth && QuestItems.Required(GameController.Instance?.Level, item))
            Atmosphere.Bounce(root.transform, new Vector3(.18f, 1.21f, -.15f), new Color(.55f, .82f, 1f), 2f, .28f);
        return root;
    }

    static void PlaceAnkh(RoomData room, Transform parent) => HideAnkhInJar(NextSpot(room), parent);

    // Version 2.17: healing is no longer left lying in the open. The level's ankhs are sealed
    // inside clay jars with a gold seal on the lid; strike or shoot the jar to free the ankh.
    // (Ordinary jars may still hold healing herbs.) Without the jar model, the ankh is placed
    // in the open as before.
    public static void HideAnkhInJar(Vector3 position, Transform parent)
    {
        GameObject jar = Shapes.Jar(parent, position, 0.95f);
        Breakable breakable = jar != null ? jar.GetComponent<Breakable>() : null;
        if (breakable == null) { if (jar != null) Object.Destroy(jar); PlaceAnkhAt(position, parent); return; }
        breakable.holds = "ankh";
        Shapes.Part(PrimitiveType.Sphere, "Gold seal", jar.transform, new Vector3(0, 0.98f, 0), new Vector3(0.16f, 0.06f, 0.16f), Art.Gold());
    }

    // An item that is not numbered for co-op and saving (placed or spilled after the level's
    // numbered things, so older saves keep the same numbers for everything else).
    public static GameObject PlaceUntagged(string item, Vector3 position, Transform parent, bool plinth = true)
    {
        bool building = NetIds.Building;
        NetIds.Building = false;
        GameObject thing = PlaceItemAt(item, position, parent, plinth);
        NetIds.Building = building;
        return thing;
    }

    public static GameObject PlaceAnkhAt(Vector3 position, Transform parent)
    {
        GameObject root = Shapes.Root("Ankh", parent, position);
        GameObject model = Shapes.ItemModel("ankh", root.transform);
        model.transform.localPosition = new Vector3(0, 0.3f, 0);
        model.AddComponent<Hover>();
        Interactable pickup = root.AddComponent<Interactable>();
        pickup.kind = InteractKind.Ankh;
        pickup.label = "Healing ankh";
        SphereCollider collider = root.AddComponent<SphereCollider>();
        collider.center = new Vector3(0, 0.7f, 0);
        collider.radius = 0.5f;
        AddGlow(root.transform, new Color(1f, 0.8f, 0.4f), 2.5f);
        NetIds.Tag(root);
        return root;
    }

    static void PlaceMummy(RoomData room, Transform parent, float strength)
    {
        Vector3 spot = NextSpot(room);
        Vector3 toCenter = (Center(room) - spot).normalized;
        Shapes.Sarcophagus(parent, spot, Quaternion.LookRotation(toCenter).eulerAngles.y);
        Vector3 side = Vector3.Cross(Vector3.up, toCenter) * 1.3f;
        Mummy.Spawn(spot + side + toCenter * 0.8f, parent, room.id, strength);
    }

    public static void AddGlow(Transform parent, Color color, float range)
    {
        GameObject glow = Shapes.Root("Glow", parent, new Vector3(0, 1f, 0));
        Atmosphere.PointLight(glow, color, range, 2f, false);
    }

    public static string Capitalise(string text) =>
        string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
}
