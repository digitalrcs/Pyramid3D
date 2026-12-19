// Title and pause navigation. Save recovery and starting over are explicit player choices.
using UnityEngine;
using UnityEngine.InputSystem;
using static MenuView;

public partial class Hud
{
    enum FrontPage { Main, Explorer, Difficulty, Replace, Recovery, Help, Update, Entering }
    enum ExitAction { None, Title, Quit }
    FrontPage page;
    ExitAction leaving;
    bool focusName, leaveFailed;
    int pickedMode;
    string explorerName = "", notice = "";
    string titleProfile;
    int titleLevel, nextRefresh;
    bool titleSave, titleBackup;

    public void ShowMain()
    {
        page = FrontPage.Main;
        leaving = ExitAction.None;
        notice = "";
        titleProfile = null;
        focusName = leaveFailed = false;
        UiStyle.ChangedScreen();
    }

    void Change(FrontPage next)
    {
        page = next;
        notice = "";
        focusName = next == FrontPage.Explorer && !PadInput.Active;
        UiStyle.ChangedScreen();
    }

    public bool GoBack()
    {
        if (Updater.Busy) { Updater.Cancel(); return true; }
        if (page == FrontPage.Update) Updater.ClearStatus();
        if (page == FrontPage.Entering) return true;
        if (leaving != ExitAction.None) { ShowMain(); return true; }
        if (page == FrontPage.Main) return false;
        if (page == FrontPage.Recovery) SaveGame.Dismiss();
        Change(page == FrontPage.Replace ? FrontPage.Difficulty :
               page == FrontPage.Difficulty ? FrontPage.Explorer : FrontPage.Main);
        return true;
    }

    // The developer preview uses the same views as real menu navigation.
    public void Preview(string view)
    {
        ShowMain();
        if (view == "name") BeginSolo();
        else if (view == "difficulty") ChooseDifficulty();
        else if (view == "help") Change(FrontPage.Help);
#if PYRAMID_QA
        else if (view == "update" && RunOptions.Regression) Change(FrontPage.Update);
#endif
    }

    void BeginSolo()
    {
        explorerName = Profiles.Current;
        Change(FrontPage.Explorer);
    }

    internal void ChooseDifficulty()
    {
        explorerName = Profiles.Current;
        Change(FrontPage.Difficulty);
    }

    void RefreshSummary()
    {
        if (titleProfile == Profiles.Current && Time.frameCount < nextRefresh) return;
        titleProfile = Profiles.Current;
        titleSave = SaveGame.Exists;
        titleBackup = SaveGame.BackupExists;
        titleLevel = titleSave ? SaveGame.SavedLevel(titleProfile) : 0;
        nextRefresh = Time.frameCount + 90;
    }

    void ResumeSave(bool backup = false, bool restart = false)
    {
        StartCoroutine(EnterLevel(true, backup, restart));
    }

    void BeginMode(int mode)
    {
        pickedMode = mode;
        if (SaveGame.Exists && page != FrontPage.Replace) { Change(FrontPage.Replace); return; }
        StartCoroutine(EnterLevel(false, false, false));
    }

    System.Collections.IEnumerator EnterLevel(bool resume, bool backup, bool restart)
    {
        if (page == FrontPage.Entering) yield break;
        FrontPage from = page;
        Change(FrontPage.Entering);
        // Present the transition before asset loading or the first render
        // blocks the main thread, even if the click came in a Repaint event.
        yield return null;
        yield return null;
        if (!game.TitleOpen) { ShowMain(); yield break; }
        if (resume)
        {
            if (game.ContinueGame(backup, restart)) { ShowMain(); yield break; }
            titleProfile = null;
            Change(FrontPage.Recovery);
            yield break;
        }
        if (!game.StartExpedition(pickedMode == 3 ? 0 : pickedMode, pickedMode == 3))
        {
            Change(from);
            notice = Profiles.ReadOnly ? Profiles.Notice : SaveGame.Problem;
            yield break;
        }
        ShowMain();
        IntroFilm.Play(game.gameObject, null);
    }


