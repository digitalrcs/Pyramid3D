using System;
using System.Collections.Generic;
using UnityEngine;

public partial class GameController
{
    // When a guest leaves, anything required for the level is returned to camp. Its on-disk
    // representation is always a recoverable pickup, even if the host exits before the guest.
    readonly HashSet<string> guestItems = new HashSet<string>();
    readonly Dictionary<int, string> guestClaims = new Dictionary<int, string>();

    internal void GuestCustody(string item, bool theirs)
    {
        if (!Coop.IsHost || !QuestItems.Required(Level, item)) return;
        if (theirs && !State.banked.Contains(item) && !QuestItems.Consumed(Level, item, State.flags)) guestItems.Add(item);
        else guestItems.Remove(item);
        SaveSoon();
    }

    // The host serializes competing pickups. A grant takes the object out of the world at
    // once so a second interaction in the same frame cannot win the same relic.
    internal void GrantPickup(int id)
    {
        if (!Coop.IsHost || NetIds.Taken.Contains(id)) return;
        GameObject obj = NetIds.Find(id);
        Interactable target = obj != null ? obj.GetComponent<Interactable>() : null;
        if (target == null || !obj.activeInHierarchy || !QuestItems.Required(Level, target.itemName)) return;
        string item = target.itemName;
        if (State.Has(item) || State.banked.Contains(item) || guestItems.Contains(item)) return;
        GuestCustody(item, true);
        guestClaims[id] = item;
        NetIds.RemoveTaken(id);
        Coop.Send("GRANT", id, item);
    }

    internal void ReceivePickup(int id, string item)
    {
        if (!Coop.IsClient || NetIds.Taken.Contains(id)) return;
        var obj = NetIds.Find(id);
        var target = obj != null ? obj.GetComponent<Interactable>() : null;
        if (target == null || target.itemName != item || !QuestItems.Required(Level, item)
            || State.Has(item) || !TakeItem(item))
        {
            NetIds.RemoveTaken(id);
            Coop.Send("RETURN", id);
            return;
        }
        FoundEffect.Play(obj, item, Level);
        NetIds.RemoveTaken(id);
        Coop.Send("RECEIVED", id);
    }

    internal void ResolveClaim(int id, bool accepted)
    {
        if (!Coop.IsHost || !guestClaims.TryGetValue(id, out string item)) return;
        guestClaims.Remove(id);
        if (!accepted && guestItems.Remove(item))
        {
            Drop(item, ReturnSpot(0));
            SaveSoon();
        }
    }

    Vector3 ReturnSpot(int index) => View.playerStart + Vector3.forward * (1.9f + index / 4)
        + Vector3.right * (index % 4 - 1.5f) * 1.15f - Vector3.up * 0.15f;

    void CaptureGuestItems(SaveGame.Place p)
    {
        int at = 0;
        foreach (string item in guestItems)
        {
            if (State.Has(item) || State.banked.Contains(item) || p.looseItems.Contains(item)
                || QuestItems.Consumed(Level, item, State.flags)) continue;
            p.looseItems.Add(item);
            p.loosePlaces.Add(ReturnSpot(at++));
        }
    }

    internal void PartnerLeft(bool wasHost)
    {
        PartnerTrade.CancelPending(this);
        PartnerTrade.Reset();
        guestClaims.Clear();
        if (State == null || View == null || State.won) return;
        if (wasHost)
        {
            int at = 0;
            foreach (string item in guestItems)
            {
                if (!State.Has(item) && !State.banked.Contains(item) && !QuestItems.Consumed(Level, item, State.flags))
                    Drop(item, ReturnSpot(at++));
            }
            guestItems.Clear();
            if (at != 0)
            {
                Say("Your partner's quest items are waiting at the level entrance.", true);
                SaveSoon();
            }
        }
        else if (State.joinedPartner)
        {
            // A disconnected client cannot author a second copy of the expedition.
            TitleOpen = true;
            MenuOpen = InventoryOpen = ShopOpen = JournalOpen = WordPromptOpen = ChoiceOpen = MapOpen = false;
            DeathTimer = 0f;
            GetComponent<Hud>()?.ShowMain();
        }
    }

    internal void SendLateJoinState()
    {
        Coop.Send("DEFEATED", string.Join(",", SaveGame.Defeated));
        foreach (string entry in State.journal) Coop.Send("JOURNAL", entry);
        foreach (var entry in State.niches) Coop.Send("NICHE", entry.Key, entry.Value);
        for (int i = 0; i < drops.Count; i++)
        {
            var thing = drops[i];
            if (thing == null || !thing.activeInHierarchy) continue;
            int id = NetIds.IdOf(thing);
            if (id == 0 || NetIds.Taken.Contains(id)) continue;
            Vector3 pos = thing.transform.position;
            Coop.Send("DROP", dropItems[i], pos.x, pos.y, pos.z, id);
        }
    }

    internal void SyncNiche(int index, string god)
    {
        if (index < 1 || index > 5 || Array.IndexOf(GodNames, god) < 0) return;
        for (int i = 1; i <= 5; i++)
            if (State.niches.TryGetValue(i, out string previous) && previous == god) State.niches.Remove(i);
        State.niches[index] = god;
        RefreshWorld();
    }

    void RepairMissingKey()
    {
        const string key = "bronze key";
        if (!QuestItems.Required(Level, key) || State.Has(key) || QuestItems.Consumed(Level, key, State.flags) ||
            dropItems.Contains(key)) return;
        foreach (Mummy enemy in Mummy.All)
            if (enemy != null && enemy.carriesKey && !enemy.IsDead) return;
        Drop(key, ReturnSpot(0));
    }
}
