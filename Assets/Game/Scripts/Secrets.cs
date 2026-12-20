// Secrets.cs
// Hidden chambers. Each level has two secret coin chambers, and Levels 1 to 5
// also have a golden idol chamber. They lie behind false walls in rooms on the
// pyramid's outer edge: the only clue is a faint crack in the stone. Pushing
// the wall (E) or striking it with a weapon slides it into the floor.
// Hidden chambers never appear on the map.
//
// Which walls hide chambers changes with each expedition (the layout seed).
//
// Version 2.17: the lit hand lamp finds them. Within a few metres of a false wall the lamp's
// flame catches the draught through the crack: the crack shows from further away in lamplight
// gold, and the first time it happens on a wall the explorer is told. Hidden chambers are
// never in the starting room and never on the way to the gate, so they are always optional.

using System.Collections.Generic;
using UnityEngine;

public class SecretPlan
{
    public string room;        // Room whose wall hides the chamber.
    public string side;        // Wall: north, south, east or west.
    public float offset;       // Metres along the wall from its centre.
    public bool idol;          // A golden idol chamber instead of a coin chamber.
    public string kind = "coins";   // coins, idol, dungeon (stairs down) water (flooded grotto) or summit.
    public string passageTo;        // For a chamber off a passage: the room the passage leads to (room is where it starts).
    public bool inCorridor;    // Behind a passage wall instead of a room wall.
    public Vector3 origin;     // Middle of the wall opening at floor height (in the wall's thickness).
    public Vector3 outward;    // From the room or passage into the chamber.

    public bool Collection => kind is "healer" or "scribe" or "jeweller" or "outfitter";
    public bool Hidden => kind == "coins" || kind == "idol" || Collection;
    public float Width => Hidden ? Secrets.OpeningWidth : Underworld.ArchWidth;
    public float Height => Hidden ? Secrets.OpeningHeight : Underworld.ArchHeight;
}

public static class Secrets
{
    internal static bool HasGrotto(int level) => level is 1 or 3 or 5;
    public const int CoinRoomsPerLevel = 2;
    public const int CoinsPerRoom = 5;
    public const int IdolLevels = 5;                       // Levels 1 to 5 each have an idol.
    public const int ShotgunLevel = 2;                     // Version 2.6: the hidden armoury with the shotgun.
    public const int TotalCoins = 6 * CoinRoomsPerLevel * CoinsPerRoom;   // 60 coins in all.
    public const float OpeningWidth = 2f, OpeningHeight = 2.6f, Depth = 5f;

    public static readonly List<Bounds> Chambers = new List<Bounds>();   // Kept off the map.

