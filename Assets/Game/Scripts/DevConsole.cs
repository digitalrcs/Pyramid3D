// DevConsole.cs
// A hidden developer console for testing the game and for guided walk-throughs.
//
// Unlocking it (normal players never see it):
//   - start the game with "-dev" on the command line, or
//   - open the pause menu (Esc) and type the word  khufu
// Then press ~ (the key left of 1) to open or close the console.
//
// Type "help" in the console for the list of commands.
//
// Commands can also run at start-up, separated by semicolons, for testing or
// for a prepared walk-through, for example:
//   Pyramid3D.exe -dev -run "level 3; god; reveal; wait 2; shot C:\temp\level3.png"

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class DevConsole : MonoBehaviour
{
    public static bool Unlocked;     // The console can be opened.
    public static bool God;          // The explorer takes no damage.
    public static bool Fly;          // Fly through walls (noclip).
    public static bool FullMap;      // The map shows everything, including secrets, treasure and enemies.

    const string SecretWord = "khufu";
    // Startup scripts can run without granting the live keyboard shortcut.
    // This is a session unlock, never a saved preference or a command-line flag.
    bool passwordEntered;

    public static void ResetAssists()
    {
        God = Fly = FullMap = Mummy.Frozen = false;
    }

    void MarkAssisted()
    {
        if (game.State.cheated) return;
        game.State.cheated = true;
        Coop.Send("ASSIST");
        game.SaveSoon();
        Print("This expedition and its score are now marked Assisted.");
    }

    GameController game;
    string input = "";
    string typed = "";                                   // Letters typed in the pause menu (for the secret word).
    readonly List<string> lines = new List<string>();
    readonly List<string> history = new List<string>();
    int historyIndex;
    bool focusInput;

    void Awake()
    {
        game = GetComponent<GameController>();
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-dev") >= 0) Unlocked = true;
        if (Parental.Blocks(Parental.Lock.Cheats) && !Testing) Unlocked = false;     // Version 2.14: parental controls.
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-run" && (!Parental.Blocks(Parental.Lock.Cheats) || Testing)) { Unlocked = true; StartCoroutine(RunScript(args[i + 1])); }
    }

    // Runs start-up commands once the first level is ready. "wait N" pauses N seconds.
    System.Collections.IEnumerator RunScript(string script)
    {
        Application.runInBackground = true;     // Keep going without focus (two copies on one PC for co-op tests).
        yield return new WaitForSecondsRealtime(2f);
        if (game.Player != null) game.TitleOpen = false;
        foreach (string part in script.Split(';'))
        {
            string command = part.Trim();
            if (command.Length == 0) continue;
            if (command == "wait" || command.StartsWith("wait "))
            {
                float.TryParse(command.Substring(4).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float seconds);
                yield return new WaitForSecondsRealtime(seconds > 0f ? seconds : 1f);
                continue;
            }
            if (!command.StartsWith("ptest ", System.StringComparison.OrdinalIgnoreCase)) Print("> " + command);
            Run(command);
            yield return null;
        }
    }

    // Parental-controls tests ("-parentaltest") may still be driven by "-run".
    static bool Testing => RunOptions.Has("-parentaltest");

    Keyboard inputKeyboard;
    void OnEnable() => WatchKeyboard(Keyboard.current);
    void OnDisable() => WatchKeyboard(null);

    void WatchKeyboard(Keyboard current)
    {
        if (inputKeyboard == current) return;
        if (inputKeyboard != null) inputKeyboard.onTextInput -= OnText;
        inputKeyboard = current;
        typed = "";
        if (current != null) current.onTextInput += OnText;
    }

    // Watches for the secret word while the pause menu is open.
    void OnText(char letter)
    {
        if (passwordEntered || game == null || !game.MenuOpen || SettingsScreen.Open || CoopScreen.Open || ProfileScreen.Open || Parental.Blocks(Parental.Lock.Cheats)) { typed = ""; return; }
        typed = (typed + char.ToLowerInvariant(letter));
        if (typed.Length > 12) typed = typed.Substring(typed.Length - 12);
        if (typed.EndsWith(SecretWord))
        {
            typed = "";
            passwordEntered = true;
            Unlocked = true;
            Sound.Play("relic", 0.8f, 0f);
            game.Say("Developer tools unlocked. F2 opens a command line during play. Use ~ for the full menu.", true);
        }
    }

    float frameTime = 1f / 60f;     // Smoothed time per frame, for the "fps" command.

    void Update()
    {
        frameTime = Mathf.Lerp(frameTime, Time.unscaledDeltaTime, 0.05f);
        WatchKeyboard(Keyboard.current);
        if (!Unlocked) passwordEntered = false;
        if (!game.MenuOpen) typed = "";
        if (Parental.Blocks(Parental.Lock.Cheats) && !Testing && Unlocked)
        {
            passwordEntered = false;
            Unlocked = false;
            ResetAssists();
            Hud.Hidden = PlayerController.ForceWheel = PadInput.Forced = false;
            Close();
        }
        if (game.CommandLineOpen && (!passwordEntered || !Unlocked || game.Paused || game.LevelFinished || !game.Player))
        {
            Close();
            return;
        }
        var keyboard = Keyboard.current;
        if (!Unlocked || keyboard == null || game.TitleOpen || Chat.Typing || game.WordPromptOpen ||
            SettingsScreen.Open || CoopScreen.Open || ProfileScreen.Open || IntroFilm.Playing) return;
        if (passwordEntered && keyboard.f2Key.wasPressedThisFrame)
        {
            if (game.CommandLineOpen) Close();
            else OpenLine();
            return;
        }
        if (game.CommandLineOpen && keyboard.escapeKey.wasPressedThisFrame) { Close(); return; }
        if (!game.ConsoleOpen && keyboard.backquoteKey.wasPressedThisFrame) OpenTools();
    }

    void OpenLine()
    {
        if (!passwordEntered || !Unlocked || !game.Player || game.LevelFinished || Parental.Blocks(Parental.Lock.Cheats)) return;
        bool fromMenu = game.ConsoleOpen;
        game.ConsoleOpen = false;
        if (game.Paused) { game.ConsoleOpen = fromMenu; return; }
        game.CommandLineOpen = true;
        openedAt = Time.frameCount;
        historyIndex = history.Count;
        completionAt = -1;
        focusInput = true;
        resultUntil = 0;
        UiStyle.ChangedScreen();
    }

    void Close()
    {
        game.ConsoleOpen = game.CommandLineOpen = false;
        completionAt = -1;
        input = draft = "";
        focusInput = false;
        game.MenuClosedFrame = Time.frameCount;
        UiStyle.ChangedScreen();
    }

    void Print(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        lines.Add(line);
        if (game && game.CommandLineOpen && !line.StartsWith("> ")) lastReply = line;
        toBottom = true;
        if (lines.Count > 200) lines.RemoveAt(0);
        Debug.Log("[Console] " + line);
    }

    // ----- Commands -----

    void Run(string line)
    {
        line = line?.Trim();
        if (string.IsNullOrEmpty(line) || !Unlocked || (Parental.Blocks(Parental.Lock.Cheats) && !Testing)) return;
        int split = line.IndexOf(' ');
        string command = (split < 0 ? line : line.Substring(0, split)).ToLowerInvariant();
        string rest = split < 0 ? "" : line.Substring(split + 1).Trim();
        if (game.Player == null && command != "title" && command != "quit" && command != "shot" &&
            command != "newgame" && command != "continue" && command != "settings" &&
            command != "pad" && command != "coop" && command != "help")
        { Print("Start an expedition first."); return; }
        if (Coop.Mode != CoopMode.Off && (command == "level" || command == "next" || command == "goto" ||
            command == "newgame" || command == "opengate" || command == "finale" || command == "win" || command == "victory" || command == "peaceful"))
        { Print("Leave co-op first so both explorers stay on the same level."); return; }
        switch (command)
        {
#if PYRAMID_QA
            case "study":
                if (RunOptions.Has("-run") && !game.Player.ThirdPerson) game.Player.Arms?.Study(rest);
                break;
            case "inspect":
                if (RunOptions.Has("-run")) { Close(); game.InspectOverlay(rest); }
                break;
#endif
            case "help": case "?": Help(rest); break;
            case "normal": ResetAssists(); Hud.Hidden = PadInput.Forced = PlayerController.ForceWheel = game.MapOpen = false; Print("Movement, map and camera assists off."); break;
            case "level": case "goto": GoToLevel(rest); break;
            case "next": GoToLevel((game.State.level + 1).ToString()); break;
            case "god": MarkAssisted(); God = !God; Print("God mode " + (God ? "ON: nothing can hurt you." : "off.")); break;
            case "fly": case "noclip": MarkAssisted(); Fly = !Fly; Print("Fly mode " + (Fly ? "ON: W A S D fly where you look, Space up, C down, Shift fast. Walls do not stop you." : "off.")); break;
            case "chart":
                if (game.MapOpen) game.CloseMap();
                else { FullMap = false; game.MapOpen = true; }
                Close();
                break;
            case "map":
                if (rest.Equals("off", System.StringComparison.OrdinalIgnoreCase))
                {
                    if (FullMap && game.MapOpen) game.CloseMap();
                    FullMap = false;
                    Print("Exploration map restored.");
                }
                else if (rest.Length == 0 || rest.Equals("on", System.StringComparison.OrdinalIgnoreCase)) ShowFullMap();
                else Print("Use map to see relics and tools, or map off to restore the exploration map.");
                break;
            case "reveal": MarkAssisted(); Reveal(); break;
            case "treasure": Collect(item => item.StartsWith("gold coin") || item == "golden idol" || item == "magic armor" || item == "crystal of thoth", "treasure"); break;
            case "relics": Collect(item => System.Array.IndexOf(game.Level.relics, item) >= 0, "relics"); break;
            case "collect": Collect(item => true, "items"); break;
            case "items": CountItems(); break;
            case "camp": CampCheck(); break;
            case "trade": PartnerTrade.Show(); if (rest.Length > 0) PartnerTrade.Choose(game, rest, false); break;   // "trade coins" also opens the how-many picker.
            case "offer": case "ask":
            {
                // "offer coins 25" or "ask arrows 5": the number is optional (1 if left out).
                string[] parts = rest.Split(' ');
                int amount = parts.Length > 1 && int.TryParse(parts[parts.Length - 1], out int n) ? n : 1;
                string key = parts.Length > 1 && int.TryParse(parts[parts.Length - 1], out _) ? rest.Substring(0, rest.LastIndexOf(' ')) : rest;
                if (command == "offer") PartnerTrade.Give(game, key, amount); else PartnerTrade.Ask(key, amount);
                Print(PartnerTrade.Status);
                break;
            }
            case "reply":
                if (PartnerTrade.Asked.Count == 0) { Print("No requests waiting."); break; }
                if (rest == "no") PartnerTrade.Refuse(PartnerTrade.Asked[0]); else PartnerTrade.Give(game, PartnerTrade.Asked[0].key, PartnerTrade.Asked[0].amount);
                Print(PartnerTrade.Status);
                break;
            case "give": Give(rest.ToLowerInvariant()); break;
            case "ibistest": PracticeIbis(); break;
            case "heal": MarkAssisted(); Heal(); break;
            case "kill": KillAll(); break;
            case "answer": case "word": MarkAssisted(); Print("The gate answer for " + game.Level.name + " is " + game.Level.word.ToUpperInvariant() + "."); break;
            case "gods": case "order": MarkAssisted(); GodOrder(); break;
            case "pad": PadInput.Forced = !PadInput.Forced; Print(PadInput.Forced ? "Acting as if a controller is in use." : "Controller view off."); break;
            case "wheel": PlayerController.ForceWheel = !PlayerController.ForceWheel; Close(); break;
            case "rooms": ListRooms(); break;
            case "tp": case "room": Teleport(rest); break;
            case "pos": Print("Position " + game.Player.transform.position.ToString("F1") + ", room " + game.State.room + "."); break;
            case "look": Look(rest); break;
            case "prop": GoToProp(rest); break;
            case "gore": { int g = System.Array.IndexOf(new[] { "off", "normal", "high" }, rest.ToLowerInvariant()); if (g >= 0) { Settings.Current.gore = g; Print("Carnage " + Carnage.Levels[g] + "."); } break; }
            case "say": Voice.Speak(rest); break;
            case "host": Coop.Instance.Host(Settings.Current.coopPort); Print(Coop.Status); break;
            case "join": if (!game.TitleOpen && !game.State.joinedPartner && (!RunOptions.Automated || Profiles.SaveTest) && !game.SaveNow(true)) { Print("Save failed. Still playing solo."); break; } Coop.Instance.Join(rest.Length > 0 ? rest : "127.0.0.1", Settings.Current.coopPort); Print(Coop.Status); break;
            case "partner": Print(Coop.Partner == null ? "No partner shown." : "Partner at " + Coop.Partner.transform.position.ToString("F1") + ", active " + Coop.Partner.gameObject.activeInHierarchy + ", renderers " + Coop.Partner.GetComponentsInChildren<Renderer>().Length + "; me at " + game.Player.transform.position.ToString("F1")); break;
            case "coopscreen": CoopScreen.Show(); game.ConsoleOpen = false; break;
            // Version 2.14: testing co-op chat.
            case "chat": if (Coop.Active) { Coop.Send("CHAT", rest); Print("Sent: " + rest); } else Print("Not in co-op."); break;
            case "voicetest": VoiceChat.Instance?.StartFake(rest); Print("Sending a made-up voice as if from the microphone."); break;
            case "voicestats": Print(VoiceChat.Stats()); Debug.Log("[Voice] " + VoiceChat.Stats()); break;
            case "voicerec":
            {
                string[] parts = rest.Split(' ');
                float seconds = parts.Length > 1 && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s) ? s : 6f;
                VoiceChat.Record(parts[0], seconds);
                Print("Recording the partner's voice for " + seconds + " s to " + parts[0]);
                break;
            }
            case "netsim":
            {
                string[] parts = rest.Split(' ');
                float.TryParse(parts.Length > 0 ? parts[0] : "0", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out VoiceChat.SimLoss);
                float.TryParse(parts.Length > 1 ? parts[1] : "0", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out VoiceChat.SimJitterMs);
                VoiceChat.ForceTcp = parts.Length > 2 && parts[2] == "tcp";
                Print("Voice network test: " + VoiceChat.SimLoss + "% lost, up to " + VoiceChat.SimJitterMs + " ms late" + (VoiceChat.ForceTcp ? ", sent by the TCP link." : "."));
                break;
            }
            case "voice": Settings.Current.voiceChat = rest != "off"; Print("Voice chat " + (Settings.Current.voiceChat ? "on." : "off.")); break;
            case "settings": SettingsScreen.Show(); SettingsScreen.Page = SettingsScreen.FindPage(rest); Close(); break;
            case "ptest":       // Parental controls, for tests started with -parentaltest only.
            {
                if (!Testing) { Print("Only with -parentaltest."); break; }
                string[] parts = rest.Split(' ');
                if (parts.Length < 2 && (parts[0] == "pin" || parts[0] == "try") || parts[0] == "lock" && (parts.Length < 3 || !int.TryParse(parts[1], out _))) { Print("Missing test arguments."); break; }
                System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
                if (parts[0] == "pin") { Parental.SetPin(parts[1]); Print("PIN set for test."); }
                else if (parts[0] == "try") Print("PIN " + (Parental.TryPin(parts[1]) ? "accepted" : "refused: " + Parental.Message) + " (" + timer.ElapsedMilliseconds + " ms)");
                else if (parts[0] == "lock") { Parental.Unlocked = true; Parental.SetLock((Parental.Lock)int.Parse(parts[1]), parts[2] == "on"); Parental.Unlocked = false; Print("Lock " + (Parental.Lock)int.Parse(parts[1]) + " " + parts[2]); }
                else if (parts[0] == "off") { Parental.Unlocked = true; Parental.TurnOff(); Print("Parental controls off."); }
                else if (parts[0] == "relock") { Parental.Unlocked = false; Print("Locked again."); }
                Debug.Log("[Console] Test command " + parts[0] + " completed.");
                break;
            }
            case "continue":
                if (Coop.Mode != CoopMode.Off) Print("Leave co-op before loading a save.");
                else Print(game.ContinueGame() ? "Expedition resumed." : SaveGame.Problem);
                break;
            case "save": Print(game.SaveNow(true) ? "Progress saved." : game.SaveFailed ? SaveGame.Problem : "Cannot save here. Automated runs need -savetest."); break;
            case "newgame":
                if (!RunOptions.Automated)
                {
                    if (game.GetComponent<Hud>().ReturnToTitle()) { game.GetComponent<Hud>().Preview("name"); Close(); }
                    else Print("Check your save before leaving this expedition.");
                }
                else if (game.StartExpedition(1))
                {
                    game.GetComponent<Hud>().ShowMain();
                    Print("New expedition" + (game.State.peaceful ? " (Peaceful)." : "."));
                }
                break;
            case "enemies": Print(Mummy.All.Count + " enemies on this level."); Debug.Log("[Console] enemies " + Mummy.All.Count); break;
            case "peaceful":
                if (Parental.Blocks(Parental.Lock.Fighting)) { Print("Fighting is off in family settings."); break; }
                MarkAssisted();
                game.State.peaceful = !game.State.peaceful;
                Print(game.State.peaceful ? "Peaceful on." : "Fighting returns on the next level.");
                break;
            case "find": { var games = Coop.Search(); Print(games.Count == 0 ? "No games found on the home network." : "Found: " + string.Join(", ", games.ConvertAll(g => g.name + " at " + g.address + ":" + g.port))); break; }
            case "coop": Print("Co-op: " + Coop.Mode + ", " + (Coop.Active ? "connected to " + Coop.PartnerName : "not connected") + ". " + Coop.Status + " " + Upnp.Result); break;
            case "explorers":
                if (game.GetComponent<Hud>().ReturnToTitle()) { ProfileScreen.Show(); Close(); }
                else Print("Check your save before switching explorers.");
                break;
            case "bleed":
            {
                Vector3 front = game.Player.transform.position + game.Player.transform.forward * 2f + Vector3.up * 1.2f;
                Blood.Spray(front, game.Player.transform.forward, new Color(0.5f, 0.02f, 0.02f, 1f), 40, 1.2f);
                Blood.Pool(front, new Color(0.5f, 0.02f, 0.02f, 1f), 1.6f);
                if (Physics.Raycast(game.Player.transform.position + Vector3.up * 1.5f, game.Player.transform.forward, out RaycastHit wall, 12f))
                    Blood.Stain(wall.point, wall.normal, new Color(0.5f, 0.02f, 0.02f, 1f), 1.2f, "blood_drips");
                break;
            }
            case "opengate": MarkAssisted(); game.ForceOpenGate(); Print("The gate opens."); break;
            // Version 2.13: the finale, for checking it without playing through.
            case "hall": MarkAssisted(); Print(game.DevGoToHall() != null ? "At the foot of the great hall. Anubis waits sealed under the dais." : "This level has no great hall."); break;
            case "anubis": MarkAssisted(); game.DevReadyForAnubis(); Print(game.DevGoToHall() != null ? "Relics on the altar, riddle read: Anubis rises." : "This level has no great hall."); Close(); break;
            case "finale": MarkAssisted(); game.JumpToLevel(6); game.DevReadyForAnubis(); game.DevGoToHall(); Print("Level 6, the hall of the throne, ready for Anubis. Then: kill, gods, and invoke at the throne (or type win)."); Close(); break;
            case "win": MarkAssisted(); game.DevWin(); Print("The pyramid is won. The ending film plays in a moment (any key skips it)."); Close(); break;
            case "ending": Close(); IntroFilm.PlayEnding(game.gameObject, null); break;
            case "victory": MarkAssisted(); game.State.won = true; Close(); break;
            case "view": View(rest); break;
            case "fps": Print("About " + Mathf.RoundToInt(1f / frameTime) + " frames a second (" + (frameTime * 1000f).ToString("F1") + " ms), preset " + Settings.Presets[Settings.Current.preset] + ", " + SystemInfo.graphicsDeviceType + "."); break;
            case "portal": if (Portal.Current != null) { Vector3 f = Portal.Current.Foot; Vector3 dir = Portal.Current.StairBottom - f; dir.y = 0; MovePlayer(f - dir.normalized * 4f + Vector3.up * 0.2f); game.Player.transform.rotation = Quaternion.LookRotation(dir); Print("Facing the gate and the stair."); } break;
            case "stairs": if (Portal.Current != null) { Vector3 b = Portal.Current.StairBottom; Vector3 dir = Portal.Current.StairTop - b; dir.y = 0; MovePlayer((rest == "top" ? Portal.Current.StairTop : b) + Vector3.up * 0.3f); game.Player.transform.rotation = Quaternion.LookRotation(dir); } break;
            case "menu": game.MenuOpen = !game.MenuOpen; Close(); break;
            case "title":
                if (game.GetComponent<Hud>().ReturnToTitle()) { game.GetComponent<Hud>().Preview(rest); Close(); }
                else Print("Check your save before leaving this expedition.");
                break;
            case "inventory": case "journal":
            {
                bool reading = command == "journal";
                var hud = game.GetComponent<Hud>();
                if (rest == "" && (reading ? game.JournalOpen : game.InventoryOpen)) hud.ClosePage();
                else
                {
                    int page = rest switch { "gear" => 1, "treasures" => 2, "codex" => 4, "events" => 5, _ => reading ? 3 : 0 };
                    hud.OpenPage(page);
                }
                Close();
                break;
            }
            case "smash":
            {
                int smashed = 0;
                foreach (Breakable jar in FindObjectsByType<Breakable>())
                    if (!jar.jar) continue; else
                    if (Vector3.Distance(jar.transform.position, game.Player.transform.position) < (float.TryParse(rest, out float reach) ? reach : 12f)) { jar.Break(game.Player.transform.position); smashed++; }
                if (smashed > 0) MarkAssisted();
                Print("Smashed " + smashed + " jar" + (smashed == 1 ? "" : "s") + " nearby.");
                break;
            }
            case "preset": { int p = System.Array.IndexOf(new[] { "low", "medium", "high", "ultra" }, rest.ToLowerInvariant()); if (p < 0) Print("preset low, medium, high or ultra"); else { Settings.SetPreset(p); Settings.Apply(); Print("Graphics preset " + Settings.Presets[p] + "."); } break; }
            case "passage": GoToPassage(rest); break;
            case "secret": GoToSecret(rest); break;
            case "idol": GoToIdol(); break;
            case "enemy": GoToEnemy(rest); break;
            case "decor": GoToDecor(rest); break;
            case "history": GoToHistory(rest, false); break;      // Version 2.17: stand before history stone N (from 1).
            case "readstone": GoToHistory(rest, true); break;     // The same, then read it as if E were pressed.
            case "item": GoToItem(rest); break;
            case "coins":
                int extra = 100;
                if (rest.Length > 0 && (!int.TryParse(rest, out extra) || extra < 1 || extra > 1000000) || game.State.purse > int.MaxValue - extra)
                { Print("Use coins and a number from 1 to 1000000."); break; }
                MarkAssisted();
                game.State.purse += extra;
                Print("Purse has " + game.State.purse + " coins.");
                break;
            case "shop": GoToShop(); if (rest == "open") { game.ShopOpen = true; } break;
            case "economy": Economy(); break;
            case "buy": Shop.Buy(game, rest.ToLowerInvariant()); break;
            case "blast": MarkAssisted(); Blast.Explode(game.Player.transform.position + game.Player.transform.forward * 6f, Weapons.Get("dynamite").damage); Print("Boom."); break;
            case "freeze": MarkAssisted(); Mummy.Frozen = !Mummy.Frozen; Print("Enemies " + (Mummy.Frozen ? "frozen." : "free to move.")); break;
            case "face": GoToFace(rest); break;
            case "wield":
                if (!System.Array.Exists(Weapons.All, item => item.id == rest)) { Print("Unknown item. Use an equipment ID."); break; }
                if (rest == "ibisfeed" && game.State.ibisFeed == 0) { Print("Buy ibis feed or use ibistest to simulate the first feeding."); break; }
                MarkAssisted();
                if (!game.State.weapons.Contains(rest)) game.GiveWeapon(rest);
                game.State.weapon = rest;
                Print("Holding " + Weapons.Get(rest).display + ".");
                break;
            case "console": OpenTools(); break;
            case "hud": Hud.Hidden = !Hud.Hidden; Print("HUD " + (Hud.Hidden ? "hidden (F10 or hud shows it again)." : "shown.")); break;
            case "photo": MarkAssisted(); Hud.Hidden = !Hud.Hidden; Fly = Hud.Hidden; Mummy.Frozen = Hud.Hidden; Print(Hud.Hidden ? "Photo mode: HUD hidden, enemies frozen, fly with W A S D. F12 saves a picture. Type photo again to end." : "Photo mode off."); if (Hud.Hidden) Close(); break;
            case "shot": StartCoroutine(game.SavePhoto(rest, Print)); break;
            case "quit": Application.Quit(); break;
            case "clear": lines.Clear(); logScroll = Vector2.zero; break;
            case "close": case "exit": Close(); break;
            default:
                string answer = ExplorerModel.Command(command, rest);   // Version 2.15: explorer model tests.
                Print(answer ?? "Unknown command: " + command + ". Type help for the list.");
                break;
        }
    }

    void MovePlayer(Vector3 position)
    {
        MarkAssisted();
        game.Player.TeleportTo(position);
    }

    // "view X Y Z YAW PITCH": fly mode on, and stand at that spot measured from the centre
    // of the room you are in, looking that way (for screenshots; version 2.13).
    void View(string numbers)
    {
        string[] parts = numbers.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        float[] v = new float[5];
        if (parts.Length != 5) { Print("Use view X Y Z YAW PITCH."); return; }
        for (int i = 0; i < 5; i++)
            if (!float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i]) ||
                !float.IsFinite(v[i]) || Mathf.Abs(v[i]) > 10000) { Print("Expected five finite coordinates and angles."); return; }
        RoomData room = game.CurrentRoom;
        if (room == null) { Print("Stand in a room first."); return; }
        Fly = true;
        MovePlayer(WorldBuilder.Center(room) + new Vector3(v[0], v[1], v[2]));
        game.Player.transform.rotation = Quaternion.Euler(0, v[3], 0);
        game.Player.Pitch = v[4];
        Print("Viewing from " + (WorldBuilder.Center(room) + new Vector3(v[0], v[1], v[2])).ToString("F1") + ".");
    }

    void GoToLevel(string number)
    {
        if (!int.TryParse(number, out int level) || level < 1 || level > 6 || LevelLoader.Load(level) == null) { Print("Which level? Use a number from 1 to 6."); return; }
        MarkAssisted();
        game.JumpToLevel(level);
        Print("Now on level " + level + ": " + game.Level.name + ".");
    }

    void ShowFullMap()
    {
        MarkAssisted();
        // The HUD gives books, prompts and the console precedence over the chart.
        if (game.JournalOpen || game.InventoryOpen || game.ShopOpen) game.GetComponent<Hud>().ClosePage();
        if (PartnerTrade.Open) PartnerTrade.Close();
        if (game.ChoiceOpen) game.CloseChoice();
        if (game.WordPromptOpen) game.CloseWord();
        game.MenuOpen = false;
        FullMap = true;
        game.MapOpen = true;
        Print("Full map on. Press " + Controls.Name("Map") + " to reopen it. Use map off to restore the exploration map.");
        Close();
    }

    void Reveal()
    {
        int opened = 0;
        foreach (HiddenWall wall in FindObjectsByType<HiddenWall>()) { wall.Open(); opened++; }
        Print("Opened " + opened + " hidden wall" + (opened == 1 ? "" : "s") + ".");
        ShowFullMap();
    }

    void Collect(System.Predicate<string> wanted, string what)
    {
        int taken = 0, remaining = 0, requested = 0;
        foreach (Interactable thing in FindObjectsByType<Interactable>())
        {
            if (!thing || !thing.isActiveAndEnabled || thing.kind != InteractKind.Item || !wanted(thing.itemName)) continue;
            bool claim = Coop.IsClient && Coop.Active && QuestItems.Required(game.Level, thing.itemName)
                && PartnerTrade.PackSpace(game.State) > 0 && NetIds.IdOf(thing.gameObject) > 0;
            game.Interact(thing);
            if (!thing || !thing.isActiveAndEnabled) taken++;
            else if (claim) requested++;
            else remaining++;
        }
        if (taken + requested > 0) MarkAssisted();
        if (taken + requested + remaining == 0) { Print("No loose " + what + " found on this level."); return; }
        if (taken > 0) Print("Collected " + taken + " " + what + ".");
        if (requested > 0) Print("Requested " + requested + " pickups from the host.");
        if (remaining > 0) Print("Still on the map — " + remaining + ". " +
            (PartnerTrade.PackSpace(game.State) == 0 ? "Your satchel is full. Bring relics to the altar." : "Check your carrying limits."));
    }

    // How many items are left on this level: basic gear (each co-op explorer has their own) and shared.
    // Version 2.14.1 test aid: lists what lies in the level's first room (it should hold only
    // the lamp and the first weapon), jars and hidden chambers there, and the room of every
    // other item, marking any that cannot be reached from the start without a puzzle flag.
    void CampCheck()
    {
        LevelData level = game.Level;
        RoomData start = level.rooms[0];
        HashSet<string> reachable = WorldBuilder.ReachableRooms(level);
        List<string> inCamp = new List<string>(), elsewhere = new List<string>(), unreachable = new List<string>();
        foreach (Interactable thing in FindObjectsByType<Interactable>())
        {
            if (thing == null || (thing.kind != InteractKind.Item && thing.kind != InteractKind.Ankh)) continue;
            string name = thing.kind == InteractKind.Ankh ? "ankh" : thing.itemName;
            RoomData room = RoomAt(level, thing.transform.position);
            if (room == start) inCamp.Add(name);
            else if (room == null) elsewhere.Add(name + "@passage");
            else
            {
                elsewhere.Add(name + "@" + room.id);
                if (!reachable.Contains(room.id) && !Secrets.InsideAChamber(thing.transform.position)) unreachable.Add(name + "@" + room.id);
            }
        }
        int jars = 0;
        foreach (Breakable b in FindObjectsByType<Breakable>()) if (b.jar && RoomAt(level, b.transform.position) == start) jars++;
        int secrets = 0, besideCamp = 0;
        foreach (SecretPlan plan in WorldBuilder.SecretPlans)
        {
            if (plan.inCorridor && (plan.room == start.id || plan.passageTo == start.id)) besideCamp++;   // Off a passage out of camp.
            else if (plan.room == start.id) secrets++;
        }
        string report = "Level " + level.number + " seed " + game.State.layoutSeed + ": camp holds [" + string.Join(", ", inCamp) + "], jars " + jars + ", hidden chambers " + secrets + ", passage chambers off camp " + besideCamp
            + ". Elsewhere: " + string.Join(", ", elsewhere) + ". Behind seals: " + (unreachable.Count == 0 ? "none" : string.Join(", ", unreachable)) + ".";
        Print(report);
        Debug.Log("[Camp] " + report);
    }

    // The room whose floor area holds a point, or null in a passage.
    static RoomData RoomAt(LevelData level, Vector3 point)
    {
        foreach (RoomData room in level.rooms)
        {
            Vector3 c = WorldBuilder.Center(room);
            if (Mathf.Abs(point.x - c.x) <= room.width / 2f + 0.3f && Mathf.Abs(point.z - c.z) <= room.depth / 2f + 0.3f && Mathf.Abs(point.y - c.y) <= 4f) return room;
        }
        return null;
    }

    void CountItems()
    {
        int personal = 0, shared = 0;
        foreach (Interactable thing in FindObjectsByType<Interactable>())
        {
            if (thing == null || (thing.kind != InteractKind.Item && thing.kind != InteractKind.Ankh)) continue;
            if (thing.kind == InteractKind.Ankh || Weapons.IsPersonal(thing.itemName)) personal++; else shared++;
        }
        Print("Items left: " + personal + " basic gear, " + shared + " shared. Lamp " + (game.State.Has("lamp") ? "carried" : "not carried") + ", weapon " + game.State.weapon + ", purse " + game.State.purse + ", arrows " + game.State.arrows + ", potions " + game.State.potions + ", flasks " + game.State.flasks + ", dynamite " + game.State.dynamite + ", satchel: " + string.Join(", ", game.State.inventory) + ".");
    }

    void PracticeIbis()
    {
        if (Coop.Mode != CoopMode.Off) { Print("Use ibistest in solo play. Feed the ibis together in co-op."); return; }
        MarkAssisted();
        game.DevIbisFeed();
        Print("Ibis feed equipped. Throw it on dry ground after the ibis leaves.");
    }

    void Give(string item)
    {
        if (item is "ibisfeed" or "ibis feed") { PracticeIbis(); return; }
        if (item == "" ) { Print("Give what? Try: give all"); return; }
        if (item == "all" || item == "weapons")
        {
            MarkAssisted();
            foreach (WeaponInfo weapon in Weapons.All) if (weapon.id is not ("fists" or "ibisfeed")) game.GiveWeapon(weapon.id);
            if (game.State.ibisFriend && game.State.ibisFeed < int.MaxValue)
            {
                game.State.ibisFeed++;
                IbisFeed.SyncSlot(game.State);
            }
            game.State.arrows += 30;
            game.State.flasks += 10;
            game.State.dynamite += 6;
            game.State.scarabBombs += 6;                 // Version 2.17.
            game.State.potions += PartnerTrade.BeltSpace(game.State);
            game.State.hasShield = true;
            if (item == "all") game.State.FitArmour();
            Print("Given every weapon, 30 arrows, 10 fire flasks, 6 scarab bombs, a full potion belt and a shield" + (item == "all" ? ", and royal armour at 100%." : "."));
            return;
        }
        if (item == "armor" || item == "armour") item = "magic armor";
        if (item == "potion") item = "healing potion";
        if (item == "khopesh" || item == "sword") item = "bronze khopesh";
        if (item == "axe") item = "war axe";
        if (item == "flasks") item = "fire flasks";
        if (!Weapons.IsSupply(item) && item != "lamp" && item != "bronze key" &&
            !System.Array.Exists(game.Level.rooms, room => System.Array.IndexOf(room.items, item) >= 0))
        { Print("That item isn’t on this level. Use items to check its name."); return; }
        if (!game.TakeItem(item)) { Print("Could not take " + item + ". Check your supplies and satchel."); return; }
        MarkAssisted();
        if (item == "lamp") game.State.lampOn = true;
        Print("Given " + item + ".");
    }

    void Heal()
    {
        game.State.health = game.State.maxHealth;
        game.State.stamina = game.State.maxStamina;
        game.State.breath = 15f;
        Print("Health, stamina and breath restored.");
    }

    void KillAll()
    {
        int count = 0;
        foreach (Mummy enemy in FindObjectsByType<Mummy>())
        {
            if (enemy.health <= 0f) continue;
            MarkAssisted();
            enemy.TakeHit(100000f, enemy.transform.position + enemy.transform.forward, true);
            count++;
        }
        Print("Defeated " + count + " enem" + (count == 1 ? "y." : "ies."));
    }

    // Goes to the middle of a passage (by number; with no number, lists them).
    void GoToPassage(string number)
    {
        if (!int.TryParse(number, out int index) || index < 1 || index > Layout.Routes.Count)
        {
            for (int i = 0; i < Layout.Routes.Count; i++)
                Print("  " + (i + 1) + "  " + Layout.Routes[i].exit.from + " to " + Layout.Routes[i].exit.to + (Layout.Routes[i].straight ? "  (sealed or trapped)" : ""));
            return;
        }
        Route route = Layout.Routes[index - 1];
        if (route.line.Count < 2) { Print("That passage is a straight corridor."); return; }
        int middle = (route.line.Count - 1) / 2;
        Vector2Int cell = route.line[middle], next = route.line[middle + 1];
        MovePlayer(Layout.CellCentre(cell, route.floor[cell]) + Vector3.up * 0.2f);
        game.Player.transform.rotation = Quaternion.LookRotation(new Vector3(next.x - cell.x, 0, next.y - cell.y));
        Print("In the passage from " + route.exit.from + " to " + route.exit.to + ".");
    }

    // Stands in front of a puzzle prop (by its kind, such as mirror or cistern), facing it.
    void GoToProp(string kind)
    {
        foreach (Interactable thing in FindObjectsByType<Interactable>())
        {
            if (thing.kind != InteractKind.Hotspot) continue;
            HotspotData hotspot = null;
            foreach (HotspotData h in game.Level.hotspots) if (h.id == thing.hotspotId) hotspot = h;
            if (hotspot == null || (kind.Length > 0 && hotspot.kind != kind.ToLowerInvariant())) continue;
            Transform t = thing.transform;
            RoomData room = LevelLoader.FindRoom(game.Level, hotspot.room);
            Vector3 toward = room != null ? WorldBuilder.Center(room) - t.position : t.forward;
            toward.y = 0;
            if (toward.sqrMagnitude < 1f) toward = t.forward;
            toward.Normalize();
            Vector3 front = room != null ? Vector3.Lerp(WorldBuilder.Center(room), t.position, 0.4f) : t.position + toward * 2.2f;
            MovePlayer(new Vector3(front.x, t.position.y + 0.2f, front.z));
            game.Player.transform.rotation = Quaternion.LookRotation(-toward);
            Print("Facing the " + hotspot.label.ToLowerInvariant() + ".");
            return;
        }
        Print("No such prop on this level.");
    }

    // Stands a few steps in front of an enemy (of a kind, if given), facing it.
    // Stands 3 m in front of the first furnishing with this model name (for example
    // "stele" for decor_stele), facing it, to check how it looks (version 2.6.2).
    void GoToDecor(string name)
    {
        foreach (Transform thing in FindObjectsByType<Transform>())
        {
            if (!thing.name.StartsWith("decor_" + name.ToLowerInvariant()) || thing.childCount == 0) continue;
            Transform model = thing.GetChild(0);
            Vector3 front = thing.position + model.forward * 3f;
            MovePlayer(new Vector3(front.x, thing.position.y + 0.2f, front.z));
            game.Player.transform.rotation = Quaternion.LookRotation(-new Vector3(model.forward.x, 0, model.forward.z));
            Print("Facing " + thing.name + ".");
            return;
        }
        Print("No such furnishing on this level.");
    }

    // Stands 2.4 m in front of this level's history stone N (1 = the first), facing it,
    // and with read also reads it as if E were pressed (version 2.17).
    void GoToHistory(string number, bool read)
    {
        List<Interactable> stones = new List<Interactable>();
        foreach (Interactable thing in FindObjectsByType<Interactable>())
            if (thing.kind == InteractKind.History) stones.Add(thing);
        stones.Sort((a, b) => string.CompareOrdinal(a.hotspotId, b.hotspotId));
        if (stones.Count == 0) { Print("No history stones on this level."); return; }
        int.TryParse(number, out int n);
        Interactable stone = stones[Mathf.Clamp(n - 1, 0, stones.Count - 1)];
        Transform glow = stone.transform.Find("History glow");
        Vector3 front = glow != null ? glow.position - stone.transform.position : Vector3.forward;
        front.y = 0;
        front = front.sqrMagnitude > 0.01f ? front.normalized : Vector3.forward;
        Vector3 stand = stone.transform.position + front * 2.4f;
        MovePlayer(new Vector3(stand.x, stone.transform.position.y + 0.2f, stand.z));
        game.Player.transform.rotation = Quaternion.LookRotation(-front);
        game.Player.Pitch = 0f;
        Print("Facing history stone " + stone.hotspotId + " (" + stone.label + "), " + stones.Count + " on this level, at " + stone.transform.position.ToString("F1") + ".");
        Debug.Log("[Console] history " + stone.hotspotId + " at " + stone.transform.position.ToString("F1") + " of " + stones.Count);
        if (read) { game.Interact(stone); Close(); }
    }

    // Stands 1.6 m from the first item of this name lying in the level, facing it (version 2.7).
    void GoToItem(string name)
    {
        foreach (Transform thing in FindObjectsByType<Transform>())
        {
            if (thing.name != "Item " + name.ToLowerInvariant()) continue;
            Vector3 away = game.Player.transform.position - thing.position;
            away.y = 0;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back;
            Vector3 stand = thing.position + away * 1.6f;
            MovePlayer(new Vector3(stand.x, thing.position.y + 0.2f, stand.z));
            game.Player.transform.rotation = Quaternion.LookRotation(-away);
            game.Player.Pitch = 28f;        // Looking down at it.
            Print("Beside the " + name + ".");
            return;
        }
        Print("No such item lying in this level.");
    }

    // The order of the gods for the final chamber's five niches, left to right. It is
    // shuffled for each new game and kept in the save, so this reads it from the game state.
    void GodOrder()
    {
        string[] gods = game.State.gods;
        string order = "";
        for (int niche = 0; niche < gods.Length; niche++)
            order += (niche > 0 ? ",  " : "") + (niche + 1) + " " + gods[niche];
        Print("Order of the gods, niches 1 to 5 from left to right:  " + order + ".");
    }

    // Stands in front of the trader's stall, facing it (version 2.8).
    void GoToShop()
    {
        foreach (Interactable thing in FindObjectsByType<Interactable>())
        {
            if (thing.kind != InteractKind.Shop) continue;
            Vector3 front = thing.transform.position + thing.transform.forward * 3.4f;
            MovePlayer(new Vector3(front.x, thing.transform.position.y + 0.2f, front.z));
            game.Player.transform.rotation = Quaternion.LookRotation(-thing.transform.forward);
            game.Player.Pitch = 8f;
            Print("At the trader's stall.");
            return;
        }
        Print("No stall on this level.");
    }

    // What this level holds for the purse: clay jars (about 1.8 coins each on average,
    // from the odds in Collectibles.SpillFrom), and the hidden chambers' gold coins and chests.
    void Economy()
    {
        int jars = 0, gold = 0, chests = 0;
        foreach (Transform thing in FindObjectsByType<Transform>())
        {
            if (thing.name == "Jar" && thing.GetComponentInParent<Breakable>() != null) jars++;
            if (thing.name.StartsWith("Item gold coin")) gold++;
            if (thing.name == "Item coin chest") chests++;
        }
        const float perJar = 1.79f;     // 0.08 x 4 + 0.32 x 2.5 deben per jar, worth 1.6 coins each.
        int fromJars = Mathf.RoundToInt(jars * perJar);
        Print($"Floor {game.State.level}  •  {jars} jars (about {fromJars} copper), {gold} gold coins " +
              $"({gold * Shop.GoldCoin} copper) and {chests} coin chests ({chests * Shop.ChestCoins} copper). " +
              $"Hidden total {gold * Shop.GoldCoin + chests * Shop.ChestCoins} copper.");
        Debug.Log("ECONOMY level " + game.State.level + " jars " + jars + " jarcoins " + fromJars + " gold " + gold + " chests " + chests);
    }

    // Stands close in front of an enemy and looks at its face (version 2.8).
    void GoToFace(string kind)
    {
        foreach (Mummy enemy in Mummy.All)
        {
            if (enemy.IsDead || (kind.Length > 0 && !enemy.kind.ToString().ToLowerInvariant().StartsWith(kind.ToLowerInvariant()))) continue;
            Vector3 forward = enemy.transform.forward;
            forward.y = 0;
            forward.Normalize();
            float near = Mathf.Clamp(enemy.Height * 0.5f, 0.8f, 1.4f);
            Vector3 stand = enemy.transform.position + forward * near;
            // The eye's height above the feet, measured before the move (the camera follows a frame later).
            float eyeHeight = Camera.main != null ? Camera.main.transform.position.y - game.Player.transform.position.y : 1.6f;
            MovePlayer(new Vector3(stand.x, enemy.transform.position.y + 0.2f, stand.z));
            game.Player.transform.rotation = Quaternion.LookRotation(-forward);
            float face = enemy.transform.position.y + enemy.Height * 0.94f;
            float drop = enemy.transform.position.y + 0.2f + eyeHeight - face;
            game.Player.Pitch = Mathf.Atan2(drop, near) * Mathf.Rad2Deg;
            Print("Face to face with a " + enemy.DisplayName.ToLowerInvariant() + ".");
            return;
        }
        Print("No such enemy on this level.");
    }

    void GoToEnemy(string kind)
    {
        foreach (Mummy enemy in Mummy.All)
        {
            if (enemy.IsDead || (kind.Length > 0 && !enemy.kind.ToString().ToLowerInvariant().StartsWith(kind.ToLowerInvariant()))) continue;
            Vector3 front = enemy.transform.position + enemy.transform.forward * 3.5f;
            MovePlayer(new Vector3(front.x, enemy.transform.position.y + 0.2f, front.z));
            Vector3 toward = enemy.transform.position - front;
            game.Player.transform.rotation = Quaternion.LookRotation(new Vector3(toward.x, 0, toward.z));
            Print("Facing a " + enemy.DisplayName.ToLowerInvariant() + ".");
            return;
        }
        Print("No such enemy on this level.");
    }

    // Stands in front of a hidden wall (the first, or by number), facing it.
    void GoToSecret(string number)
    {
        HiddenWall[] walls = FindObjectsByType<HiddenWall>();
        if (walls.Length == 0) { Print("No hidden walls left on this level."); return; }
        int.TryParse(number, out int index);
        HiddenWall wall = walls[Mathf.Clamp(index - 1, 0, walls.Length - 1)];
        // The pool seal faces out of the treasury. Its reverse side is
        // underwater and locked. Always approach it from dry ground.
        if (wall.vault != null) { PoolLedge(wall.vault); return; }
        Vector3 into = wall.transform.forward;
        MovePlayer(wall.transform.position - into * 2.5f + Vector3.up * 0.2f);
        game.Player.transform.rotation = Quaternion.LookRotation(new Vector3(into.x, 0, into.z));
        Print("Facing hidden wall " + (System.Array.IndexOf(walls, wall) + 1) + " of " + walls.Length + ".");
    }

    // Opens this level's idol shrine (on Level 2 also the hidden armoury) and stands in its doorway.
    void GoToIdol()
    {
        foreach (HiddenWall wall in FindObjectsByType<HiddenWall>())
        {
            if (!wall.idol) continue;
            Vector3 into = wall.transform.forward;
            Vector3 at = wall.transform.position;
            wall.Open();
            MovePlayer(at - into * 1.5f + Vector3.up * 0.2f);
            game.Player.transform.rotation = Quaternion.LookRotation(new Vector3(into.x, 0, into.z));
            Print("Opened the idol shrine.");
            return;
        }
        Print("No closed idol shrine on this level (" + FindObjectsByType<HiddenWall>().Length + " hidden walls).");
    }

    void Look(string degrees)
    {
        if (!float.TryParse(degrees, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float yaw) ||
            !float.IsFinite(yaw)) { Print("Use look and a number of degrees."); return; }
        game.Player.transform.rotation = Quaternion.Euler(0, yaw, 0);
    }

    void ListRooms()
    {
        if (game.View.shallows)
        {
            Print("  descent  -  Stairs to the Sunken Store");
            if (game.View.shallows.DripCount > 0) Print("  spring  -  Water in the Sunken Store");
        }
        if (game.View.summit) Print("  summit  -  Golden Summit window");
        if (game.View.treasury != null) Print("  pool  -  Grotto ledge");
        foreach (RoomData room in game.Level.rooms)
            Print("  " + room.id + "  -  " + room.name + (game.State.visited.Contains(room.id) ? "" : "  (not visited)"));
    }

    void PoolLedge(FloodTreasury treasury)
    {
        var forward = treasury.Frame.forward;
        var ledge = treasury.Pool.center - forward * 3.83f + Vector3.up * 2.32f;
        MovePlayer(ledge);
        game.Player.transform.rotation = Quaternion.LookRotation(forward);
        game.Player.Pitch = 36f;
        Print("Pool ledge. Dive and turn around to see the seal below you.");
    }

    void Teleport(string name)
    {
        string wanted = name.ToLowerInvariant();
        if (wanted == "puzzle" || wanted == "mechanism" || (wanted == "x-levers" && game.View.mechanism))
        {
            var m = game.View.mechanism;
            if (!m) { Teleport("x-levers"); return; }
            MovePlayer(m.Approach);
            game.Player.transform.rotation = m.transform.rotation;
            game.Player.Pitch = -2;
            Print("Treasury mechanism. Aim at a control and interact.");
            return;
        }
        if (wanted == "descent")
        {
            var route = Layout.Routes.Find(r => r.DeepStair);
            if (route == null) { Print("Start a new expedition to visit the Level 1 descent."); return; }
            MovePlayer(route.a.face-route.a.outward*.68f+Vector3.up*.12f);
            game.Player.transform.rotation = Quaternion.LookRotation(route.a.outward);
            game.Player.Pitch = 14f;
            Print("Stairs to the Sunken Store. Light the hanging bowls on the way down.");
            return;
        }
        if (wanted == "spring")
        {
            var water = game.View.shallows;
            if (!water || water.DripCount == 0) { Print("Start a new Level 1 expedition to see the springs."); return; }
            Vector3 target = water.DripSpot;
            float side = Mathf.Sign(water.StoreCentre.z-target.z);
            Vector3 back = new Vector3(1.68f, 0, side*2.02f);
            MovePlayer(target + back + Vector3.up*.07f);
            game.Player.transform.rotation = Quaternion.LookRotation(-back);
            game.Player.Pitch = 19.5f;
            game.EnterRoom("x-store");
            Print("Sunken Store. Follow the rising steps to return to the Hall of Dust.");
            return;
        }
        if (wanted == "pool")
        {
            if (game.View.treasury != null) PoolLedge(game.View.treasury);
            else Print("A flooded grotto appears on levels 1, 3 and 5.");
            return;
        }
        if (wanted == "summit")
        {
            var hill = game.View.summit;
            if (!hill) { Print("The Golden Summit is on level 6."); return; }
            MovePlayer(hill.Centre + hill.Room.forward * 5.94f + Vector3.up * .07f);
            game.Player.transform.rotation = Quaternion.LookRotation(hill.Room.forward);
            game.Player.Pitch = 10.8f;
            Print("Golden Summit. Look out over the camp. Use tp camp to return.");
            return;
        }
        RoomData found = null;
        foreach (RoomData room in game.Level.rooms)
            if (room.id.ToLowerInvariant() == wanted) found = room;
        if (found == null && wanted.Length > 0)
            foreach (RoomData room in game.Level.rooms)
                if (room.name.ToLowerInvariant().Contains(wanted) || room.id.ToLowerInvariant().Contains(wanted)) { found = room; break; }
        if (found == null) { Print("No room called '" + name + "'. Type rooms for the list."); return; }
        MovePlayer(WorldBuilder.Center(found) + new Vector3(0, 0.2f, 0));
        game.EnterRoom(found.id);
        Print("Moved to " + found.name + ".");
    }
}
