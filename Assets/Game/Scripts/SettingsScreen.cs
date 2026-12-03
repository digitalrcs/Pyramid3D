// SettingsScreen.cs
// The settings screen, opened from the title screen or the pause menu.
// Five pages: Graphics, Display, Audio, Controls and Gameplay. Changes take
// effect straight away (screen resolution and window mode when "Apply" is
// pressed) and are saved when the screen is closed.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public class SettingsScreen : MonoBehaviour
{
    public static bool Open;
    static readonly string[] Pages = { "Graphics", "Display", "Audio", "Controls", "Gameplay" };
    int page;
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
            default: GameplayPage(); break;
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
        s.dlss = Toggle("NVIDIA DLSS upscaling", s.dlss, Settings.DlssAvailable ? "Supported on this PC" : "Not supported on this PC (ignored)");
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
        bool vsync = Toggle("Vertical sync", s.vsync, "Stops tearing; limits frames to the monitor");
        int[] caps = { 0, 30, 60, 90, 120, 144, 165, 240 };
        int cap = Choice("Frame rate limit", Mathf.Max(0, System.Array.IndexOf(caps, s.frameCap)), new[] { "None", "30", "60", "90", "120", "144", "165", "240" });
        if (vsync != s.vsync || caps[cap] != s.frameCap) { s.vsync = vsync; s.frameCap = caps[cap]; Settings.Apply(); }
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
        s.damageNumbers = Toggle("Damage numbers over enemies", s.damageNumbers);
        s.crosshairSize = Choice("Aiming dot size", s.crosshairSize, new[] { "Small", "Medium", "Large" });
        s.crosshairColour = Choice("Aiming dot colour", s.crosshairColour, Hud.CrosshairColourNames, "Always drawn with a dark outline so it shows on any wall");
        s.gore = Choice("Carnage when fighting", s.gore, Carnage.Levels, "Bits, splashes and marks; High breaks the dead apart");
    }
}
