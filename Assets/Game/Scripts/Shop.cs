// Shop.cs
// Version 2.8: the trader's stall. Every level's camp has a stall where the coins found in
// the pyramid buy weapons, potions and other supplies. Coins go in the purse (State.purse):
//
//   copper deben (clay jars)        1 coin
//   silver deben (clay jars)        3 coins
//   gold coin (hidden chambers)    10 coins
//   chest of coins (every hidden chamber, new in 2.8)   60 coins
//
// What one level gives, measured with the developer console's "economy" command: about
// 115 clay jars, which hold about 205 coins if every one is broken (they are random; about
// 1.8 coins a jar on average). The hidden chambers add 10 gold coins and a chest in each of
// the three chambers: another 280 coins, so an explorer who finds them more than doubles their money.
//
// Prices follow from that. A potion or a bundle of arrows costs about a tenth of a level's
// jars. The hunting rifle, which fells almost anything with one shot, and the dynamite,
// which clears a whole room, cost more than two levels of jar coins (450 and 480), or
// about one level with every jar broken and every hidden chamber found.
//
// Purchases are kept in each explorer's own save (and in co-op each explorer has their own
// purse; nothing is shared).

using System.Collections.Generic;
using UnityEngine;

public class ShopItem
{
    public string id;         // What Buy() hands over.
    public string display;    // Shown on the stall's screen.
    public int price;         // In coins.
    public string about;      // One line on what it is.
}

public static class Shop
{
    public const int GoldCoin = 10, ChestCoins = 60;
    // More than an ordinary floor's gold, chests, jars and enemy drops together.
    public const int NecklacePrice = 750;

    public static int Price(GameState state, ShopItem item) =>
        item.id == "repair" ? Mathf.CeilToInt((100 - state.durability) * item.price / 100f) : item.price;

    public static string LastSale = "";
    public static readonly ShopItem[] Goods =
    {
        new ShopItem { id = "potion", display = "Healing potion", price = 25, about = "A clay vial of honey, wine and herbs. Drink it to restore health over time. The belt holds six." },
        new ShopItem { id = "arrows", display = "Ten arrows", price = 20, about = "Reed arrows with bronze heads, for the bow." },
        new ShopItem { id = "flasks", display = "Three fire flasks", price = 45, about = "Oil flasks that burst into flame." },
        new ShopItem { id = "scarabbombs", display = "Two scarab bombs", price = 30, about = "Sealed pots of natron and incense. Green mist keeps scarabs out of the room or passage for good." },
        new ShopItem { id = "shield", display = "Hide shield", price = 60, about = "Ox-hide on a wooden frame. Blocking stops almost every blow." },
        new ShopItem { id = "armour", display = "Royal armour", price = 120, about = "Bronze scales protect your health. Heavy blows wear them down faster. Repair them here." },
        new ShopItem { id = "mace", display = "Bronze mace", price = 90, about = "A flanged bronze head on an old wooden haft. Cracks bone and shell." },
        new ShopItem { id = "rifle", display = "Hunting rifle", price = 450, about = "A rare item from the trader’s private collection." },
        new ShopItem { id = "dynamite", display = "Dynamite, three sticks", price = 480, about = "A bundle of three sticks. Each takes one space in your supply count." },
        new ShopItem { id = "ward", display = "Tyet necklace", price = NecklacePrice, about = "Wear this red jasper knot around your neck. The pharaoh’s daughters can visit, but they cannot slow you." },
        new ShopItem { id = "repair", display = "Repair armour", price = 60, about = "The trader replaces worn scales and mends broken straps. Pay only for the damage." },
    };

    // Keep the familiar supply shortcuts intact. A second shelf also
    // offers replacements for gear that an explorer may have left behind.
    static ShopItem Supply(string id) => System.Array.Find(Goods, item => item.id == id);
    public static readonly ShopItem[] Armoury =
    {
        new ShopItem { id = "khopesh", display = "Khopesh", price = 45, about = "A quick curved blade. Especially effective against mummies and priests." },
        new ShopItem { id = "spear", display = "Spear", price = 55, about = "Keep a cobra at the end of a long bronze point." },
        new ShopItem { id = "axe", display = "War axe", price = 110, about = "A slow, powerful swing. Allow time to recover." },
        new ShopItem { id = "bow", display = "Bow and ten arrows", price = 90, about = "Hold to draw, release to shoot. More arrows are on the supplies shelf." },
        new ShopItem { id = "shotgun", display = "Shotgun", price = 220, about = "Two short barrels, a wide spread. Find shells in supply chests and sarcophagi." },
        Supply("mace"), Supply("rifle"), Supply("flasks"), Supply("scarabbombs"), Supply("dynamite")
    };

    // Coins in the purse for a collected treasure (0 for amulets and the rest).
    public static int CoinValue(string item) => item == "copper deben" ? 1 : item == "silver deben" ? 3 : 0;

