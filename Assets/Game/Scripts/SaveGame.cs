// SaveGame.cs
// Saves the expedition so the player can continue from the title screen.
// Saved: the level reached, the journal tablets, the gods' hidden order,
// weapons and supplies, the satchel, score and Mummies defeated.
//
// Version 2.16: the place in the level is saved too, so quitting part way
// through loses nothing. The game autosaves at the start of each level, after
// anything important (an item taken, a puzzle solved, a relic laid on the
// altar), every 20 seconds of play, on the pause menu and when the game closes.
// The place is: where the explorer last stood safely, health, the rooms seen,
// puzzles solved, relics on the altar, and what is gone from the level (items
// taken, ankhs used, jars broken, hidden walls opened, enemies defeated), plus
// loot still lying on the floor and the trail drawn on the map. Continue
// builds the level again from its layout seed (the same way a co-op partner
// joins, see Coop.cs) and then takes those things away again.
// File: %USERPROFILE%\AppData\LocalLow\DigitalRCS\Pyramid 3D\profiles\<explorer>\save.json

using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class SaveGame
{
    [System.Serializable]
    class SaveData
    {
        public int level;
        public bool lampOn;
        public List<string> inventory, journal, weapons;
        public string[] gods;
        public string weapon;
        public int arrows, flasks, potions, score, mummiesDefeated;
        public bool hasShield;
        public int layoutSeed;
        public int coins, idols, peekLevel, armorFound, armorCharges;
        public bool peekUsed;
        public int difficulty = 1;
        public bool peaceful;            // Version 2.14.
        public List<string> treasures;
        public int purse, dynamite;      // Version 2.8: coins to spend, and sticks of dynamite.
        public int scarabBombs;          // Version 2.17.
        public int lives = 3, nextLifeScore;   // Version 2.17 (lives mode).
        public List<string> codex, levelStars;  // Version 2.17: relic codex and star ratings.
        public float levelSeconds;              // Version 2.17: this level's totals for its summary.
        public int levelKills, levelTreasure, levelMishaps;
        public bool hasPurse;            // False in saves made before 2.8.
        public bool cheated;             // Version 2.16: the developer console changed this expedition.
        public int crystalLevel;
        public bool hasPlace;            // Version 2.16: false in older saves (the level then starts fresh).
        public Place place;
    }

    // Version 2.16: where the explorer is in the level, and what has changed in it.
    [System.Serializable]
    public class Place
    {
        public Vector3 position;
        public float facing;                         // The way the explorer looks (degrees around).
        public Vector3 checkpoint;                   // Where they wake after falling in battle.
        public float health = 100f;
        public string room;
        public List<string> flags = new List<string>(), banked = new List<string>(), visited = new List<string>();
        public List<int> nicheNumbers = new List<int>();
        public List<string> nicheGods = new List<string>();
        public List<int> shared = new List<int>();   // Items taken that are gone for a co-op partner too.
        public List<int> personal = new List<int>(); // Basic gear and ankhs this explorer took or used.
        public List<int> broken = new List<int>(), walls = new List<int>(), defeated = new List<int>();
        public List<string> looseItems = new List<string>();      // Loot still lying on the floor...
        public List<Vector3> loosePlaces = new List<Vector3>();   // ...and where it lies.
        public bool levelFinished;
        public List<Vector3> trail = new List<Vector3>();
    }

    // What has gone from the level since it was built (cleared at each new level).
    // NetIds.Taken and NetIds.OpenedWalls (Coop.cs) hold the rest.
    public static readonly List<int> Personal = new List<int>();
    public static readonly List<int> Broken = new List<int>();
    public static readonly List<int> Defeated = new List<int>();

    public static void NewLevel() { Personal.Clear(); Broken.Clear(); Defeated.Clear(); }
    public static void NoteBroken(int id) { if (id != 0 && !Broken.Contains(id)) Broken.Add(id); }
    public static void NoteDefeated(int netId) { if (netId != 0 && !Defeated.Contains(netId)) Defeated.Add(netId); }
    public static void NotePersonal(int id) { if (id != 0 && !Personal.Contains(id)) Personal.Add(id); }

    static string FilePath => Path.Combine(Profiles.Folder, "save.json");     // Each explorer has their own (see Profiles.cs).

    public static bool Exists => File.Exists(FilePath);

    // The level an explorer's saved expedition has reached (0: none). Read once and remembered,
    // because the title screen asks every frame.
    static string summaryFile;
    static int summaryLevel;
    public static int SavedLevel(string explorer)
    {
        string file = Path.Combine(Profiles.FolderOf(explorer), "save.json");
        if (file == summaryFile) return summaryLevel;
        summaryFile = file;
        summaryLevel = 0;
        try { if (File.Exists(file)) summaryLevel = JsonUtility.FromJson<SaveData>(File.ReadAllText(file))?.level ?? 0; }
        catch (System.Exception problem) { Debug.LogWarning("Could not read the save: " + problem.Message); }
        return summaryLevel;
    }

    // Removes the current explorer's saved expedition (after the pyramid is won).
    public static void Clear()
    {
        summaryFile = null;
        try { if (Exists) File.Delete(FilePath); }
        catch (System.Exception problem) { Debug.LogWarning("Could not clear the save: " + problem.Message); }
    }

    public static void Save(GameState state, Place place = null)
    {
        summaryFile = null;
        SaveData data = new SaveData
        {
            level = state.level, lampOn = state.lampOn,
            // Without a place the level starts fresh, so only the lamp may travel (tools stay behind).
            inventory = place != null ? new List<string>(state.inventory) : state.inventory.FindAll(item => item == "lamp"),
            cheated = state.cheated, crystalLevel = state.crystalLevel, hasPlace = place != null, place = place,
            journal = new List<string>(state.journal), weapons = new List<string>(state.weapons),
            gods = state.gods, weapon = state.weapon,
            arrows = state.arrows, flasks = state.flasks, potions = state.potions,
            score = state.score, mummiesDefeated = state.mummiesDefeated, hasShield = state.hasShield,
            layoutSeed = state.layoutSeed,
            coins = state.coins, idols = state.idols, peekLevel = state.peekLevel, peekUsed = state.peekUsed,
            armorFound = state.armorFound, armorCharges = state.armorCharges, difficulty = state.difficulty, peaceful = state.peaceful,
            treasures = new List<string>(state.treasures),
            purse = state.purse, dynamite = state.dynamite, hasPurse = true, scarabBombs = state.scarabBombs, lives = state.lives, nextLifeScore = state.nextLifeScore,
            codex = new List<string>(state.codex), levelStars = new List<string>(state.levelStars),
            levelSeconds = state.levelSeconds, levelKills = state.levelKills, levelTreasure = state.levelTreasure, levelMishaps = state.levelMishaps,
        };
        // Written to a spare file first, then swapped in, so a crash mid-write cannot spoil the save.
        try
        {
            string spare = FilePath + ".tmp";
            File.WriteAllText(spare, JsonUtility.ToJson(data));
            if (File.Exists(FilePath)) File.Replace(spare, FilePath, null);
            else File.Move(spare, FilePath);
        }
        catch (System.Exception problem) { Debug.LogWarning("Could not save: " + problem.Message); }
    }

    // The place in the level from the save (null for saves made before 2.16).
    public static Place LoadPlace()
    {
        try
        {
            SaveData data = Exists ? JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) : null;
            return data != null && data.hasPlace ? data.place : null;
        }
        catch (System.Exception problem) { Debug.LogWarning("Could not load the place: " + problem.Message); return null; }
    }

    public static GameState Load()
    {
        try
        {
            if (!Exists) return null;
            SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
            if (data == null || data.level < 1) return null;
            GameState state = new GameState
            {
                level = data.level, lampOn = data.lampOn,
                inventory = data.inventory ?? new List<string>(), journal = data.journal ?? new List<string>(),
                weapons = data.weapons != null && data.weapons.Count > 0 ? data.weapons : new List<string> { "fists" },
                weapon = data.weapon ?? "fists",
                arrows = data.arrows, flasks = data.flasks, potions = data.potions,
                score = data.score, mummiesDefeated = data.mummiesDefeated, hasShield = data.hasShield,
                layoutSeed = data.layoutSeed,
                coins = data.coins, idols = data.idols, peekLevel = data.peekLevel, peekUsed = data.peekUsed,
                armorFound = data.armorFound, armorCharges = data.armorCharges, difficulty = data.difficulty, peaceful = data.peaceful,
                treasures = data.treasures ?? new List<string>(),
                purse = data.purse, dynamite = data.dynamite, scarabBombs = data.scarabBombs, lives = data.lives > 0 ? data.lives : 3, nextLifeScore = data.nextLifeScore,
                codex = data.codex ?? new List<string>(), levelStars = data.levelStars ?? new List<string>(),
                levelSeconds = data.levelSeconds, levelKills = data.levelKills, levelTreasure = data.levelTreasure, levelMishaps = data.levelMishaps,
                cheated = data.cheated, crystalLevel = data.crystalLevel,
            };
            // Without a place the level starts fresh, so tools found on it are found again.
            if (!data.hasPlace) state.inventory.RemoveAll(item => item != "lamp");
            // A save from before 2.8 has no purse: fill it with the coins already found.
            if (!data.hasPurse) state.purse = Shop.CoinsFound(state);
            if (!state.weapons.Contains("pistol")) state.weapons.Insert(Mathf.Min(1, state.weapons.Count), "pistol");
            if (data.gods != null && data.gods.Length == 5) state.gods = data.gods;
            return state;
        }
        catch (System.Exception problem)
        {
            Debug.LogWarning("Could not load the save: " + problem.Message);
            return null;
        }
    }
}
