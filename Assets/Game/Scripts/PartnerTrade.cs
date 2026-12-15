// PartnerTrade.cs
// Version 2.12: handing things to the other co-op explorer, and asking them for things.
// Look at your partner and press E (A on a controller) to open the trade screen:
//   Give     - what you carry. One click hands it over at once.
//   Ask for  - what your partner carries. They see the request (a message, and on their
//              own trade screen) and choose to give it or keep it, so nothing is ever
//              taken from an explorer without their say.
// Version 2.12.1: things that come in numbers (coins, arrows, potions, fire flasks,
// dynamite) open a picker first, to choose how many to give or ask for. Both lists show
// how many each explorer has, and the one who receives is told their new total.
//
// What can change hands. Each is written as a short "key" in the messages:
//   item:<name>    an object from the satchel (a relic, a key, the lamp...)
//   weapon:<id>    a weapon, except fists and the pistol (every explorer has those);
//                  fire flasks and dynamite go by number instead
//   shield         the hide shield
//   coins, arrows, potion, flask, dynamite    with a number
//   ammo:pistol, ammo:shotgun, ammo:rifle   finite reserves even in Unlimited mode
//
// Messages between the two PCs (sent through Coop.cs):
//   INVQ                      "what do you carry?"
//   INV|free|key=n,key=n...   the answer: free places in the satchel, then the list and counts
//   GIVE|key|n|ticket|level   capacity-checked offer for this floor
//   RECEIPT|key|n|ticket      actual amount received, including zero
//   ASK|key|n                 may I have them?
//   KEEP|key|n                no, I am keeping them

using System;
using System.Collections.Generic;
using UnityEngine;

public static class PartnerTrade
{
    public class Request { public string key; public int amount; }

    public static bool Open;
    public static int OpenedFrame;
    public static readonly List<string> PartnerHas = new List<string>();                      // From the last INV.
    public static readonly Dictionary<string, int> PartnerCount = new Dictionary<string, int>();
    public static int PartnerFree = GameState.SatchelSize;
    public static readonly List<Request> Asked = new List<Request>();      // Partner's requests waiting for an answer.
    public static string Status = "";
    static int nextTransfer, pendingId, reserved, lastReceived, lastAccepted;
    static string pendingKey, lastKey;
    static int pendingLevel, lastOffered, lastLevel;
    static GameState owner;
    public static bool Pending => pendingId != 0;
    public static bool AmmoPending => Pending && AmmoKey(pendingKey);

    // Goods in transit must have space to come back. A second trade, the
    // shop, an ankh and regular pickups all use the same capacity rules.
    static int Held(GameState state, string key) => state == owner && pendingKey == key ? reserved : 0;
    public static int BeltSpace(GameState state) =>
        Mathf.Max(0, GameController.MaxPotions - state.potions - Held(state, "potion"));
    public static int PackSpace(GameState state) => Mathf.Max(0, GameState.SatchelSize - state.inventory.Count -
        (state == owner && pendingKey != null && pendingKey.StartsWith("item:", StringComparison.Ordinal) ? 1 : 0));

    static bool Transferable(LevelData level, string key)
    {
        if (string.IsNullOrEmpty(key)) return false;
        if (Counted(key) || key == "shield") return true;
        if (key.StartsWith("item:", StringComparison.Ordinal))
        {
            string item = key.Substring(5);
            if (item == "lamp" || item == "bronze key") return true;
            if (level == null || item.Length == 0 || Weapons.IsSupply(item)) return false;
            foreach (var room in level.rooms)
                if (Array.IndexOf(room.items, item) >= 0) return true;
        }
        if (!key.StartsWith("weapon:", StringComparison.Ordinal)) return false;
        string id = key.Substring(7);
        return id != "fists" && id != "pistol" && id != "flask" && id != "dynamite" &&
            id != "scarabbomb" && Weapons.Get(id).id == id;
    }

    public static int Acceptable(GameState recipient, string key, int offered)
    {
        if (offered <= 0 || string.IsNullOrEmpty(key)) return 0;
        if (key == "potion") return Mathf.Min(BeltSpace(recipient), offered);
        if (AmmoKey(key)) return Mathf.Clamp(GunAmmo.Capacity(key.Substring(5)) - Have(recipient, key) - Held(recipient, key), 0, offered);
        if (key.StartsWith("item:", StringComparison.Ordinal))
            return Held(recipient, key) == 0 && PackSpace(recipient) > 0 && !recipient.Has(key.Substring(5)) ? 1 : 0;
        if (key == "shield" || key.StartsWith("weapon:", StringComparison.Ordinal))
            return Held(recipient, key) == 0 && Have(recipient, key) == 0 ? 1 : 0;
        return Counted(key) ? Mathf.Clamp(int.MaxValue - Have(recipient, key) - Held(recipient, key), 0, offered) : 0;
    }