    // A save made before 2.8 starts with the coins already found.
    public static int CoinsFound(GameState state)
    {
        int total = state.coins * GoldCoin;
        foreach (string item in state.treasures) total += CoinValue(item);
        return total;
    }

    // What one hit does, shown beside each weapon (the "hit amount").
    public static string HitText(GameController game, string id)
    {
        float mummy = 90f * Difficulty.EnemyHealth * (game.Level != null ? game.Level.mummyStrength : 1f);
        switch (id)
        {
            case "ward": return "Worn automatically for the rest of this expedition.";
            case "potion": return "Heals " + GameController.PotionHealing + " over " + GameController.PotionSeconds + " s";
            case "scarabbombs": return "Clears the entire area where the bomb lands.";
            case "arrows": return "Hit 45 each (bow, fully drawn)";
            case "flasks": return "Burst 70 across 3 m, double to mummies";
            case "shield": return "Blocks almost every blow";
            case "armour": return "100% condition. Stops 20 ordinary hits.";
            case "repair": return !game.State.hasArmour ? "Buy or find royal armour first." :
                game.State.durability == 100 ? "Already in perfect condition." : "Restore " + game.State.durability + "% to 100%.";
        }
        WeaponInfo weapon = Weapons.Get(id);
        int blows = Mathf.CeilToInt(mummy / (weapon.damage * Weapons.Effect(id, EnemyKind.Mummy)));
        string fell = blows <= 1 ? "one hit fells a mummy" : "a mummy falls in " + blows + " hits";
        switch (id)
        {
            case "mace": return "Hit " + weapon.damage + ", heavy " + Mathf.RoundToInt(weapon.damage * weapon.heavyFactor) + "; " + fell;
            case "rifle":
                // The tomb guardian is the toughest enemy after Anubis (220 before level and difficulty).
                bool guardian = 220f * mummy / 90f <= weapon.damage;
                return "Hit " + weapon.damage + "; one shot fells " + (guardian ? "any enemy but Anubis" : "most enemies");
            case "dynamite": return "Blast " + weapon.damage + " across " + weapon.radius + " m; clears a room";
        }
        return "Hit " + weapon.damage;
    }

    // Why an item cannot be bought just now ("" when it can).
    public static string Unavailable(GameState state, ShopItem item)
    {
        if (item.id == "armour" && state.hasArmour) return "owned";
        if (item.id == "repair" && !state.hasArmour) return "no armour";
        if (item.id == "repair" && state.durability >= 100) return "fully repaired";
        if (item.id == "ward" && state.Warded) return "worn";
        if (item.id == "ward" && state.peaceful) return "no ghosts";
        if (item.id == "arrows" && !state.weapons.Contains("bow")) return "needs a bow";
        if (item.id == "shield" && state.hasShield) return "owned";
        if (item.id == "potion" && PartnerTrade.BeltSpace(state) == 0) return "belt full (" + GameController.MaxPotions + ")";
        if (item.id != "dynamite" && state.weapons.Contains(item.id)) return "owned";
        int price = Price(state, item);
        if (state.purse < price) return "need " + (price - state.purse) + " more";
        return "";
    }

    public static void Buy(GameController game, string id)
    {
        GameState state = game.State;
        ShopItem item = Supply(id) ?? System.Array.Find(Armoury, g => g.id == id);
        if (item == null) return;
        string why = Unavailable(state, item);
        if (why != "")
        {
            LastSale = item.display + " unavailable. " + WorldBuilder.Capitalise(why) + ".";
            game.Say(LastSale);
            Sound.Play("stamina_empty", 0.5f);
            return;
        }
        int paid = Price(state, item);
        state.purse -= paid;
        switch (id)
        {
            case "ward": game.WearNecklace(); break;
            case "potion": state.potions++; break;
            case "arrows": state.arrows += 10; break;
            case "flasks": state.flasks += 3; if (!state.weapons.Contains("flask")) state.weapons.Add("flask"); break;
            case "shield": state.hasShield = true; break;
            case "armour": case "repair": state.FitArmour(); break;
            case "dynamite": state.dynamite += 3; game.GiveWeapon("dynamite"); break;
            case "scarabbombs": state.scarabBombs += 2; if (!state.weapons.Contains("scarabbomb")) state.weapons.Add("scarabbomb"); break;
            case "bow": state.arrows += 10; game.GiveWeapon(id); break;
            default: game.GiveWeapon(id); break;
        }
        Sound.Play(id == "rifle" || id == "mace" ? "sword_draw" : "weapon_pickup", 0.8f, 0.05f);
        LastSale = (id == "repair" ? "Armour restored to 100%" : id == "ward" ? "Tyet necklace equipped" : "Bought " + item.display.ToLowerInvariant()) + " for " + paid + (paid == 1 ? " coin." : " coins.");
        game.Say(LastSale, true);
        game.SaveSoon();
    }

    // ----- The stall -----

