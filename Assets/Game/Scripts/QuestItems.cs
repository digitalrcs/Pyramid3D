using System;
using System.Collections.Generic;

internal static class QuestItems
{
    public static bool Required(LevelData level, string item)
    {
        if (item == "lamp" || string.IsNullOrEmpty(item) || level == null) return false;
        if (Array.IndexOf(level.relics, item) >= 0) return true;
        foreach (var puzzle in level.puzzles)
            if (Array.IndexOf(puzzle.needs, item) >= 0) return true;
        return false;
    }

    public static bool Consumed(LevelData level, string item, ICollection<string> flags)
    {
        if (item != "bronze key" && item != "stone weight") return false;
        foreach (var puzzle in level.puzzles)
            if (flags.Contains(puzzle.flag) && Array.IndexOf(puzzle.needs, item) >= 0) return true;
        return false;
    }
}
