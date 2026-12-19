using System.Collections.Generic;
using UnityEngine;

// Personal finds use stable keys, never pickup indices. Neither a partner
// nor a full satchel can make the other explorer lose a weapon.
internal sealed class ExpeditionCache : MonoBehaviour
{
    // Each floor has a gunner, a lost surveyor and a porter. All three
    // locations are in the accessible part of the level. Existing authored
    // pickups, hidden armoury and trader stock are additional sources.
    internal static readonly (string room, string gear)[][] Trails =
    {
        new[] { ("hub","pistol"), ("west","scarabbomb"), ("x-store","axe") },
        new[] { ("east","shotgun"), ("study","flask"), ("x-store","bow") },
        new[] { ("west","shotgun"), ("study","dynamite"), ("x-store","bow") },
        new[] { ("x-store","shotgun"), ("west","bow"), ("east","axe") },
        new[] { ("study","pistol"), ("west","axe"), ("east","bow") },
        new[] { ("east","shotgun"), ("study","dynamite"), ("x-store","pistol") }
    };

    internal static string Hint(GameController game, string id)
    {
        foreach (var cache in game.View.caches)
            if (cache && cache.Gear == id && cache.Target && cache.Target.isActiveAndEnabled)
                return "Search the fallen explorer in " + LevelLoader.FindRoom(game.Level, cache.Room).name + ".";
        foreach (var item in Interactable.Active)
            if (item && item.kind == InteractKind.Item && Weapons.FromItem(item.itemName) == id &&
                item.transform.IsChildOf(game.View.root))
                return "Look in " + QuestItems.Location(game.Level, item.transform.position) + ".";
        for (int i = game.Level.number; i < Trails.Length; i++)
            foreach (var (_, gear) in Trails[i])
                if (gear == id) return "Search fallen explorers on floor " + (i + 1) + " or visit the trader’s Weapons shelf.";
        return "Available on the Weapons shelf at the trader’s stall.";
    }

    internal string Key { get; private set; }
    internal string Room { get; private set; }
    internal string Gear { get; private set; }
    internal bool Tomb => lid;
    internal bool Stocked { get; private set; }
    internal Interactable Target { get; private set; }
    Transform lid;
    Vector3 closed;
    Quaternion closedTurn;
    const float FullTravel = .44f;
    float openSide = -1, travel;
    GameObject contents;
    float lift;

