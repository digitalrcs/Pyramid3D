// GameState.cs
// Everything that describes the player's progress. Kept as plain data so
// it can be saved to a file later (Phase 4).

using System;
using System.Collections.Generic;

[Serializable]
public class GameState
{
    public int level = 1;
    public string room = "camp";
    public float health = 100f;
    public float maxHealth = 100f;
    public bool lampOn;
    public List<string> inventory = new List<string>();
    public List<string> banked = new List<string>();     // Relics laid on the threshold altar.
    [System.NonSerialized] public HashSet<string> flags = new HashSet<string>(); // Solved puzzles and opened passages.
    public List<string> journal = new List<string>();
    [System.NonSerialized] public HashSet<string> visited = new HashSet<string>();
    [System.NonSerialized] public Dictionary<string, int> hintsGiven = new Dictionary<string, int>();
    public string[] gods = { "RA", "ISIS", "THOTH", "ANUBIS", "OSIRIS" }; // Shuffled at the start of a new game.
    // Weapons and supplies (kept between levels, not in the satchel).
    public List<string> weapons = new List<string> { "fists", "pistol" };
    public string weapon = "fists";
    public int arrows, flasks, potions;
    public GunAmmo ammo = new GunAmmo();
    public bool hasShield, heardRa;
    public List<string> searched = new(); // Personal weapons and sarcophagi, by floor and stable placement key.
    public float stamina = 100f, maxStamina = 100f;

    [System.NonSerialized] public Dictionary<int, string> niches = new Dictionary<int, string>(); // Final chamber: niche number -> god.
    public bool won;
    public int layoutSeed;
    public bool expandedRooms = true;
    public bool deepStore = true;   // Old level-one positions use the original west passage.
    public int coins, idols;      // Hidden treasure found.
    public int armorFound;     // Number of armour pickups found in the tomb.
    public bool hasArmour, necklace;
    public int durability;
    public bool Warded => necklace;
    public string ArmourStatus => !hasArmour ? "No armour" : durability > 0 ? "Armour   " + durability + "%" : "Armour broken";
    public void FitArmour()
    {
        hasArmour = true;
        durability = 100;
    }

    // A successful dodge or parry never gets this far. Tiny bites do less
    // damage to the scales than an arrow or a heavy blow from a guardian.
    internal bool AbsorbImpact(float force)
    {
        if (!hasArmour || durability <= 0 || !(force > 0)) return false;
        int wear = force <= 3 ? 1 : force >= 25 ? 10 : 5;
        durability = Math.Max(0, durability - wear);
        return true;
    }

    public float hauntWait = RoyalHaunting.FirstDelay;
    public float catWait = TempleCat.FirstVisit;
    // Feeding opens the arch permanently. Only her own kills spend the six hunts.
    public const int IbisLimit = 6;
    public bool ibisFriend;
    public int ibisKills, ibisFeed;
    public int IbisRemaining => ibisFriend ? Math.Max(0, IbisLimit - ibisKills) : 0;
    public int crystalLevel;      // Level whose gate answer the Crystal of Thoth has revealed.
    public float breath = 15f;    // Seconds of air when under water.
    public int mummiesDefeated;
    public List<string> treasures = new List<string>();   // Deben and amulets from broken jars (see Collectibles.cs).
    public bool peaceful;         // Version 2.14: no enemies (chosen, or locked by parental controls).
    public int difficulty = 1;    // 0 Explorer (easy), 1 Adventurer (normal), 2 Legend (hard).
    public int score;
    // Version 2.8: coins to spend at the trader's stall (see Shop.cs), and sticks of dynamite.
    public int purse, dynamite;
    // Version 2.17: scarab bombs (a weapon that kills every scarab near the burst).
    public int scarabBombs;
    public List<string> fumigated = new(); // Area keys include the floor and survive a lost final life.
    // Version 2.17: lives (used only when Lives is on in the gameplay settings), and the score that earns the next one.
    public int lives = 3, nextLifeScore;
    // Version 2.17: the relic codex (see Codex.cs), best star rating per level ("level:stars"),
    // and this level's running totals for the end-of-level summary.
    public List<string> codex = new List<string>();
    public List<string> levelStars = new List<string>();
    public float levelSeconds;
    public int levelKills, levelTreasure, levelMishaps;
    // Version 2.16: the developer console was used on this expedition (its high score is marked).
    public bool cheated;
    // Version 2.16: this explorer joined someone else's co-op expedition, so it is not saved
    // (it would replace their own expedition). Not written to the save.
    [NonSerialized] public bool joinedPartner;

    public const int SatchelSize = 8;  // Same limit as the text game.

    public bool Has(string item) => inventory.Contains(item);

    public bool HasAll(string[] items)
    {
        foreach (string item in items) if (!inventory.Contains(item)) return false;
        return true;
    }

    public bool FlagsSet(string[] required)
    {
        foreach (string flag in required) if (!flags.Contains(flag)) return false;
        return true;
    }
}