    void DrawTitle()
    {
        RefreshSummary();
        Background(page == FrontPage.Help);
        if (page == FrontPage.Help) { Guide(); return; }
        float s = MenuView.Scale;
        float width = Mathf.Min(Screen.width * .44f, 596 * s);
        // Keep the tablet beside the doorway, including on a 32:9 display.
        float stage = Mathf.Min(Screen.width, Screen.height * 2.18f);
        float x = Mathf.Max(59 * s, Mathf.Min(Screen.width * .064f, (Screen.width * .42f - width) / 2f));
        if (Screen.width > stage) x = (Screen.width - stage + stage * .27f - width) * .5f;
        float top = (Screen.height - 960 * s) * .5f;
        MenuView.Panel(new Rect(x - 34 * s, top - 5 * s, width + 68 * s, 970 * s));
        Rect At(float y, float h) => new Rect(x, top + y * s, width, h * s);

        TitleText.Inlaid(At(18, 115), "PYRAMID 3D", 85 * s);
        Text(At(136, 40), "T H E   C H A M B E R   O F   T H E   G O D S", 20 * s, Paper, false, TextAnchor.MiddleCenter, carved: true);
        StoneMenu.Divider(At(187, 41));
        float y = 239;
        bool Action(string label, string detail = null, bool primary = false, bool danger = false)
        {
            float h = detail != null ? 94 : page == FrontPage.Main && Updater.AvailableVersion != null ? 60 : 68;
            bool hit = Row(At(y, h), label, detail, primary, danger, 28);
            y += h + 7;
            return hit;
        }
        void Header(string label)
        {
            Text(At(y, 50), label, 32 * s, MenuView.Gold, true);
            y += 65;
        }
        void Explain(string body, float height = 96)
        {
            Text(At(y, height), body, 23 * s, Paper, false, TextAnchor.UpperLeft, true);
            y += height + 14;
        }

        switch (page)
        {
            case FrontPage.Update:
                Header("Update Pyramid 3D");
                if (Updater.Busy)
                {
                    Explain(Updater.Status, 160);
                    if (Updater.CanCancel && Action("Cancel download")) Updater.Cancel();
                }
                else
                {
                    Explain("Download version " + Updater.AvailableVersion +
                        " from GitHub? Windows will check the publisher before installation. The game will close and restart.", 210);
                    if (Action("Back to main menu")) GoBack();
                    if (Action("Download and install", null, true)) Updater.Begin(game);
                }
                break;

            case FrontPage.Entering:
                Header("Entering the pyramid");
                Explain("Preparing the chambers, light and sound. The first visit may take a little longer.", 176);
                break;
            case FrontPage.Main:
                Text(At(y, 38), "Playing as  " + Profiles.Current, 23 * s, Jade, true, TextAnchor.MiddleCenter, carved: true);
                y += 55;
                if (!Profiles.ReadOnly)
                {
                    if (titleSave && Action(titleLevel > 0 ? "Continue expedition" : "Recover expedition",
                        titleLevel > 0 ? "Level " + titleLevel + " of 6  ·  Resume your last save" : "Check the save or use a backup", true))
                        ResumeSave();
                    if (Action(titleSave ? "New expedition" : "Play solo", titleSave ? null : "Choose an explorer and difficulty", !titleSave)) BeginSolo();
                    if (Action("Play co-op")) CoopScreen.Show();
                }
                if (Action("Explorers & scores")) ProfileScreen.Show();
                if (Action("How to play")) Change(FrontPage.Help);
                if (Action("Settings")) SettingsScreen.Show();
                if (Action("Quit game")) game.QuitGame();
                if (Updater.AvailableVersion != null && !Updater.Busy)
                    if (Action("Update to " + Updater.AvailableVersion)) Change(FrontPage.Update);
                break;

            case FrontPage.Explorer:
                Header("Who’s playing?");
                Explain("Keep the current name or type a new one. Each explorer has a separate save.", 86);
                bool enter = Event.current.type == EventType.KeyDown &&
                    (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter) &&
                    GUI.GetNameOfFocusedControl() == "new-explorer";
                if (enter) Event.current.Use();
                explorerName = Input(At(y, 68), "new-explorer", explorerName, 24, 29 * s);
                if (focusName && Event.current.type == EventType.Repaint)
                {
                    GUI.FocusControl("new-explorer");
                    var editor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
                    editor.SelectAll();
                    focusName = false;
                }
                y += 100;
                if (Action("Choose difficulty", null, true) || enter)
                {
                    if (Profiles.Create(explorerName))
                    {
                        SaveGame.Dismiss();
                        titleProfile = null;
                        explorerName = Profiles.Current;
                        Change(FrontPage.Difficulty);
                    }
                    else notice = Profiles.Notice;
                }
                if (Action("Choose an existing explorer")) { ShowMain(); ProfileScreen.Show(); }
                if (Action("Back")) GoBack();
                break;

            case FrontPage.Difficulty:
                Header("Choose difficulty");
                bool peacefulOnly = Parental.Blocks(Parental.Lock.Fighting);
                if (peacefulOnly) Explain("Family settings allow exploration without enemies.");
                else
                {
                    if (Action("Explorer  ·  Easy", "One attacker at a time and faster healing")) BeginMode(0);
                    if (Action("Adventurer  ·  Normal", "Up to two attackers at once", true)) BeginMode(1);
                    if (Action("Legend  ·  Hard", "Stronger enemies, up to three at once")) BeginMode(2);
                }
                if (Action("Peaceful", "Solve puzzles and find treasure without enemies", peacefulOnly)) BeginMode(3);
                if (Action("Back")) GoBack();
                break;

            case FrontPage.Replace:
                Header("Start a new expedition?");
                Explain(Profiles.Current + (titleLevel > 0 ? " has reached level " + titleLevel + "." : " has a saved expedition.") +
                    " Starting over replaces this save. A recovery copy will stay on this PC.", 148);
                if (Action("Keep current save", null, true)) ShowMain();
                if (Action("Start over", pickedMode == 3 ? Difficulty.PeacefulName : Difficulty.Names[pickedMode], false, true)) BeginMode(pickedMode);
                if (Action("Back")) GoBack();
                break;

            case FrontPage.Recovery:
                Header("Save recovery");
                Explain(Profiles.ReadOnly ? Profiles.Notice : SaveGame.Problem, 132);
                if (!Profiles.ReadOnly && titleBackup && Action("Restore backup", "Use the previous autosave", true)) ResumeSave(true);
                if (!Profiles.ReadOnly && SaveGame.CanRestartLevel && Action("Restart this level", "Keep earlier levels and reset this floor")) ResumeSave(false, true);
                if (Action("Back to main menu")) GoBack();
                break;
        }

        string note = notice.Length > 0 ? notice : page == FrontPage.Update && !Updater.Busy ? Updater.Status :
            page == FrontPage.Main ? Profiles.Notice : "";
        if (!string.IsNullOrEmpty(note)) Text(At(867, 84), note, 20 * s, Warning, false, TextAnchor.MiddleCenter, true);
        else
        {
            Text(At(884, 34), PadInput.Active ? "D-pad   Move       " + PadInput.Label("Use") + "   Select       " + PadInput.Label("Back to game") + "   Back"
                : "Arrow keys   Move       Enter   Select       Esc   Back", 18 * s, Paper, false, TextAnchor.MiddleCenter);
            Text(At(922, 28), "DigitalRCS     /     v" + Application.version, 16 * s, Muted, false, TextAnchor.MiddleCenter);
        }
    }

