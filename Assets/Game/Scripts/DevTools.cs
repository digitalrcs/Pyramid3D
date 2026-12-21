// Searchable developer console. Picking a command stages it for editing, never runs it.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static MenuView;

public partial class DevConsole
{
    static readonly string[] Sections = { "Inspect", "Assists", "Travel", "Puzzles", "View", "Co-op", "Game" };
    readonly struct Entry
    {
        public readonly int section;
        public readonly string name, syntax, description;
        public Entry(int group, string usage, string line)
        {
            section = group;
            syntax = usage;
            int space = usage.IndexOf(' ');
            name = space < 0 ? usage : usage.Substring(0, space);
            description = line;
        }
        public string Suggestion => name == syntax ? name : name + " ";
        public bool Matches(string filter) => name.StartsWith(filter, StringComparison.OrdinalIgnoreCase) ||
            description.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static readonly Entry[] Catalog =
    {
        new Entry(0, "fps", "Frame time and graphics preset"),
        new Entry(0, "pos", "Current position and room"),
        new Entry(0, "rooms", "Room names and IDs"),
        new Entry(0, "items", "Count remaining pickups"),
        new Entry(0, "camp", "Check starting gear and reachability"),
        new Entry(0, "enemies", "Count enemies in the level"),
        new Entry(0, "economy", "Check the shop and coin balance"),
        new Entry(0, "gripinfo", "Inspect the explorer pose"),
        new Entry(1, "normal", "Turn off active assists and restore the HUD"),
        new Entry(1, "god", "Toggle damage immunity"),
        new Entry(1, "fly", "Toggle free flight through walls"),
        new Entry(1, "freeze", "Pause or resume enemy movement"),
        new Entry(1, "map", "Find every relic and puzzle tool. Use map off to reset."),
        new Entry(1, "heal", "Restore health, breath and stamina"),
        new Entry(1, "give ITEM", "Add supplies or gear, e.g. give potion"),
        new Entry(1, "ibistest", "Simulate first feeding, open the level 1 arch and equip a pouch"),
        new Entry(1, "wield ID", "Equip a game item by ID"),
        new Entry(1, "coins [N]", "Add coins to the purse"),
        new Entry(1, "peaceful", "Toggle peaceful play"),
        new Entry(1, "kill", "Defeat enemies in this level"),
        new Entry(1, "collect", "Try to take every item"),
        new Entry(1, "treasure", "Collect treasure"),
        new Entry(1, "smash [RANGE]", "Break nearby jars"),
        new Entry(1, "blast", "Preview the blast effect"),
        new Entry(2, "level 1–6", "Go to a level and reset its progress"),
        new Entry(2, "next", "Jump to the next level"),
        new Entry(2, "tp ROOM", "Room, pool, descent, spring or summit"),
        new Entry(2, "passage [N]", "List passages or visit one"),
        new Entry(2, "portal", "Face the level gate"),
        new Entry(2, "stairs [top]", "Move to the stairs"),
        new Entry(2, "item NAME", "Find a pickup"),
        new Entry(2, "shop [open]", "Visit the trader"),
        new Entry(2, "secret [N]", "Find a hidden wall"),
        new Entry(2, "idol", "Open the idol shrine"),
        new Entry(2, "history [N]", "Visit a history stone"),
        new Entry(2, "readstone [N]", "Visit and read a history stone"),
        new Entry(2, "prop NAME", "Find a prop"),
        new Entry(2, "decor NAME", "Find a decoration"),
        new Entry(2, "enemy KIND", "Find an enemy"),
        new Entry(2, "face KIND", "Inspect an enemy up close"),
        new Entry(3, "answer", "Show the gate word"),
        new Entry(3, "gods", "Show the five names in order"),
        new Entry(3, "relics", "Collect the level’s relics"),
        new Entry(3, "reveal", "Open hidden rooms and reveal the map"),
        new Entry(3, "opengate", "Open the exit gate"),
        new Entry(3, "hall", "Visit the great hall"),
        new Entry(3, "anubis", "Start the guardian encounter"),
        new Entry(3, "finale", "Prepare the last level"),
        new Entry(3, "ending", "Preview the ending film"),
        new Entry(3, "victory", "Show the final score screen"),
        new Entry(3, "win", "Complete this expedition"),
        new Entry(4, "hud", "Toggle the on-screen display"),
        new Entry(4, "shot [FILE]", "Save a PNG screenshot"),
        new Entry(4, "photo", "Toggle flight, frozen enemies and hidden HUD"),
        new Entry(4, "thirdperson", "Switch the camera perspective"),
        new Entry(4, "look DEGREES", "Set camera heading"),
        new Entry(4, "view X Y Z YAW PITCH", "Place the camera relative to this room"),
        new Entry(4, "preset NAME", "Low, medium, high or ultra"),
        new Entry(4, "pad", "Toggle controller labels"),
        new Entry(4, "wheel", "Preview the equipment wheel"),
        new Entry(4, "say ID", "Play a voice line"),
        new Entry(4, "gore MODE", "Off, normal or high"),
        new Entry(4, "bleed", "Preview impact decals"),
        new Entry(5, "coop", "Show connection status"),
        new Entry(5, "partner", "Inspect the other explorer"),
        new Entry(5, "coopscreen", "Open co-op options"),
        new Entry(5, "find", "Find hosts on your home network"),
        new Entry(5, "host", "Host this expedition on your network"),
        new Entry(5, "join ADDRESS", "Join another host"),
        new Entry(5, "trade [ITEM]", "Open the trade screen"),
        new Entry(5, "offer ITEM [N]", "Offer supplies"),
        new Entry(5, "ask ITEM [N]", "Request supplies"),
        new Entry(5, "reply yes|no", "Answer the oldest request"),
        new Entry(5, "chat TEXT", "Send a message to your partner"),
        new Entry(5, "voice on|off", "Change co-op voice chat"),
        new Entry(5, "voicestats", "Inspect audio delivery"),
        new Entry(5, "voicetest [FILE]", "Send a synthetic audio test"),
        new Entry(5, "netsim LOSS JITTER", "Test voice packet loss and delay"),
        new Entry(6, "settings [PAGE]", "Open settings by name or tab number"),
        new Entry(6, "save", "Save the expedition now"),
        new Entry(6, "continue", "Load the saved expedition"),
        new Entry(6, "menu", "Toggle the pause menu"),
        new Entry(6, "journal", "Open the journal"),
        new Entry(6, "inventory", "Open the inventory"),
        new Entry(6, "explorers", "Save and open explorer selection"),
        new Entry(6, "title", "Save and return to the main menu"),
        new Entry(6, "newgame", "Choose a new expedition"),
        new Entry(6, "help [TERM]", "Find commands by name or description"),
        new Entry(6, "clear", "Clear the log"),
        new Entry(6, "close", "Close developer tools"),
        new Entry(6, "quit", "Exit the game")
    };

    int section, page, openedAt = -1, completionAt = -1;
    string draft = "", completionPrefix = "", filter = "";
    bool toBottom;
    Vector2 logScroll;
    GUIStyle logText;
    readonly GUIContent logLine = new GUIContent();
    readonly List<int> matches = new List<int>();
    const int PageSize = 6;

    public void OpenTools()
    {
        if (!Unlocked || (Parental.Blocks(Parental.Lock.Cheats) && !Testing)) return;
        game.CommandLineOpen = false;
        game.ConsoleOpen = true;
        game.MenuOpen = false;
        openedAt = Time.frameCount;
        historyIndex = history.Count;
        focusInput = toBottom = true;
        UiStyle.ChangedScreen();
    }

    void Help(string term)
    {
        int count = 0;
        foreach (var entry in Catalog)
            if (term.Length == 0 || entry.Matches(term))
            {
                Print(entry.syntax + "   " + entry.description);
                count++;
            }
        if (count == 0) Print("No matching command. Try help map.");
        else if (term.Length == 0) Print("Pick a tab or start typing. Tab completes a name, Enter runs it.");
    }

    void SetInput(string text)
    {
        input = text;
        focusInput = true;
        page = 0;
        completionAt = -1;
    }

    void Complete()
    {
        if (completionAt < 0) completionPrefix = input.Trim();
        for (int i = 1; i <= Catalog.Length; i++)
        {
            int n = (completionAt + i) % Catalog.Length;
            if (!Catalog[n].name.StartsWith(completionPrefix, StringComparison.OrdinalIgnoreCase)) continue;
            SetInput(Catalog[n].Suggestion);
            completionAt = n;
            break;
        }
    }

    void Submit()
    {
        string command = input.Trim();
        SetInput("");
        draft = "";
        if (command.Length == 0) return;
        if (!command.StartsWith("ptest ", StringComparison.OrdinalIgnoreCase))
        {
            if (history.Count == 0 || history[history.Count - 1] != command) history.Add(command);
            if (history.Count > 80) history.RemoveAt(0);
            Print("> " + command);
        }
        historyIndex = history.Count;
        bool quick = game.CommandLineOpen;
        lastReply = "";
        Run(command);
        if (quick && game.CommandLineOpen)
        {
            Close();
            if (lastReply.Length > 0) resultUntil = Time.unscaledTime + 3.25f;
        }
    }

#if PYRAMID_QA
    internal void StageCheck(string command) => SetInput(command);
    internal void SubmitCheck() => Submit();
#endif

    void HandleKeys()
    {
        var e = Event.current;
        if (e.type != EventType.KeyDown) return;
        switch (e.keyCode)
        {
            case KeyCode.BackQuote:
            case KeyCode.Escape: if (openedAt != Time.frameCount) Close(); break;
            case KeyCode.KeypadEnter:
            case KeyCode.Return: Submit(); break;
            case KeyCode.Tab: Complete(); break;
            case KeyCode.UpArrow:
            case KeyCode.DownArrow:
                if (historyIndex == history.Count) draft = input;
                historyIndex = Mathf.Clamp(historyIndex + (e.keyCode == KeyCode.UpArrow ? -1 : 1), 0, history.Count);
                SetInput(historyIndex == history.Count ? draft : history[historyIndex]);
                break;
            case KeyCode.PageUp: logScroll.y = Mathf.Max(0, logScroll.y - 400 * Scale); break;
            case KeyCode.PageDown: logScroll.y += 400 * Scale; break;
            case KeyCode.L when e.control: lines.Clear(); break;
            default: if (e.character != '`' && e.character != '~') return; break;
        }
        e.Use();
    }

    void OnGUI()
    {
        if (game == null || !Unlocked) return;
        if (!game.ConsoleOpen && !game.CommandLineOpen)
        {
            if (!Hud.Hidden && !game.Paused && !game.LevelFinished && Time.unscaledTime < resultUntil)
                DrawLine(false);
            return;
        }
        GUI.depth = -100;
        HandleKeys();
        if (game.CommandLineOpen) { DrawLine(true); return; }
        if (!game.ConsoleOpen) return;
        float s = Scale;
        float w = Mathf.Min(Screen.width - 72 * s, 1660 * s);
        Rect panel = new Rect((Screen.width - w) / 2f, (Screen.height - 970 * s) / 2, w, 970 * s);
        Fill(ScreenArea, new Color32(0, 5, 8, 134));
        Panel(panel);
        float inner = w / s - 96, split = Mathf.Min(inner * 0.44f, 602);
        Rect At(float x, float y, float width, float height) => new Rect(panel.x + (48 + x) * s, panel.y + y * s, width * s, height * s);

        Text(At(0, 24, 500, 60), "Developer tools", 40 * s, Gold, true);
        Text(At(0, 85, inner - 480, 42), "Level " + game.State.level + "   /   " + game.State.room +
            "     ·     Seed " + game.State.layoutSeed + "     ·     " + SystemInfo.graphicsDeviceType, 21 * s, Muted);
        Text(At(inner - 645, 33, 435, 45), game.State.cheated ? "Assisted expedition" : "No assists used", 22 * s,
            game.State.cheated ? Warning : Jade, true, TextAnchor.MiddleRight);
        if (Button(At(inner - 180, 31, 180, 52), "Close  Esc")) { Close(); return; }
        Text(At(inner - 520, 88, 520, 36), "God  " + State(God) + "      Fly  " + State(Fly) + "      Map  " + State(FullMap)
            + "      Freeze  " + State(Mummy.Frozen), 20 * s, Paper, false, TextAnchor.MiddleRight);
        float tab = inner / Sections.Length;
        for (int i = 0; i < Sections.Length; i++)
            if (Button(At(i * tab, 144, tab - 5, 54), Sections[i], i == section && input.Trim().Length == 0))
            {
                section = i;
                SetInput("");
            }

        string typed = input.Trim();
        int space = typed.IndexOf(' ');
        string query = space < 0 ? typed : typed.Substring(0, space);
        if (query != filter) { page = 0; filter = query; }
        matches.Clear();
        for (int i = 0; i < Catalog.Length; i++)
            if (query.Length == 0 ? Catalog[i].section == section : Catalog[i].Matches(query)) matches.Add(i);

        Text(At(0, 213, split, 39), query.Length > 0 ? "Matching commands" : "Pick a command to edit", 20 * s, Muted);
        if (matches.Count == 0)
            Text(At(0, 274, split, 75), "No match in the command list. Try a shorter name or type help.", 22 * s, Muted, false, TextAnchor.UpperLeft, true);
        for (int j = 0; j < PageSize && j + page * PageSize < matches.Count; j++)
        {
            Entry item = Catalog[matches[j + page * PageSize]];
            if (Row(At(0, 258 + j * 77, split, 73), item.syntax, item.description, false, false, 23))
                SetInput(item.Suggestion);
        }
        int pages = Mathf.Max(1, (matches.Count + PageSize - 1) / PageSize);
        if (pages > 1)
        {
            if (Button(At(0, 730, 140, 46), "Previous", false, 19)) page = (page + pages - 1) % pages;
            Text(At(142, 730, split - 284, 46), (page + 1) + " / " + pages, 20 * s, Muted, false, TextAnchor.MiddleCenter);
            if (Button(At(split - 140, 730, 140, 46), "Next", false, 19)) page = (page + 1) % pages;
        }
        Text(At(split + 36, 213, 186, 39), "Command log", 20 * s, Muted);
        if (Button(At(inner - 384, 208, 243, 45), "Full map & relics", true, 21))
        {
            Run("map");
            return;
        }
        if (Button(At(inner - 131, 214, 126, 36), "Clear log", false, 18)) lines.Clear();
        DrawLog(At(split + 36, 258, inner - split - 36, 518), s);
        Line(panel.x + 48 * s, panel.y + 800 * s, inner * s, Rule);
        Rect field = At(0, 826, inner - 198, 65);
        CommandField(field, 25 * s);
        if (string.IsNullOrEmpty(input))
            Text(At(22, 826, inner - 250, 65), "Type a command or search the list", 22 * s, Muted);
        if (Button(At(inner - 177, 826, 177, 65), "Run", true, 24)) Submit();
        if (passwordEntered)
        {
            if (Button(At(0, 901, 266, 46), "F2   Live command line", false, 20)) OpenLine();
        }
        else Text(At(0, 901, 266, 46), "F2 locked · Enter code in Pause", 17 * s, Muted);
        Text(At(286, 901, inner - 286, 46), "Tab   Complete      ↑ ↓   History      Enter   Run      Gameplay assists mark your score.", 19 * s, Muted);
    }

    string lastReply = "";
    float resultUntil;

    void CommandField(Rect field, float font)
    {
        bool setCursor = focusInput;
        string result = Input(field, "dev-command", input, 512, font);
        if (result != input) { input = result; completionAt = -1; }
        if (setCursor && (game.CommandLineOpen || !PadInput.Active) && Event.current.type == EventType.Repaint)
        {
            GUI.FocusControl("dev-command");
            var editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
            editor.text = input;
            editor.MoveTextEnd();
            focusInput = false;
        }
    }

    // Leave the sights, health, ammo and the two lower corners visible.
    // Commands share history, completion, assisted scoring and execution
    // with the full menu. Results remain in its scrollback after fading.
    void DrawLine(bool editing)
    {
        GUI.depth = -100;
        float s = Scale, w = Mathf.Min(1030 * s, Screen.width - 600 * s);
        var bar = new Rect((Screen.width - w) * .5f, Screen.height - 79 * s, w, 62 * s);
        Fill(bar, new Color32(8, 19, 22, 227));
        Line(bar.x, bar.y, w, Rule);
        var tag = new Rect(bar.x + 13 * s, bar.y, 70 * s, bar.height);
        Text(tag, editing ? "F2  ›" : "DEV", 20 * s, Gold, true, TextAnchor.MiddleCenter);
        var field = new Rect(bar.x + 84 * s, bar.y + 6 * s, w - 96 * s, bar.height - 12 * s);
        if (editing)
        {
            CommandField(field, 23 * s);
            if (input.Length == 0)
                Text(new Rect(field.x + 18*s, field.y, field.width - 22*s, field.height),
                    "Live command    ·    Enter to run    ·    Esc to cancel    ·    ~ for tools", 18 * s, Muted);
        }
        else if (Event.current.type == EventType.Repaint)
        {
            string reply = lastReply.Replace('\n', ' ').Replace('\r', ' ');
            int max = Mathf.Max(16, Mathf.FloorToInt(field.width / (12 * s)));
            Text(field, reply.Length > max ? reply.Substring(0, max - 1) + "…" : reply, 20 * s, Paper);
        }
    }

    static string State(bool on) => on ? "ON" : "off";

    void DrawLog(Rect area, float s)
    {
        Fill(area, new Color32(5, 14, 16, 244));
        int pixels = Mathf.Max(11, Mathf.RoundToInt(21 * s));
        if (logText == null || logText.fontSize != pixels)
            logText = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false, fontSize = pixels, alignment = TextAnchor.UpperLeft };
        if (lines.Count == 0)
        {
            Text(new Rect(area.x + 24 * s, area.y + 20 * s, area.width - 48 * s, 120 * s),
                "Command results appear here. Try fps or rooms to inspect the current level.", 23 * s, Muted, false, TextAnchor.UpperLeft, true);
            return;
        }
        float width = area.width - 20 - 38 * s;
        float height = 25 * s;
        foreach (string line in lines) { logLine.text = line; height += logText.CalcHeight(logLine, width) + 6 * s; }
        if (toBottom) { logScroll.y = Mathf.Max(0, height - area.height); toBottom = false; }
        logScroll = GUI.BeginScrollView(area, logScroll, new Rect(0, 0, area.width - 20, height));
        float y = 12 * s;
        foreach (string line in lines)
        {
            logLine.text = line;
            float lineHeight = logText.CalcHeight(logLine, width);
            if (y + lineHeight >= logScroll.y && y < logScroll.y + area.height)
            {
                logText.normal.textColor = line.StartsWith("> ", StringComparison.Ordinal) ? Jade : Paper;
                GUI.Label(new Rect(18 * s, y, width, lineHeight), logLine, logText);
            }
            y += lineHeight + 6 * s;
        }
        GUI.EndScrollView();
    }
}