    internal static void Build(LevelData level, LevelView view, int seed, System.Func<string,List<Vector3>> taken)
    {
        var state = GameController.Instance.State;
        var tombs = view.root.GetComponentsInChildren<ExpeditionCache>();
        // Also query the newly placed masonry when restoring an open tomb.
        Physics.SyncTransforms();
        int start = new System.Random(seed ^ 0x58312).Next(2);
        for (int i = 0; i < tombs.Length; i++)
        {
            var tomb = tombs[i];
            tomb.Key = level.number + "/" + WorldKeys.ObjectKey(NetIds.IdOf(tomb.gameObject));
            // Difficulty can leave a floor with just one sarcophagus.
            tomb.Stocked = tombs.Length == 1 || (i + start) % 2 == 0;
            tomb.Prepare(state);
        }

        var plan = Trails[level.number - 1];
        for (int i = 0; i < plan.Length; i++)
        {
            var (roomId, gear) = plan[i];
            RoomData room = LevelLoader.FindRoom(level, roomId);
            if (room == null) continue;
            var keepClear = new List<Vector3>(taken(roomId));
            foreach (var chest in view.supplies.Chests)
                if (chest.room == roomId) keepClear.Add(chest.target.transform.position);
            if (view.trick?.block) keepClear.Add(view.trick.block.position);
            var (spot, facing) = AtWall(room, keepClear, seed + 349 * i);
            var root = Shapes.Root("Lost explorer " + roomId, view.root, spot);
            root.transform.rotation = facing;
            var cache = root.AddComponent<ExpeditionCache>();
            cache.Room = roomId;
            cache.Key = level.number + "/expedition/" + roomId;
            cache.Gear = gear;
            cache.Stocked = true;
            bool surveyor = i == 1;
            Models.Spawn(surveyor ? "fallen_surveyor" : "fallen_sentry", root.transform, Vector3.zero);
            cache.contents = Shapes.Root("Equipment", root.transform, Vector3.zero);
            var reward = cache.contents.transform;
            var model = gear switch
            {
                "flask" => Shapes.ItemModel("fire flasks", reward),
                "scarabbomb" => Shapes.ItemModel("scarab bomb", reward),
                "shotgun" => Shapes.ItemModel("shotgun", reward),
                _ => Models.Spawn(Weapons.Get(gear).model, reward, Vector3.zero)
            };
            if (model) RestAgainstWall(model, reward, gear, surveyor);
            if (Weapons.IsGun(gear)) Cartridges(reward, gear);
            var box = root.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0,.52f,.44f);
            box.size = new Vector3(1.58f,1.04f,1.20f);
            cache.Prepare(state);
        }
        view.caches = view.root.GetComponentsInChildren<ExpeditionCache>();
    }

    static (Vector3, Quaternion) AtWall(RoomData room, List<Vector3> occupied, int seed)
    {
        var centre = WorldBuilder.Center(room);
        float best = float.NegativeInfinity;
        var pos = centre;
        var facing = Quaternion.identity;
        var roll = new System.Random(seed);
        foreach (var side in new[] { "north", "east", "west", "south" })
        {
            var normal = Layout.Out(side);
            var along = Layout.Along(side);
            float reach = (normal.x == 0 ? room.depth : room.width) * .5f;
            float edge = (normal.x == 0 ? room.width : room.depth) * .5f - (room.chamfered ? 3.2f : 1.35f);
            Quaternion rotation = Quaternion.LookRotation(-normal);
            for (float offset = -edge; offset <= edge; offset += .42f)
            {
                bool clear = true;
                foreach (var door in Layout.DoorsOn(room.id, side))
                    if (Mathf.Abs(door.offset - offset) < 2.52f) clear = false;
                var anchor = centre + normal * (reach - .24f) + along * offset;
                foreach (var secret in WorldBuilder.SecretPlans)
                    if (!secret.inCorridor && secret.room == room.id && secret.side == side &&
                        Mathf.Abs(Vector3.Dot(anchor - secret.origin, along)) < secret.Width * .5f + 1.07f) clear = false;
                if (!clear) continue;
                var location = anchor - normal * .44f;
                float score = 7;
                foreach (var other in occupied)
                    score = Mathf.Min(score, (location - other).sqrMagnitude);
                score += (float)roll.NextDouble() * 1.4f;
                // Prefer clean, reachable wall and floor over a wider gap in
                // the decor list. No solid colliders are added to the route.
                if (Physics.CheckBox(location + Vector3.up * .535f, new Vector3(.78f, .495f, .61f),
                    rotation, ~0, QueryTriggerInteraction.Ignore)) score -= 50;
                var stand = location - normal * 1.27f;
                if (Physics.CheckCapsule(stand + Vector3.up * .39f,stand + Vector3.up * 1.5f,.34f,
                    ~0, QueryTriggerInteraction.Ignore)) score -= 30;
                if (score > best) { best = score; pos = anchor; facing = rotation; }
            }
        }
        return (pos, facing);
    }

    static void RestAgainstWall(GameObject weapon, Transform local, string gear, bool surveyor)
    {
        var t = weapon.transform;
        bool longGun = gear == "shotgun";
        bool stick = gear == "axe";
        if (longGun) t.localRotation = Quaternion.Euler(-73, 0, -12);
        else if (gear == "pistol") t.localRotation = Quaternion.Euler(3, 15, 87);
        else if (stick) t.localRotation = Quaternion.Euler(-12, 0, 14);
        else if (gear == "bow") t.localRotation = Quaternion.Euler(-12, 30, -9);
        var pieces = weapon.GetComponentsInChildren<Renderer>();
        if (pieces.Length == 0) return;
        Bounds bounds = pieces[0].bounds;
        foreach (var piece in pieces) bounds.Encapsulate(piece.bounds);
        var bottom = local.InverseTransformPoint(bounds.center - Vector3.up * bounds.extents.y);
        t.localPosition += new Vector3(surveyor ? .62f : .53f, .022f, longGun || stick ? .18f : .52f) - bottom;
    }

    static void Cartridges(Transform kit, string gear)
    {
        var box = Shapes.Root("Field ammunition",kit, new Vector3(-.53f,.071f,.46f)).transform;
        box.localRotation = Quaternion.Euler(0,14,-2);
        Shapes.Part(PrimitiveType.Cube,"Leather pouch",box,Vector3.zero,new Vector3(.25f,.13f,.157f),Art.Named("hide"));
        Shapes.Part(PrimitiveType.Cube,"Binding",box,Vector3.up*.043f,new Vector3(.257f,.018f,.164f),Art.Bronze());
        for (int i = 0; i < 5; i++)
        {
            var at = new Vector3((i-2)*.043f,.079f,.012f);
            Shapes.Part(PrimitiveType.Cylinder,"Round",box,at,new Vector3(.034f,.034f,.034f),gear == "shotgun" ? Art.Named("dyn_paper") : Art.Bronze());
            Shapes.Part(PrimitiveType.Cylinder,"Brass rim",box,at+Vector3.up*.035f,new Vector3(.038f,.007f,.038f),Art.Gold());
        }
    }

    internal static void TombAt(Transform root, Transform deck)
    {
        if (!deck) return;
        var cache = root.gameObject.AddComponent<ExpeditionCache>();
        cache.lid = deck;
        cache.closed = deck.localPosition;
        cache.closedTurn = deck.localRotation;
    }

    void Prepare(GameState state)
    {
        Target = gameObject.AddComponent<Interactable>();
        Target.kind = InteractKind.Cache;
        Target.label = Tomb ? "Sarcophagus" : "Fallen explorer";
        enabled = false;
        if (Tomb && state.searched.Contains(Key + "/right"))
        {
            Key += "/right";
            openSide = 1;
        }
        if (state.searched.Contains(Key)) Finish(false);
    }

    internal string Prompt(GameState state)
    {
        if (Tomb) return "Slide the sarcophagus lid";
        if (Weapons.IsGun(Gear) && state.weapons.Contains(Gear))
            return "Take " + Weapons.Get(Gear).display.ToLowerInvariant() + " ammunition";
        return "Take " + Weapons.Get(Gear).display.ToLowerInvariant() + (Weapons.IsGun(Gear) ? " and ammunition" : "") + " from explorer";
    }

    internal void Search(GameController game)
    {
        var state = game.State;
        if (!Target || !Target.isActiveAndEnabled || state.searched.Contains(Key)) return;
        if ((Tomb || Weapons.IsGun(Gear)) && PartnerTrade.AmmoPending)
        {
            game.Say("Finish the ammunition trade first.");
            return;
        }
        var loot = new List<string>(3);
        var pouch = state.ammo;
        if (Tomb)
        {
            if (Stocked) loot = pouch.Refill(false);
        }
        else
        {
            bool owned = state.weapons.Contains(Gear);
            if (!owned)
            {
                game.GiveWeapon(Gear);
                // A throwable and its charge are one find, unlike a gun and its rounds.
                if (Gear is not ("flask" or "dynamite" or "scarabbomb"))
                    loot.Add(Weapons.Get(Gear).display);
            }
            if (Weapons.IsGun(Gear))
            {
                int amount = Mathf.Min(Gear == "pistol" ? 15 : 6,
                    GunAmmo.Capacity(Gear) - pouch.Count(Gear));
                if (amount > 0 && pouch.Change(Gear, amount))
                {
                    string rounds = Gear == "shotgun" ? "Shells" : "Rounds";
                    if (owned) rounds = Gear switch
                    {
                        "shotgun" => "Shotgun shells",
                        _ => "Pistol rounds"
                    };
                    loot.Add(rounds + " +" + amount);
                }
            }
            else switch (Gear)
            {
                case "bow": state.arrows += 10; loot.Add("Arrows +10"); break;
                case "flask": state.flasks += 3; loot.Add("Fire flasks +3"); break;
                case "scarabbomb": state.scarabBombs += 2; loot.Add("Scarab bombs +2"); break;
                case "dynamite": state.dynamite += 2; loot.Add("Dynamite +2"); break;
                default:
                    if (owned) { game.GiveWeapon(Gear); loot.Add(Weapons.Get(Gear).display + " equipped"); }
                    break;
            }
        }
        if (Stocked && loot.Count == 0)
        {
            game.View.supplies.Report(game, Target.label, "Ammo pouch full. Come back later.");
            return;
        }
        if (Tomb)
        {
            float away = transform.InverseTransformPoint(game.Player.transform.position).x < 0 ? 1 : -1;
            PlanSlide(away);
            if (openSide > 0) Key += "/right";
        }
        state.searched.Add(Key);
        Finish(true);
        if (loot.Count == 0) game.View.supplies.Report(game, Target.label, "Only dust and old linen remain.");
        else game.View.supplies.Receipt(game, Target.label, loot);
        game.SaveSoon();
    }

    void Finish(bool animate)
    {
        Target.enabled = false;
        if (contents)
        {
            contents.SetActive(false);
            Target.Shape.enabled = false;
        }
        if (!lid) return;
        if (animate)
        {
            Sound.PlayAt("door_grind",transform.position,.45f,.06f);
            enabled = true;
        }
        else
        {
            // Preserve the key in old saves even when its preferred side now
            // meets a column. Only the visible slide needs correcting.
            PlanSlide(openSide);
            Slide(1);
        }
    }

    void Update()
    {
        lift = Mathf.Min(1,lift + Time.deltaTime * 1.05f);
        Slide(lift);
        if (lift >= 1) enabled = false;
    }

    // Check the swept strip beyond the closed lid's edge. Don't let a
    // passing character change the direction when a save is reloaded.
    bool Clear(float side, float width)
    {
        Vector3 centre = transform.TransformPoint(side * (.518f + width * .5f), .921f, 0);
        foreach (var other in Physics.OverlapBox(centre, new Vector3(width * .5f + .009f, .257f, 1.15f),
                     transform.rotation, ~0, QueryTriggerInteraction.Ignore))
        {
            if (other.transform.IsChildOf(transform) || other is CharacterController ||
                other.attachedRigidbody || other.GetComponentInParent<Mummy>() ||
                other.GetComponentInParent<RemoteExplorer>()) continue;
            return false;
        }
        return true;
    }

    void PlanSlide(float preferred)
    {
        openSide = preferred;
        for (int n = 4; n > 0; n--)
        {
            travel = FullTravel * (.25f * n);
            if (Clear(preferred,travel)) return;
            if (Clear(-preferred,travel)) { openSide = -preferred; return; }
        }
        travel = 0;
    }

    void Slide(float t)
    {
        float offset = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,1,t));
        // Keep the head square with the end wall. Where both sides are
        // obstructed, tip the foot end open about the head of the coffin.
        float rise = .038f * Mathf.Sin(t * Mathf.PI);
        lid.localPosition = closed + new Vector3(openSide * travel * offset, rise, 0);
        if (travel == 0 && offset > 0)
        {
            lid.localRotation = closedTurn;
            lid.RotateAround(transform.TransformPoint(0,.684f,1.139f),transform.right,offset * 6f);
        }
    }

}
