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
//
// Messages between the two PCs (sent through Coop.cs):
//   INVQ                      "what do you carry?"
//   INV|free|key=n,key=n...   the answer: free places in the satchel, then the list and counts
//   GIVE|key|n                here they are (handed back if the satchel is full)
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

    // The "how many?" picker. PickKey is empty when it is closed.
    public static string PickKey = "";
    public static bool PickAsking;      // True: asking the partner. False: giving.
    public static int PickAmount, PickMax;

    static string Partner => Coop.PartnerName.Length > 0 ? Coop.PartnerName : "your partner";

    public static void Show()
    {
        if (!Coop.Active) return;
        Open = true;
        OpenedFrame = Time.frameCount;
        PickKey = "";
        Status = Asked.Count > 0 ? "" : "Asking " + Partner + " what they carry...";
        PartnerHas.Clear();
        Coop.Send("INVQ");
        Sound.Play("pickup", 0.4f, 0.05f);
    }

    public static void Close() { Open = false; PickKey = ""; }

    // ----- What there is -----

    public static bool Counted(string key) => key == "coins" || key == "arrows" || key == "potion" || key == "flask" || key == "dynamite";

    // How many this explorer has (1 or 0 for single things).
    public static int Have(GameState s, string key)
    {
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
        foreach (string key in new[] { "coins", "arrows", "potion", "flask", "dynamite", "shield" }) if (Have(s, key) > 0) list.Add(key);
        return list;
    }

    // The name on a button, with the count for things that come in numbers: "Coins (280)".
    public static string Label(string key, int count = -1)
    {
        if (key.StartsWith("item:")) return key.Substring(5);
        if (key.StartsWith("weapon:")) return Weapons.Get(key.Substring(7)).display;
        if (key == "shield") return "Hide shield";
        string name = key == "coins" ? "Coins" : key == "arrows" ? "Arrows" : key == "potion" ? "Healing potions" : key == "flask" ? "Fire flasks" : key == "dynamite" ? "Dynamite" : key;
        return count >= 0 ? name + " (" + count + ")" : name;
    }

    // "10 coins", "1 healing potion", "the war axe".
    public static string Amount(string key, int amount)
    {
        if (!Counted(key)) return key.StartsWith("item:") ? "the " + key.Substring(5) : "the " + Label(key).ToLowerInvariant();
        string one = key == "coins" ? "coin" : key == "arrows" ? "arrow" : key == "potion" ? "healing potion" : key == "flask" ? "fire flask" : "stick of dynamite";
        string many = key == "coins" ? "coins" : key == "arrows" ? "arrows" : key == "potion" ? "healing potions" : key == "flask" ? "fire flasks" : "sticks of dynamite";
        return amount + " " + (amount == 1 ? one : many);
    }

    // ----- The picker -----

    // A click on a button: single things go at once, counted things open the picker.
    public static void Choose(GameController game, string key, bool asking)
    {
        int max = asking ? (PartnerCount.TryGetValue(key, out int n) ? n : 1) : Have(game.State, key);
        if (!Counted(key) || max <= 1)
        {
            if (asking) Ask(key, 1); else Give(game, key, 1);
            return;
        }
        PickKey = key;
        PickAsking = asking;
        PickMax = max;
        PickAmount = Mathf.Min(key == "coins" || key == "arrows" ? 10 : 1, max);
    }

    public static void Nudge(int by) { if (PickKey != "") PickAmount = Mathf.Clamp(PickAmount + by, 1, PickMax); }

    public static void Confirm(GameController game)
    {
        if (PickKey == "") return;
        string key = PickKey;
        PickKey = "";
        if (PickAsking) Ask(key, PickAmount); else Give(game, key, PickAmount);
    }

    // ----- Giving and asking -----

    public static void Give(GameController game, string key, int amount)
    {
        if (!Coop.Active) return;
        GameState s = game.State;
        Asked.RemoveAll(r => r.key == key);
        if (key.StartsWith("item:") && PartnerFree <= 0) { Status = Partner + "'s satchel is full."; return; }
        amount = Mathf.Min(Mathf.Max(1, amount), Have(s, key));
        if (amount <= 0 || !Remove(s, key, amount))
        {
            Status = "You have no " + Label(key).ToLowerInvariant() + " to give.";
            Coop.Send("KEEP", key, 0);
            return;
        }
        Coop.Send("GIVE", key, amount);
        if (key.StartsWith("item:")) PartnerFree--;
        Status = "You give " + Amount(key, amount) + " to " + Partner + "." + (Counted(key) ? " You have " + Have(s, key) + " left." : "");
        game.Say(Status);
        Sound.Play("pickup", 0.7f, 0.05f);
        Coop.Send("INVQ");      // Refresh what the partner now has.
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
        int amount = f.Length > 2 && int.TryParse(f[2], out int n) ? n : 1;
        switch (f[0])
        {
            case "INVQ":
                List<string> list = new List<string>();
                foreach (string key in Offer(s)) list.Add(key + "=" + Have(s, key));
                Coop.Send("INV", GameState.SatchelSize - s.inventory.Count, string.Join(",", list));
                break;
            case "INV":
                PartnerFree = int.Parse(f[1]);
                PartnerHas.Clear();
                PartnerCount.Clear();
                foreach (string entry in f[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] parts = entry.Split('=');
                    PartnerHas.Add(parts[0]);
                    PartnerCount[parts[0]] = parts.Length > 1 && int.TryParse(parts[1], out int count) ? count : 1;
                }
                if (Status.StartsWith("Asking")) Status = "";
                break;
            case "GIVE":
                if (f[1].StartsWith("item:") && s.inventory.Count >= GameState.SatchelSize)
                {
                    Coop.Send("GIVE", f[1], amount);     // No room: hand it straight back.
                    game.Say(Partner + " tried to give you " + Amount(f[1], amount) + ", but your satchel is full. It goes back to them.", true);
                    break;
                }
                Add(s, f[1], amount);
                Status = Partner + " gives you " + Amount(f[1], amount) + "." + (Counted(f[1]) ? " You now have " + Have(s, f[1]) + "." : "");
                game.Say(Status, true);
                Sound.Play("pickup", 0.8f, 0.05f);
                if (Open) Coop.Send("INVQ");
                break;
            case "ASK":
                Asked.RemoveAll(r => r.key == f[1]);
                Asked.Add(new Request { key = f[1], amount = amount });
                game.Say(Partner + " asks for " + Amount(f[1], amount) + ". Face them and press " + Controls.Name("Use") + " to give or keep.", true);
                break;
            case "KEEP":
                string kept = amount > 0 ? Partner + " keeps " + Amount(f[1], amount) + "." : Partner + " has none of that to give.";
                game.Say(kept);
                if (Open) Status = kept;
                break;
        }
    }

    // The partner left: forget their list and requests.
    public static void Reset()
    {
        Open = false; PickKey = ""; Asked.Clear(); PartnerHas.Clear(); PartnerCount.Clear();
        PartnerFree = GameState.SatchelSize; Status = "";
    }
}