    // Picks the walls for this level's hidden chambers: outer walls with no doorway.
    public static List<SecretPlan> Plan(LevelData level, int seed)
    {
        Chambers.Clear();
        bool niches = false;
        foreach (HotspotData hotspot in level.hotspots) if (hotspot.kind == "niche") niches = true;

        // Any wall without a doorway may hide something, if there is solid rock behind it.
        List<SecretPlan> candidates = new List<SecretPlan>();
        foreach (RoomData room in level.rooms)
            foreach (string side in new[] { "north", "south", "east", "west" })
            {
                if (Layout.DoorsOn(room.id, side).Count > 0) continue;
                if (room.id == "gate" && side == "north" && niches) continue;
                if (Portal.SideFor(level, room.id) == side) continue;      // The stair to the portal goes here.
                if (room.lit) continue;
                if (room == level.rooms[0]) continue;                       // Version 2.14.1: nothing hidden in the starting room.
                candidates.Add(new SecretPlan { room = room.id, side = side });
            }
        System.Random random = new System.Random(seed + level.number * 131);
        for (int i = candidates.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (candidates[i], candidates[j]) = (candidates[j], candidates[i]); }

        // First the open places (a dungeon on even levels, a flooded grotto on odd ones),
        // then the hidden coin chambers and the idol shrine.
        // A coin chamber may already be hidden behind a passage wall (see Layout.cs).
        List<SecretPlan> plan = new List<SecretPlan>(Layout.CorridorSecrets);
        List<string> kinds = new List<string>();
        kinds.Add(HasGrotto(level.number) ? "water" : "dungeon");
        for (int i = plan.Count; i < CoinRoomsPerLevel; i++) kinds.Add("coins");
        if (level.number <= IdolLevels) kinds.Add("idol");
        // Add to the end so every pre-existing wall keeps its side and random offset.
        // All six pairings appear in a full expedition.
        var pair = level.number switch
        {
            1 => ("healer", "outfitter"), 2 => ("scribe", "jeweller"),
            3 => ("outfitter", "scribe"), 4 => ("jeweller", "healer"),
            5 => ("healer", "scribe"), _ => ("jeweller", "outfitter")
        };
        kinds.Add(pair.Item1);
        kinds.Add(pair.Item2);

        HashSet<string> used = new HashSet<string>();
        foreach (string kind in kinds)
            foreach (SecretPlan candidate in candidates)
            {
                if (used.Contains(candidate.room + ":" + candidate.side)) continue;
                RoomData room = LevelLoader.FindRoom(level, candidate.room);
                bool open = kind == "dungeon" || kind == "water";
                bool collection = !open && kind != "coins" && kind != "idol";
                if (collection && (room.id == "gate" || plan.Exists(p => p.room == room.id && !p.inCorridor)
                    || System.Array.Exists(level.hotspots, h => h.room == room.id && h.slot == candidate.side.Substring(0, 1)))) continue;
                if (open && Mathf.Abs(room.floor) > 0.01f) continue;     // Dungeons and grottos only below ground-level rooms.
                Vector3 outward = Out(candidate.side);
                Vector3 along = new Vector3(Mathf.Abs(outward.z), 0, Mathf.Abs(outward.x));
                float inner = candidate.side == "north" || candidate.side == "south" ? room.depth / 2f : room.width / 2f;
                float wallLength = candidate.side == "north" || candidate.side == "south" ? room.width : room.depth;
                // Open archways sit near the middle of the wall; hidden doors toward one end.
                float offset = collection ? 0 : (random.Next(2) == 0 ? -1 : 1) * wallLength * (open ? 0.12f : 0.27f);
                Vector3 face = WorldBuilder.Center(room) + outward * (inner + 1f) + along * offset;
                float reach = kind == "dungeon" ? 30f : kind == "water" ? 33f : Depth + 1.5f;
                float half = kind == "dungeon" ? 9f : kind == "water" ? 6f : 3.5f;
                Vector3 cornerA = face - along * half, cornerB = face + outward * reach + along * half;
                // The first metre beyond the wall is this room's own margin (always taken),
                // so the rock is checked from just past it.
                if (!Layout.Free(cornerA + outward * 1.1f, cornerB)) continue;
                Layout.Reserve(cornerA, cornerB);
                used.Add(candidate.room + ":" + candidate.side);
                plan.Add(new SecretPlan
                {
                    room = candidate.room, side = candidate.side, offset = offset, kind = kind, idol = kind == "idol",
                    origin = face - outward * 0.5f, outward = outward,
                });
                break;
            }
        // Fit the open climb last. Older saves keep exactly the same secrets.
        if (level.number == 6)
        {
            kinds.Add("summit");
            SecretPlan climb = GoldenSummit.FindClimb(level,candidates,plan);
            if (climb != null) plan.Add(climb);
            else Debug.LogError("No clear ascent to the Golden Summit");
        }
        // Report what was placed, so a crowded level that loses a chamber is noticed.
        List<string> placed = new List<string>();
        foreach (SecretPlan secret in plan) placed.Add(secret.kind + (secret.inCorridor ? " (passage)" : " in " + secret.room));
        Debug.Log("[Secrets] Level " + level.number + ": wanted " + string.Join(", ", kinds) + "; placed " + string.Join(", ", placed));
        return plan;
    }

    public static SecretPlan Find(List<SecretPlan> plan, string room, string side)
    {
        foreach (SecretPlan secret in plan) if (secret.room == room && secret.side == side) return secret;
        return null;
    }

    static string Opposite(string d) => d == "north" ? "south" : d == "south" ? "north" : d == "east" ? "west" : "east";

    internal static Vector3 Out(string side) => side == "north" ? Vector3.forward : side == "south" ? Vector3.back : side == "east" ? Vector3.right : Vector3.left;

    // Where the false wall stands (inner face of the room wall), for keeping furniture clear.
    public static Vector3 EntranceSpot(RoomData room, SecretPlan secret)
    {
        Vector3 outward = Out(secret.side);
        Vector3 along = new Vector3(Mathf.Abs(outward.z), 0, Mathf.Abs(outward.x));
        float inner = secret.side == "north" || secret.side == "south" ? room.depth / 2f : room.width / 2f;
        return WorldBuilder.Center(room) + outward * (inner - 1f) + along * secret.offset;
    }

