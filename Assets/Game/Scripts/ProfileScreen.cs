// Explorer selection is a title-only operation. Archiving leaves every save on disk.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using static MenuView;

public class ProfileScreen : MonoBehaviour
{
    public static bool Open;
    const int PageSize = 6;
    string newName = "", confirmArchive, message;
    int index;
    bool archived;
    List<Profiles.ScoreEntry> scores;
    readonly List<string> details = new List<string>();

    public static void Show()
    {
        var game = GameController.Instance;
        if (!game.TitleOpen || Coop.Mode != CoopMode.Off) return;
        var screen = game.GetComponent<ProfileScreen>();
        screen.newName = "";
        screen.message = Profiles.Notice;
        screen.confirmArchive = null;
        screen.archived = false;
        screen.index = Mathf.Max(0, Profiles.Names.IndexOf(Profiles.Current) / PageSize);
        screen.Refresh();
        Open = true;
        UiStyle.ChangedScreen();
    }

    void Refresh()
    {
        scores = Profiles.Top(10);
        details.Clear();
        foreach (string name in Profiles.Names)
        {
            int level = SaveGame.SavedLevel(name);
            Profiles.ScoreEntry best = Profiles.BestFor(name);
            details.Add((level > 0 ? "Level " + level + " of 6" : "No active expedition") +
                (best != null ? "     ·     Best score " + best.score : ""));
        }
        index = Mathf.Clamp(index, 0, (Count - 1) / PageSize);
    }

    int Count => archived ? Profiles.Archived.Count : Profiles.Names.Count;

    void Close()
    {
        Open = false;
        GameController.Instance.GetComponent<Hud>().ShowMain();
        UiStyle.ChangedScreen();
    }

    void Update()
    {
        if (!Open) return;
        if (PadInput.Back() || Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (confirmArchive != null) confirmArchive = null;
            else if (archived) { archived = false; index = 0; }
            else Close();
        }
    }

    void OnGUI()
    {
        if (!Open) return;
        GUI.depth = -50;
        Background(true);
        float s = Scale;
        Rect area = new Rect((Screen.width - 1310 * s) / 2, (Screen.height - 966 * s) / 2, 1310 * s, 966 * s);
        Rect At(float x, float y, float w, float h) => new Rect(area.x + x * s, area.y + y * s, w * s, h * s);
        Panel(area);
        Text(At(48, 30, 990, 63), "Explorers & scores", 42 * s, Gold, true);
        Text(At(48, 98, 1200, 43), "Each explorer has a separate expedition and settings on this PC.", 23 * s, Paper);
        Line(area.x + 48 * s, area.y + 162 * s, 1214 * s, Rule);

        if (confirmArchive != null)
        {
            Text(At(48, 225, 1160, 65), "Archive " + confirmArchive + "?", 34 * s, Gold, true);
            Text(At(48, 321, 1110, 110), "This removes the explorer from the active list. Their saves and scores stay on this PC. Use the archive to restore them.", 26 * s, Paper, false, TextAnchor.UpperLeft, true);
            if (Button(At(48, 505, 360, 66), "Keep explorer", true)) confirmArchive = null;
            else if (Button(At(434, 505, 360, 66), "Archive explorer"))
            {
                Profiles.Delete(confirmArchive);
                confirmArchive = null;
                message = Profiles.Notice;
                Refresh();
            }
            return;
        }

        Text(At(48, 182, 397, 50), archived ? "Archived explorers" : "Choose an explorer", 26 * s, Jade, true);
        if ((Profiles.Archived.Count > 0 || archived) && Button(At(446, 182, 154, 48), archived ? "Active list" : "Archive", false, 20))
        { archived = !archived; index = 0; message = ""; UiStyle.ChangedScreen(); }

        for (int i = index * PageSize; i < Count && i < (index + 1) * PageSize; i++)
        {
            float y = 252 + (i % PageSize) * 83;
            if (archived)
            {
                Text(At(48, y, 376, 68), Profiles.Archived[i], 24 * s, Paper);
                if (Button(At(434, y, 166, 68), "Restore"))
                {
                    if (Profiles.Restore(i)) { archived = false; index = (Profiles.Names.Count - 1) / PageSize; }
                    message = Profiles.Notice;
                    Refresh();
                    break;
                }
                continue;
            }
            string name = Profiles.Names[i];
            bool canArchive = Profiles.Names.Count > 1 && !Profiles.ReadOnly;
            if (Row(At(48, y, canArchive ? 412 : 552, 76), name, details[i], name == Profiles.Current, false, 23))
            {
                if (Profiles.Switch(name)) { Close(); return; }
                message = Profiles.Notice;
            }
            if (canArchive && Button(At(470, y, 130, 76), "Archive", false, 19)) { confirmArchive = name; UiStyle.ChangedScreen(); }
        }
        if (Count > PageSize)
        {
            int pages = (Count + PageSize - 1) / PageSize;
            if (Button(At(48, 752, 150, 43), "Previous", false, 19)) index = (index + pages - 1) % pages;
            Text(At(210, 752, 229, 43), (index + 1) + " / " + pages, 20 * s, Muted, false, TextAnchor.MiddleCenter);
            if (Button(At(449, 752, 151, 43), "Next", false, 19)) index = (index + 1) % pages;
        }
        if (!archived && !Profiles.ReadOnly)
        {
            bool enter = GUI.GetNameOfFocusedControl() == "add-explorer" && Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            if (enter) Event.current.Use();
            newName = Input(At(48, 810, 374, 57), "add-explorer", newName, 24, 23 * s);
            if (newName.Length == 0) Text(At(75, 810, 340, 57), "New explorer name", 19 * s, Muted);
            if (Button(At(436, 810, 164, 57), "Add & use", false, 20) || enter)
            {
                if (Profiles.Existing(newName.Trim()) != null) message = "That explorer already exists. Select their name above.";
                else if (Profiles.Create(newName)) { Close(); return; }
                else message = Profiles.Notice;
            }
        }

        Text(At(677, 182, 578, 50), "High scores", 26 * s, Jade, true);
        if (scores.Count == 0)
            Text(At(677, 264, 536, 115), "Reach the next level to see how your expedition ranks.", 23 * s, Muted, false, TextAnchor.UpperLeft, true);
        for (int i = 0; i < scores.Count; i++)
        {
            var e = scores[i];
            float y = 252 + i * 58;
            Text(At(677, y, 47, 49), (i + 1).ToString("00"), 20 * s, Muted);
            Text(At(733, y, 231, 49), e.explorer, 22 * s, Paper, true);
            Text(At(967, y, 150, 49), (e.won ? "Won" : "Lv " + e.level) + (e.cheated ? "  ·  Assisted" : ""), 18 * s, e.cheated ? Warning : Muted);
            Text(At(1122, y, 138, 49), e.score.ToString("N0"), 24 * s, Gold, true, TextAnchor.MiddleRight);
            Line(area.x + 677 * s, area.y + (y + 53) * s, 585 * s, Rule);
        }
        if (!string.IsNullOrWhiteSpace(message))
            Text(At(48, 883, 917, 70), message, 20 * s, Warning, false, TextAnchor.MiddleLeft, true);
        if (Button(At(1008, 887, 252, 54), "Back", true)) Close();
    }
}