    static void Settle(GameState state, int accepted)
    {
        // A late receipt may arrive after both explorers have passed the gate.
        // Old-floor tools stay behind. Only the lamp and supplies travel.
        if (owner == state && accepted < reserved &&
            (state.level == pendingLevel || pendingKey == "item:lamp" || !pendingKey.StartsWith("item:", StringComparison.Ordinal)))
            Add(state, pendingKey, reserved - accepted);
        owner = null;
        pendingKey = null;
        pendingId = reserved = pendingLevel = 0;
    }

    public static void CancelPending(GameController game)
    {
        if (Pending) Settle(game.State, 0);
    }

    // The "how many?" picker. PickKey is empty when it is closed.
    public static string PickKey = "";
    public static bool PickAsking;      // True: asking the partner. False: giving.
    public static int PickAmount, PickMax;

    static string Partner => Coop.PartnerName.Length > 0 ? Coop.PartnerName : "your partner";

    public static void Show()
    {
        if (!Coop.Active) return;
        Open = true;
        UiStyle.ChangedScreen();
        OpenedFrame = Time.frameCount;
        PickKey = "";
        Status = Asked.Count > 0 ? "" : "Asking " + Partner + " what they carry...";
        PartnerHas.Clear();
        Coop.Send("INVQ");
        Sound.Play("pickup", 0.4f, 0.05f);
    }

    public static void Close() { Open = false; PickKey = ""; UiStyle.ChangedScreen(); }
    public static void CancelPicker() { PickKey = ""; UiStyle.ChangedScreen(); }

    // ----- What there is -----

    static bool AmmoKey(string key) => key is "ammo:pistol" or "ammo:shotgun" or "ammo:rifle";
    public static bool Counted(string key) => AmmoKey(key) || key is "coins" or "arrows" or "potion" or "flask" or "dynamite";

    // How many this explorer has (1 or 0 for single things).
    public static int Have(GameState s, string key)
    {
        if (AmmoKey(key)) return s.ammo.Count(key.Substring(5));
        if (key.StartsWith("item:")) return s.inventory.Contains(key.Substring(5)) ? 1 : 0;
        if (key.StartsWith("weapon:")) return s.weapons.Contains(key.Substring(7)) ? 1 : 0;
        switch (key)
        {
            case "coins": return s.purse;
            case "arrows": return s.arrows;
            case "potion": return s.potions;
            case "flask": return s.flasks;
            case "dynamite": return s.dynamite;
            case "shield": return s.hasShield ? 1 : 0;
        }
        return 0;
    }

    // Everything this explorer could hand over.
    public static List<string> Offer(GameState s)
    {
        List<string> list = new List<string>();
        foreach (string item in s.inventory) if (!list.Contains("item:" + item)) list.Add("item:" + item);
        foreach (string weapon in s.weapons) if (weapon != "fists" && weapon != "pistol" && weapon != "flask" && weapon != "dynamite" && weapon != "scarabbomb") list.Add("weapon:" + weapon);   // Flasks and dynamite go by number.
        foreach (string key in new[] { "coins", "arrows", "potion", "flask", "dynamite", "shield", "ammo:pistol", "ammo:shotgun", "ammo:rifle" })
            if (Have(s, key) > 0) list.Add(key);
        return list;
    }

    // The name on a button, with the count for things that come in numbers: "Coins (280)".
    public static string Label(string key, int count = -1)
    {
        if (key.StartsWith("item:")) return key.Substring(5);
        if (key.StartsWith("weapon:")) return Weapons.Get(key.Substring(7)).display;
        if (key == "shield") return "Hide shield";
        string name = key switch
        {
            "coins" => "Coins", "arrows" => "Arrows", "potion" => "Healing potions", "flask" => "Fire flasks",
            "dynamite" => "Dynamite", "ammo:pistol" => "Pistol rounds", "ammo:shotgun" => "Shotgun shells",
            "ammo:rifle" => "Rifle rounds", _ => key
        };
        return count >= 0 ? name + " (" + count + ")" : name;
    }

    // "10 coins", "1 healing potion", "the war axe".
    public static string Amount(string key, int amount)
    {
        if (!Counted(key)) return key.StartsWith("item:") ? "the " + key.Substring(5) : "the " + Label(key).ToLowerInvariant();
        if (AmmoKey(key))
        {
            string rounds = Label(key).ToLowerInvariant();
            return amount + " " + (amount == 1 ? rounds.TrimEnd('s') : rounds);
        }
        string one = key == "coins" ? "coin" : key == "arrows" ? "arrow" : key == "potion" ? "healing potion" : key == "flask" ? "fire flask" : "stick of dynamite";
        string many = key == "coins" ? "coins" : key == "arrows" ? "arrows" : key == "potion" ? "healing potions" : key == "flask" ? "fire flasks" : "sticks of dynamite";
        return amount + " " + (amount == 1 ? one : many);
    }

