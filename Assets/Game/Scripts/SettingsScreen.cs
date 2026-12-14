// SettingsScreen.cs
// The settings screen, opened from the title screen or the pause menu.
// Seven pages: Graphics, Display, Audio, Controls, Gameplay, Chat (version 2.14:
// co-op text and voice chat) and Family (version 2.14: parental controls). Changes take
// effect straight away (screen resolution and window mode when "Apply" is
// pressed) and are saved when the screen is closed.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public class SettingsScreen : MonoBehaviour
{
    public static bool Open;
    static readonly string[] Pages = { "Graphics", "Display", "Audio", "Controls", "Gameplay", "Chat", "Family" };
    int page;
    public static int Page { set { GameController.Instance.GetComponent<SettingsScreen>().page = value; } }   // Developer console "settings N".
    string waitingFor;          // Action waiting for a new key.
    Vector2 scroll;
    float scale;
    GUIStyle label, value, heading, button, small;
    List<Vector2Int> resolutions;
    string notice = "";

    public static void Show() { Open = true; }

    void Update()
    {
        if (!Open) return;
        Keyboard keys = Keyboard.current;
        if (keys == null) { if (PadInput.Back()) Close(); return; }
        if (waitingFor != null)
        {
            foreach (KeyControl key in keys.allKeys)
                if (key != null && key.wasPressedThisFrame)
                {
                    if (key.keyCode != Key.Escape) { Controls.Bind(waitingFor, key.keyCode); Settings.Save(); }
                    waitingFor = null;
                    break;
                }
            return;
        }
        if (keys.escapeKey.wasPressedThisFrame || PadInput.Back()) Close();
    }

    void Close()
    {
        Open = false;
        Parental.Unlocked = false;          // The parent's PIN is needed again next time.
        familyStage = FamilyStage.Normal;
        pinA = pinB = attempt = recoveryCode = "";
        Settings.Save();
    }

    void Styles()
    {
        scale = Screen.height / 1080f;
        label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(21 * scale), alignment = TextAnchor.MiddleLeft };
        label.normal.textColor = new Color(0.93f, 0.88f, 0.76f);
        value = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
        value.normal.textColor = new Color(0.95f, 0.78f, 0.38f);
        heading = new GUIStyle(label) { fontSize = Mathf.RoundToInt(40 * scale), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        heading.normal.textColor = new Color(0.88f, 0.69f, 0.29f);
        small = new GUIStyle(label) { fontSize = Mathf.RoundToInt(16 * scale), wordWrap = true };
        small.normal.textColor = new Color(0.8f, 0.76f, 0.66f);
        button = UiStyle.Button(scale, 20);
    }

    void OnGUI()
    {
        if (!Open) return;
        GUI.depth = -50;
        Styles();
        GUI.color = new Color(0.02f, 0.015f, 0.01f, 0.96f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float width = Mathf.Min(Screen.width - 40 * scale, 1100 * scale);
        Rect area = new Rect((Screen.width - width) / 2f, 30 * scale, width, Screen.height - 60 * scale);
        GUI.Label(new Rect(area.x, area.y, area.width, 60 * scale), "SETTINGS", heading);

        // Page tabs.
        float tab = area.width / Pages.Length;
        for (int i = 0; i < Pages.Length; i++)
        {
            GUIStyle style = new GUIStyle(button);
            if (i == page) { style.normal.background = style.hover.background; style.normal.textColor = style.hover.textColor; }   // The open page looks pressed.
            if (UiStyle.Button(new Rect(area.x + i * tab + 4, area.y + 70 * scale, tab - 8, 44 * scale), Pages[i], style)) { page = i; waitingFor = null; }
        }

        Rect body = new Rect(area.x, area.y + 130 * scale, area.width, area.height - 210 * scale);
        GUILayout.BeginArea(body);
        scroll = GUILayout.BeginScrollView(scroll);
        switch (page)
        {
            case 0: GraphicsPage(); break;
            case 1: DisplayPage(); break;
            case 2: AudioPage(); break;
            case 3: ControlsPage(); break;
            case 4: GameplayPage(); break;
            case 5: ChatPage(); break;
            default: FamilyPage(); break;
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();

        GUI.Label(new Rect(area.x, area.yMax - 76 * scale, area.width, 26 * scale), notice, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
        if (UiStyle.Button(new Rect(area.x + area.width / 2f - 150 * scale, area.yMax - 46 * scale, 300 * scale, 46 * scale), "Done", button)) Close();
    }

    // ----- Row helpers -----

    float RowHeight => 46 * scale;

    int Choice(string name, int current, string[] options, string help = null)
    {
        GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
        GUILayout.Label(name, label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
        if (UiStyle.LayoutButton("<", button, GUILayout.Width(50 * scale), GUILayout.Height(RowHeight * 0.85f))) current = (current - 1 + options.Length) % options.Length;
        GUILayout.Label(options[Mathf.Clamp(current, 0, options.Length - 1)], value, GUILayout.Width(300 * scale), GUILayout.Height(RowHeight));
        if (UiStyle.LayoutButton(">", button, GUILayout.Width(50 * scale), GUILayout.Height(RowHeight * 0.85f))) current = (current + 1) % options.Length;
        if (help != null) GUILayout.Label(help, small, GUILayout.Height(RowHeight));
        GUILayout.EndHorizontal();
        return current;
    }

    bool Toggle(string name, bool current, string help = null) => Choice(name, current ? 1 : 0, new[] { "Off", "On" }, help) == 1;

    float Slider(string name, float current, float min, float max, string shown)
    {
        GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
        GUILayout.Label(name, label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
        GUILayout.BeginVertical();
        GUILayout.Space(RowHeight * 0.4f);
        current = UiStyle.LayoutSlider(current, min, max, GUILayout.Width(400 * scale));
        GUILayout.EndVertical();
        GUILayout.Label(shown, value, GUILayout.Width(120 * scale), GUILayout.Height(RowHeight));
        GUILayout.EndHorizontal();
        return current;
    }

    void Heading(string text)
    {
        GUILayout.Space(10 * scale);
        GUILayout.Label(text, new GUIStyle(value) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold }, GUILayout.Height(RowHeight * 0.8f));
    }

    // ----- Pages -----

    void GraphicsPage()
    {
        SettingsData s = Settings.Current;
        int preset = Choice("Quality preset", s.preset, Settings.Presets, "Detected for this PC: " + Settings.Presets[Settings.DetectPreset()]);
        if (preset != s.preset) { if (preset == 4) preset = 0; Settings.SetPreset(preset); Settings.Apply(); }

        Heading("Individual settings");
        SettingsData before = JsonUtility.FromJson<SettingsData>(JsonUtility.ToJson(s));
        s.renderScale = Mathf.Round(Slider("Render scale", s.renderScale, 0.5f, 1f, Mathf.RoundToInt(s.renderScale * 100) + "%") * 20f) / 20f;
        s.dynamicResolution = Toggle("Hold frame rate", s.dynamicResolution, "Lowers the 3D resolution a little when the graphics card falls behind");
        s.upscaler = Choice("Upscaler", s.upscaler, Smoothness.UpscalerNames, s.upscaler == 1 && !Settings.DlssAvailable ? "DLSS is not supported on this PC: STP is used" : "Rebuilds a sharp picture when the 3D view is drawn smaller");
        s.rayTracing = Toggle("Ray tracing", s.rayTracing, SystemInfo.supportsRayTracing ? "Reflections and shading (RTX cards)" : "Not supported on this PC (ignored)");
        s.reflections = Toggle("Reflections", s.reflections);
        s.shadows = Choice("Shadows", s.shadows, new[] { "Off", "Low", "Medium", "High" }, "Applies fully from the next level");
        s.volumetricFog = Toggle("Volumetric fog and light shafts", s.volumetricFog);
        s.ambientOcclusion = Toggle("Ambient occlusion", s.ambientOcclusion);
        s.textures = Choice("Texture quality", s.textures, new[] { "Full", "Half", "Quarter" });
        s.antialiasing = Choice("Anti-aliasing", s.antialiasing, new[] { "Off", "FXAA (fast)", "SMAA", "TAA (best)" });
        s.filmEffects = Toggle("Bloom, film grain and vignette", s.filmEffects);
        if (JsonUtility.ToJson(before) != JsonUtility.ToJson(s))
        {
            s.preset = 4;
            Settings.Apply();
        }
    }

    void DisplayPage()
    {
        SettingsData s = Settings.Current;
        if (resolutions == null)
        {
            resolutions = new List<Vector2Int> { Vector2Int.zero };
            foreach (Resolution r in Screen.resolutions)
            {
                Vector2Int size = new Vector2Int(r.width, r.height);
                if (!resolutions.Contains(size) && r.width >= 1024) resolutions.Add(size);
            }
        }
        string[] names = new string[resolutions.Count];
        for (int i = 0; i < resolutions.Count; i++) names[i] = i == 0 ? "Monitor (" + Display.main.systemWidth + " x " + Display.main.systemHeight + ")" : resolutions[i].x + " x " + resolutions[i].y;
        int index = Mathf.Max(0, resolutions.IndexOf(new Vector2Int(s.width, s.height)));
        index = Choice("Resolution", index, names);
        s.width = resolutions[index].x;
        s.height = resolutions[index].y;
        s.windowMode = Choice("Window", s.windowMode, new[] { "Borderless full screen", "Exclusive full screen", "Window" });
        GUILayout.BeginHorizontal();
        GUILayout.Space(360 * scale);
        if (UiStyle.LayoutButton("Apply resolution and window", button, GUILayout.Width(400 * scale), GUILayout.Height(RowHeight * 0.9f)))
        {
            Settings.ApplyDisplay();
            notice = "Display changed.";
        }
        GUILayout.EndHorizontal();

        Heading("Frame rate");
        string[] syncHelp = { "Fastest, but the picture can tear", "No tearing; drops to half rate if the PC falls behind", "No tearing while the PC keeps up; never halves the frame rate",
                              "A steady " + Smoothness.RefreshRate / 2 + " frames a second", "For monitors with variable refresh: no tearing, little delay" };
        int sync = Choice("Vertical sync", Mathf.Clamp(s.syncMode, 0, 4), Smoothness.SyncNames, syncHelp[Mathf.Clamp(s.syncMode, 0, 4)]);
        int[] caps = { 0, 30, 60, 90, 120, 144, 165, 240 };
        int cap = Choice("Frame rate limit", Mathf.Max(0, System.Array.IndexOf(caps, s.frameCap)), new[] { "None", "30", "60", "90", "120", "144", "165", "240" },
            s.syncMode == 1 || s.syncMode == 3 ? "Not used while vertical sync is On or Half rate" : "Steadier frames and a cooler, quieter PC");
        bool latency = Toggle("Low latency", s.lowLatency, "Quicker response to the mouse; a little less speed");
        s.showFps = Choice("Performance overlay", s.showFps, Smoothness.OverlayNames, "Frame rate at the top of the screen");
        if (sync != s.syncMode || caps[cap] != s.frameCap || latency != s.lowLatency) { s.syncMode = sync; s.frameCap = caps[cap]; s.lowLatency = latency; Settings.Apply(); }
    }

    void AudioPage()
    {
        SettingsData s = Settings.Current;
        float master = Slider("Master volume", s.master, 0f, 1f, Mathf.RoundToInt(s.master * 100) + "%");
        float music = Slider("Music", s.music, 0f, 1f, Mathf.RoundToInt(s.music * 100) + "%");
        float effects = Slider("Sound effects", s.effects, 0f, 1f, Mathf.RoundToInt(s.effects * 100) + "%");
        float voice = Slider("Voices", s.voice, 0f, 1f, Mathf.RoundToInt(s.voice * 100) + "%");
        s.subtitles = Toggle("Subtitles for voices", s.subtitles);
        if (master != s.master || music != s.music || effects != s.effects || voice != s.voice)
        {
            s.master = master; s.music = music; s.effects = effects; s.voice = voice;
            Settings.Apply();
        }
    }

    void ControlsPage()
    {
        GUILayout.Label("Click an action, then press the new key (Esc cancels). Mouse: click to strike, right click to block. Controller buttons are fixed: see the Gameplay page and the player guide.", small);
        foreach (string action in Controls.Actions)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
            GUILayout.Label(action, label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
            string shown = waitingFor == action ? "Press a key..." : Controls.KeyFor(action).ToString();
            if (UiStyle.LayoutButton(shown, button, GUILayout.Width(300 * scale), GUILayout.Height(RowHeight * 0.85f))) waitingFor = action;
            GUILayout.EndHorizontal();
        }
        GUILayout.Space(10 * scale);
        GUILayout.BeginHorizontal();
        GUILayout.Space(360 * scale);
        if (UiStyle.LayoutButton("Reset to defaults", button, GUILayout.Width(300 * scale), GUILayout.Height(RowHeight * 0.85f))) { Controls.ResetAll(); Settings.Save(); }
        GUILayout.EndHorizontal();
    }

    void GameplayPage()
    {
        SettingsData s = Settings.Current;
        s.mouseSensitivity = Slider("Mouse sensitivity", s.mouseSensitivity, 0.02f, 0.4f, (s.mouseSensitivity * 10f).ToString("0.0"));
        s.invertY = Toggle("Invert mouse up and down", s.invertY);
        s.stickSensitivity = Mathf.Round(Slider("Controller look speed", s.stickSensitivity, 60f, 300f, Mathf.RoundToInt(s.stickSensitivity) + "°/s") / 5f) * 5f;
        s.invertStickY = Toggle("Invert controller up and down", s.invertStickY);
        s.aimAssist = Choice("Aim assist (controller)", s.aimAssist, new[] { "Off", "Light", "Strong" }, "Slows and nudges your aim onto a nearby enemy");
        bool vibration = Toggle("Controller vibration", s.vibration);
        if (vibration != s.vibration) { s.vibration = vibration; if (vibration) PadInput.Rumble(0.4f, 0.6f, 0.25f); }
        float fov = Mathf.Round(Slider("Field of view", s.fieldOfView, 55f, 100f, Mathf.RoundToInt(s.fieldOfView) + "°"));
        if (fov != s.fieldOfView) { s.fieldOfView = fov; Settings.Apply(); }
        s.cameraShake = Toggle("Camera shake", s.cameraShake);
        s.finisherCamera = Toggle("Finishing-move camera", s.finisherCamera, "A moment of slow motion from the side when you fell Anubis, a guardian or scorpion, or the last enemy in a room");
        s.lives = Toggle("Lives", s.lives, "Off: you never die, you wake at the last shrine. On: 3 lives, extra lives on each new level and every 1500 points; lose them all and the level starts again");
        s.damageNumbers = Toggle("Damage numbers over enemies", s.damageNumbers);
        s.crosshairSize = Choice("Aiming dot size", s.crosshairSize, new[] { "Small", "Medium", "Large" });
        s.crosshairColour = Choice("Aiming dot colour", s.crosshairColour, Hud.CrosshairColourNames, "Always drawn with a dark outline so it shows on any wall");
        if (Parental.Blocks(Parental.Lock.Carnage)) LockedRow("Carnage when fighting");
        else s.gore = Choice("Carnage when fighting", s.gore, Carnage.Levels, "Bits, splashes and marks; High breaks the dead apart");
    }

    void LockedRow(string name)
    {
        GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
        GUILayout.Label(name, label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
        GUILayout.Label("Locked by parental controls", value, GUILayout.Width(400 * scale), GUILayout.Height(RowHeight));
        GUILayout.EndHorizontal();
    }

    // ----- Version 2.14: co-op chat -----

    void ChatPage()
    {
        SettingsData s = Settings.Current;
        GUILayout.Label("Chat works in co-op, straight between the two PCs. Nothing is recorded or stored, and nothing passes through a server. If either explorer turns a kind of chat off, it is off for both.", small);
        Heading("Text chat");
        if (Parental.Blocks(Parental.Lock.TextChat)) LockedRow("Text chat");
        else
        {
            s.textChat = Toggle("Text chat", s.textChat, "In co-op, " + Controls.KeyFor("Text chat") + " opens the chat line");
            s.chatFilter = Toggle("Word filter", s.chatFilter, "Rude words in messages you receive show as ***");
            s.hidePartnerText = Toggle("Hide your partner's messages", s.hidePartnerText);
        }

        Heading("Voice chat");
        if (Parental.Blocks(Parental.Lock.VoiceChat)) { LockedRow("Voice chat"); return; }
        s.voiceChat = Toggle("Voice chat", s.voiceChat, "Off until you turn it on");
        if (!s.voiceChat) return;
        s.voiceMode = Choice("How to talk", s.voiceMode, new[] { "Push to talk", "Open mic" },
            s.voiceMode == 0 ? "Hold " + Controls.KeyFor("Push to talk") + " (controller: hold D-pad down)" : "Sends whenever you speak; use headphones");
        string[] devices = Microphone.devices;
        string[] names = new string[devices.Length + 1];
        names[0] = "Windows default";
        for (int i = 0; i < devices.Length; i++) names[i + 1] = devices[i].Length > 30 ? devices[i].Substring(0, 30) + "..." : devices[i];
        int chosen = Mathf.Max(0, System.Array.IndexOf(devices, s.micDevice) + 1);
        chosen = Choice("Microphone", chosen, names);
        s.micDevice = chosen == 0 ? "" : devices[chosen - 1];
        s.micVolume = Mathf.Round(Slider("Microphone volume", s.micVolume, 0.25f, 3f, Mathf.RoundToInt(s.micVolume * 100) + "%") * 20f) / 20f;
        s.autoMicLevel = Toggle("Automatic microphone level", s.autoMicLevel, "Evens out quiet and loud voices");
        s.noiseSuppression = Toggle("Noise suppression", s.noiseSuppression, "Quietens fans, hiss and hum between words");
        if (s.voiceMode == 1)
            s.openMicLevel = Mathf.Round(Slider("Open mic sensitivity", -s.openMicLevel, 20f, 65f, Mathf.RoundToInt(-s.openMicLevel) + "") * -1f);

        // The level meter: green while sending would happen (the gold mark is the open-mic level).
        VoiceChat.MeterWantedUntil = Time.unscaledTime + 0.5f;
        GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
        GUILayout.Label("Microphone level", label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
        Rect bar = GUILayoutUtility.GetRect(400 * scale, RowHeight * 0.5f, GUILayout.Width(400 * scale));
        bar.y += RowHeight * 0.25f;
        float Map(float db) => Mathf.Clamp01((db + 70f) / 70f);
        Color old = GUI.color;
        GUI.color = new Color(0.15f, 0.12f, 0.08f); GUI.DrawTexture(bar, Texture2D.whiteTexture);
        bool sending = s.voiceMode == 0 || VoiceChat.GateOpen;
        GUI.color = sending ? new Color(0.35f, 0.85f, 0.4f) : new Color(0.55f, 0.5f, 0.4f);
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Map(VoiceChat.LevelDb), bar.height), Texture2D.whiteTexture);
        if (s.voiceMode == 1) { GUI.color = new Color(0.95f, 0.78f, 0.38f); GUI.DrawTexture(new Rect(bar.x + bar.width * Map(VoiceChat.GateDb) - 2, bar.y - 4, 4, bar.height + 8), Texture2D.whiteTexture); }
        GUI.color = old;
        GUILayout.Label(s.voiceMode == 1 ? (VoiceChat.GateOpen ? "Sending" : "Quiet") : "", value, GUILayout.Width(120 * scale), GUILayout.Height(RowHeight));
        GUILayout.EndHorizontal();
        if (!string.IsNullOrEmpty(VoiceChat.MicProblem)) GUILayout.Label("<color=#E0B04A>" + VoiceChat.MicProblem + "</color>", new GUIStyle(small) { richText = true });

        GUILayout.BeginHorizontal();
        GUILayout.Space(360 * scale);
        string test = VoiceChat.Test == VoiceChat.TestStage.Recording ? "Recording: speak now (" + Mathf.CeilToInt(VoiceChat.TestUntil - Time.unscaledTime) + ")"
            : VoiceChat.Test == VoiceChat.TestStage.Playing ? "Playing it back..." : "Test my microphone";
        if (UiStyle.LayoutButton(test, button, GUILayout.Width(400 * scale), GUILayout.Height(RowHeight * 0.85f)) && VoiceChat.Test == VoiceChat.TestStage.Off) VoiceChat.StartTest();
        GUILayout.EndHorizontal();
        GUILayout.Label("The test records four seconds, then plays them back the way your partner would hear you.", small);

        Heading("Your partner's voice");
        s.partnerVolume = Mathf.Round(Slider("Partner's voice volume", s.partnerVolume, 0f, 2f, Mathf.RoundToInt(s.partnerVolume * 100) + "%") * 20f) / 20f;
        s.mutePartner = Toggle("Mute your partner", s.mutePartner, "Also in the pause menu during co-op");
        GUILayout.Label("If your partner hears an echo of their own voice, use headphones or push to talk.", small);
    }

    // ----- Version 2.14: parental controls (Parental.cs) -----

    enum FamilyStage { Normal, ChoosePin, ShowCode, Recover, ConfirmOff }
    FamilyStage familyStage;
    string pinA = "", pinB = "", attempt = "", recoveryCode = "", familyNotice = "";

    static string Digits(string text) { System.Text.StringBuilder kept = new System.Text.StringBuilder(); foreach (char c in text) if (char.IsDigit(c)) kept.Append(c); return kept.ToString(); }

    string PinField(string name, string text, int length = 8)
    {
        GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
        GUILayout.Label(name, label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
        GUIStyle field = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(24 * scale), alignment = TextAnchor.MiddleCenter };
        text = GUILayout.PasswordField(text, '*', length, field, GUILayout.Width(300 * scale), GUILayout.Height(RowHeight * 0.85f));
        GUILayout.EndHorizontal();
        return text;
    }

    bool FamilyButton(string text)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Space(360 * scale);
        bool pressed = UiStyle.LayoutButton(text, button, GUILayout.Width(400 * scale), GUILayout.Height(RowHeight * 0.85f));
        GUILayout.EndHorizontal();
        return pressed;
    }

    void FamilyPage()
    {
        GUILayout.Label("Parental controls let a parent lock options with a PIN. They apply to every explorer on this PC. To limit the PC itself (time, purchases, other games), also use Microsoft Family Safety.", small);
        if (familyNotice.Length > 0) GUILayout.Label("<color=#E0B04A>" + familyNotice + "</color>", new GUIStyle(small) { richText = true });
        switch (familyStage)
        {
            case FamilyStage.ChoosePin:
                Heading(Parental.Enabled ? "Choose a new PIN" : "Set up parental controls: choose a PIN");
                pinA = Digits(PinField("New PIN (4 to 8 digits)", pinA));
                pinB = Digits(PinField("The same PIN again", pinB));
                if (FamilyButton("Save the PIN"))
                {
                    if (pinA.Length < 4) familyNotice = "The PIN needs at least 4 digits.";
                    else if (pinA != pinB) familyNotice = "The two PINs are not the same.";
                    else { recoveryCode = Parental.SetPin(pinA); pinA = pinB = ""; familyNotice = ""; familyStage = FamilyStage.ShowCode; }
                }
                if (FamilyButton("Cancel")) { familyStage = FamilyStage.Normal; pinA = pinB = ""; familyNotice = ""; }
                return;
            case FamilyStage.ShowCode:
                Heading("Your recovery code");
                GUILayout.Label("If the PIN is ever forgotten, this code lets you choose a new one. Write it down and keep it somewhere safe: it is shown only this once.", small);
                GUILayout.Label(recoveryCode, new GUIStyle(heading) { fontSize = Mathf.RoundToInt(44 * scale) }, GUILayout.Height(70 * scale));
                if (FamilyButton("I have written it down")) { recoveryCode = ""; familyStage = FamilyStage.Normal; }
                return;
            case FamilyStage.Recover:
                Heading("Forgotten PIN");
                GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
                GUILayout.Label("Recovery code", label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
                GUIStyle field = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(24 * scale), alignment = TextAnchor.MiddleCenter };
                attempt = GUILayout.TextField(attempt, 11, field, GUILayout.Width(300 * scale), GUILayout.Height(RowHeight * 0.85f));
                GUILayout.EndHorizontal();
                if (FamilyButton("Use the recovery code"))
                {
                    if (Parental.TryRecoveryCode(attempt)) { familyStage = FamilyStage.ChoosePin; familyNotice = "Recovery code accepted. Choose a new PIN."; }
                    else familyNotice = Parental.Message;
                    attempt = "";
                }
                if (FamilyButton("Cancel")) { familyStage = FamilyStage.Normal; attempt = ""; familyNotice = ""; }
                return;
            case FamilyStage.ConfirmOff:
                Heading("Turn parental controls off?");
                GUILayout.Label("Every option is unlocked and the PIN is removed.", small);
                if (FamilyButton("Yes, turn them off")) { Parental.TurnOff(); familyStage = FamilyStage.Normal; familyNotice = "Parental controls are off."; }
                if (FamilyButton("Cancel")) familyStage = FamilyStage.Normal;
                return;
        }

        if (!Parental.Enabled)
        {
            Heading("Parental controls are off");
            GUILayout.Label("A parent can lock: blood and gore, fighting (Peaceful expeditions only), text chat, voice chat, co-op play over the network, and the developer console and cheats.", small);
            if (FamilyButton("Set up parental controls")) { familyStage = FamilyStage.ChoosePin; familyNotice = ""; }
            return;
        }

        Heading(Parental.Unlocked ? "Parental controls (unlocked: changes take effect now)" : "Parental controls are on");
        for (int i = 0; i < Parental.LockNames.Length; i++)
        {
            Parental.Lock which = (Parental.Lock)i;
            if (Parental.Unlocked)
            {
                bool locked = Choice(Parental.LockNames[i], Parental.IsLocked(which) ? 1 : 0, new[] { "Allowed", "Locked" }) == 1;
                if (locked != Parental.IsLocked(which)) Parental.SetLock(which, locked);
            }
            else
            {
                GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
                GUILayout.Label(Parental.LockNames[i], label, GUILayout.Width(460 * scale), GUILayout.Height(RowHeight));
                GUILayout.Label(Parental.IsLocked(which) ? "Locked" : "Allowed", value, GUILayout.Width(200 * scale), GUILayout.Height(RowHeight));
                GUILayout.EndHorizontal();
            }
        }
        GUILayout.Space(10 * scale);
        if (Parental.Unlocked)
        {
            if (FamilyButton("Change the PIN")) { familyStage = FamilyStage.ChoosePin; familyNotice = ""; }
            if (FamilyButton("Turn parental controls off")) familyStage = FamilyStage.ConfirmOff;
            if (FamilyButton("Lock again")) { Parental.Unlocked = false; familyNotice = ""; }
        }
        else
        {
            attempt = Digits(PinField("Parent's PIN", attempt));
            if (FamilyButton("Unlock"))
            {
                familyNotice = Parental.TryPin(attempt) ? "" : Parental.Message;
                attempt = "";
            }
            if (FamilyButton("Forgot the PIN?")) { familyStage = FamilyStage.Recover; familyNotice = ""; }
        }
    }
}
