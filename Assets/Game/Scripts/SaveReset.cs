using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Only reachable from the title. Move the two playable snapshots to each
// explorer's existing recovery history. Never erase a directory or a profile.
internal sealed class SaveReset
{
    readonly List<(string live, string backup)> files = new();
    readonly string owner = Profiles.CurrentId;
    internal bool Everyone { get; }
    internal int Count { get; private set; }
    internal bool Cleared { get; private set; }

    SaveReset(bool everyone) { Everyone = everyone; }

    static void RequireTitle()
    {
        if (!GameController.Instance || !GameController.Instance.TitleOpen || Coop.Mode != CoopMode.Off ||
            Profiles.ReadOnly || GameFiles.Linked(RunOptions.DataRoot) ||
            GameFiles.Linked(Path.Combine(RunOptions.DataRoot, "explorers")))
            throw new IOException("Explorer storage isn't available for reset.");
    }

    static void CheckFolder(string folder)
    {
        if (GameFiles.Linked(folder) || GameFiles.Linked(Path.Combine(folder, "history")))
            throw new IOException("Unexpected link in an explorer folder.");
    }

    internal static SaveReset Prepare(bool everyone, out string message)
    {
        message = "";
        try
        {
            RequireTitle();
            var plan = new SaveReset(everyone);
            string prefix = "reset-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + "-";
            foreach (var folder in Profiles.SaveFolders(everyone))
            {
                CheckFolder(folder);
                int before = plan.files.Count;
                foreach (string name in new[] { "save.json", "save.json.bak" })
                {
                    string live = Path.Combine(folder, name);
                    if (Directory.Exists(live) || GameFiles.Linked(live)) throw new IOException("Unexpected save path.");
                    if (File.Exists(live)) plan.files.Add((live, Path.Combine(folder, "history", prefix + name)));
                }
                if (plan.files.Count > before) plan.Count++;
            }
            if (plan.Count > 0) return plan;
            message = everyone ? "There are no saved games to clear." : "This explorer has no saved game.";
        }
        catch (Exception error)
        {
            Debug.LogWarning("Preparing reset: " + error.Message);
            message = "Couldn’t check every save. Nothing changed.";
        }
        return null;
    }

    internal bool Apply(bool undo, out string message)
    {
        var moved = new Stack<(string from, string to)>();
        try
        {
            RequireTitle();
            if (owner != Profiles.CurrentId || Cleared != undo) throw new IOException("Stale selection.");
            foreach (var file in files)
            {
                string folder = Path.GetDirectoryName(file.live);
                CheckFolder(folder);
                string from = undo ? file.backup : file.live, to = undo ? file.live : file.backup;
                if (!File.Exists(from) || GameFiles.Linked(from) || File.Exists(to) || Directory.Exists(to))
                    throw new IOException("Save files changed during confirmation.");
                if (!undo) Directory.CreateDirectory(Path.GetDirectoryName(file.backup));
            }
            foreach (var file in files)
            {
                string from = undo ? file.backup : file.live, to = undo ? file.live : file.backup;
                File.Move(from, to);
                moved.Push((from, to));
            }
            Cleared = !undo;
            message = undo ? "Saved games restored." : "Saved games cleared.";
            return true;
        }
        catch (Exception error)
        {
            Debug.LogWarning("Reset saves: " + error.Message);
            bool repaired = true;
            while (moved.Count > 0)
            {
                var step = moved.Pop();
                try { File.Move(step.to, step.from); }
                catch (Exception problem) { repaired = false; Debug.LogWarning("Restoring save: " + problem.Message); }
            }
            message = repaired ? "Couldn’t change the saved games. Nothing changed. Please check folder access."
                : "Some saves are in recovery history. Check the explorer folders before starting over.";
            return false;
        }
        finally { SaveGame.Dismiss(); }
    }
}
