// CoopScreen.cs
// "Play together": host a co-op game (this PC is the server) or join one by
// address. Opened from the title screen and the pause menu.
//
// Hosting shows this PC's address on the home network and, if the router
// opened the port by itself (UPnP), the internet address to give a friend.
// Joining takes an address and port, or a game found on the home network.

using System.Collections.Generic;
using UnityEngine;

public class CoopScreen : MonoBehaviour
{
    public static bool Open;
    string address = "";
    string portText = "";
    List<Coop.Found> found = new List<Coop.Found>();
    bool searched;
    float scale;

    public static void Show() { Open = true; Firewall.CheckAsync(); }

    void Update()
    {
        if (Open && ((UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) || PadInput.Back())) Open = false;
    }

    void OnGUI()
    {
        if (!Open) return;
        GUI.depth = -50;
        scale = Mathf.Max(0.75f, Screen.height / 1080f);
        if (portText.Length == 0) portText = Settings.Current.coopPort.ToString();
        GUI.color = new Color(0.02f, 0.015f, 0.01f, 0.96f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUIStyle heading = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(40 * scale), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        heading.normal.textColor = UiStyle.Gold;
        GUIStyle label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(21 * scale), richText = true, wordWrap = true };
        label.normal.textColor = new Color(0.93f, 0.88f, 0.76f);
        GUIStyle small = new GUIStyle(label) { fontSize = Mathf.RoundToInt(17 * scale) };
        GUIStyle button = UiStyle.Button(scale, 21);
        GUIStyle field = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(22 * scale) };
        GameController game = GameController.Instance;

