// Profiles.cs
// Several people can play on one PC, each as their own explorer. A profile
// keeps its own saved game and settings, in its own folder:
//   %USERPROFILE%\AppData\LocalLow\DigitalRCS\Pyramid 3D\profiles\<name>\
// The high-score table (highscores.json, next to the profiles) lists the best
// expeditions of every explorer on this PC.
//
// On the first run of this version, an existing saved game and settings are
// moved into a profile called "Explorer", so nobody loses their progress.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class Profiles
{
    [Serializable] class ProfileList { public List<string> names = new List<string>(); public string current = ""; }

    [Serializable]
    public class ScoreEntry
    {
        public string explorer;
        public int score, level, difficulty;
        public bool won;
        public string date;
        public int run;              // The expedition (its layout seed), so one run is one entry.
        public bool cheated;         // Version 2.16: the developer console was used on this run.
    }

    [Serializable] class ScoreList { public List<ScoreEntry> entries = new List<ScoreEntry>(); }

    static ProfileList list;
    static ScoreList scores;
    // Version 2.16: "-savetest" keeps test explorers and saves in a separate folder, so tests
    // never touch the real ones.
    static string Root => SaveTest ? Path.Combine(Application.persistentDataPath, "savetest") : Application.persistentDataPath;
    public static bool SaveTest => Array.IndexOf(Environment.GetCommandLineArgs(), "-savetest") >= 0;
    static string ListPath => Path.Combine(Root, "profiles.json");
    static string ScorePath => Path.Combine(Root, "highscores.json");

    public static string Current { get { Load(); return list.current; } }
    public static List<string> Names { get { Load(); return list.names; } }
    public static string CurrentSafe => Current.Replace("|", "/");

    // The folder for the current explorer's save and settings.
    public static string Folder
    {
        get
        {
            Load();
            string folder = Path.Combine(Root, "profiles", Safe(list.current));
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    // The folder of any explorer (not created if missing).
    public static string FolderOf(string name) => Path.Combine(Root, "profiles", Safe(name));

    static string Safe(string name)
    {
        foreach (char bad in Path.GetInvalidFileNameChars()) name = name.Replace(bad, '_');
        return name.Trim().Length == 0 ? "Explorer" : name.Trim();
    }

    static void Load()
    {
        if (list != null) return;
        try { list = File.Exists(ListPath) ? JsonUtility.FromJson<ProfileList>(File.ReadAllText(ListPath)) : null; }
        catch (Exception problem) { Debug.LogWarning("Could not read profiles: " + problem.Message); }
        if (list == null || list.names.Count == 0)
        {
            list = new ProfileList { names = new List<string> { "Explorer" }, current = "Explorer" };
            // Move an older single save and settings into the first profile.
            string folder = Path.Combine(Root, "profiles", "Explorer");
            Directory.CreateDirectory(folder);
            foreach (string file in new[] { "save.json", "settings.json" })
            {
                string old = Path.Combine(Root, file), moved = Path.Combine(folder, file);
                try { if (File.Exists(old) && !File.Exists(moved)) File.Move(old, moved); } catch (Exception problem) { Debug.LogWarning(problem.Message); }
            }
            SaveList();
        }
        if (!list.names.Contains(list.current)) list.current = list.names[0];
    }

    static void SaveList()
    {
        try { File.WriteAllText(ListPath, JsonUtility.ToJson(list, true)); }
        catch (Exception problem) { Debug.LogWarning("Could not save profiles: " + problem.Message); }
    }

    // Creates an explorer (or switches to it if the name exists). Returns false for an empty name.
    public static bool Create(string name)
    {
        Load();
        name = name.Trim();
        if (name.Length == 0 || name.Length > 24) return false;
        if (!list.names.Contains(name)) list.names.Add(name);
        Switch(name);
        return true;
    }

    // Changes to another explorer: their settings are loaded and applied.
    public static void Switch(string name)
    {
        Load();
        if (!list.names.Contains(name)) return;
        list.current = name;
        SaveList();
        Settings.Load();
        Settings.Apply();
    }

    // Removes an explorer and their saved game (their high scores stay in the table).
    public static void Delete(string name)
    {
        Load();
        if (!list.names.Contains(name) || list.names.Count <= 1) return;
        list.names.Remove(name);
        try { Directory.Delete(Path.Combine(Root, "profiles", Safe(name)), true); } catch (Exception problem) { Debug.LogWarning(problem.Message); }
        if (list.current == name) Switch(list.names[0]);
        SaveList();
    }

    // ----- High scores -----

    static void LoadScores()
    {
        if (scores != null) return;
        try { scores = File.Exists(ScorePath) ? JsonUtility.FromJson<ScoreList>(File.ReadAllText(ScorePath)) : null; }
        catch (Exception problem) { Debug.LogWarning("Could not read high scores: " + problem.Message); }
        if (scores == null) scores = new ScoreList();
    }

    // Records how far this expedition has got (called at each level and at the end).
    public static void Record(GameState state)
    {
        if (state == null || GameController.IsAutomatedRun()) return;
        LoadScores();
        ScoreEntry entry = scores.entries.Find(e => e.explorer == Current && e.run == state.layoutSeed);
        if (entry == null) { entry = new ScoreEntry { explorer = Current, run = state.layoutSeed }; scores.entries.Add(entry); }
        entry.score = Mathf.Max(entry.score, state.score);
        entry.level = Mathf.Max(entry.level, state.level);
        entry.difficulty = state.difficulty;
        entry.won |= state.won;
        entry.cheated |= state.cheated;
        entry.date = DateTime.Now.ToString("yyyy-MM-dd");
        scores.entries.Sort((a, b) => b.score.CompareTo(a.score));
        if (scores.entries.Count > 100) scores.entries.RemoveRange(100, scores.entries.Count - 100);
        try { File.WriteAllText(ScorePath, JsonUtility.ToJson(scores, true)); }
        catch (Exception problem) { Debug.LogWarning("Could not save high scores: " + problem.Message); }
    }

    public static List<ScoreEntry> Top(int count)
    {
        LoadScores();
        return scores.entries.GetRange(0, Mathf.Min(count, scores.entries.Count));
    }

    public static ScoreEntry BestFor(string explorer)
    {
        LoadScores();
        return scores.entries.Find(e => e.explorer == explorer);
    }
}