    // ----- The picker -----

    // A click on a button: single things go at once, counted things open the picker.
    public static void Choose(GameController game, string key, bool asking)
    {
        int max = asking ? (PartnerCount.TryGetValue(key, out int n) ? n : 1) : Have(game.State, key);
        if (max < 1) { Status = "That item is no longer available."; return; }
        if (!Counted(key) || max == 1)
        {
            if (asking) Ask(key, 1); else Give(game, key, 1);
            return;
        }
        UiStyle.ChangedScreen();
        PickKey = key;
        PickAsking = asking;
        PickMax = max;
        PickAmount = Mathf.Min(key == "coins" || key == "arrows" ? 10 : 1, max);
    }

    public static void Nudge(int by)
    {
        if (PickKey != "") PickAmount = (int)Math.Max(1L, Math.Min((long)PickAmount + by, PickMax));
    }

    public static void Confirm(GameController game)
    {
        if (PickKey == "") return;
        string key = PickKey;
        CancelPicker();
        if (PickAsking) Ask(key, PickAmount); else Give(game, key, PickAmount);
    }

    // ----- Giving and asking -----

    public static void Give(GameController game, string key, int amount)
    {
        if (!Coop.Active || !Transferable(game.Level, key) || amount <= 0) return;
        if (Pending) { Status = "Waiting for the last trade to finish."; return; }
        GameState s = game.State;
        if (key.StartsWith("item:") && PartnerFree <= 0) { Status = Partner + "'s satchel is full."; return; }
        Asked.RemoveAll(r => r.key == key);
        amount = Mathf.Min(Mathf.Max(1, amount), Have(s, key));
        if (amount <= 0 || !Remove(s, key, amount))
        {
            Status = "You have no " + Label(key).ToLowerInvariant() + " to give.";
            Coop.Send("KEEP", key, 0);
            return;
        }
        owner = s;
        pendingLevel = s.level;
        pendingId = ++nextTransfer;
        pendingKey = key;
        reserved = amount;
        Status = "Waiting for " + Partner + " to receive " + Amount(key, amount) + "…";
        Coop.Send("GIVE", key, amount, pendingId, pendingLevel);
    }

    public static void Refuse(Request request)
    {
        Asked.Remove(request);
        Coop.Send("KEEP", request.key, request.amount);
        Status = "You keep " + Amount(request.key, request.amount) + ".";
    }

    public static void Ask(string key, int amount)
    {
        Coop.Send("ASK", key, amount);
        Status = "You ask " + Partner + " for " + Amount(key, amount) + ". It is up to them.";
    }

    // Takes the things out of this explorer's pack. False if they are not there any more.
    static bool Remove(GameState s, string key, int amount)
    {
        if (Have(s, key) < amount) return false;
        if (AmmoKey(key)) return s.ammo.Change(key.Substring(5), -amount);
        if (key.StartsWith("item:"))
        {
            string item = key.Substring(5);
            s.inventory.Remove(item);
            if (item == "lamp" && !s.Has("lamp")) s.lampOn = false;
            return true;
        }
        if (key.StartsWith("weapon:"))
        {
            string weapon = key.Substring(7);
            s.weapons.Remove(weapon);
            if (s.weapon == weapon) s.weapon = "fists";
            return true;
        }
        switch (key)
        {
            case "coins": s.purse -= amount; return true;
            case "arrows": s.arrows -= amount; return true;
            case "potion": s.potions -= amount; return true;
            case "flask": s.flasks -= amount; return true;
            case "dynamite": s.dynamite -= amount; return true;
            case "shield": s.hasShield = false; return true;
        }
        return false;
    }

    // Puts what the partner handed over into this explorer's pack.
    static void Add(GameState s, string key, int amount)
    {
        if (AmmoKey(key)) { s.ammo.Change(key.Substring(5), amount); return; }
        if (key.StartsWith("item:")) { s.inventory.Add(key.Substring(5)); return; }
        if (key.StartsWith("weapon:")) { string weapon = key.Substring(7); if (!s.weapons.Contains(weapon)) s.weapons.Add(weapon); return; }
        switch (key)
        {
            case "coins": s.purse += amount; break;
            case "arrows": s.arrows += amount; break;
            case "potion": s.potions += amount; break;
            case "flask": s.flasks += amount; if (!s.weapons.Contains("flask")) s.weapons.Add("flask"); break;
            case "dynamite": s.dynamite += amount; if (!s.weapons.Contains("dynamite")) s.weapons.Add("dynamite"); break;
            case "shield": s.hasShield = true; break;
        }
    }

