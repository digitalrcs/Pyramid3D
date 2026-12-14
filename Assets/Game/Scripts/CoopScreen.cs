// The host owns this expedition. Joining never replaces the guest’s solo save.
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using static MenuView;

public class CoopScreen : MonoBehaviour
{
    public static bool Open;
    string address = "", portText, note = "", local;
    int chosen, page;
    bool askReplace, advanced, internet;
    Task<List<Coop.Found>> search;
    List<Coop.Found> found;
    GameController game;
    bool HasSave => game.TitleOpen && SaveGame.Exists;

    public static void Show()
    {
        GameController game = GameController.Instance;
        var ui = game.GetComponent<CoopScreen>();
        ui.game = game;
        ui.portText = Settings.Current.coopPort.ToString();
        ui.chosen = Parental.Blocks(Parental.Lock.Fighting) ? 3 : 1;
        ui.advanced = ui.askReplace = ui.internet = false;
        ui.page = 0;
        ui.note = "";
        ui.local = null;
        ui.found = null;
        Open = true;
        UiStyle.ChangedScreen();
    }

    void Update()
    {
        if (!Open) return;
        if (PadInput.Back() || Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (advanced) { advanced = false; internet = false; portText = Settings.Current.coopPort.ToString(); }
            else if (askReplace) askReplace = false;
            else Close();
        }
        if (search != null && search.IsCompleted)
        {
            if (search.IsFaulted) { note = "Search failed. Enter the host’s address instead."; _ = search.Exception; }
            else found = search.Result;
            search = null;
            page = 0;
        }
    }

    void Close()
    {
        if (Coop.Mode == CoopMode.Client && !Coop.Active) Coop.Instance.Stop();
        Open = false;
        game.MenuClosedFrame = Time.frameCount;
        UiStyle.ChangedScreen();
    }