    public bool ReturnToTitle(bool force = false)
    {
        if (!force && !game.State.won && !game.State.joinedPartner && !game.TitleOpen &&
            (!RunOptions.Automated || Profiles.SaveTest) && !game.SaveNow(true))
        {
            leaveFailed = true;
            return false;
        }
        if (Coop.Mode != CoopMode.Off) Coop.Instance.Stop();
        game.TitleOpen = true;
        if (game.Player != null && !IntroFilm.Playing) game.Player.view.enabled = false;
        game.MenuOpen = game.JournalOpen = game.MapOpen = game.InventoryOpen = game.ShopOpen = false;
        Hidden = false;
        DevConsole.ResetAssists();
        ShowMain();
        return true;
    }

    void DrawMenu()
    {
        Fill(ScreenArea, new Color32(3, 10, 12, 172));
        if (page == FrontPage.Help) { Guide(); return; }
        float s = MenuView.Scale;
        bool guest = game.State.joinedPartner;
        bool dev = DevConsole.Unlocked && !Parental.Blocks(Parental.Lock.Cheats);
        float w = 1160 * s, h = 802 * s;
        Rect area = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
        MenuView.Panel(area);
        Rect At(float x, float y, float width, float height) => new Rect(area.x + x * s, area.y + y * s, width * s, height * s);
        Text(At(56, 37, 1050, 43), Coop.Active ? "CO-OP   /   " + Coop.PartnerName + " is still playing" : "EXPEDITION PAUSED", 22 * s, Jade, true);
        Text(At(56, 90, 1040, 65), game.Level.name, 46 * s, Paper, true);
        Line(area.x + 56 * s, area.y + 172 * s, 1048 * s, Rule);
        if (leaving != ExitAction.None)
        {
            Text(At(56, 220, 1030, 56), leaveFailed ? "Couldn’t save this time" :
                leaving == ExitAction.Title ? "Return to the main menu?" : "Quit the game?", 36 * s, MenuView.Gold, true);
            string details = leaveFailed ? "Your previous save is safe. Retry saving or leave without your latest progress."
                : guest ? "You’ll leave your partner’s expedition. Your solo save stays as it was."
                : Coop.Active ? "Your expedition will be saved and the co-op session will end." : "Your expedition will be saved before you leave.";
            Text(At(56, 300, 960, 105), details, 26 * s, Paper, false, TextAnchor.UpperLeft, true);
            if (Row(At(56, 448, 650, 70), "Stay in game", null, true)) ShowMain();
            else if (Row(At(56, 530, 650, 70), leaveFailed ? "Retry save" : leaving == ExitAction.Quit ? "Quit game" : "Return to main menu"))
            {
                if (leaving == ExitAction.Title) ReturnToTitle();
                else if (!guest && (!RunOptions.Automated || Profiles.SaveTest) && !game.SaveNow(true)) leaveFailed = true;
                else game.QuitGame();
            }
            else if (leaveFailed && Row(At(56, 612, 650, 70), "Leave without saving", null, false, true))
            {
                if (leaving == ExitAction.Title) ReturnToTitle(true); else game.QuitGame();
            }
            return;
        }
        float rowY = 206;
        bool Action(string label, bool primary = false)
        {
            bool hit = Row(At(56, rowY, 440, 65), label, null, primary);
            rowY += 75;
            return hit;
        }
        if (Action("Resume", true)) game.MenuOpen = false;
        if (Action("How to play")) Change(FrontPage.Help);
        if (Action("Settings")) SettingsScreen.Show();
        if (Action(Coop.Mode == CoopMode.Off ? "Play co-op" : "Manage co-op")) CoopScreen.Show();
        if (dev && Action("Developer tools")) game.GetComponent<DevConsole>().OpenTools();
        if (Action("Main menu")) { leaving = ExitAction.Title; UiStyle.ChangedScreen(); }
        if (Action("Quit game")) { leaving = ExitAction.Quit; UiStyle.ChangedScreen(); }

        Text(At(564, 205, 530, 45), Profiles.Current, 30 * s, MenuView.Gold, true);
        Text(At(564, 257, 530, 42), "Level " + game.State.level + " of 6    /    " + (game.CurrentRoom?.name ?? "Passage"), 23 * s, Paper);
        Text(At(564, 303, 530, 42), "Relics on altar    " + game.State.banked.Count + " / " + game.Level.relics.Length + "       Score    " + game.State.score, 22 * s, Muted);
        Line(area.x + 564 * s, area.y + 369 * s, 530 * s, Rule);
        Text(At(564, 388, 530, 45), "Objective", 24 * s, MenuView.Gold, true);
        Text(At(564, 442, 530, 192), game.Level.objective, 23 * s, Paper, false, TextAnchor.UpperLeft, true);
        if (game.SaveFailed)
        {
            Text(At(564, 633, 530, 48), "Save failed. Check disk space and access.", 20 * s, Warning);
            if (Button(At(564, 696, 275, 53), "Retry save")) game.SaveNow(true);
        }
        else
        {
            Text(At(564, 636, 530, 45), guest ? "Only the host’s expedition saves." :
                Time.unscaledTime - game.LastSaved < 60 ? "Progress saved" : "Autosave enabled", 22 * s, Jade, true);
            Text(At(564, 685, 530, 60), guest ? "Your solo expedition stays separate." :
                "Continue returns you to your last safe spot.", 20 * s, Muted, false, TextAnchor.UpperLeft, true);
        }
    }

