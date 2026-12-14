// Collectibles.cs
// Small treasures found in broken clay jars: deben weights (the coins of
// ancient Egypt), amulets, rings and figurines. They are kept in the
// inventory (I), counted toward the score, and never take satchel space.
//
// A broken jar holds, at random: nothing (about half the time), a few deben,
// one treasure (rarer ones less often), a bundle of healing herbs, or arrows.
// Items spill out of the jar and are gathered by walking over them or with E.

using System.Collections.Generic;
using UnityEngine;

public class CollectibleInfo
{
    public string name;          // Item name, as picked up and shown.
    public string model;         // Blender model in Resources/Models.
    public int value;            // Score when collected.
    public int weight;           // How often it turns up (higher is more common).
    public bool rare;            // Rare finds get the title banner.
    public string about;         // Shown in the inventory.
    public float scale;          // Version 2.17: model scale when lying on the floor (0 = the usual small-amulet size).
}

public static class Collectibles
{
    public static readonly CollectibleInfo[] All =
    {
        new CollectibleInfo { name = "copper deben", model = "copper_deben", value = 5, weight = 0, about = "A copper weight of one deben, about 91 grams. Egyptians priced goods in deben of copper." },
        new CollectibleInfo { name = "silver deben", model = "silver_deben", value = 15, weight = 0, about = "A silver deben. Silver was rarer than gold in Egypt and worth more." },
        new CollectibleInfo { name = "scarab amulet", model = "scarab_amulet", value = 40, weight = 30, about = "A lapis scarab. The beetle that rolls the sun each morning stands for rebirth." },
        new CollectibleInfo { name = "eye of horus", model = "eye_of_horus", value = 50, weight = 25, about = "The wedjat eye, an amulet of protection and healing." },
        new CollectibleInfo { name = "isis knot", model = "tyet_amulet", value = 50, weight = 20, about = "A tyet amulet in red jasper, the knot of Isis, for her protection." },
        new CollectibleInfo { name = "ushabti figurine", model = "ushabti", value = 75, weight = 15, rare = true, about = "A faience servant figure, placed in tombs to work for the dead in the afterlife." },
        new CollectibleInfo { name = "gold signet ring", model = "gold_ring", value = 120, weight = 7, rare = true, about = "A gold ring with a turning jade scarab, used to seal documents." },
        new CollectibleInfo { name = "broad collar", model = "broad_collar", value = 250, weight = 3, rare = true, about = "A wesekh collar of gold, lapis, jade and carnelian beads, with falcon-head clasps." },
        // Version 2.17: royal burial treasures (ArtSource/build_relics.py).
        new CollectibleInfo { name = "book of the dead scroll", model = "papyrus_scroll", value = 60, weight = 10, scale = 1.1f, about = "A rolled papyrus of spells to guide the dead through the underworld, painted with the weighing of the heart." },
        new CollectibleInfo { name = "canopic jar", model = "canopic_jar", value = 90, weight = 7, rare = true, scale = 0.8f, about = "An alabaster jar with a royal head for a lid. Four such jars held the organs, guarded by the Sons of Horus." },
        new CollectibleInfo { name = "gold coffinette", model = "gold_coffin", value = 220, weight = 3, rare = true, scale = 0.2f, about = "A miniature coffin of beaten gold and inlay, made to hold a king's embalmed organs. Feathered wings wrap its body." },
        new CollectibleInfo { name = "gold funerary mask", model = "gold_mask", value = 320, weight = 2, rare = true, scale = 0.6f, about = "A small mask of gold with a striped nemes headcloth of lapis, a cobra and a vulture on the brow, and a braided beard." },
    };

    public static CollectibleInfo Find(string name)
    {
        foreach (CollectibleInfo info in All) if (info.name == name) return info;
        return null;
    }

    public static bool Is(string name) => Find(name) != null || name == "healing herbs";

    // Picks a treasure at random, rarer ones less often.
    static CollectibleInfo RandomTreasure()
    {
        int total = 0;
        foreach (CollectibleInfo info in All) total += info.weight;
        int roll = Random.Range(0, total);
        foreach (CollectibleInfo info in All)
        {
            roll -= info.weight;
            if (roll < 0) return info;
        }
        return All[2];
    }

