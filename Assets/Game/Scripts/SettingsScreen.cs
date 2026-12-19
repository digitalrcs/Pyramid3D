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
    static readonly string[] Help =
    {
        "Choose a preset or adjust individual effects.",
        "Set resolution, window mode and frame pacing.",
        "Balance music, sound effects, dialogue and subtitles.",
        "Select an action, then press a new key. Esc cancels.",
        "Adjust ammo, movement, camera and combat options.",
        "Set up co-op messages, microphone and partner volume.",
        "Manage age-sensitive features for everyone using this PC."
    };
    int page;
    string waitingFor;
    Vector2 scroll;
    float scale;
    GUIStyle label, value, heading, button, small, group, entry;
    GUISkin lastSkin;
    List<Vector2Int> resolutions;
    string[] resolutionNames;
    string notice = "";
    int previewWidth, previewHeight;
    FullScreenMode previewMode;
    float keepUntil;
    int desiredWidth, desiredHeight, desiredMode;
    bool confirmingReset;

    public static int FindPage(string text)
    {
        if (int.TryParse(text, out int n)) return Mathf.Clamp(n, 0, Pages.Length - 1);
        return Mathf.Max(0, System.Array.FindIndex(Pages, name => name.Equals(text, System.StringComparison.OrdinalIgnoreCase)));
    }
    public static int Page { set => GameController.Instance.GetComponent<SettingsScreen>().SelectPage(value); }

    public static void Show()
    {
        var screen = GameController.Instance.GetComponent<SettingsScreen>();
        Open = true;
        screen.resolutions = null;
        screen.SelectPage(0);
        screen.notice = Settings.Notice;
    }

    void SelectPage(int next)
    {
        if (keepUntil > 0) Revert();
        StopPreview();
        page = Mathf.Clamp(next, 0, Pages.Length - 1);
        scroll = Vector2.zero;
        waitingFor = null;
        confirmingReset = false;
        notice = "";
        desiredWidth = Settings.Current.width;
        desiredHeight = Settings.Current.height;
        desiredMode = Settings.Current.windowMode;
        if (page != 6)
        {
            Parental.Unlocked = false;
            familyStage = FamilyStage.Normal;
            pinA = pinB = attempt = recoveryCode = familyNotice = "";
        }
        UiStyle.ChangedScreen();
    }

    void Update()
    {
        if (!Open) { StopPreview(); return; }
        PreviewingVoice = sample && sample.isPlaying && preview == 2 && PreviewLevel > 0;
        if (sample && sample.isPlaying)
        {
            float left = previewUntil - Time.unscaledTime;
            if (left <= 0) StopPreview();
            else sample.volume = PreviewLevel * Mathf.Clamp01(left * 3f);
        }
        Keyboard keys = Keyboard.current;
        bool back = PadInput.Back() || (keys != null && keys.escapeKey.wasPressedThisFrame);
        if (keepUntil > 0)
        {
            if (back || Time.unscaledTime >= keepUntil) Revert();
            return;
        }
        if (confirmingReset) { if (back) confirmingReset = false; return; }
        if (waitingFor != null)
        {
            if (back) { waitingFor = null; return; }
            if (keys == null) return;
            foreach (KeyControl key in keys.allKeys)
            {
                if (key == null || !key.wasPressedThisFrame) continue;
                notice = Controls.Rebind(waitingFor, key.keyCode);
                waitingFor = null;
                return;
            }
            return;
        }
        if (back) { Close(); return; }
        var pad = Gamepad.current;
        if (pad != null && pad.leftShoulder.wasPressedThisFrame) SelectPage((page + Pages.Length - 1) % Pages.Length);
        if (pad != null && pad.rightShoulder.wasPressedThisFrame) SelectPage((page + 1) % Pages.Length);
        if (keys == null) return;
        if (keys.pageUpKey.wasPressedThisFrame) scroll.y = Mathf.Max(0, scroll.y - 460 * scale);
        if (keys.pageDownKey.wasPressedThisFrame) scroll.y += 460 * scale;
    }

    void Close()
    {
        if (keepUntil > 0) Revert();
        Settings.Save();
        if (Settings.SaveFailed && notice != Settings.Notice) { notice = Settings.Notice; return; }
        StopPreview();
        Open = false;
        GameController.Instance.MenuClosedFrame = Time.frameCount;
        Parental.Unlocked = false;
        familyStage = FamilyStage.Normal;
        pinA = pinB = attempt = recoveryCode = familyNotice = "";
        UiStyle.ChangedScreen();
    }

    void Styles()
    {
        if (lastSkin == GUI.skin && scale == MenuView.Scale && label != null) return;
        scale = MenuView.Scale;
        lastSkin = GUI.skin;
        label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(11, Mathf.RoundToInt(22 * scale)), alignment = TextAnchor.MiddleLeft };
        label.normal.textColor = MenuView.Paper;
        value = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
        value.normal.textColor = MenuView.Jade;
        group = new GUIStyle(label) { fontStyle = FontStyle.Bold };
        group.normal.textColor = MenuView.Gold;
        heading = new GUIStyle(group) { fontSize = Mathf.RoundToInt(38 * scale), alignment = TextAnchor.MiddleCenter };
        small = new GUIStyle(label) { fontSize = Mathf.Max(10, Mathf.RoundToInt(19 * scale)), wordWrap = true };
        small.normal.textColor = MenuView.Muted;
        button = new GUIStyle(value) { fontStyle = FontStyle.Bold, padding = new RectOffset(4,4,0,0) };
        button.normal.background = button.hover.background = button.active.background = Texture2D.whiteTexture;
        button.normal.textColor = button.hover.textColor = button.active.textColor = MenuView.Ink;
        entry = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(24 * scale), alignment = TextAnchor.MiddleCenter };
    }

    void OnGUI()
    {
        if (!Open) return;
        GUI.depth = -50;
        Styles();
        MenuView.Background(true);
        float width = Mathf.Min(Screen.width - 40 * scale, 1520 * scale);
        Rect area = new Rect((Screen.width - width) / 2f, 24 * scale, width, Screen.height - 48 * scale);
        MenuView.Panel(area);
        area.xMin += 48 * scale;
        area.xMax -= 48 * scale;
        if (keepUntil > 0 || confirmingReset) { DrawConfirmation(area); return; }
        MenuView.Text(new Rect(area.x, area.y + 20 * scale, area.width, 56 * scale), "Settings", 40 * scale, MenuView.Gold, true);
        MenuView.Text(new Rect(area.x, area.y + 80 * scale, area.width, 40 * scale), Help[page], 22 * scale, MenuView.Paper);
        MenuView.Text(new Rect(area.xMax - 306 * scale,area.y + 27 * scale,306 * scale,39 * scale),
            "Pyramid 3D   v" + Application.version,20 * scale,MenuView.Muted,false,TextAnchor.MiddleRight);
        float tab = area.width / Pages.Length;
        for (int i = 0; i < Pages.Length; i++)
            if (MenuView.Button(new Rect(area.x + i * tab, area.y + 139 * scale, tab - 5 * scale, 54 * scale), Pages[i], i == page))
                SelectPage(i);
        Rect body = new Rect(area.x, area.y + 213 * scale, area.width, area.height - 326 * scale);
        int firstRow = UiStyle.ControlCount;
        GUILayout.BeginArea(body);
        scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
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
        if (Event.current.type == EventType.Repaint && UiStyle.FocusSince(firstRow, out Rect focus))
        {
            float y = GUIUtility.GUIToScreenPoint(body.position).y;
            // Keep the focused row in the scrolled region in either direction.
            // Tabs and the fixed footer are outside the scroll group.
            float move = focus.yMax > y + body.height ? focus.yMax - y - body.height + 8 * scale :
                         focus.y < y && scroll.y > 0 ? Mathf.Max(-scroll.y, focus.y - y - 8 * scale) : 0;
            if (move != 0)
            {
                scroll.y += move;
                UiStyle.ScrollFocus(move, firstRow);
            }
        }
        MenuView.Line(area.x, area.yMax - 96 * scale, area.width, MenuView.Rule);
        string message = notice.Length > 0 ? notice : PadInput.Active ? "Shoulder buttons change tabs. Back saves your settings."
            : page == 2 ? "Listen as you adjust. Changes save when you close settings." : "Scroll for more options. Changes save when you close settings.";
        MenuView.Text(new Rect(area.x, area.yMax - 87 * scale, area.width - 320 * scale, 74 * scale), message, 20 * scale,
            notice.Length > 0 ? MenuView.Gold : MenuView.Muted, false, TextAnchor.MiddleLeft, true);
        if (MenuView.Button(new Rect(area.xMax - 280 * scale, area.yMax - 78 * scale, 280 * scale, 58 * scale), "Save & back", true)) Close();
    }

    void Revert()
    {
        Screen.SetResolution(previewWidth, previewHeight, previewMode);
        keepUntil = 0f;
        desiredWidth = Settings.Current.width;
        desiredHeight = Settings.Current.height;
        desiredMode = Settings.Current.windowMode;
        notice = "Restored your previous display.";
    }

    void DrawConfirmation(Rect area)
    {
        bool display = keepUntil > 0;
        float x = area.center.x - 435 * scale, y = area.center.y;
        string question = display ? "Keep these display settings?" : "Reset all keyboard controls?";
        string detail = display ? "Your previous display returns in " + Mathf.CeilToInt(keepUntil - Time.unscaledTime) + " seconds." :
            "This replaces your custom keys with the original controls.";
        MenuView.Text(new Rect(x, y - 164 * scale, 870 * scale, 68 * scale), question, 37 * scale, MenuView.Gold, true);
        MenuView.Text(new Rect(x, y - 76 * scale, 870 * scale, 65 * scale), detail, 25 * scale, MenuView.Paper);
        if (MenuView.Button(new Rect(x, y + 54 * scale, 395 * scale, 66 * scale), display ? "Revert" : "Keep my keys"))
        {
            if (display) Revert();
            confirmingReset = false;
        }
        else if (MenuView.Button(new Rect(x + 425 * scale, y + 54 * scale, 395 * scale, 66 * scale), display ? "Keep display" : "Reset keys", true))
        {
            if (display)
            {
                keepUntil = 0;
                Settings.Current.width = desiredWidth;
                Settings.Current.height = desiredHeight;
                Settings.Current.windowMode = desiredMode;
                notice = "Display settings kept.";
            }
            else { confirmingReset = false; Controls.ResetAll(); notice = "Default keyboard controls restored."; }
            Settings.Save();
        }
    }

    float RowHeight => 55 * scale;
    bool ActionButton(string caption, float width, float height)
    {
        Rect r = GUILayoutUtility.GetRect(width * scale, height, GUILayout.Width(width * scale), GUILayout.Height(height));
        return MenuView.Button(r, caption);
    }

    int Choice(string name, int current, string[] options, string help = null)
    {
        int last = current;
        GUILayout.BeginHorizontal(GUILayout.MinHeight(RowHeight));
        GUILayout.Label(name, label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
        if (ActionButton("‹", 52, RowHeight * 0.88f)) current = (current - 1 + options.Length) % options.Length;
        GUILayout.Label(options[Mathf.Clamp(current, 0, options.Length - 1)], value, GUILayout.Width(295 * scale), GUILayout.Height(RowHeight));
        if (ActionButton("›", 52, RowHeight * 0.88f)) current = (current + 1) % options.Length;
        GUILayout.Space(22 * scale);
        if (!string.IsNullOrEmpty(help)) GUILayout.Label(help, small, GUILayout.MinHeight(RowHeight), GUILayout.ExpandWidth(true));
        GUILayout.EndHorizontal();
        if (current != last) GUI.changed = true;
        return current;
    }

    bool Toggle(string name, bool current, string help = null, string offLabel = "Off", string onLabel = "On")
    {
        GUILayout.BeginHorizontal(GUILayout.MinHeight(RowHeight));
        GUILayout.Label(name, label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
        bool result = current;
        for (int i = 0; i < 2; i++)
        {
            Rect area = GUILayoutUtility.GetRect(199 * scale, RowHeight * 0.88f, GUILayout.Width(199 * scale), GUILayout.Height(RowHeight * 0.88f));
            if (MenuView.Button(area, i == 0 ? offLabel : onLabel, current == (i == 1))) result = i == 1;
        }
        GUILayout.Space(22 * scale);
        if (!string.IsNullOrEmpty(help)) GUILayout.Label(help, small, GUILayout.MinHeight(RowHeight), GUILayout.ExpandWidth(true));
        GUILayout.EndHorizontal();
        if (result != current) GUI.changed = true;
        return result;
    }

    float Slider(string name, float current, float min, float max, string shown)
    {
        GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
        GUILayout.Label(name, label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
        Rect track = GUILayoutUtility.GetRect(400 * scale, RowHeight, GUILayout.Width(400 * scale), GUILayout.Height(RowHeight));
        track.y += 9 * scale;
        track.height -= 18 * scale;
        current = UiStyle.Slider(track, current, min, max);
        GUILayout.Space(22 * scale);
        GUILayout.Label(shown, value, GUILayout.Width(120 * scale), GUILayout.Height(RowHeight));
        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
        return current;
    }

    void Heading(string text)
    {
        GUILayout.Space(10 * scale);
        GUILayout.Label(text, group, GUILayout.Height(RowHeight * 0.8f));
    }

    // ----- Pages -----

    void GraphicsPage()
    {
        SettingsData s = Settings.Current;
        int preset = Choice("Graphics quality", s.preset, Settings.Presets, "Recommended for this PC · " + Settings.Presets[Settings.DetectPreset()]);
        if (preset != s.preset)
        {
            if (preset == 4) preset = s.preset == 0 ? 3 : 0;
            Settings.SetPreset(preset);
            Settings.Apply();
        }

        Heading("Individual settings");
        var before = (s.renderScale, s.dynamicResolution, s.upscaler, s.rayTracing, s.reflections, s.shadows, s.volumetricFog,
            s.ambientOcclusion, s.textures, s.antialiasing, s.filmEffects);
        s.renderScale = Mathf.Round(Slider("Render scale", s.renderScale, 0.5f, 1f, Mathf.RoundToInt(s.renderScale * 100) + "%") * 20f) / 20f;
        s.dynamicResolution = Toggle("Hold frame rate", s.dynamicResolution, "Adjust resolution when the graphics card falls behind.");
        s.upscaler = Choice("Upscaling", s.upscaler, Smoothness.UpscalerNames, s.upscaler == 1 && !Settings.DlssAvailable ? "DLSS unavailable. Unity STP takes over." : "Keep the image sharp below full resolution.");
        if (SystemInfo.supportsRayTracing) s.rayTracing = Toggle("Ray tracing", s.rayTracing, "Adds detail to reflections and shadows.");
        else if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Direct3D11)
            GUILayout.Label("DirectX 11 active. For ray tracing on supported cards, launch Pyramid 3D (DirectX 12).", small);
        else GUILayout.Label("Ray tracing is unavailable on this graphics device.", small);
        s.reflections = Toggle("Reflections", s.reflections);
        s.shadows = Choice("Shadows", s.shadows, new[] { "Off", "Low", "Medium", "High" }, "Some changes take effect on the next level.");
        s.volumetricFog = Toggle("Fog and light shafts", s.volumetricFog, "Floor mist settles over eight seconds of play after you switch fog off.");
        s.ambientOcclusion = Toggle("Ambient occlusion", s.ambientOcclusion, "Deepen shadows where surfaces meet.");
        s.textures = Choice("Texture quality", s.textures, new[] { "Full", "Half", "Quarter" });
        s.antialiasing = Choice("Anti-aliasing", s.antialiasing, new[] { "Off", "FXAA (fast)", "SMAA", "TAA (best)" });
        s.filmEffects = Toggle("Bloom, film grain and vignette", s.filmEffects);
        if (before != (s.renderScale, s.dynamicResolution, s.upscaler, s.rayTracing, s.reflections, s.shadows, s.volumetricFog,
            s.ambientOcclusion, s.textures, s.antialiasing, s.filmEffects))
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
            resolutionNames = new string[resolutions.Count];
            for (int i = 0; i < resolutions.Count; i++)
                resolutionNames[i] = i == 0 ? "Automatic" : resolutions[i].x + " × " + resolutions[i].y;
        }
        int index = Mathf.Max(0, resolutions.IndexOf(new Vector2Int(desiredWidth, desiredHeight)));
        index = Choice("Resolution", index, resolutionNames, "Preview your display before keeping it.");
        desiredWidth = resolutions[index].x;
        desiredHeight = resolutions[index].y;
        desiredMode = Choice("Screen mode", desiredMode, new[] { "Borderless full screen", "Exclusive full screen", "Windowed" });
        GUILayout.BeginHorizontal();
        GUILayout.Space(360 * scale);
        if (ActionButton("Preview display", 400, RowHeight * 0.9f))
        {
            previewWidth = Screen.width;
            previewHeight = Screen.height;
            previewMode = Screen.fullScreenMode;
            Settings.ApplyDisplay(desiredWidth, desiredHeight, desiredMode);
            keepUntil = Time.unscaledTime + 15;
            UiStyle.ChangedScreen();
        }
        GUILayout.EndHorizontal();

        Heading("Frame rate");
        string[] syncHelp = { "Fastest. The picture may tear.", "Match each monitor refresh.", "Allow tearing if frames repeatedly run late.",
                              "One frame every two refreshes.", "For displays with variable refresh." };
        int sync = Choice("Vertical sync", Mathf.Clamp(s.syncMode, 0, 4), Smoothness.SyncNames, syncHelp[Mathf.Clamp(s.syncMode, 0, 4)]);
        int[] caps = { 0, 30, 60, 90, 120, 144, 165, 240 };
        int cap = Choice("Frame rate limit", Mathf.Max(0, System.Array.IndexOf(caps, s.frameCap)), new[] { "None", "30", "60", "90", "120", "144", "165", "240" },
            sync == 1 || sync == 3 ? "Vertical sync overrides the frame limit." : "Limit frame rate to reduce power use.");
        bool latency = Toggle("Low latency", s.lowLatency, "Reduce input delay by queuing fewer frames.");
        s.showFps = Choice("Performance overlay", s.showFps, Smoothness.OverlayNames, "Frame rate at the top of the screen");
        if (sync != s.syncMode || caps[cap] != s.frameCap || latency != s.lowLatency) { s.syncMode = sync; s.frameCap = caps[cap]; s.lowLatency = latency; Settings.Apply(); }
    }

    static readonly string[] Soundtracks = { "Chamber orchestra", "Classic" };
    AudioSource sample;
    float previewUntil;
    int preview;
    float PreviewLevel => preview switch
    {
        1 => Settings.Current.ambience * .41f,
        2 => Settings.Current.voice,
        _ => Sound.Effects * .54f
    };
    internal static bool PreviewingVoice { get; private set; }

    void StopPreview()
    {
        if (sample && sample.isPlaying) sample.Stop();
        PreviewingVoice = false;
    }

    internal void Preview(int kind)
    {
        if (Sound.Muted || !Open || page != 2) return;
        if (!sample)
        {
            sample = gameObject.AddComponent<AudioSource>();
            sample.playOnAwake = false;
            sample.spatialBlend = 0;
            sample.priority = 12;
        }
        StopPreview();
        preview = kind;
        sample.clip = kind == 2 ? Resources.Load<AudioClip>("Voices/gate_ask") :
            Sound.Clip(kind == 1 ? "reservoir" : "find");
        if (!sample.clip) return;
        sample.volume = PreviewLevel;
        previewUntil = Time.unscaledTime + Mathf.Min(5f, sample.clip.length);
        sample.Play();
        PreviewingVoice = kind == 2 && sample.volume > 0;
    }

    void AudioPage()
    {
        SettingsData s = Settings.Current;
        s.classicMusic = Choice("Soundtrack", s.classicMusic ? 1 : 0, Soundtracks,
            s.classicMusic ? "The original music for each level." : "The orchestra follows the action.") == 1;
        s.master = Level("Master volume", s.master);
        s.music = Level("Music", s.music);
        s.effects = Level("Sound effects", s.effects);
        s.ambience = Level("Wind, water and echoes", s.ambience);
        s.voice = Level("Character voices", s.voice);
        s.subtitles = Toggle("Subtitles for voices", s.subtitles, "Show dialogue even with voices muted.");
        Heading("Listen to a sample");
        GUILayout.BeginHorizontal();
        if (ActionButton("Relic found", 280, RowHeight)) Preview(0);
        if (ActionButton("Grotto water", 280, RowHeight)) Preview(1);
        if (ActionButton("Gatekeeper", 280, RowHeight)) Preview(2);
        if (ActionButton("Stop sample", 253, RowHeight)) StopPreview();
        GUILayout.EndHorizontal();
        AudioListener.volume = Sound.Muted ? 0f : s.master;
        Music.SetVolume(s.music);

        float Level(string name, float value) => Slider(name, value, 0f, 1f, Mathf.RoundToInt(value * 100) + "%");
    }

    void ControlsPage()
    {
        GUILayout.Label("Left click to attack and right click to block. Reusing an assigned key swaps the two actions.", small);
        foreach (string action in Controls.Actions)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(RowHeight));
            GUILayout.Label(action, label, GUILayout.Width(360 * scale), GUILayout.Height(RowHeight));
            string shown = waitingFor == action ? "Press a key…" : Controls.KeyLabel(Controls.KeyFor(action));
            if (ActionButton(shown, 300, RowHeight * 0.85f)) waitingFor = action;
            GUILayout.Space(36 * scale);
            GUILayout.Label(PadInput.Label(action), small, GUILayout.Height(RowHeight));
            GUILayout.EndHorizontal();
        }
        GUILayout.Space(10 * scale);
        GUILayout.BeginHorizontal();
        GUILayout.Space(360 * scale);
        if (ActionButton("Reset keyboard", 300, RowHeight * 0.85f)) { confirmingReset = true; UiStyle.ChangedScreen(); }
        GUILayout.EndHorizontal();
    }

    void GameplayPage()
    {
        SettingsData s = Settings.Current;
        s.hideIbis = Toggle("Ibis companion", s.hideIbis,
            "Even when hidden, she protects you until her sixth scarab kill.",
            offLabel: "Visible", onLabel: "Hidden");
        bool limited = Toggle("Gun ammo", s.limitedAmmo,
            "Switch anytime. Unlimited saves your rounds. New runs follow difficulty.",
            offLabel: "Unlimited", onLabel: "Limited");
        if (s.limitedAmmo != limited)
        {
            s.limitedAmmo = limited;
            var game = GameController.Instance;
            if (game != null && !game.TitleOpen && game.State != null)
            {
                game.State.ammo.Remember(limited);
                game.SaveSoon();
            }
        }
        s.autoHints = Toggle("Room hints", s.autoHints, "Brief clues if you linger. You can still ask for a hint at any time.");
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
        s.finisherCamera = Toggle("Finishing camera", s.finisherCamera, "Cut to a slow-motion view at the end of a fight.");
        s.lives = Toggle("Limited lives", s.lives, "Start with 3 lives. At zero, restart the level solo or return to camp in co-op.");
        s.damageNumbers = Toggle("Damage numbers over enemies", s.damageNumbers);
        s.crosshairSize = Choice("Aiming dot size", s.crosshairSize, new[] { "Small", "Medium", "Large" });
        s.crosshairColour = Choice("Aiming dot colour", s.crosshairColour, Hud.CrosshairColourNames, "Always drawn with a dark outline so it shows on any wall");
        if (Parental.Blocks(Parental.Lock.Carnage)) LockedRow("Carnage when fighting");
        else s.gore = Choice("Combat effects", s.gore, Carnage.Levels, "Control the amount of blood and debris.");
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
        GUILayout.Label("Chat connects the two players directly. Both players must enable a feature to use it.", small);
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
        if (ActionButton(test, 400, RowHeight * 0.85f) && VoiceChat.Test == VoiceChat.TestStage.Off) VoiceChat.StartTest();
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
        GUIStyle field = entry;
        text = GUILayout.PasswordField(text, '*', length, field, GUILayout.Width(300 * scale), GUILayout.Height(RowHeight * 0.85f));
        GUILayout.EndHorizontal();
        return text;
    }

    bool FamilyButton(string text)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Space(360 * scale);
        bool pressed = ActionButton(text, 400, RowHeight * 0.85f);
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
                GUIStyle field = entry;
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
