// ProfileScreen.cs
// The "Explorers" screen, opened from the title screen: choose who is
// playing, add a new explorer, remove one, and see the high-score table for
// everyone on this PC.

using UnityEngine;

public class ProfileScreen : MonoBehaviour
{
    public static bool Open;
    string newName = "";
    string confirmDelete;        // An explorer waiting for a second click to be removed.
    float scale;

    public static void Show() { Open = true; }

    void Update()
    {
        if (Open && ((UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) || PadInput.Back())) Open = false;
    }

    void OnGUI()
    {
        if (!Open) return;
        GUI.depth = -50;
        scale = Mathf.Max(0.75f, Screen.height / 1080f);
        GUI.color = new Color(0.02f, 0.015f, 0.01f, 0.96f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUIStyle heading = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(40 * scale), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        heading.normal.textColor = UiStyle.Gold;
        GUIStyle label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(21 * scale), richText = true };
        label.normal.textColor = new Color(0.93f, 0.88f, 0.76f);
        GUIStyle small = new GUIStyle(label) { fontSize = Mathf.RoundToInt(17 * scale) };
        GUIStyle button = UiStyle.Button(scale, 21);
        GUIStyle field = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(22 * scale) };

        float width = Mathf.Min(Screen.width - 40 * scale, 1300 * scale);
        Rect area = new Rect((Screen.width - width) / 2f, 30 * scale, width, Screen.height - 60 * scale);
        GUI.Label(new Rect(area.x, area.y, area.width, 60 * scale), "EXPLORERS", heading);

        // Left: who is playing.
        float left = area.x + 20 * scale, column = area.width * 0.42f;
        float y = area.y + 90 * scale;
        GUI.Label(new Rect(left, y, column, 32 * scale), "<color=#E0B04A>Who is playing?</color>", label);
        y += 44 * scale;
        foreach (string name in Profiles.Names.ToArray())
        {
            bool current = name == Profiles.Current;
            Profiles.ScoreEntry best = Profiles.BestFor(name);
            string text = (current ? "> " : "") + name + (best != null ? "   (best " + best.score + ")" : "");
            GUIStyle look = button;
            if (current) { look = new GUIStyle(button); look.normal.background = button.hover.background; look.normal.textColor = button.hover.textColor; }
            if (UiStyle.Button(new Rect(left, y, column - 140 * scale, 46 * scale), text, look)) { Profiles.Switch(name); confirmDelete = null; }
            if (Profiles.Names.Count > 1 && UiStyle.Button(new Rect(left + column - 130 * scale, y, 130 * scale, 46 * scale), confirmDelete == name ? "Sure?" : "Remove", button))
            {
                if (confirmDelete == name) { Profiles.Delete(name); confirmDelete = null; }
                else confirmDelete = name;
            }
            y += 54 * scale;
        }
        y += 16 * scale;
        GUI.Label(new Rect(left, y, column, 30 * scale), "New explorer's name:", small);
        y += 32 * scale;
        newName = GUI.TextField(new Rect(left, y, column - 140 * scale, 44 * scale), newName, 24, field);
        if (UiStyle.Button(new Rect(left + column - 130 * scale, y, 130 * scale, 44 * scale), "Add", button) && Profiles.Create(newName)) newName = "";
        y += 60 * scale;
        GUI.Label(new Rect(left, y, column, 90 * scale), "Each explorer has their own saved expedition and settings. Progress saves as you play.", small);

        // Right: the high-score table.
        float right = area.x + area.width * 0.48f, tableWidth = area.width * 0.5f;
        y = area.y + 90 * scale;
        GUI.Label(new Rect(right, y, tableWidth, 32 * scale), "<color=#E0B04A>High scores on this PC</color>", label);
        y += 44 * scale;
        float[] columns = { 0f, 0.08f, 0.42f, 0.6f, 0.74f, 0.88f };
        string[] titles = { "#", "Explorer", "Score", "Level", "Difficulty", "" };
        for (int c = 0; c < titles.Length; c++) GUI.Label(new Rect(right + tableWidth * columns[c], y, tableWidth * 0.3f, 28 * scale), "<color=#B89A5E>" + titles[c] + "</color>", small);
        y += 32 * scale;
        var top = Profiles.Top(12);
        if (top.Count == 0) GUI.Label(new Rect(right, y, tableWidth, 60 * scale), "No expeditions yet. Scores are kept as you reach each level.", small);
        bool anyConsole = top.Exists(e => e.cheated);
        for (int i = 0; i < top.Count; i++)
        {
            Profiles.ScoreEntry entry = top[i];
            string[] cells = { (i + 1).ToString(), entry.explorer, entry.score.ToString(), entry.won ? "All 6" : entry.level.ToString(), Difficulty.Names[Mathf.Clamp(entry.difficulty, 0, 2)], (entry.won ? "<color=#E0B04A>Won</color> " : "") + (entry.cheated ? "<color=#9A8A70>Console</color>" : "") };
            for (int c = 0; c < cells.Length; c++) GUI.Label(new Rect(right + tableWidth * columns[c], y, tableWidth * 0.34f, 28 * scale), cells[c], small);
            y += 30 * scale;
        }
        if (anyConsole) GUI.Label(new Rect(right, y + 8 * scale, tableWidth, 30 * scale), "Console: the developer console helped on that run.", small);

        if (UiStyle.Button(new Rect(area.x + area.width / 2f - 150 * scale, area.yMax - 50 * scale, 300 * scale, 48 * scale), "Done", button)) Open = false;
    }
}
