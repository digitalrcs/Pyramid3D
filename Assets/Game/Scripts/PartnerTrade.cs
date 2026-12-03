// PartnerTrade.cs
// Version 2.12: handing things to the other co-op explorer, and asking them for things.
// Look at your partner and press E (A on a controller) to open the trade screen:
//   Give     - what you carry. One click hands it over at once.
//   Ask for  - what your partner carries. They see the request (a message, and on their
//              own trade screen) and choose to give it or keep it, so nothing is ever
//              taken from an explorer without their say.
//
// What can change hands. Each is written as a short "key" in the messages:
//   item:<name>    an object from the satchel (a relic, a key, the lamp...)
//   weapon:<id>    a weapon, except fists and the pistol (every explorer has those)
//   coins          ten coins from the purse (or what is left, if fewer)
//   arrows         ten arrows (or what is left)
//   potion, flask, dynamite   one of each
//   shield         the hide shield
//
// Messages between the two PCs (sent through Coop.cs):
//   INVQ               "what do you carry?"
//   INV|free|key,key   the answer: free places in the satchel, then the list
//   GIVE|key           here it is (handed back if the satchel is full)
//   ASK|key            may I have it?
//   KEEP|key           no, I am keeping it

using System.Collections.Generic;
using UnityEngine;

public static class PartnerTrade
{
    public static bool Open;
    public static int OpenedFrame;
    public static readonly List<string> PartnerHas = new List<string>();   // From the last INV.
    public static int PartnerFree = GameState.SatchelSize;
    public static readonly List<string> Asked = new List<string>();        // Partner's requests waiting for an answer.
    public static string Status = "";

    static string Partner => Coop.PartnerName.Length > 0 ? Coop.PartnerName : "your partner";

    public static void Show()
    {
        if (!Coop.Active) return;
        Open = true;
        OpenedFrame = Time.frameCount;
        Status = Asked.Count > 0 ? "" : "Asking " + Partner + " what they carry...";
        PartnerHas.Clear();
        Coop.Send("INVQ");
        Sound.Play("pickup", 0.4f, 0.05f);
    }

    public static void Close() { Open = false; }

    // Everything this explorer could hand over.
    public static List<string> Offer(GameState s)
    {
        List<string> list = new List<string>();
        foreach (string item in s.inventory) if (!list.Contains("item:" + item)) list.Add("item:" + item);
        foreach (string weapon in s.weapons) if (weapon != "fists" && weapon != "pistol") list.Add("weapon:" + weapon);
        if (s.purse > 0) list.Add("coins");
        if (s.arrows > 0) list.Add("arrows");
        if (s.potions > 0) list.Add("potion");
        if (s.flasks > 0) list.Add("flask");
        if (s.dynamite > 0) list.Add("dynamite");
        if (s.hasShield) list.Add("shield");
        return list;
    }

    // How a key reads on screen.
    public static string Label(string key, GameState s = null)
    {
        if (key.StartsWith("item:")) return key.Substring(5);
        if (key.StartsWith("weapon:")) return Weapons.Get(key.Substring(7)).display.ToLowerInvariant();
        switch (key)
        {
            case "coins": return s != null ? Mathf.Min(10, s.purse) + " coins" : "10 coins";
            case "arrows": return s != null ? Mathf.Min(10, s.arrows) + " arrows" : "10 arrows";
            case "potion": return "a healing potion";
            case "flask": return "a fire flask";
            case "dynamite": return "a stick of dynamite";
            case "shield": return "the hide shield";
        }
        return key;
    }

    // ----- Giving and asking -----

    public static void Give(GameController game, string key)
    {
        if (!Coop.Active) return;
        Asked.Remove(key);
        if (key.StartsWith("item:") && PartnerFree <= 0) { Status = Partner + "'s satchel is full."; return; }
        string label = Label(key, game.State);
        if (!Remove(game.State, key))
        {
            Status = "You no longer have " + label + ".";
            Coop.Send("KEEP", key);
            return;
        }
        Coop.Send("GIVE", key, label);
        if (key.StartsWith("item:")) PartnerFree--;
        PartnerHas.Add(key);
        Status = "You give " + label + " to " + Partner + ".";
        game.Say(Status);
        Sound.Play("pickup", 0.7f, 0.05f);
    }

