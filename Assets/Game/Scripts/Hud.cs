// Hud.cs
// Draws the on-screen display with Unity's immediate-mode GUI (OnGUI):
// health, relics, inventory, the message log, the crosshair prompt, the
// journal, the gate word prompt and the pause menu.
// Colours follow the original game's gold-on-black look.

using UnityEngine;

public class Hud : MonoBehaviour
{
    static readonly Color Gold = new Color(0.88f, 0.69f, 0.29f);
    static readonly Color Pale = new Color(0.92f, 0.86f, 0.72f);
    static readonly Color Panel = new Color(0f, 0f, 0f, 0.6f);

    GameController game;
    GUIStyle text, title, small, button, field, center;
    float scale;
    string answer = "";
    bool focusField;

    void Start() => game = GetComponent<GameController>();

    void MakeStyles()
    {
        scale = Mathf.Max(0.75f, Screen.height / 1080f);
        text = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(20 * scale), wordWrap = true, richText = true };
        text.normal.textColor = Pale;
        small = new GUIStyle(text) { fontSize = Mathf.RoundToInt(16 * scale) };
        title = new GUIStyle(text) { fontSize = Mathf.RoundToInt(30 * scale), fontStyle = FontStyle.Bold };
        title.normal.textColor = Gold;
        center = new GUIStyle(text) { alignment = TextAnchor.MiddleCenter };
        button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(22 * scale) };
        button.normal.textColor = Gold;
        button.hover.textColor = Color.white;
        field = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(26 * scale), alignment = TextAnchor.MiddleCenter };
    }

    static void Fill(Rect area, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    static void Frame(Rect area)
    {
        Fill(area, Panel);
        Fill(new Rect(area.x, area.y, area.width, 2), Gold);
        Fill(new Rect(area.x, area.yMax - 2, area.width, 2), Gold);
    }

    void OnGUI()
    {
        if (game == null || game.State == null || game.Level == null) return;
        MakeStyles();
        GameState state = game.State;

        DrawStatus(state);
        DrawInventory(state);
        DrawMessages();
        DrawCrosshair();

        if (game.HurtFlash > 0f) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.6f, 0f, 0f, game.HurtFlash));
        if (game.DeathTimer > 0f)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.85f));
            GUI.Label(new Rect(0, Screen.height / 2f - 40 * scale, Screen.width, 80 * scale), "<b>YOU HAVE FALLEN</b>", new GUIStyle(center) { fontSize = Mathf.RoundToInt(40 * scale) });
        }
        if (state.won) { DrawVictory(state); return; }
        if (game.LevelFinished)
            GUI.Label(new Rect(0, Screen.height * 0.2f, Screen.width, 80 * scale), "<color=#E0B04A><b>LEVEL " + state.level + " COMPLETE</b></color>", new GUIStyle(center) { fontSize = Mathf.RoundToInt(44 * scale) });

        if (game.JournalOpen) DrawJournal(state);
        if (game.WordPromptOpen) DrawWordPrompt();
        if (game.ChoiceOpen) DrawChoice();
        if (game.MenuOpen) DrawMenu();
    }

    void DrawStatus(GameState state)
    {
        // Top left: level and room.
        RoomData room = game.CurrentRoom;
        Rect left = new Rect(20 * scale, 20 * scale, 520 * scale, 80 * scale);
        Frame(left);
        GUI.Label(new Rect(left.x + 12 * scale, left.y + 6 * scale, left.width, 40 * scale), "Level " + state.level + " · " + game.Level.name, title);
        GUI.Label(new Rect(left.x + 12 * scale, left.y + 46 * scale, left.width, 30 * scale), room != null ? room.name : "Passage", text);

        // Top right: health, relics, score, lamp.
        Rect right = new Rect(Screen.width - 360 * scale, 20 * scale, 340 * scale, 130 * scale);
        Frame(right);
        float bar = right.width - 24 * scale;
        Rect health = new Rect(right.x + 12 * scale, right.y + 14 * scale, bar, 22 * scale);
        Fill(health, new Color(0.25f, 0.05f, 0.05f));
        Fill(new Rect(health.x, health.y, bar * state.health / state.maxHealth, health.height), new Color(0.75f, 0.15f, 0.1f));
        GUI.Label(health, "Life " + Mathf.CeilToInt(state.health), new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
        GUI.Label(new Rect(right.x + 12 * scale, right.y + 44 * scale, bar, 28 * scale), "Relics on altar: " + state.banked.Count + " / " + game.Level.relics.Length, text);
        GUI.Label(new Rect(right.x + 12 * scale, right.y + 70 * scale, bar, 28 * scale), "Score " + state.score + "   Mummies " + state.mummiesDefeated, text);
        string lamp = !state.Has("lamp") ? "No lamp" : state.lampOn ? "Lamp lit (L)" : "Lamp dark (L)";
        GUI.Label(new Rect(right.x + 12 * scale, right.y + 96 * scale, bar, 28 * scale), lamp, small);

        // Bottom right: controls reminder.
        GUI.Label(new Rect(Screen.width - 620 * scale, Screen.height - 40 * scale, 600 * scale, 30 * scale),
            "WASD move · E use · Click strike · L lamp · J journal · H hint · Esc menu", new GUIStyle(small) { alignment = TextAnchor.MiddleRight });
    }

    void DrawInventory(GameState state)
    {
        float slot = 130 * scale, gap = 8 * scale;
        float total = GameState.SatchelSize * slot + (GameState.SatchelSize - 1) * gap;
        float x = (Screen.width - total) / 2f, y = Screen.height - 110 * scale;
        for (int i = 0; i < GameState.SatchelSize; i++)
        {
            Rect area = new Rect(x + i * (slot + gap), y, slot, 56 * scale);
            Frame(area);
            if (i < state.inventory.Count)
            {
                string item = state.inventory[i];
                bool relic = System.Array.IndexOf(game.Level.relics, item) >= 0;
                string label = relic ? "<color=#E0B04A>" + item + "</color>" : item;
                GUI.Label(area, label, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
            }
        }
    }

    void DrawMessages()
    {
        float y = Screen.height - 150 * scale;
        int shown = 0;
        for (int i = game.Messages.Count - 1; i >= 0 && shown < 4; i--, shown++)
        {
            GameController.Message message = game.Messages[i];
            float age = Time.time - message.time;
            float alpha = Mathf.Clamp01(1f - (age - 9f) / 3f);
            if (alpha <= 0f) break;
            GUIStyle style = new GUIStyle(small);
            Color color = message.important ? Gold : Pale;
            color.a = alpha;
            style.normal.textColor = color;
            float height = style.CalcHeight(new GUIContent(message.text), 620 * scale);
            y -= height + 4 * scale;
            Fill(new Rect(14 * scale, y - 2 * scale, 640 * scale, height + 4 * scale), new Color(0, 0, 0, 0.45f * alpha));
            GUI.Label(new Rect(24 * scale, y, 620 * scale, height), message.text, style);
        }
    }

    void DrawCrosshair()
    {
        if (game.Paused) return;
        float cx = Screen.width / 2f, cy = Screen.height / 2f;
        Fill(new Rect(cx - 2, cy - 2, 4, 4), Gold);
        Interactable target = game.Player != null ? game.Player.Target : null;
        if (target == null) return;
        string prompt = "[E]  " + game.PromptFor(target);
        GUI.Label(new Rect(cx - 400 * scale, cy + 24 * scale, 800 * scale, 40 * scale), "<color=#E0B04A>" + prompt + "</color>", center);
    }

    void DrawJournal(GameState state)
    {
        Rect area = new Rect(Screen.width * 0.2f, Screen.height * 0.12f, Screen.width * 0.6f, Screen.height * 0.7f);
        Frame(area);
        Fill(area, new Color(0, 0, 0, 0.3f));
        GUILayout.BeginArea(new Rect(area.x + 24 * scale, area.y + 16 * scale, area.width - 48 * scale, area.height - 32 * scale));
        GUILayout.Label("JOURNAL", title);
        GUILayout.Label("<color=#E0B04A>Objective</color>  " + game.Level.objective, text);
        GUILayout.Label("<color=#E0B04A>Riddle</color>  " + game.Level.riddle, text);
        GUILayout.Space(10 * scale);
        GUILayout.Label("<color=#E0B04A>Tablets</color>", text);
        if (state.journal.Count == 0) GUILayout.Label("Nothing recorded yet. Read the tablets you find.", small);
        foreach (string entry in state.journal) GUILayout.Label(entry, text);
        GUILayout.Space(10 * scale);
        GUILayout.Label("<color=#E0B04A>Relics on the altar</color>  " + (state.banked.Count == 0 ? "none" : string.Join(", ", state.banked)), text);
        GUILayout.FlexibleSpace();
        GUILayout.Label("Press J or Esc to close.", small);
        GUILayout.EndArea();
    }

    void DrawWordPrompt()
    {
        Rect area = new Rect(Screen.width / 2f - 320 * scale, Screen.height / 2f - 110 * scale, 640 * scale, 220 * scale);
        Frame(area);
        GUI.Label(new Rect(area.x, area.y + 14 * scale, area.width, 40 * scale), "Speak your answer", new GUIStyle(title) { alignment = TextAnchor.MiddleCenter });
        GUI.SetNextControlName("answer");
        answer = GUI.TextField(new Rect(area.x + 60 * scale, area.y + 70 * scale, area.width - 120 * scale, 50 * scale), answer, 30, field);
        if (!focusField) { GUI.FocusControl("answer"); focusField = true; }

        bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
        if (GUI.Button(new Rect(area.x + area.width / 2f - 100 * scale, area.y + 140 * scale, 200 * scale, 50 * scale), "Speak", button) || enter)
        {
            game.SubmitWord(answer);
            answer = "";
            focusField = false;
        }
    }

    // A row of buttons for a choice puzzle (also keys 1 to 5).
    void DrawChoice()
    {
        int count = game.ChoiceOptions.Length;
        float width = Mathf.Max(560f, count * 170f + 60f) * scale;
        Rect area = new Rect(Screen.width / 2f - width / 2f, Screen.height / 2f - 120 * scale, width, 240 * scale);
        Frame(area);
        GUI.Label(new Rect(area.x, area.y + 12 * scale, area.width, 40 * scale), game.ChoiceTitle, new GUIStyle(title) { alignment = TextAnchor.MiddleCenter });
        string sequence = game.ChoiceEntries.Count > 0 ? "So far: " + string.Join(", ", game.ChoiceEntries) : "Choose with the mouse or the number keys.";
        GUI.Label(new Rect(area.x, area.y + 56 * scale, area.width, 30 * scale), sequence, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
        float x = area.x + 30 * scale;
        for (int i = 0; i < count; i++)
        {
            if (GUI.Button(new Rect(x + i * 170 * scale, area.y + 100 * scale, 160 * scale, 56 * scale), (i + 1) + "  " + game.ChoiceOptions[i], button))
                game.Choose(i);
        }
        if (GUI.Button(new Rect(area.x + area.width / 2f - 80 * scale, area.y + 175 * scale, 160 * scale, 44 * scale), "Step back", button))
            game.CloseChoice();
    }

    void DrawVictory(GameState state)
    {
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.55f));
        Rect area = new Rect(Screen.width / 2f - 380 * scale, Screen.height / 2f - 220 * scale, 760 * scale, 440 * scale);
        Frame(area);
        GUI.Label(new Rect(area.x, area.y + 30 * scale, area.width, 60 * scale), "THE PYRAMID IS WON", new GUIStyle(title) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(46 * scale) });
        GUI.Label(new Rect(area.x + 40 * scale, area.y + 110 * scale, area.width - 80 * scale, 140 * scale),
            "The five names become one. Stone gives way to morning.\n\nScore " + state.score + "    Mummies defeated " + state.mummiesDefeated,
            new GUIStyle(text) { alignment = TextAnchor.UpperCenter });
        if (GUI.Button(new Rect(area.x + area.width / 2f - 150 * scale, area.y + 300 * scale, 300 * scale, 54 * scale), "New expedition", button)) game.NewGame();
        if (GUI.Button(new Rect(area.x + area.width / 2f - 150 * scale, area.y + 362 * scale, 300 * scale, 54 * scale), "Quit", button)) game.QuitGame();
    }

    void DrawMenu()
    {
        Rect area = new Rect(Screen.width / 2f - 260 * scale, Screen.height / 2f - 230 * scale, 520 * scale, 460 * scale);
        Frame(area);
        Fill(area, new Color(0, 0, 0, 0.4f));
        GUI.Label(new Rect(area.x, area.y + 20 * scale, area.width, 50 * scale), "PYRAMID", new GUIStyle(title) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(44 * scale) });
        GUI.Label(new Rect(area.x + 30 * scale, area.y + 80 * scale, area.width - 60 * scale, 170 * scale),
            "W A S D: walk (Shift to run)\nMouse: look\nE: take or use what you face\nLeft click: strike\nL: lamp   J: journal   H: hint", new GUIStyle(text) { alignment = TextAnchor.UpperCenter });
        float bx = area.x + area.width / 2f - 140 * scale;
        if (GUI.Button(new Rect(bx, area.y + 270 * scale, 280 * scale, 50 * scale), "Resume", button)) game.MenuOpen = false;
        if (GUI.Button(new Rect(bx, area.y + 330 * scale, 280 * scale, 50 * scale), "New expedition", button)) { game.MenuOpen = false; game.NewGame(); }
        if (GUI.Button(new Rect(bx, area.y + 390 * scale, 280 * scale, 50 * scale), "Quit", button)) game.QuitGame();
    }
}