    // What a broken jar holds; the items spill out around it.
    public static void SpillFrom(Vector3 jar)
    {
        GameController game = GameController.Instance;
        int roll = Random.Range(0, 100);
        List<string> found = new List<string>();
        // Version 2.4: more jars hold coins (40 in 100), and sometimes a good handful.
        if (roll < 40)
        {
            int count = Random.Range(1, roll < 8 ? 8 : 5);
            for (int i = 0; i < count; i++) found.Add(Random.value < 0.3f ? "silver deben" : "copper deben");
        }
        else if (roll < 52) found.Add(RandomTreasure().name);
        else if (roll < 56) found.Add("healing herbs");     // Version 2.17: half as often (health is placed where it is needed).
        else if (roll < 66 && game.State.weapons.Contains("bow")) found.Add("arrows");
        else if (roll >= 66 && roll < 70) found.Add("scarab bombs");      // Version 2.17.
        for (int i = 0; i < found.Count; i++)
        {
            Vector3 spot = jar + Quaternion.Euler(0, i * 360f / Mathf.Max(1, found.Count) + Random.Range(0f, 40f), 0) * Vector3.forward * (found.Count > 1 ? 0.5f : 0.2f);
            GameObject item = WorldBuilder.PlaceItemAt(found[i], spot + Vector3.up * 0.05f, game.View.root, false);
            item.AddComponent<SpillHop>();
            item.AddComponent<AutoCollect>();
        }
    }

    // Version 2.17: a sealed jar breaks and the healing ankh inside hops out (taken with E).
    public static void SpillAnkh(Vector3 jar)
    {
        GameController game = GameController.Instance;
        bool building = NetIds.Building;
        NetIds.Building = false;
        GameObject ankh = WorldBuilder.PlaceAnkhAt(jar + Vector3.up * 0.05f, game.View.root);
        NetIds.Building = building;
        ankh.AddComponent<SpillHop>();
        Sound.PlayAt("find_small", jar + Vector3.up, 0.8f, 0f);
        game.Say("A healing ankh was sealed in the jar.");
    }

    // Collected: added to the inventory and the score.
    public static void Collect(GameController game, string item)
    {
        if (item == "healing herbs")
        {
            game.State.health = Mathf.Min(game.State.maxHealth, game.State.health + 20f);
            game.Say("Healing herbs. You chew the bitter leaves and feel stronger. (+20 health)");
            return;
        }
        CollectibleInfo info = Find(item);
        game.State.treasures.Add(item);
        game.State.score += info.value;
        int count = game.State.treasures.FindAll(t => t == item).Count;
        // Version 2.8: deben also go in the purse, to spend at the trader's stall in the camp.
        int coins = Shop.CoinValue(item);
        game.State.purse += coins;
        if (coins > 0) { game.Say("Found: " + item + " (+" + coins + (coins == 1 ? " coin" : " coins") + ")  Purse: " + game.State.purse + "."); return; }
        game.Say("Found: " + item + " (+" + info.value + ")" + (count > 1 ? "  You now have " + count + "." : "  Press I to see your treasures."));
        if (info.rare) game.Banner(item);
    }

    public static int TotalValue(GameState state)
    {
        int total = 0;
        foreach (string item in state.treasures) { CollectibleInfo info = Find(item); if (info != null) total += info.value; }
        return total;
    }
}

// Items spilled from a jar jump out and settle.
public class SpillHop : MonoBehaviour
{
    float age;
    Vector3 start;

    void Start() { start = transform.position; }

    void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / 0.45f);
        transform.position = start + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.45f;
        if (t >= 1f) { transform.position = start; Destroy(this); }
    }
}

// Spilled items are gathered just by walking over them.
public class AutoCollect : MonoBehaviour
{
    void Update()
    {
        GameController game = GameController.Instance;
        if (game == null || game.Player == null || game.Paused || GetComponent<SpillHop>() != null) return;
        Vector3 offset = game.Player.transform.position - transform.position;
        offset.y = 0;
        if (offset.magnitude < 1.1f)
        {
            Interactable item = GetComponent<Interactable>();
            if (item != null) game.Interact(item);
        }
    }
}
