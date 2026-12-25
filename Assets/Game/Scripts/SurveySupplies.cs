using System.Collections.Generic;
using UnityEngine;

// No shared pickup IDs. A chest belongs to the explorer who opens it. It can't
// obstruct a doorway, catch a shot, or affect a partner playing on Unlimited.
public sealed class SurveySupplies
{
    // Save order. Each store is dressed as an old excavation.
    static readonly string[] Rooms = { "hub", "gallery", "study", "x-store" };
    // Open branches off the central hall first. No cache requires a puzzle, key or secret.
    static readonly string[] PatrolRooms = { "west", "east", "x-guard" };
    static readonly string[] Walls = { "north", "east", "south", "west" };
    internal readonly List<(string room, Interactable target, int bit, bool patrol)> Chests = new();
    readonly GameObject group;
    // Live feedback belongs to this floor. Restoring an open chest never issues a receipt.
    internal string ReceiptTitle { get; private set; }
    internal string ReceiptText { get; private set; }
    internal string Collected { get; private set; }
    internal float ReceiptUntil { get; private set; }

    internal SurveySupplies(LevelData level, Transform parent, System.Func<string,List<Vector3>> taken)
    {
        group = Shapes.Root("Expedition supplies", parent, Vector3.zero);
        group.SetActive(false);
        Physics.SyncTransforms();
        int posts = GameController.Instance.State.peaceful ? 0 : Difficulty.MaxAttackers;
        for (int i = 0; i < Rooms.Length + posts; i++)
        {
            bool patrol = i >= Rooms.Length;
            int index = patrol ? i - Rooms.Length : i;
            var room = LevelLoader.FindRoom(level, patrol ? PatrolRooms[index] : Rooms[index]);
            if (room == null) continue;
            bool dig = room.id == "x-store";
            var (spot, rotation) = Place(room, taken(room.id), dig);
            var chest = Shapes.Root("Expedition chest", group.transform, spot);
            chest.transform.rotation = rotation;
            var box = chest.AddComponent<BoxCollider>();
            box.size = new Vector3(1.13f, .82f, .76f);
            box.center = Vector3.up * .41f;
            box.isTrigger = true;
            var target = chest.AddComponent<Interactable>();
            target.kind = InteractKind.SupplyChest;
            target.label = patrol ? "patrol ammunition" : dig ? "excavation chest" : "expedition chest";
            int stride = patrol ? GunAmmo.CachesPerFloor : GunAmmo.PerFloor;
            Chests.Add((room.id, target, 1 << ((level.number - 1) * stride + index), patrol));
        }
    }

    // Search from the walls inward. Score real clearances after the jars, statues,
    // hints and hidden passages have been placed, without changing their save IDs.
    internal static (Vector3, Quaternion) Place(RoomData room, List<Vector3> occupied, bool dig)
    {
        Vector3 centre = WorldBuilder.Center(room), best = centre;
        Quaternion facing = Quaternion.identity;
        float high = float.NegativeInfinity;
        Vector3 size = dig ? new Vector3(1.15f, 1.09f, .85f) : new Vector3(.66f, .69f, .52f);
        foreach (string side in Walls)
        {
            Vector3 outwards = Layout.Out(side), along = Vector3.Cross(Vector3.up, outwards);
            Quaternion rotation = Quaternion.LookRotation(-outwards);
            float depth = (outwards.x == 0 ? room.depth : room.width) * .5f;
            float half = (outwards.x == 0 ? room.width : room.depth) * .5f;
            var doors = Layout.DoorsOn(room.id, side);
            for (float inset = 1.1f; inset < depth - .5f; inset += .7f)
            for (float x = -half + 1.5f; x <= half - 1.5f; x += .5f)
            {
                Vector3 spot = centre + outwards * (depth - inset) + along * x;
                float score = 9;
                foreach (var p in occupied) score = Mathf.Min(score, (spot - p).sqrMagnitude);
                foreach (var door in doors)
                    if (Mathf.Abs(Vector3.Dot(spot - door.face, along)) < 1.7f + size.x) score -= 20;
                score -= inset * 1.8f;
                if (score <= high) continue;
                if (Physics.CheckBox(spot + Vector3.up * (size.y + .06f), size, rotation, ~0, QueryTriggerInteraction.Ignore)) continue;
                Vector3 stand = spot - outwards * 1.45f;
                if (Physics.CheckCapsule(stand + Vector3.up * .4f, stand + Vector3.up * 1.45f, .35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                best = spot;
                facing = rotation;
                high = score;
            }
        }
        return (best, facing);
    }

    internal void Show(bool limited, GameState state)
    {
        if (!group || group.activeSelf == limited) return;
        ReceiptText = Collected = null;
        if (limited)
            foreach (var chest in Chests)
            {
                var root = chest.target.transform;
                if (root.childCount == 0) SurveyChestArt.Build(root, chest.room == "x-store", chest.patrol);
                SetOpened(chest.target, ((chest.patrol ? state.ammo.caches : state.ammo.opened) & chest.bit) != 0);
            }
        group.SetActive(limited);
    }

    static void SetOpened(Interactable chest, bool opened)
    {
        chest.enabled = chest.Shape.enabled = !opened;
        SurveyChestArt.SetOpen(chest.transform, opened);
    }

    internal void Receipt(GameController game, string label, List<string> loot)
    {
        Report(game, label, string.Join("    •    ", loot), true);
    }

    // Empty and full-pouch results replace the last find in the same panel.
    // This avoids showing the previous explorer’s ammunition over an empty tomb.
    internal void Report(GameController game, string label, string message, bool collected = false)
    {
        if (collected) Sound.Play("weapon_pickup", .8f, .06f);
        ReceiptTitle = label.ToUpperInvariant();
        ReceiptText = message;
        Collected = collected ? message : null;
        ReceiptUntil = Time.time + (collected ? 5f : 3.5f);
        game.Say(WorldBuilder.Capitalise(label) + " — " + message, important: true, logOnly: true);
    }

    internal void Open(GameController game, Interactable target)
    {
        if (!Settings.Current.limitedAmmo || !target.isActiveAndEnabled) return;
        var state = game.State;
        var pouch = state.ammo;
        foreach (var chest in Chests)
        {
            if (chest.target != target || ((chest.patrol ? pouch.caches : pouch.opened) & chest.bit) != 0) continue;
            if (PartnerTrade.AmmoPending) { game.Say("Wait for the ammo trade to finish first."); return; }
            bool dig = chest.room == "x-store";
            if (pouch.Full && !dig) { Report(game, target.label, "Ammo pouch full. Come back later."); return; }
            var loot = pouch.Refill(dig, chest.patrol);
            if (dig)
            {
                state.arrows += 6;
                loot.Add("Arrows +6");
                if (PartnerTrade.BeltSpace(state) > 0) { state.potions++; loot.Add("Potion +1"); }
            }
            if (chest.patrol) pouch.caches |= chest.bit;
            else pouch.opened |= chest.bit;
            SetOpened(target, true);
            Receipt(game, target.label, loot);
            game.SaveSoon();
            return;
        }
    }
}