    void OnGUI()
    {
        if (!Open) return;
        GUI.depth = -50;
        Background(true);
        float s = Scale;
        Rect area = new Rect((Screen.width - 1300 * s) / 2, (Screen.height - 895 * s) / 2, 1300 * s, 895 * s);
        Rect At(float x, float y, float w, float h) => new Rect(area.x + x * s, area.y + y * s, w * s, h * s);
        Panel(area);
        Text(At(52, 32, 1195, 60), "Play co-op", 42 * s, Gold, true);
        Text(At(52, 100, 1195, 50), "Two players, one expedition. The host keeps the shared save. Both players need the same game version.", 22 * s, Paper, false, TextAnchor.MiddleLeft, true);
        Line(area.x + 52 * s, area.y + 172 * s, 1196 * s, Rule);
        bool off = Coop.Mode == CoopMode.Off;
        bool locked = Parental.Blocks(Parental.Lock.Coop);
        if (locked)
        {
            Text(At(52, 237, 1060, 72), "Co-op is off in family settings.", 27 * s, Warning);
        }
        else if (askReplace)
        {
            Text(At(52, 228, 1150, 65), "Replace your current expedition?", 34 * s, Gold, true);
            Text(At(52, 315, 1050, 126), "Starting a new co-op game will replace " + Profiles.Current +
                "’s current save. A recovery copy will stay on this PC.", 25 * s, Paper, false, TextAnchor.UpperLeft, true);
            if (Button(At(52, 484, 355, 68), "Keep current save", true)) askReplace = false;
            else if (Button(At(432, 484, 355, 68), "Start over & host")) Host(false);
        }
        else if (advanced)
        {
            Text(At(52, 208, 980, 55), "Connection settings", 29 * s, Jade, true);
            Text(At(52, 286, 230, 54), "Network port", 24 * s, Paper);
            portText = Input(At(309, 286, 177, 54), "coop-port", portText, 5, 24 * s);
            if (Button(At(509, 286, 230, 54), "Use default")) portText = Coop.DefaultPort.ToString();
            Text(At(52, 348, 1150, 52), "Both players must choose the same port, from 1024 to 65535.", 21 * s, Muted);
            Text(At(52, 419, 455, 53), "Ask router to open this port", 23 * s, Paper);
            if (Button(At(528, 419, 164, 53), "Off", !internet)) internet = false;
            if (Button(At(704, 419, 164, 53), "On", internet)) internet = true;
            Text(At(52, 478, 1130, 86), "Leave this off for home play. Enabling UPnP asks your router to allow internet connections when you host. Only share the address with someone you trust.", 21 * s, Muted, false, TextAnchor.MiddleLeft, true);
            if (!RunOptions.TestProfiles && Firewall.Checked && !Firewall.Allowed)
            {
                Text(At(52, 583, 710, 58), "Windows Firewall may block incoming home connections.", 21 * s, Warning);
                if (Button(At(793, 583, 398, 58), "Allow on private networks")) Firewall.Allow();
            }
            if (Button(At(52, 659, 280, 62), "Use these settings", true) && SavePort()) advanced = false;
        }
        else if (!off)
        {
            bool host = Coop.Mode == CoopMode.Host;
            Text(At(52, 220, 1150, 57), Coop.Active ? "Playing with " + Coop.PartnerName : host ? "Waiting for an explorer" : "Joining the host…", 32 * s, Jade, true);
            if (host)
            {
                local ??= Coop.LocalTest ? "127.0.0.1" : Coop.LocalAddress();
                Text(At(52, 294, 1100, 54), "Home address     " + local + "      /      Port " + Settings.Current.coopPort, 27 * s, Paper, true);
                Text(At(52, 352, 1150, 80), Coop.Internet ? Upnp.Result : "Your friend can search for your game on the same network or enter this address.", 22 * s, Muted, false, TextAnchor.UpperLeft, true);
            }
            if (Coop.Active)
            {
                SettingsData settings = Settings.Current;
                if (Button(At(52, 458, 440, 64), settings.mutePartner ? "Unmute partner" : "Mute partner")) { settings.mutePartner = !settings.mutePartner; Settings.Save(); }
                if (Button(At(518, 458, 445, 64), settings.hidePartnerText ? "Show partner messages" : "Hide partner messages")) { settings.hidePartnerText = !settings.hidePartnerText; Settings.Save(); }
            }
            if (Button(At(52, 570, 440, 64), host ? "Stop hosting" : Coop.Active ? "Leave expedition" : "Cancel connection"))
            {
                Coop.Instance.Stop();
                if (host && !game.TitleOpen) game.SaveNow(true);
                Close();
                return;
            }
        }
        else
        {
            Text(At(52, 203, 558, 50), "Host a game", 29 * s, Jade, true);
            Text(At(52, 267, 547, 89), game.TitleOpen ? "Start a shared expedition as " + Profiles.Current + ". Your friend joins from their PC." :
                "Invite a friend into your current expedition. You keep your progress.", 23 * s, Paper, false, TextAnchor.UpperLeft, true);
            if (!game.TitleOpen)
            {
                if (Row(At(52, 372, 545, 83), "Host this expedition", null, true)) Host(true);
            }
            else
            {
                if (HasSave && Row(At(52, 371, 545, 73), "Host saved expedition", null, true)) Host(true);
                Text(At(52, 461, 252, 58), "New game", 22 * s, Muted);
                if (!Parental.Blocks(Parental.Lock.Fighting))
                {
                    if (Button(At(244, 461, 50, 58), "‹")) chosen = (chosen + 3) % 4;
                    if (Button(At(547, 461, 50, 58), "›")) chosen = (chosen + 1) % 4;
                }
                Text(At(300, 461, 237, 58), chosen == 3 ? Difficulty.PeacefulName : Difficulty.Names[chosen], 23 * s, Paper, true, TextAnchor.MiddleCenter);
                if (Row(At(52, 544, 545, 72), "Host new expedition", null, !HasSave))
                {
                    if (HasSave) { askReplace = true; UiStyle.ChangedScreen(); }
                    else Host(false);
                }
            }
            Text(At(52, 638, 553, 60), "Port " + Settings.Current.coopPort + (internet ? "    /    Internet hosting requested" : "    /    Home network"), 21 * s, Muted);
            Text(At(679, 203, 557, 50), "Join a friend", 29 * s, Jade, true);
            Text(At(679, 264, 556, 48), "Host address or computer name", 22 * s, Paper);
            address = Input(At(679, 319, 405, 61), "host-address", address, 160, 22 * s);
            if (Button(At(1099, 319, 140, 61), "Join", true)) Join(address.Trim(), Settings.Current.coopPort);
            if (Button(At(679, 407, 560, 62), search == null ? "Find games on this network" : "Looking for games…") && search == null)
            {
                found = null;
                note = "";
                search = Task.Run(Coop.Search);
            }
            if (found != null)
            {
                if (found.Count == 0) Text(At(679, 497, 547, 88), "No games found. Check that your friend is hosting, or enter their address.", 22 * s, Muted, false, TextAnchor.UpperLeft, true);
                for (int i = page * 2; i < found.Count && i < page * 2 + 2; i++)
                {
                    var room = found[i];
                    if (Button(At(679, 488 + i % 2 * 68, 560, 60), room.name + "   /   " + room.address + ":" + room.port))
                        Join(room.address, room.port);
                }
                if (found.Count > 2 && Button(At(679, 626, 242, 47), "More games")) page = (page + 1) % ((found.Count + 1) / 2);
            }
        }

        if (!locked)
            Text(At(52, 718, 1185, 60), note.Length > 0 ? note : Coop.Status, 21 * s, note.Length > 0 ? Warning : Muted, false, TextAnchor.MiddleLeft, true);
        Line(area.x + 52 * s, area.y + 792 * s, 1196 * s, Rule);
        if (Button(At(52, 814, 282, 56), !off && !Coop.Active && Coop.IsClient ? "Cancel connection" : "Back"))
        {
            if (askReplace) askReplace = false;
            else if (advanced) { advanced = false; internet = false; portText = Settings.Current.coopPort.ToString(); }
            else Close();
        }
        if (off && !locked && !advanced && !askReplace && Button(At(858, 814, 390, 56), "Connection settings"))
        {
            advanced = true;
            if (!RunOptions.TestProfiles) Firewall.CheckAsync();
            UiStyle.ChangedScreen();
        }
    }

