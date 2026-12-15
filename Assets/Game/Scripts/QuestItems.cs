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
