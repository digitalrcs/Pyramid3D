// Each explorer owns one GUID directory. Legacy display-name folders are read only during migration.
// A removed explorer remains recoverable on disk, and high scores survive removal.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class Profiles
{
    [Serializable] class ProfileList
    {
        public int schema;
        public List<string> names = new List<string>();
        public List<string> ids = new List<string>();
        public string current = "";
        public List<string> archived = new List<string>();
        public List<string> archivedIds = new List<string>();
    }

    [Serializable]
    public class ScoreEntry
    {
        public string explorer, profileId;
        public int score, level, difficulty;
        public bool won, peaceful;
        public string date;
        public int run;              // The expedition (its layout seed), so one run is one entry.
        public bool cheated;         // Version 2.16: the developer console was used on this run.
    }

    [Serializable] class ScoreList { public List<ScoreEntry> entries = new List<ScoreEntry>(); }

    static ProfileList list;
    static ScoreList scores;
    public static bool SaveTest => RunOptions.Has("-savetest");
    static string Root => RunOptions.DataRoot;
    static string ListPath => Path.Combine(Root, "profiles.json");
    static string ScorePath => Path.Combine(Root, "highscores.json");
    public static string Notice { get; private set; } = "";
    public static bool ReadOnly { get; private set; }
    static bool scoreReadOnly;

    public static string Current { get { Load(); return list.current; } }
    public static List<string> Names { get { Load(); return list.names; } }
    public static IReadOnlyList<string> Archived { get { Load(); return list.archived; } }
    public static string CurrentSafe => Current.Replace("|", "/").Replace("\n", " ").Replace("\r", " ");
    public static string CurrentId { get { Load(); return list.ids[list.names.IndexOf(list.current)]; } }
    public static string Folder => FolderOf(Current);

    // Only the validated profile index defines which saves belong to this game.
    internal static IEnumerable<string> SaveFolders(bool everyone)
    {
        Load();
        if (ReadOnly) throw new IOException("Explorer storage is read-only.");
        if (!everyone) { yield return Folder; yield break; }
        foreach (string id in list.ids) yield return IdFolder(id);
        foreach (string id in list.archivedIds) yield return IdFolder(id);
    }

    static string IdFolder(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("Invalid explorer identifier.");
        return Path.Combine(Root, "explorers", id);
    }

    public static string FolderOf(string name)
    {
        Load();
        int at = list.names.IndexOf(name);
        if (at < 0) throw new ArgumentException("Unknown explorer.");
        return IdFolder(list.ids[at]);
    }

    public static string Existing(string name)
    {
        Load();
        if (list.names.Contains(name)) return name;
        return list.names.Find(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
    }

    public static bool ValidName(string raw)
    {
        string name = raw?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 24 || name.EndsWith(".", StringComparison.Ordinal)
            || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.IndexOfAny(new[] {'<','>','|','/', '\\'}) >= 0)
            return false;
        string device = name.Split('.')[0].TrimEnd().ToUpperInvariant();
        if (device == "CON" || device == "AUX" || device == "PRN" || device == "NUL") return false;
        return !(device.Length == 4 && (device.StartsWith("COM") || device.StartsWith("LPT")) && char.IsDigit(device[3]));
    }

    static ProfileList ReadIndex(string path)
    {
        var data = JsonUtility.FromJson<ProfileList>(File.ReadAllText(path));
        if (data != null && (data.schema < 0 || data.schema > 1)) throw new NotSupportedException("Unknown explorer list version.");
        if (data == null || data.names == null || data.names.Count == 0 ||
            data.names.Exists(string.IsNullOrWhiteSpace) || new HashSet<string>(data.names).Count != data.names.Count)
            throw new InvalidDataException("Invalid explorer list.");
        if (data.schema == 1 && (data.ids == null || data.ids.Count != data.names.Count ||
            data.ids.Exists(id => !Guid.TryParseExact(id, "N", out _)) ||
            new HashSet<string>(data.ids, StringComparer.OrdinalIgnoreCase).Count != data.ids.Count))
            throw new InvalidDataException("Invalid explorer identifiers.");
        data.archived ??= new List<string>();
        data.archivedIds ??= new List<string>();
        if (data.archived.Count != data.archivedIds.Count || data.archived.Exists(string.IsNullOrWhiteSpace) ||
            data.archivedIds.Exists(id => !Guid.TryParseExact(id, "N", out _)))
            throw new InvalidDataException("Invalid explorer archive.");
        var ids = new HashSet<string>(data.ids ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        foreach (string id in data.archivedIds) if (!ids.Add(id)) throw new InvalidDataException("Duplicate explorer identifier.");
        if (!data.names.Contains(data.current)) data.current = data.names[0];
        return data;
    }

    static ProfileList First() => new ProfileList { names = new List<string> { "Explorer" }, current = "Explorer" };

    static void Load()
    {
        if (list != null) return;
        try
        {
            bool fresh = !File.Exists(ListPath) && !File.Exists(ListPath + ".bak");
            if (fresh) list = First();
            else
            {
                try { list = ReadIndex(ListPath); }
                catch (NotSupportedException) { throw; }
                catch (Exception)
                {
                    if (!File.Exists(ListPath + ".bak")) throw;
                    list = ReadIndex(ListPath + ".bak");
                    GameFiles.Archive(ListPath, "damaged");
                    GameFiles.Write(ListPath, File.ReadAllText(ListPath + ".bak"), false);
                    Notice = "The explorer list was recovered from its backup.";
                }
            }
            if (list.schema == 0) Migrate(fresh);
        }
        catch (Exception problem)
        {
            Debug.LogWarning("Explorer storage unavailable: " + problem.Message);
            ReadOnly = true;
            Notice = problem is NotSupportedException
                ? "This explorer list needs a different game version. Your files are unchanged."
                : "Explorer storage is unavailable. Check folder access and restart.";
            list = First();
            list.ids = new List<string> { Guid.NewGuid().ToString("N") };
        }
    }

    static void Migrate(bool firstRun)
    {
        list.ids = new List<string>();
        string baseFolder = Path.Combine(Root, "profiles");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in list.names)
        {
            string id = Guid.NewGuid().ToString("N");
            list.ids.Add(id);
            string safe = name;
            foreach (char bad in Path.GetInvalidFileNameChars()) safe = safe.Replace(bad, '_');
            safe = safe.Trim().TrimEnd('.', ' ');
            if (!ValidName(safe) || GameFiles.Linked(baseFolder))
            {
                Notice = "A legacy folder could not be safely identified. Its files are unchanged.";
                continue;
            }
            if (!seen.Add(safe))
                Notice = "Two explorers shared a folder. Each now has a separate copy of the old save.";
            string old = Path.Combine(baseFolder, safe);
            if (GameFiles.Linked(old)) throw new InvalidDataException("Linked legacy explorer directory.");
            foreach (string file in new[] { "save.json", "save.json.bak", "settings.json", "settings.json.bak" })
            {
                string source = Path.Combine(old, file);
                if (firstRun && !File.Exists(source)) source = Path.Combine(Root, file);
                if (!File.Exists(source) || GameFiles.Linked(source)) continue;
                string dest = IdFolder(id);
                Directory.CreateDirectory(dest);
                File.Copy(source, Path.Combine(dest, file));
            }
        }
        list.schema = 1;
        if (!firstRun) GameFiles.Archive(ListPath, "legacy");
        GameFiles.Write(ListPath, JsonUtility.ToJson(list, true));
    }

    static bool SaveList()
    {
        if (ReadOnly) return false;
        try
        {
            GameFiles.Write(ListPath, JsonUtility.ToJson(list, true));
            Notice = "";
            return true;
        }
        catch (Exception problem)
        {
            Notice = "Could not save the explorer list. Check free space and folder access.";
            Debug.LogWarning(Notice + " " + problem.Message);
            return false;
        }
    }

    public static bool Create(string name)
    {
        Load();
        if (ReadOnly) return false;
        name = name?.Trim() ?? "";
        string existing = Existing(name);
        if (existing != null) return Switch(existing);
        if (!ValidName(name))
        {
            Notice = "Use 1–24 characters. Avoid file symbols, reserved names and a final dot.";
            return false;
        }
        list.names.Add(name);
        list.ids.Add(Guid.NewGuid().ToString("N"));
        if (Switch(name)) return true;
        list.names.RemoveAt(list.names.Count - 1);
        list.ids.RemoveAt(list.ids.Count - 1);
        return false;
    }

    public static bool Switch(string name)
    {
        Load();
        if (ReadOnly || !list.names.Contains(name)) return false;
        string old = list.current;
        list.current = name;
        if (!SaveList()) { list.current = old; return false; }
        SaveGame.Dismiss();
        Settings.Load();
        Settings.Apply();
        return true;
    }

    // Archive the index mapping first. Never recursively delete a folder derived from player input.
    public static void Delete(string name)
    {
        Load();
        int at = list.names.IndexOf(name);
        if (ReadOnly || at < 0 || list.names.Count <= 1) return;
        string id = list.ids[at], old = list.current;
        if (list.ids.FindAll(x => x == id).Count != 1) return;
        try { GameFiles.Archive(ListPath, "removed"); }
        catch (Exception) { Notice = "Could not back up the explorer list. Nothing was removed."; return; }
        list.names.RemoveAt(at);
        list.ids.RemoveAt(at);
        list.archived.Add(name);
        list.archivedIds.Add(id);
        if (old == name) list.current = list.names[0];
        if (!SaveList())
        {
            list.names.Insert(at, name);
            list.ids.Insert(at, id);
            list.archived.RemoveAt(list.archived.Count - 1);
            list.archivedIds.RemoveAt(list.archivedIds.Count - 1);
            list.current = old;
            return;
        }
        if (old == name) { SaveGame.Dismiss(); Settings.Load(); Settings.Apply(); }
        Notice = "Explorer archived. Restore the explorer here at any time.";
    }

    public static bool Restore(int at)
    {
        Load();
        if (ReadOnly || at < 0 || at >= list.archived.Count) return false;
        string name = list.archived[at], id = list.archivedIds[at];
        if (Existing(name) != null)
        {
            Notice = "An active explorer already uses that name. Archive them first.";
            return false;
        }
        list.names.Add(name);
        list.ids.Add(id);
        list.archived.RemoveAt(at);
        list.archivedIds.RemoveAt(at);
        if (!SaveList())
        {
            list.names.RemoveAt(list.names.Count - 1);
            list.ids.RemoveAt(list.ids.Count - 1);
            list.archived.Insert(at, name);
            list.archivedIds.Insert(at, id);
            return false;
        }
        Notice = name + " restored.";
        return true;
    }

    // ----- High scores -----

    static void LoadScores()
    {
        if (scores != null) return;
        try { scores = File.Exists(ScorePath) ? JsonUtility.FromJson<ScoreList>(File.ReadAllText(ScorePath)) : null; }
        catch (Exception problem) { scoreReadOnly = true; Debug.LogWarning("Could not read high scores: " + problem.Message); }
        if (scores == null || scores.entries == null) scores = new ScoreList();
        scores.entries.RemoveAll(e => e == null);
    }

    // Records how far this expedition has got (called at each level and at the end).
    public static void Record(GameState state)
    {
        if (state == null || (GameController.IsAutomatedRun() && !RunOptions.Regression) || ReadOnly) return;
        LoadScores();
        if (scoreReadOnly) return;
        string id = CurrentId;
        ScoreEntry entry = scores.entries.Find(e => (e.profileId == id || (string.IsNullOrEmpty(e.profileId) && e.explorer == Current)) && e.run == state.layoutSeed);
        if (entry == null) { entry = new ScoreEntry { explorer = Current, run = state.layoutSeed }; scores.entries.Add(entry); }
        entry.profileId = id;
        entry.score = Mathf.Max(entry.score, state.score);
        entry.level = Mathf.Max(entry.level, state.level);
        entry.difficulty = state.difficulty;
        entry.peaceful = state.peaceful;
        entry.won |= state.won;
        entry.cheated |= state.cheated;
        entry.date = DateTime.Now.ToString("yyyy-MM-dd");
        scores.entries.Sort((a, b) => b.score.CompareTo(a.score));
        if (scores.entries.Count > 100) scores.entries.RemoveRange(100, scores.entries.Count - 100);
        try { GameFiles.Write(ScorePath, JsonUtility.ToJson(scores, true)); }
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
        string id = list.names.Contains(explorer) ? list.ids[list.names.IndexOf(explorer)] : null;
        return scores.entries.Find(e => (!string.IsNullOrEmpty(id) && e.profileId == id) || string.IsNullOrEmpty(e.profileId) && e.explorer == explorer);
    }
}