    // Stands the stall against a side wall of the camp, clear of doorways, with a few of
    // its wares laid out on the counter and a lantern overhead.
    public static void BuildStall(RoomData room, Transform parent, List<Vector3> taken)
    {
        Vector3 centre = WorldBuilder.Center(room);
        foreach (string side in new[] { "west", "east", "north" })
        {
            Vector3 outward = Layout.Out(side);
            float half = side == "north" ? room.depth / 2f : room.width / 2f;
            float length = side == "north" ? room.width : room.depth;
            if (length < 6f) continue;
            foreach (float share in new[] { 0f, 0.1f, -0.1f, 0.2f, -0.2f })
            {
                float along = share * length;
                bool clear = Mathf.Abs(along) + 2.4f < length / 2f - 0.2f;     // The stall and its crates fit before the corner.
                foreach (Door door in Layout.DoorsOn(room.id, side))
                    if (Mathf.Abs(door.offset - along) < 3.6f) clear = false;     // Half a doorway plus half the stall and its crates.
                if (!clear) continue;
                Vector3 spot = centre + outward * (half - 0.8f) + Layout.Along(side) * along;
                // Keep clear of the altar, puzzle pieces and anything else already in the camp.
                // The stall and its crates are about 4 m long: test its middle and both ends.
                foreach (Vector3 other in taken)
                    foreach (float end in new[] { -1.8f, 0f, 1.8f })
                    {
                        Vector3 gap = other - (spot + Layout.Along(side) * end);
                        gap.y = 0;
                        if (gap.magnitude < 2.2f) clear = false;
                    }
                if (!clear) continue;
                Build(spot, Quaternion.LookRotation(-outward).eulerAngles.y, parent);
                taken.Add(spot);
                taken.Add(spot + Layout.Along(side) * 1.8f);
                taken.Add(spot - Layout.Along(side) * 1.8f);
                return;
            }
        }
        // No wall is free: stand it in the room, a little toward the far wall, facing the way in.
        Vector3 middle = centre + Vector3.forward * room.depth * 0.18f;
        Build(middle, 180f, parent);
        taken.Add(middle);
    }

    static void Build(Vector3 position, float yaw, Transform parent)
    {
        GameObject root = Shapes.Root("Trader's stall", parent, position);
        root.transform.rotation = Quaternion.Euler(0, yaw, 0);
        if (Models.Spawn("shop_stall", root.transform, Vector3.zero) == null)
            Shapes.Part(PrimitiveType.Cube, "Counter", root.transform, new Vector3(0, 0.5f, 0.3f), new Vector3(2.6f, 1f, 0.5f), Art.Wood(), true);
        // Solid counter and crates, so the explorer stands in front to trade.
        BoxCollider counter = root.AddComponent<BoxCollider>();
        counter.center = new Vector3(0, 0.6f, 0);
        counter.size = new Vector3(4.2f, 1.2f, 1.2f);

        // A recessed panel between the raised rails. The standard quad faces
        // -Z so reverse the yaw on the customer's (+Z) side.
        var panel = Shapes.Part(PrimitiveType.Quad, "Sun panel", root.transform,
            new Vector3(0, .465f, .546f), new Vector3(2.15f, .651f, 1), Art.SunLintel());
        panel.transform.localRotation = Quaternion.Euler(0, 180, 0);
        panel.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Wares on the counter (local +Z is the customer's side).
        Lay(root.transform, "hunting rifle", new Vector3(-0.55f, 1.01f, 0.18f), Quaternion.Euler(0, 90, 90), 1f);
        Lay(root.transform, "bronze mace", new Vector3(-0.95f, 1.03f, 0.42f), Quaternion.Euler(0, -10, -90), 1f);
        Lay(root.transform, "dynamite", new Vector3(0.15f, 1.0f, 0.42f), Quaternion.Euler(90, 70, 0), 1f);
        Lay(root.transform, "healing potion", new Vector3(0.65f, 0.98f, 0.3f), Quaternion.identity, 1f);
        Lay(root.transform, "fire flasks", new Vector3(0.95f, 1.06f, 0.3f), Quaternion.identity, 1f);

        // A lantern hanging under the awning, so the stall can be seen across the camp.
        GameObject lantern = Shapes.Root("Stall lantern", root.transform, Vector3.zero);
        lantern.transform.localPosition = new Vector3(0, 1.95f, 0.1f);
        Firelight.HangingBowl(lantern.transform, .337f, .68f);
        Atmosphere.PointLight(lantern, new Color(1f, .75f, .49f), 5.1f, 2.35f, true);
        lantern.AddComponent<Flicker>();

        Interactable use = root.AddComponent<Interactable>();
        use.kind = InteractKind.Shop;
        use.label = "Trader's stall";
    }

    static void Lay(Transform stall, string item, Vector3 local, Quaternion turn, float scale)
    {
        GameObject model = Shapes.ItemModel(item, stall);
        model.transform.localPosition = local;
        model.transform.localRotation = turn;
        model.transform.localScale = Vector3.one * scale;
    }
}