    // ----- Messages from the other PC (called by Coop.Handle) -----

    public static void Handle(GameController game, string[] f)
    {
        GameState s = game.State;
        int amount = f.Length > 2 && int.TryParse(f[2], out int n) ? n : -1;
        switch (f[0])
        {
            case "INVQ":
                List<string> list = new List<string>();
                foreach (string key in Offer(s)) list.Add(key + "=" + Have(s, key));
                Coop.Send("INV", PackSpace(s), string.Join(",", list));
                break;
            case "INV":
                if (f.Length != 3 || !int.TryParse(f[1], out int free)) break;
                PartnerFree = Mathf.Clamp(free, 0, GameState.SatchelSize);
                PartnerHas.Clear();
                PartnerCount.Clear();
                foreach (string entry in f[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] parts = entry.Split('=');
                    if (!Transferable(game.Level, parts[0]) || PartnerCount.ContainsKey(parts[0])) continue;
                    if (parts.Length != 2 || !int.TryParse(parts[1], out int count) || count <= 0) continue;
                    PartnerHas.Add(parts[0]);
                    PartnerCount[parts[0]] = Counted(parts[0]) ? count : 1;
                }
                if (Status.StartsWith("Asking")) Status = "";
                break;
            case "GIVE":
                if (f.Length != 5 || !int.TryParse(f[3], out int ticket) || !int.TryParse(f[4], out int floor)
                    || ticket <= 0 || ticket < lastReceived) break;
                if (ticket == lastReceived)
                {
                    if (f[1] == lastKey && amount == lastOffered && floor == lastLevel)
                        Coop.Send("RECEIPT", lastKey, lastAccepted, ticket);
                    break;
                }
                lastReceived = ticket;
                lastKey = f[1];
                lastOffered = amount;
                lastLevel = floor;
                lastAccepted = floor == s.level && Transferable(game.Level, lastKey) ? Acceptable(s, lastKey, amount) : 0;
                Coop.Send("RECEIPT", f[1], lastAccepted, ticket);
                if (lastAccepted == 0)
                {
                    Status = "No room or already owned. Your partner keeps the item.";
                    game.Say(Status);
                    break;
                }
                Add(s, f[1], lastAccepted);
                if (f[1].StartsWith("item:")) game.GuestCustody(f[1].Substring(5), false);
                game.SaveSoon();
                Status = Partner + " gives you " + Amount(f[1], lastAccepted) + "." + (Counted(f[1]) ? " You now have " + Have(s, f[1]) + "." : "");
                game.Say(Status, true);
                Sound.Play("pickup", 0.8f, 0.05f);
                if (Open) Coop.Send("INVQ");
                break;
            case "RECEIPT":
                if (f.Length != 4 || !Pending || !int.TryParse(f[3], out int id) || id != pendingId || f[1] != pendingKey) break;
                if (amount < 0 || amount > reserved) break;
                int accepted = amount;
                if (accepted > 0 && pendingLevel == s.level && pendingKey.StartsWith("item:", StringComparison.Ordinal))
                    game.GuestCustody(pendingKey.Substring(5), true);
                Status = accepted == 0 ? Partner + " has no room. You kept the item."
                    : "Gave " + Amount(pendingKey, accepted) + " to " + Partner + "." +
                    (accepted < reserved ? " You kept the rest." : "");
                Settle(s, accepted);
                game.Say(Status);
                if (accepted > 0) Sound.Play("pickup", 0.7f, 0.05f);
                game.SaveSoon();
                Coop.Send("INVQ");
                break;
            case "ASK":
                if (f.Length != 3 || amount <= 0 || !Transferable(game.Level, f[1])) break;
                Asked.RemoveAll(r => r.key == f[1]);
                Asked.Add(new Request { key = f[1], amount = amount });
                game.Say(Partner + " asks for " + Amount(f[1], amount) + ". Face them and press " + Controls.Name("Use") + " to give or keep.", true);
                break;
            case "KEEP":
                if (f.Length != 3 || amount < 0 || !Transferable(game.Level, f[1])) break;
                string kept = amount > 0 ? Partner + " keeps " + Amount(f[1], amount) + "." : Partner + " has none of that to give.";
                game.Say(kept);
                if (Open) Status = kept;
                break;
        }
    }

    // An active connection keeps its ticket sequence across a portal.
    public static void Reset(bool disconnected = true)
    {
        if (disconnected)
        {
            lastKey = null;
            lastReceived = lastAccepted = lastOffered = lastLevel = 0;
            if (Pending) Settle(owner, 0);
        }
        Open = false; PickKey = ""; Asked.Clear(); PartnerHas.Clear(); PartnerCount.Clear();
        PartnerFree = GameState.SatchelSize; Status = "";
    }
}
