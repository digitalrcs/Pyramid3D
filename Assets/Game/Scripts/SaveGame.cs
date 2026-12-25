// Versioned expedition snapshots. Positions, quest state and inventory come from one read.
// Older saves are backed up before migration. Invalid data never starts a replacement run.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class SaveGame
{
    const int Schema = 1;
    [System.Serializable]
    internal class SaveData
    {
        public int schema, contentRevision;
        public int level;
        public bool lampOn;
        public List<string> inventory, journal, weapons;
        public string[] gods;
        public string weapon;
        public int arrows, flasks, potions, score, mummiesDefeated;
        public bool hasAmmo;
        public GunAmmo ammo;
        public bool expandedRooms, deepStore;
        public bool hasShield, heardRa;
        public int layoutSeed;
        public int coins, idols, armorFound, armorCharges;
        public int difficulty = 1;
        public bool peaceful;            // Version 2.14.
        public List<string> treasures;
        public int purse, dynamite;      // Version 2.8: coins to spend, and sticks of dynamite.
        public List<string> fumigated, searched;
        public int scarabBombs;          // Version 2.17.
        public int lives = 3, nextLifeScore;   // Version 2.17 (lives mode).
        public List<string> codex, levelStars;  // Version 2.17: relic codex and star ratings.
        public bool hasHauntClock, ibisFriend;
        public int ibisKills, ibisFeed;
        public float hauntWait, catWait;
        // Floor wards were free pickups. Only the paid necklace carries forward.
        public bool necklace, hasArmour;
        public int durability;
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
        public TreasuryState treasury;
        [NonSerialized] public int source;
        public List<string> sharedKeys, personalKeys, brokenKeys, wallKeys, enemyKeys;
        public int falls;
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

    public static bool Exists => File.Exists(FilePath) || BackupExists;
    public static bool BackupExists => File.Exists(FilePath + ".bak");
    public static string Problem { get; private set; } = "";
    public static bool CanRestartLevel { get; private set; }
    public static void Dismiss() { Problem = ""; CanRestartLevel = false; summaryFile = null; }

    public static void IncompatiblePlace()
    {
        CanRestartLevel = true;
        Problem = "This level has changed. Restart just this level or restore an earlier save.";
    }

    public static bool BeforeReplacement(string reason)
    {
        if (!Exists) return true;
        try
        {
            GameFiles.Archive(FilePath, reason);
            GameFiles.Archive(FilePath + ".bak", reason);
            return true;
        }
        catch (Exception error)
        {
            Debug.LogWarning("Save archive: " + error.Message);
            Problem = "Could not make a safety copy. Your expedition has not been replaced.";
            return false;
        }
    }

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
        try
        {
            if (Exists && !BeforeReplacement("completed")) return;
            File.Delete(FilePath + ".bak");
            File.Delete(FilePath);
        }
        catch (System.Exception problem) { Debug.LogWarning("Could not clear the save: " + problem.Message); }
    }

    public static bool Save(GameState state, Place place = null)
    {
        if (Profiles.ReadOnly || state == null || state.joinedPartner || state.won) return false;
        if (place != null)
        {
            place.sharedKeys = WorldKeys.Encode(place.shared);
            place.personalKeys = WorldKeys.Encode(place.personal);
            place.brokenKeys = WorldKeys.Encode(place.broken);
            place.wallKeys = WorldKeys.Encode(place.walls);
            place.enemyKeys = WorldKeys.Encode(place.defeated, true);
            // Only the old format reads transient network numbers. Do not serialize them again.
            place.shared.Clear();
            place.personal.Clear();
            place.broken.Clear();
            place.walls.Clear();
            place.defeated.Clear();
        }
        summaryFile = null;
        state.ammo.Remember(Settings.Current.limitedAmmo);
        SaveData data = new SaveData
        {
            schema = Schema, contentRevision = WorldKeys.Revision,
            level = state.level, lampOn = state.lampOn,
            hasHauntClock = true, hauntWait = state.hauntWait, catWait = state.catWait, ibisFriend = state.ibisFriend,
            ibisKills = state.ibisKills, ibisFeed = state.ibisFeed, fumigated = state.fumigated, searched = state.searched,
            necklace = state.necklace, hasArmour = state.hasArmour, durability = state.durability,
            // Without a place the level starts fresh, so only the lamp may travel (tools stay behind).
            inventory = place != null ? new List<string>(state.inventory) : state.inventory.FindAll(item => item == "lamp"),
            cheated = state.cheated, crystalLevel = state.crystalLevel, hasPlace = place != null, place = place,
            journal = new List<string>(state.journal), weapons = new List<string>(state.weapons),
            gods = state.gods, weapon = state.weapon,
            arrows = state.arrows, flasks = state.flasks, potions = state.potions,
            hasAmmo = true, ammo = state.ammo, expandedRooms = state.expandedRooms, deepStore = state.deepStore,
            score = state.score, mummiesDefeated = state.mummiesDefeated, hasShield = state.hasShield, heardRa = state.heardRa,
            layoutSeed = state.layoutSeed,
            coins = state.coins, idols = state.idols,
            armorFound = state.armorFound, difficulty = state.difficulty, peaceful = state.peaceful,
            treasures = new List<string>(state.treasures),
            purse = state.purse, dynamite = state.dynamite, hasPurse = true, scarabBombs = state.scarabBombs, lives = state.lives, nextLifeScore = state.nextLifeScore,
            codex = new List<string>(state.codex), levelStars = new List<string>(state.levelStars),
            levelSeconds = state.levelSeconds, levelKills = state.levelKills, levelTreasure = state.levelTreasure, levelMishaps = state.levelMishaps,
        };
        try
        {
            GameFiles.Write(FilePath, JsonUtility.ToJson(data));
            Problem = "";
            return true;
        }
        catch (Exception problem)
        {
            Problem = "Save failed. Check disk space and folder access. Your last good save is still safe.";
            Debug.LogWarning("Could not save: " + problem.Message);
            return false;
        }
    }

    static bool ValidPoint(Vector3 v) => v.sqrMagnitude < 100000000f;
    static bool ValidText(List<string> list) => list != null && !list.Exists(string.IsNullOrEmpty);
    static bool ValidPlace(Place place, LevelData level)
    {
        if (place == null || !ValidPoint(place.position) || !ValidPoint(place.checkpoint)
            || float.IsNaN(place.facing) || float.IsInfinity(place.facing) || !(place.health > 0 && place.health <= 100)
            || !ValidText(place.flags) || !ValidText(place.visited) || !ValidText(place.banked)
            || !ValidText(place.looseItems) || place.loosePlaces == null || place.looseItems.Count != place.loosePlaces.Count
            || place.loosePlaces.Exists(v => !ValidPoint(v)) || place.trail == null || place.trail.Exists(v => !ValidPoint(v))
            || place.nicheNumbers == null || !ValidText(place.nicheGods) || place.nicheNumbers.Count != place.nicheGods.Count
            || place.shared == null || place.personal == null || place.walls == null || place.broken == null || place.defeated == null)
            return false;
        if (place.banked.Exists(x => Array.IndexOf(level.relics, x) < 0)
            || new HashSet<string>(place.banked).Count != place.banked.Count
            || place.nicheNumbers.Exists(x => x < 1 || x > 5)
            || place.nicheGods.Exists(g => Array.IndexOf(GameController.GodNames, g) < 0)) return false;
        return true;
    }

    static bool ValidGods(string[] gods) => gods != null && gods.Length == 5
        && new HashSet<string>(gods).SetEquals(GameController.GodNames);

    // Do not apply a damaged, incompatible or partial snapshot. The player may explicitly
    // choose to restart this level using the valid expedition inventory, score and journal.
    public static bool TryLoad(out GameState state, out Place place, bool backup = false, bool restartLevel = false)
    {
        state = null;
        place = null;
        Dismiss();
        try
        {
            string path = FilePath + (backup ? ".bak" : "");
            if (!File.Exists(path))
            {
                Problem = backup ? "No backup was found." : "This save is missing. You can try its backup.";
                return false;
            }
            string json = File.ReadAllText(path);
            SaveData data = JsonUtility.FromJson<SaveData>(json);
            if (data == null || data.schema < 0 || data.schema > Schema)
            {
                Problem = "This save uses a different format. Check the game version.";
                return false;
            }
            if (data.level < 1 || data.level > 6 || !ValidGods(data.gods) || !ValidText(data.inventory)
                || !ValidText(data.journal) || data.difficulty < 0 || data.difficulty > 2
                || data.score < 0 || data.layoutSeed < 0 || data.potions < 0
                || (data.searched != null && !ValidText(data.searched))
                || (data.fumigated != null && !ValidText(data.fumigated))
                || (data.schema > 0 && (data.contentRevision <= 0 || !ValidText(data.codex)
                    || !ValidText(data.levelStars) || !ValidText(data.treasures) || !ValidText(data.weapons))))
                throw new InvalidDataException("Invalid expedition fields.");
            LevelData level = LevelLoader.Load(data.level);
            if (level == null) throw new InvalidDataException("Unknown level.");
            if (data.hasPlace && !restartLevel)
            {
                if ((data.schema > 0 && data.contentRevision != WorldKeys.Revision) || !ValidPlace(data.place, level))
                {
                    IncompatiblePlace();
                    return false;
                }
                place = data.place;
                place.source = data.schema > 0 ? data.contentRevision : json.Contains("\"scarabBombs\"") ? 217 : 216;
            }
            if ((data.schema == 0 || backup || restartLevel) &&
                !BeforeReplacement(backup ? "recovery" : restartLevel ? "level-restart" : "migration")) return false;
            if (backup)
            {
                // A corrupt primary must never replace the known-good backup on the first autosave.
                GameFiles.Write(FilePath, json, false);
            }
            state = new GameState
            {
                level = data.level, lampOn = data.lampOn,
                hauntWait = data.hasHauntClock && data.hauntWait >= 0f && data.hauntWait <= RoyalHaunting.MaxDelay
                    ? data.hauntWait : RoyalHaunting.FirstDelay,
                catWait = data.hasHauntClock && data.catWait >= 0 && data.catWait <= 315
                    ? data.catWait : TempleCat.FirstVisit,
                searched = data.searched ?? new List<string>(),
                fumigated = data.fumigated ?? new List<string>(),
                necklace = data.necklace,
                // Before durability, armour absorbed three hits per set. Preserve
                // partially used sets and let players repair exhausted finds.
                hasArmour = data.hasArmour || data.armorFound > 0 || data.armorCharges > 0,
                durability = data.hasArmour ? Mathf.Clamp(data.durability, 0, 100) :
                    Mathf.CeilToInt(Mathf.Clamp(data.armorCharges, 0, 3) * (100f / 3f)),
                // Prior expeditions had to feed the ibis to reach the second floor.
                ibisFriend = data.ibisFriend || (!data.hasHauntClock && data.level > 1),
                ibisKills = Mathf.Clamp(data.ibisKills, 0, GameState.IbisLimit),
                ibisFeed = Mathf.Max(0, data.ibisFeed),
                inventory = data.inventory ?? new List<string>(), journal = data.journal ?? new List<string>(),
                weapons = data.weapons != null && data.weapons.Count > 0 ? data.weapons : new List<string> { "fists" },
                weapon = data.weapon ?? "fists",
                arrows = data.arrows, flasks = data.flasks, potions = data.potions,
                ammo = data.hasAmmo && data.ammo != null ? data.ammo : new GunAmmo(),
                score = data.score, mummiesDefeated = data.mummiesDefeated, hasShield = data.hasShield, heardRa = data.heardRa,
                layoutSeed = data.layoutSeed,
                expandedRooms = data.expandedRooms || place == null,
                deepStore = data.deepStore || place == null,
                coins = data.coins, idols = data.idols,
                armorFound = data.armorFound, difficulty = data.difficulty, peaceful = data.peaceful,
                treasures = data.treasures ?? new List<string>(),
                purse = data.purse, dynamite = data.dynamite, scarabBombs = data.scarabBombs, lives = data.lives > 0 ? data.lives : 3, nextLifeScore = data.nextLifeScore,
                codex = data.codex ?? new List<string>(), levelStars = data.levelStars ?? new List<string>(),
                levelSeconds = data.levelSeconds, levelKills = data.levelKills, levelTreasure = data.levelTreasure, levelMishaps = data.levelMishaps,
                cheated = data.cheated, crystalLevel = data.crystalLevel,
            };
            state.ammo.Clamp();
            state.weapons.RemoveAll(Weapons.Retired);
            if (!state.weapons.Contains("fists")) state.weapons.Insert(0, "fists");
            if (Weapons.Retired(state.weapon)) state.weapon = state.weapons.Contains("khopesh") ? "khopesh" : "pistol";
            state.inventory.RemoveAll(Weapons.Retired);
            // Without a place the level starts fresh, so tools found on it are found again.
            if (place == null) state.inventory.RemoveAll(item => item != "lamp");
            bool keptLamp = false;
            state.inventory.RemoveAll(item =>
            {
                if (item != "lamp") return false;
                if (keptLamp) return true;
                keptLamp = true;
                return false;
            });
            if (!keptLamp) state.lampOn = false;
            // A save from before 2.8 has no purse: fill it with the coins already found.
            if (!data.hasPurse) state.purse = Shop.CoinsFound(state);
            if (!state.weapons.Contains("pistol")) state.weapons.Insert(Mathf.Min(1, state.weapons.Count), "pistol");
            IbisFeed.SyncSlot(state);
            if (data.gods != null && data.gods.Length == 5) state.gods = data.gods;
            return true;
        }
        catch (System.Exception problem)
        {
            Debug.LogWarning("Could not load the save: " + problem.Message);
            Problem = "This expedition could not be read. The original has been kept.";
            state = null;
            place = null;
            return false;
        }
    }
}
