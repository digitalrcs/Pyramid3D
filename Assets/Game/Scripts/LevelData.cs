// LevelData.cs
// Plain data classes that mirror the JSON files in Assets/Resources/Levels.
// Each level file describes rooms, the exits between them, interactive
// hotspots, puzzles, and where Mummies and healing ankhs appear.
// The content comes from the original text game (Pyramid.Web/Game/World.cs).

using System;
using UnityEngine;

[Serializable]
public class RoomData
{
    public string id;            // Short key used by exits, items and spawns, such as "camp".
    public string name;          // Name shown on screen when the player enters.
    public string description;   // Text from the original game, shown in the message log.
    public string art;           // Room emblem in Resources/RoomArt, used on small reliefs.
    public int gridX;            // Room position on the level grid (east is +X).
    public int gridZ;            // Room position on the level grid (north is +Z).
    public float width = 12f;    // Interior size in metres along X.
    [System.NonSerialized] public bool chamfered;
    public float depth = 12f;    // Interior size in metres along Z.
    public float height = 7f;    // Ceiling height in metres.
    public float floor;          // Floor height in metres (rooms up or down a stairway).
    public float offsetX, offsetZ;   // Metres from the grid position, so rooms need not line up.
    // Chosen once per floor, also used by the separate hidden-wall meshes.
    [NonSerialized] internal int wallStyle, mural;
    public bool lit;             // True when daylight reaches the room without a lamp.
    public bool keepItems;       // Version 2.4: items stay in this room (a reward behind a sealed door), not scattered.
    public string[] items = new string[0];
}

[Serializable]
public class ExitData
{
    public string from;          // Room the passage starts from.
    public string direction;     // north, south, east or west, seen from the "from" room.
    public string toSide;        // Wall of the "to" room the passage enters (empty: opposite of direction).
    public string to;            // Room the passage leads to.
    public string requiresFlag;  // Empty when always open; otherwise the puzzle flag that opens it.
    public string block;         // How a sealed passage looks: "door" or "chasm".
    public string blockedText;   // Message shown when the player tries the sealed passage.
    public string bridge = "plank"; // For a chasm: "plank" (wooden bridge) or "light" (a bridge of light).
}

[Serializable]
public class HotspotData
{
    public string id;            // Puzzles refer to a hotspot by this id.
    public string room;
    public string kind;          // altar, basin, cistern, ibis, ring, tablet, gate.
    public string slot;          // Where in the room: n, s, e, w, ne, nw, se, sw or c (centre).
    public string label;         // Name shown in the interaction prompt.
}

[Serializable]
public class PuzzleData
{
    public string hotspot;       // Hotspot the player uses to attempt this puzzle.
    public string action;        // Verb shown in the prompt, such as "Fill bottle".
    public string cue;           // A clue visible while handling a tool.
    public string[] needs = new string[0];     // Items that must be carried.
    public string[] requires = new string[0];  // Flags that must already be set.
    public string flag;          // Flag set when solved.
    public string response;      // Message shown when solved.
    public string[] hints = new string[0];     // Three hints, from gentle to direct.
    public string[] options = new string[0];   // For a choice puzzle: the choices offered (dial settings, bell marks, names).
    public string[] answer = new string[0];    // For a choice puzzle: the correct choice, or the correct sequence.
    public string command;                     // The original text-game command, for reference.

    public bool IsChoice => options != null && options.Length > 0;
}

[Serializable]
public class SpawnData
{
    public string kind;          // "mummy" or "ankh".
    public string room;
}

[Serializable]
public class TrapData
{
    public string kind;          // spikes, firejet (in a room) or darts, boulder, floor (in a corridor).
    public string room;          // For room traps.
    public string from, to;      // For corridor traps: the two rooms the corridor joins.
}

[Serializable]
public class ReadableData
{
    public string item;          // Picking up this item copies its text into the journal.
    public string text;
}

[Serializable]
public class LevelData
{
    public int number;
    public string name;
    public string objective;
    public string word;          // Answer to speak at the gate.
    public string riddle;
    public string[] relics = new string[0];
    public RoomData[] rooms = new RoomData[0];
    public ExitData[] exits = new ExitData[0];
    public HotspotData[] hotspots = new HotspotData[0];
    public PuzzleData[] puzzles = new PuzzleData[0];
    public SpawnData[] spawns = new SpawnData[0];
    public ReadableData[] readables = new ReadableData[0];
    public TrapData[] traps = new TrapData[0];
    public float mummyStrength = 1f; // Multiplies Mummy health, damage and speed on harder levels.
}

public static class LevelLoader
{
    // Reads Resources/Levels/level{number}.json. Returns null when the file does not exist.
    public static LevelData Load(int number, bool expanded = true, bool deepStore = true)
    {
        TextAsset file = Resources.Load<TextAsset>("Levels/level" + number);
        if (file == null) return null;
        var level = JsonUtility.FromJson<LevelData>(file.text);
        if (expanded) Expand(level, deepStore);
        return level;
    }

    // Keep the original measurements in the level files for expeditions with
    // saved world positions. New floors use the same puzzle graph at a larger scale.
    static void Expand(LevelData level, bool deepStore)
    {
        bool even = level.number % 2 == 0;
        foreach (var room in level.rooms)
        {
            switch (room.id)
            {
                case "hub": room.width = 20; room.depth = 16; room.height = 11; break;
                case "west": room.width = even ? 16 : 12; room.depth = even ? 12 : 16; break;
                case "east": room.width = even ? 12 : 16; room.depth = even ? 16 : 12; break;
                case "gallery": room.width = 18; room.height = 10; break;
                case "study": room.width = 14; break;
                case "x-store":
                    room.width = 16; room.depth = 12; room.height = 8;
                    if (level.number == 1 && deepStore)
                    {
                        // Enough run west of the hub for 8.4 m of descent and
                        // level landings at the doors and bends.
                        room.offsetX = -29;
                        room.floor = -8.4f;
                        room.name = "Sunken Store";
                        room.description = "Water beads on the stone. Behind the old baskets, something glints in the shallows.";
                    }
                    break;
                case "x-guard": room.width = 16; room.depth = 14; break;
                case "x-levers": room.depth = 16; break;
                case "west-shrine": case "east-shrine": case "north-shrine":
                case "x-treasury": case "x-vault": case "x-chamber":
                    room.chamfered = true;
                    room.width = room.id == "north-shrine" || room.id == "x-vault" ? 14 : 12;
                    room.depth = room.id == "west-shrine" || room.id == "x-treasury" ? 14 : 12;
                    room.height = 8;
                    break;
                case "gate" when level.number == 6:
                    room.width = 48; room.depth = 44; room.height = 25;
                    break;
            }
            // Retain aligned doors and leave enough rock around bends and stair landings.
            float Widen(float centre) => (float)Math.Round(centre * 1.25f);
            var at = WorldBuilder.Center(room);
            room.offsetX += Widen(at.x) - at.x;
            room.offsetZ += Widen(at.z) - at.z;
        }
    }

    public static RoomData FindRoom(LevelData level, string id)
    {
        foreach (RoomData room in level.rooms)
            if (room.id == id) return room;
        return null;
    }
}
