using System;
using System.Collections.Generic;
using UnityEngine;

internal static class QuestItems
{
    internal static RoomData RoomAt(LevelData level, Vector3 at)
    {
        foreach (RoomData room in level.rooms)
            if (GameController.InsideRoom(room, at)) return room;
        return null;
    }

    // A level file records a tool's source, not necessarily its location in this expedition.
    internal static string Location(LevelData level, Vector3 at)
    {
        RoomData room = RoomAt(level, at);
        if (room != null) return room.name;
        foreach (Route route in Layout.Routes)
            if (route.floor.ContainsKey(Layout.Cell(at)))
                return LevelLoader.FindRoom(level, route.exit.from).name + " – " +
                    LevelLoader.FindRoom(level, route.exit.to).name;
        return "Passage";
    }

    internal static Interactable Pickup(string name)
    {
        foreach (Interactable thing in Interactable.Active)
            if (thing && thing.kind == InteractKind.Item && thing.itemName == name) return thing;
        return null;
    }

    internal static string Purpose(LevelData level, GameState state, string item)
    {
        bool used = false;
        foreach (var puzzle in level.puzzles)
        {
            if (Array.IndexOf(puzzle.needs, item) < 0) continue;
            if (state.flags.Contains(puzzle.flag)) { used = true; continue; }
            var target = Array.Find(level.hotspots, x => x.id == puzzle.hotspot);
            if (target == null) continue;
            string room = LevelLoader.FindRoom(level,target.room).name;
            string action = item switch {
                "rope" => "Tie the rope to the anchor ring and secure the crossing.",
                "grain" => "Feed the ibis to open the arch and win her friendship.",
                "bottle" when puzzle.hotspot == "basin" => "The bottle is full. Pour the water into the basin.",
                "bottle" => "Fill the bottle at the cistern, then find the counterweight basin.",
                "bronze key" => "Turn the key in the bronze lock to reach the vault.",
                "bronze mirror" when puzzle.hotspot == "serpent" => "Show the serpent its own reflection to clear the passage.",
                _ => puzzle.action + "."
            };
            return room + "\n\n" + action;
        }
        return used ? "You have used this item in every mechanism that needs it on this floor."
            : "Carried in your satchel until you leave this floor.";
    }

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
        // Parts stay in the mechanism. Keep anything still needed elsewhere.
        if (item is not ("bronze key" or "stone weight" or "rope" or "grain" or "iron weight" or
            "cedar plank" or "brass cog" or "feather" or "stone cube" or "copper rod" or "oil flask")) return false;
        bool installed = false;
        foreach (var puzzle in level.puzzles)
        {
            if (Array.IndexOf(puzzle.needs, item) < 0) continue;
            if (!flags.Contains(puzzle.flag)) return false;
            installed = true;
        }
        return installed;
    }
}