    bool SavePort()
    {
        if (!int.TryParse(portText, out int port) || port < 1024 || port > 65535)
        { note = "Choose a port between 1024 and 65535."; return false; }
        note = "";
        if (Settings.Current.coopPort != port) { Settings.Current.coopPort = port; Settings.Save(); }
        return true;
    }

    void Host(bool resume)
    {
        if (!SavePort()) return;
        askReplace = false;
        Coop.Instance.Host(Settings.Current.coopPort, internet);
        if (Coop.Mode != CoopMode.Host) return;
        if (game.TitleOpen && !(resume ? game.ContinueGame() : game.StartExpedition(chosen == 3 ? 0 : chosen, chosen == 3)))
        {
            Coop.Instance.Stop();
            note = SaveGame.Problem + " Use Continue on the main menu to check your save.";
            return;
        }
        Close();
        game.MenuOpen = false;
        game.Say("Hosting on port " + Settings.Current.coopPort + ". Open Play co-op to see your address.", true);
    }

    void Join(string destination, int port)
    {
        if (string.IsNullOrWhiteSpace(destination)) { note = "Enter the host’s address or search for a game."; return; }
        if (port < 1024 || port > 65535) { note = "That host is using an invalid port."; return; }
        if (!game.TitleOpen && (!RunOptions.Automated || Profiles.SaveTest) && !game.SaveNow(true))
        { note = "Couldn’t save your expedition. Retry saving before you join."; return; }
        note = "";
        Coop.Instance.Join(destination, port);
    }
}
