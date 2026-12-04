// SaveGame.cs
// Saves the expedition at the start of each level (an autosave), so the
// player can continue from the title screen. Saved: the level reached, the
// journal tablets, the gods' hidden order, weapons and supplies, the lamp,
// score and Mummies defeated. The level itself starts fresh when continued.
// File: %USERPROFILE%\AppData\LocalLow\DigitalRCS\Pyramid 3D\save.json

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
        public bool hasPurse;            // False in saves made before 2.8.
    }

    static string FilePath => Path.Combine(Profiles.Folder, "save.json");     // Each explorer has their own (see Profiles.cs).

    public static bool Exists => File.Exists(FilePath);

    public static void Save(GameState state)
    {
        SaveData data = new SaveData
        {
            level = state.level, lampOn = state.lampOn,
            inventory = state.inventory.FindAll(item => item == "lamp"),
            journal = new List<string>(state.journal), weapons = new List<string>(state.weapons),
            gods = state.gods, weapon = state.weapon,
            arrows = state.arrows, flasks = state.flasks, potions = state.potions,
            score = state.score, mummiesDefeated = state.mummiesDefeated, hasShield = state.hasShield,
            layoutSeed = state.layoutSeed,
            coins = state.coins, idols = state.idols, peekLevel = state.peekLevel, peekUsed = state.peekUsed,
            armorFound = state.armorFound, armorCharges = state.armorCharges, difficulty = state.difficulty, peaceful = state.peaceful,
            treasures = new List<string>(state.treasures),
            purse = state.purse, dynamite = state.dynamite, hasPurse = true,
        };
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(data, true)); }
        catch (System.Exception problem) { Debug.LogWarning("Could not save: " + problem.Message); }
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
                purse = data.purse, dynamite = data.dynamite,
            };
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