    void Guide()
    {
        float s = MenuView.Scale;
        Rect area = new Rect((Screen.width - 1220 * s) / 2, (Screen.height - 890 * s) / 2, 1220 * s, 890 * s);
        MenuView.Panel(area);
        Rect At(float x, float y, float w, float h) => new Rect(area.x + s * x, area.y + s * y, w * s, h * s);
        Text(At(54, 36, 1050, 68), "How to play", 44 * s, MenuView.Gold, true);
        Text(At(54, 119, 1090, 95), "Take the lamp and light it. Explore the open rooms for clues and tools. Bring three relics back to the altar, read the tablet and speak the gate word.", 26 * s, Paper, false, TextAnchor.UpperLeft, true);
        Line(area.x + 54 * s, area.y + 229 * s, 1112 * s, Rule);
        string Key(string a) => PadInput.Active ? PadInput.Label(a) : Controls.Name(a);
        void Pair(int col, int row, string label, string key)
        {
            int x = 54 + col * 579, y = 246 + row * 55;
            Text(At(x, y, 287, 49), label, 23 * s, Paper);
            Text(At(x + 290, y, 229, 49), key, 22 * s, Jade, true, TextAnchor.MiddleRight);
        }
        Pair(0, 0, "Move", PadInput.Active ? "Left stick" : Key("Forward") + " " + Key("Left") + " " + Key("Back") + " " + Key("Right"));
        Pair(0, 1, "Look around", PadInput.Active ? "Right stick" : "Mouse");
        Pair(0, 2, "Run", PadInput.Active ? "Click left stick" : Key("Run"));
        Pair(0, 3, "Take or use", Key("Use"));
        Pair(0, 4, "Light the lamp", Key("Lamp"));
        Pair(0, 5, "Switch camera", Key("View"));
        Pair(0, 6, "Open map", Key("Map"));
        Pair(1, 0, "Ask for a hint", Key("Hint"));
        Pair(1, 1, "Read journal", Key("Journal"));
        Pair(1, 2, "Open inventory", Key("Inventory"));
        Pair(1, 3, "Drink a potion", Key("Potion"));
        Pair(1, 4, "Attack  /  Hold for heavy", PadInput.Active ? Key("Attack") : "Left mouse");
        Pair(1, 5, "Aim gun or block", PadInput.Active ? Key("Block") : "Right mouse");
        Pair(1, 6, "Dash", Key("Dash"));
        Pair(0, 7, PadInput.Active ? "Jump if no target" : "Jump or swim up", Key("Jump / swim up"));
        Pair(1, 7, PadInput.Active ? "Crouch" : "Crouch or swim down", Key("Crouch"));
        Line(area.x + 54 * s, area.y + 698 * s, 1112 * s, Rule);
        Text(At(54, 721, 1090, 43), "Progress saves automatically. In co-op the host keeps the shared expedition.", 22 * s, Muted);
        if (Button(At(54, 787, 250, 59), "Back", true)) GoBack();
        if (Button(At(331, 787, 380, 59), "Control settings")) { SettingsScreen.Show(); SettingsScreen.Page = 3; }
    }
}