    public static void Refuse(string key)
    {
        Asked.Remove(key);
        Coop.Send("KEEP", key);
        Status = "You keep " + Label(key) + ".";
    }

    public static void Ask(string key)
    {
        Coop.Send("ASK", key);
        Status = "You ask " + Partner + " for " + Label(key) + ". It is up to them.";
    }

    // Takes the thing out of this explorer's pack. False if it is not there any more.
    static bool Remove(GameState s, string key)
    {
        if (key.StartsWith("item:"))
        {
            string item = key.Substring(5);
            if (!s.inventory.Remove(item)) return false;
            if (item == "lamp" && !s.Has("lamp")) s.lampOn = false;
            return true;
        }
        if (key.StartsWith("weapon:"))
        {
            string weapon = key.Substring(7);
            if (!s.weapons.Remove(weapon)) return false;
            if (s.weapon == weapon) s.weapon = "fists";
            return true;
        }
        switch (key)
        {
            case "coins": if (s.purse <= 0) return false; s.purse -= Mathf.Min(10, s.purse); return true;
            case "arrows": if (s.arrows <= 0) return false; s.arrows -= Mathf.Min(10, s.arrows); return true;
            case "potion": if (s.potions <= 0) return false; s.potions--; return true;
            case "flask": if (s.flasks <= 0) return false; s.flasks--; return true;
            case "dynamite": if (s.dynamite <= 0) return false; s.dynamite--; return true;
            case "shield": if (!s.hasShield) return false; s.hasShield = false; return true;
        }
        return false;
    }

    // Puts what the partner handed over into this explorer's pack. "amount" is in the label
    // the giver sent ("7 coins"), so a nearly empty purse passes on only what it had.
    static void Add(GameState s, string key, string label)
    {
        int amount = 10;
        if (label != null) int.TryParse(label.Split(' ')[0], out amount);
        if (key.StartsWith("item:")) { s.inventory.Add(key.Substring(5)); return; }
        if (key.StartsWith("weapon:")) { string weapon = key.Substring(7); if (!s.weapons.Contains(weapon)) s.weapons.Add(weapon); return; }
        switch (key)
        {
            case "coins": s.purse += amount; break;
            case "arrows": s.arrows += amount; break;
            case "potion": s.potions++; break;
            case "flask": s.flasks++; break;
            case "dynamite": s.dynamite++; break;
            case "shield": s.hasShield = true; break;
        }
    }

    // ----- Messages from the other PC (called by Coop.Handle) -----

    public static void Handle(GameController game, string[] f)
    {
        GameState s = game.State;
        switch (f[0])
        {
            case "INVQ":
                Coop.Send("INV", GameState.SatchelSize - s.inventory.Count, string.Join(",", Offer(s)));
                break;
            case "INV":
                PartnerFree = int.Parse(f[1]);
                PartnerHas.Clear();
                foreach (string key in f[2].Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries)) PartnerHas.Add(key);
                if (Status.StartsWith("Asking")) Status = "";
                break;
            case "GIVE":
                string label = f.Length > 2 ? f[2] : Label(f[1]);
                if (f[1].StartsWith("item:") && s.inventory.Count >= GameState.SatchelSize)
                {
                    Coop.Send("GIVE", f[1], label);     // No room: hand it straight back.
                    game.Say(Partner + " tried to give you " + label + ", but your satchel is full. It goes back to them.", true);
                    break;
                }
                Add(s, f[1], label);
                game.Say(Partner + " gives you " + label + ".", true);
                Sound.Play("pickup", 0.8f, 0.05f);
                if (Open) Coop.Send("INVQ");
                break;
            case "ASK":
                if (!Asked.Contains(f[1])) Asked.Add(f[1]);
                game.Say(Partner + " asks for " + Label(f[1], s) + ". Face them and press " + Controls.Name("Use") + " to give it or keep it.", true);
                break;
            case "KEEP":
                game.Say(Partner + " keeps " + Label(f[1]) + ".");
                if (Open) Status = Partner + " keeps " + Label(f[1]) + ".";
                break;
        }
    }

    // The partner left: forget their list and requests.
    public static void Reset() { Open = false; Asked.Clear(); PartnerHas.Clear(); PartnerFree = GameState.SatchelSize; Status = ""; }
}