        float width = Mathf.Min(Screen.width - 40 * scale, 1300 * scale);
        Rect area = new Rect((Screen.width - width) / 2f, 30 * scale, width, Screen.height - 60 * scale);
        GUI.Label(new Rect(area.x, area.y, area.width, 60 * scale), "PLAY TOGETHER", heading);
        float y = area.y + 80 * scale;
        if (Parental.Blocks(Parental.Lock.Coop))
        {
            // Version 2.14: a parent has turned co-op off.
            GUI.Label(new Rect(area.x, y + 40 * scale, area.width, 80 * scale), "Co-op play over the network is turned off by parental controls. A parent can change this in Settings > Family.", new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });
            if (UiStyle.Button(new Rect(area.x + area.width / 2f - 150 * scale, area.yMax - 50 * scale, 300 * scale, 48 * scale), game.TitleOpen ? "Back" : "Return to the game", button)) Open = false;
            return;
        }
        GUI.Label(new Rect(area.x, y, area.width, 60 * scale), "Two explorers in one pyramid. One PC hosts (it is the server); the other joins it. Both find relics, fight and solve puzzles together, and rise through the portal together.", small);
        y += 64 * scale;

        // The port, used by both host and joiner.
        GUI.Label(new Rect(area.x, y, 200 * scale, 40 * scale), "Port (TCP):", label);
        portText = GUI.TextField(new Rect(area.x + 200 * scale, y, 140 * scale, 40 * scale), portText, 5, field);
        if (int.TryParse(portText, out int port) && port > 1023 && port < 65536 && port != Settings.Current.coopPort) { Settings.Current.coopPort = port; Settings.Save(); }
        GUI.Label(new Rect(area.x + 360 * scale, y, area.width - 360 * scale, 44 * scale), "Default 47515. The host forwards this port on the router, or lets the game open it automatically.", small);
        y += 60 * scale;

        float column = (area.width - 40 * scale) / 2f;
        float left = area.x, right = area.x + column + 40 * scale;
        float top = y;

        // Host.
        GUI.Label(new Rect(left, y, column, 34 * scale), "<color=#E0B04A>Host a game</color>", label);
        y += 44 * scale;
        if (Coop.Mode == CoopMode.Host)
        {
            GUI.Label(new Rect(left, y, column, 60 * scale), Coop.Status, label); y += 64 * scale;
            GUI.Label(new Rect(left, y, column, 90 * scale), Upnp.Result, small); y += 94 * scale;
            GUI.Label(new Rect(left, y, column, 30 * scale), "On your home network, friends join <color=#E0B04A>" + Coop.LocalAddress() + ":" + Settings.Current.coopPort + "</color>", small); y += 40 * scale;
            GUI.Label(new Rect(left, y, column, 50 * scale), "Windows may ask whether Pyramid 3D may use the network: choose Allow.", small); y += 54 * scale;
            if (UiStyle.Button(new Rect(left, y, column, 46 * scale), "Stop hosting", button)) Coop.Instance.Stop();
        }
        else if (Coop.Mode == CoopMode.Off)
        {
            int[] choices = Parental.Blocks(Parental.Lock.Fighting) ? new[] { 3 } : new[] { 0, 1, 2, 3 };
            foreach (int i in choices)
            {
                if (UiStyle.Button(new Rect(left, y, column, 46 * scale), "Host a new expedition: " + (i == 3 ? Difficulty.PeacefulName : Difficulty.Names[i]), button)) StartHosting(i == 3 ? 0 : i, i == 3);
                y += 54 * scale;
            }
            if (SaveGame.Exists && UiStyle.Button(new Rect(left, y, column, 46 * scale), "Host my saved expedition", button)) StartHosting(-1);
        }

        // Join.
        y = top;
        GUI.Label(new Rect(right, y, column, 34 * scale), "<color=#E0B04A>Join a game</color>", label);
        y += 44 * scale;
        if (Coop.Mode == CoopMode.Client)
        {
            GUI.Label(new Rect(right, y, column, 60 * scale), Coop.Status, label); y += 70 * scale;
            if (UiStyle.Button(new Rect(right, y, column, 46 * scale), "Leave", button)) Coop.Instance.Stop();
        }
        else if (Coop.Mode == CoopMode.Off)
        {
            GUI.Label(new Rect(right, y, column, 30 * scale), "Host's address (for example 192.168.1.20 or an internet address):", small); y += 32 * scale;
            address = GUI.TextField(new Rect(right, y, column - 150 * scale, 44 * scale), address, 64, field);
            if (UiStyle.Button(new Rect(right + column - 140 * scale, y, 140 * scale, 44 * scale), "Join", button) && address.Trim().Length > 0)
                Coop.Instance.Join(address.Trim(), Settings.Current.coopPort);
            y += 60 * scale;
            if (UiStyle.Button(new Rect(right, y, column, 46 * scale), "Find games on my home network", button)) { found = Coop.Search(); searched = true; }
            y += 56 * scale;
            if (searched && found.Count == 0)
            {
                GUI.Label(new Rect(right, y, column, 96 * scale), "No games found. Check that the host is waiting on the co-op screen, that both PCs are on the same network set to Private in Windows, and that the host has allowed Pyramid 3D through the firewall (below). You can always type the host's address above.", small);
                y += 100 * scale;
            }
            foreach (Coop.Found game2 in found)
            {
                if (UiStyle.Button(new Rect(right, y, column, 44 * scale), game2.name + "'s game  (" + game2.address + ":" + game2.port + ")", button))
                    Coop.Instance.Join(game2.address, game2.port);
                y += 52 * scale;
            }
            if (!string.IsNullOrEmpty(Coop.Status)) GUI.Label(new Rect(right, y + 10 * scale, column, 60 * scale), Coop.Status, small);
        }
        else if (Coop.Mode == CoopMode.Host) GUI.Label(new Rect(right, y, column, 60 * scale), "This PC is hosting.", small);

        // Version 2.14: what chat is turned on (Settings > Chat).
        string chat = "Chat: text " + (VoiceChat.TextAllowed ? "on" : "off") + ", voice " + (VoiceChat.VoiceAllowed ? (Settings.Current.voiceMode == 0 ? "on (hold " + Controls.KeyFor("Push to talk") + " to talk)" : "on (open mic)") : "off")
            + ". Change it in Settings > Chat. Chat goes only between the two PCs; nothing is recorded.";
        GUI.Label(new Rect(area.x + 24 * scale, area.yMax - 160 * scale, area.width - 48 * scale, 44 * scale), chat, small);

        // Version 2.12.2: the Windows Firewall must let the host's game in (see Firewall.cs).
        Rect wall = new Rect(area.x + 24 * scale, area.yMax - 112 * scale, area.width - 48 * scale, 50 * scale);
        if (!Firewall.Checked) GUI.Label(wall, "Checking the Windows Firewall...", small);
        else if (Firewall.Allowed) GUI.Label(wall, "<color=#9FE09F>Windows Firewall: Pyramid 3D is allowed in on home networks.</color>", small);
        else
        {
            GUI.Label(new Rect(wall.x, wall.y, wall.width - 380 * scale, wall.height), "<color=#E0B04A>Windows Firewall may block co-op on this PC.</color> The host needs this; Windows asks for permission.", small);
            if (UiStyle.Button(new Rect(wall.xMax - 370 * scale, wall.y, 370 * scale, 46 * scale), "Allow through the firewall", button)) Firewall.Allow();
        }

        if (UiStyle.Button(new Rect(area.x + area.width / 2f - 150 * scale, area.yMax - 50 * scale, 300 * scale, 48 * scale), game.TitleOpen ? "Back" : "Return to the game", button)) Open = false;
    }

    // Starts hosting and the expedition (difficulty, or -1 to continue the saved one).
    void StartHosting(int difficulty, bool peaceful = false)
    {
        GameController game = GameController.Instance;
        Coop.Instance.Host(Settings.Current.coopPort);
        game.TitleOpen = false;
        if (difficulty < 0) game.ContinueGame(); else game.NewGame(difficulty, peaceful);
        Open = false;
    }
}