    // Builds the false wall in the room wall's gap, and the chamber behind it.
    public static void BuildChamber(RoomData room, SecretPlan secret, Transform parent, float wallThickness, bool tribute = false)
    {
        Vector3 outward = secret.outward;
        Transform root = Shapes.Root("Hidden chamber", parent, secret.origin).transform;
        root.rotation = Quaternion.LookRotation(outward);    // Local +Z points into the chamber.

        // The false wall: the same carved stone, with a hairline crack as the only hint.
        GameObject slab = Shapes.Root("False wall", root, Vector3.zero);
        slab.transform.localRotation = Quaternion.identity;
        // The same stone as the wall around it, so it only gives itself away up close.
        var centre = new Vector3(0, OpeningHeight / 2f, 0);
        var size = new Vector3(OpeningWidth, OpeningHeight, wallThickness);
        var stone = new PassageStone.Builder(slab.transform,
            secret.inCorridor ? null : WorldBuilder.WallSurface(room, secret.side));
        stone.Wall(centre, size, 0);
        stone.Finish();
        // Tiny, uneven mineral deposits sit flush with the same stone as the lintel.
        // They take the lamp's actual light, without revealing the entrance across a room.
        Material mineral = Art.Plain("ochre seam", new Color(.31f, .195f, .106f), 0f, .04f);
        for (int i = 0; i < 5; i++)
        {
            float h = .19f - .028f * i + (i % 2) * .038f;
            var stain = Shapes.Part(PrimitiveType.Sphere, "Crack", slab.transform,
                new Vector3(-OpeningWidth * .5f + .024f + .018f * i, OpeningHeight - h * .5f - .02f,
                    -wallThickness * .5f - .002f), new Vector3(.027f, h, .007f), mineral);
            stain.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Material crack = Art.Plain("crack", new Color(0.16f, 0.11f, 0.07f), 0f, 0.1f);
        Shapes.Part(PrimitiveType.Cube, "Crack", slab.transform, new Vector3(-OpeningWidth / 2f + 0.02f, OpeningHeight / 2f, -wallThickness / 2f - 0.004f), new Vector3(0.006f, OpeningHeight, 0.006f), crack);
        Shapes.Part(PrimitiveType.Cube, "Crack", slab.transform, new Vector3(OpeningWidth / 2f - 0.02f, OpeningHeight / 2f, -wallThickness / 2f - 0.004f), new Vector3(0.006f, OpeningHeight, 0.006f), crack);
        Shapes.Part(PrimitiveType.Cube, "Crack", slab.transform, new Vector3(0, OpeningHeight - 0.02f, -wallThickness / 2f - 0.004f), new Vector3(OpeningWidth, 0.006f, 0.006f), crack);
        HiddenWall hidden = slab.AddComponent<HiddenWall>();
        hidden.idol = secret.idol;
        hidden.faceZ = -wallThickness / 2f - 0.35f;      // Just in front of the room-side face.
        NetIds.Tag(slab);

        // The chamber: floor, ceiling and painted walls.
        float width = 4f, height = 3.2f;
        Vector3 c = new Vector3(0, 0, wallThickness / 2f + Depth / 2f);
        Material paint = Art.Carving(secret.kind switch
        {
            "idol" or "jeweller" => "Aswan", "scribe" or "outfitter" => "Registry", _ => "BlueFaience"
        }, Vector2.one);
        Shapes.Part(PrimitiveType.Cube, "Floor", root, c + new Vector3(0, -0.25f, 0), new Vector3(width + 2, 0.5f, Depth + 0.2f), Art.Floor(new Vector2(1, 1)), true);
        Shapes.Part(PrimitiveType.Cube, "Ceiling", root, c + new Vector3(0, height + 0.25f, 0), new Vector3(width + 2, 0.5f, Depth + 0.2f), Art.Carving("Nut", Vector2.one), true);
        Shapes.Part(PrimitiveType.Cube, "Back", root, c + new Vector3(0, height / 2f, Depth / 2f + 0.5f), new Vector3(width + 2, height, 1f), paint, true);
        Shapes.Part(PrimitiveType.Cube, "Left", root, c + new Vector3(-width / 2f - 0.5f, height / 2f, 0), new Vector3(1f, height, Depth), paint, true);
        Shapes.Part(PrimitiveType.Cube, "Right", root, c + new Vector3(width / 2f + 0.5f, height / 2f, 0), new Vector3(1f, height, Depth), paint, true);

        // Light the offerings from an actual suspended lamp. Low fill on the
        // back wall keeps a silhouette against the cool painted relief.
        float lampHeight = tribute ? 2.8f : 2.53f;
        GameObject glow = Shapes.Root("Treasury flame", root, c + new Vector3(0, lampHeight, .23f));
        Atmosphere.PointLight(glow, new Color(1f, .75f, .44f), 5.6f, 2.19f, false);
        Firelight.HangingBowl(glow.transform, height - lampHeight, .76f);
        glow.AddComponent<Flicker>();
        Color wash = secret.kind switch
        {
            "healer" => new Color(.22f, 1f, .63f), "jeweller" => new Color(1f, .52f, .19f),
            "scribe" => new Color(.44f, .52f, 1f), "outfitter" => new Color(1f, .8f, .46f),
            _ => new Color(.3f, .7f, 1f)
        };
        if (tribute) wash = new Color(1, .8f, .53f);
        Atmosphere.Bounce(root, c + new Vector3(0, 1.62f, 1.8f), wash, 3.5f, secret.Collection ? 1.8f : .68f);

        Vector3 world(Vector3 local) => root.TransformPoint(local);
        Bounds bounds = new Bounds(world(c + Vector3.up * 1.5f), Vector3.zero);
        bounds.Encapsulate(world(c + new Vector3(-width / 2f, 0, -Depth / 2f)));
        bounds.Encapsulate(world(c + new Vector3(width / 2f, height, Depth / 2f)));
        Chambers.Add(bounds);
        if (tribute) QuestTribute.Mount(root, bounds, c.z + Depth / 2f);
        else
        {
            var relief = Shapes.Part(PrimitiveType.Quad, "Treasury relief", root,
                c + new Vector3(0, 1.84f, Depth / 2f - .02f), new Vector3(3.31f, 1.04f, 1f),
                secret.idol || secret.kind == "jeweller" ? Art.SunLintel() : Art.TempleBand(false, 3.31f, 1.04f));
            relief.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (secret.Collection)
        {
            // These are existing collectibles and counted supplies, never quest items.
            var (name, left, middle, right) = secret.kind switch
            {
                "healer" => ("House of Healing", "healing herbs", "healing potion", "isis knot"),
                "scribe" => ("Scribe’s Archive", "ushabti figurine", "book of the dead scroll", "eye of horus"),
                "jeweller" => ("Royal Jeweller’s Vault", "gold signet ring", "broad collar", "scarab amulet"),
                _ => ("Expedition Stores", "arrows", "scarab bombs", "fire flasks")
            };
            hidden.discovery = name;
            root.name = name;
            HiddenRoomArt.Dress(root, secret.kind);
            WorldBuilder.PlaceItemAt(left, world(new Vector3(-1.14f, 0, 3.65f)), parent);
            WorldBuilder.PlaceItemAt(middle, world(new Vector3(0, 0, 4.24f)), parent);
            WorldBuilder.PlaceItemAt(right, world(new Vector3(1.14f, 0, 3.65f)), parent);
            return;
        }
        if (secret.idol)
        {
            var stand = Shapes.Root("Offering stand", root, c + Vector3.forward);
            TombDetails.Pedestal(stand.transform, true, false);
            stand.transform.localScale = Vector3.one * (0.9f / .61f);
            var obstacle = stand.AddComponent<BoxCollider>();
            obstacle.center = new Vector3(0, .305f, 0);
            obstacle.size = new Vector3(.55f, .61f, .55f);
            GameObject idol = WorldBuilder.PlaceItemAt("golden idol", world(c + new Vector3(0, 0.9f, 1f)), parent, false);
            idol.transform.rotation = Quaternion.LookRotation(-outward);
            // Version 2.6: on Level 2 the idol shares its shrine with a hidden armoury:
            // a shotgun on a weapon rack against the left wall.
            if (GameController.Instance != null && GameController.Instance.Level != null && GameController.Instance.Level.number == ShotgunLevel)
            {
                Vector3 rack = c + new Vector3(-width / 2f + 0.35f, 0, 0.2f);
                Shapes.Part(PrimitiveType.Cube, "Rack", root, rack + new Vector3(0, 1.1f, 0), new Vector3(0.12f, 1.6f, 1.4f), Art.Wood(), true);
                Shapes.Part(PrimitiveType.Cube, "Rack shelf", root, rack + new Vector3(0.25f, 0.45f, 0), new Vector3(0.5f, 0.08f, 1.4f), Art.Wood(), true);
                GameObject gun = WorldBuilder.PlaceItemAt("shotgun", world(rack + new Vector3(0.3f, 0.5f, 0)), parent, false);
                gun.transform.rotation = Quaternion.LookRotation(root.TransformDirection(Vector3.forward), Vector3.up);
                GameObject gunGlow = Shapes.Root("Armoury glow", root, rack + new Vector3(0.8f, 1.6f, 0));
                Atmosphere.PointLight(gunGlow, new Color(0.7f, 0.85f, 1f), 4f, 3f, false);
            }
        }
        else
        {
            for (int i = 0; i < CoinsPerRoom; i++)
            {
                float a = (i - 2) * 0.75f;
                WorldBuilder.PlaceItemAt("gold coin " + (i + 1), world(c + new Vector3(a, 0, 0.6f + Mathf.Abs(i - 2) * 0.35f)), parent);
            }
        }
        // Version 2.8: a chest of coins in every hidden chamber, to spend at the trader's stall.
        GameObject chest = WorldBuilder.PlaceItemAt("coin chest", world(c + new Vector3(secret.idol ? 1.2f : 0f, 0, 2.1f)), parent, false);
        chest.transform.rotation = Quaternion.LookRotation(root.TransformDirection(Vector3.back), Vector3.up);
        Hover bob = chest.GetComponentInChildren<Hover>();
        if (bob != null) Object.Destroy(bob);      // A chest sits still on the floor.
        Shapes.Jar(root, c + new Vector3(-1.5f, 0, 2f), 0.9f);
        Shapes.Jar(root, c + new Vector3(1.5f, 0, 2f), 0.8f);

    }

    public static bool InsideAChamber(Vector3 point)
    {
        foreach (Bounds chamber in Chambers) if (chamber.Contains(point)) return true;
        return false;
    }
}

// A false wall. It opens when pushed or struck, and stays open.
public class HiddenWall : MonoBehaviour
{
    public bool idol;
    internal string discovery;
    internal FloodTreasury vault;
    bool opening;
    float sunk;
    Renderer[] cracks;
    bool told;            // The explorer has been told about this wall's draught.
    public float faceZ = -0.6f;   // Local z just in front of the wall's room-side face.

    public const float NearDistance = 3.2f;     // The cracks show this close without a light.
    public const float LampDistance = 7f;       // With the lamp lit, from this far, without giving away the opening.

    // The hairline cracks only show within a few steps of the wall, or further with the lamp lit.
    void LateUpdate()
    {
        if (vault != null) return;
        if (cracks == null)
        {
            List<Renderer> found = new List<Renderer>();
            foreach (Renderer part in GetComponentsInChildren<Renderer>()) if (part.name == "Crack") found.Add(part);
            cracks = found.ToArray();
        }
        GameController game = GameController.Instance;
        if (game == null || game.Player == null || game.State == null) return;
        float distance = Vector3.Distance(game.Player.transform.position, transform.position);
        bool lamp = game.State.lampOn && game.State.Has("lamp") && !opening;
        bool lampFinds = lamp && distance < LampDistance;
        bool show = distance < NearDistance || lampFinds;
        foreach (Renderer crack in cracks) if (crack != null && crack.enabled != show) crack.enabled = show;
        if (lampFinds && !told && distance < 2.65f && Settings.Current.autoHints)
        {
            told = true;
            game.Say("The flame leans toward a draught between the stones.");
        }
    }

    public void Open(bool fromPartner = false)
    {
        if (opening) return;
        if (!fromPartner && vault != null && vault.Guarded)
        {
            GameController.Instance.Say("The seal resists. Defeat both eels in this pool.",true);
            return;
        }
        if (vault != null) GetComponent<Interactable>().enabled = false;
        opening = true;
        if (!fromPartner) { int id = NetIds.IdOf(gameObject); if (id != 0) { NetIds.OpenedWalls.Add(id); Coop.Send("WALL", id); } }
        Sound.PlayAt("door_grind", transform.position + Vector3.up, 1f, 0.05f);
        if (discovery != null)
        {
            GameController.Instance.Banner(discovery.ToUpperInvariant(), "Hidden chamber discovered");
            GameController.Instance.Say("The wall slides down to reveal the " + discovery + ".", true);
        }
        else GameController.Instance.Say(idol ? "The wall grinds away... a gleam of gold in the dark. A hidden shrine!" : "The wall grinds away. A hidden chamber!", true);
        GameController.Instance.SaveSoon();
        GameController.Instance.Shake(0.15f);
    }

    void Update()
    {
        if (!opening || sunk >= Secrets.OpeningHeight + 0.1f) return;
        float step = Time.deltaTime * 1.2f;
        sunk += step;
        transform.position += Vector3.down * step;
        if (sunk >= Secrets.OpeningHeight + 0.1f) gameObject.SetActive(false);
    }
}
