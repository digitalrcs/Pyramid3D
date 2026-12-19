// Settings.cs
// The player's settings for this PC: graphics, display, audio, controls and
// gameplay. Saved as settings.json next to the saved game:
//   %USERPROFILE%\AppData\LocalLow\DigitalRCS\Pyramid 3D\settings.json
//
// On the first run a graphics preset is picked from the graphics card:
//   Ultra  - ray tracing card with 10 GB or more (ray-traced reflections and shadows of light)
//   High   - ray tracing card, or 7 GB or more
//   Medium - 3.5 GB or more
//   Low    - anything smaller, or Intel graphics built into the processor
//            (lower render scale, no volumetric fog, few shadows)
// Changing any single graphics option turns the preset into "Custom".
//
// Testing aid: "-preset low" (or medium, high, ultra) on the command line.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

[Serializable]
public class SettingsData
{
    // Graphics.
    public int preset = -1;              // 0 Low, 1 Medium, 2 High, 3 Ultra, 4 Custom (-1: not chosen yet).
    public float renderScale = 1f;       // 0.5 to 1: share of the screen resolution the 3D view is drawn at.
    public bool dlss = true;             // Upscale with NVIDIA DLSS when the card supports it.
    public bool rayTracing = true;
    public bool reflections = true;      // Screen-space reflections (when ray tracing is off).
    public int shadows = 3;              // 0 off, 1 low, 2 medium, 3 high.
    public bool volumetricFog = true;
    public bool ambientOcclusion = true;
    public int textures = 0;             // 0 full, 1 half, 2 quarter resolution.
    public int antialiasing = 3;         // 0 off, 1 FXAA, 2 SMAA, 3 TAA.
    public bool filmEffects = true;      // Bloom, film grain and vignette.

    // Display.
    public int width, height;            // 0: the monitor's own resolution.
    public int windowMode = 0;           // 0 borderless full screen, 1 exclusive full screen, 2 window.
    public bool vsync = true;            // Before version 2.15; now syncMode.
    public int frameCap = 0;             // 0 unlimited, otherwise frames per second.
    // Version 2.15: smoothness (see Smoothness.cs).
    public int syncMode = -1;            // 0 off, 1 on, 2 adaptive, 3 half rate, 4 G-Sync/FreeSync (-1: from an older file).
    public bool dynamicResolution = true;   // "Hold frame rate": lower the 3D view's resolution when the graphics card falls behind.
    public int upscaler = 0;             // 0 automatic, 1 DLSS, 2 FSR 2, 3 STP.
    public bool lowLatency = false;      // Queue one frame instead of two: quicker response, a little less speed.
    public int showFps = 0;              // Performance overlay: 0 off, 1 frame rate, 2 detailed.

    // Audio.
    public float master = 1f, music = 0.6f, effects = 1f, voice = 1f, ambience = .8f;
    public bool classicMusic;
    public bool subtitles = true;

    // Gameplay and controls.
    public float mouseSensitivity = 0.1f;
    public bool invertY;
    public float stickSensitivity = 140f;   // Controller look: degrees a second at full stick.
    public bool invertStickY;
    public bool vibration = true;           // Controller vibration on hits, shots and blasts.
    public int aimAssist = 1;               // Controller only: 0 off, 1 light, 2 strong.
    public float fieldOfView = 70f;
    public bool cameraShake = true;
    public bool hideIbis;                // Visibility only. She still protects both explorers.
    public bool autoHints = true;
    public bool limitedAmmo;              // Mirrors the active expedition. New runs use the chosen difficulty.
    // Version 2.17: off (default): you never die, you black out and wake at the last checkpoint.
    // On: three lives; each black-out costs one, more are earned, and losing the last restarts the level.
    public bool lives;
    // Version 2.17: a short slow-motion camera cut on big kills (bosses, elites, the last enemy in a room).
    public bool finisherCamera = true;
    public bool damageNumbers = true;
    public int crosshairSize = 1;       // Aiming dot: 0 small, 1 medium, 2 large.
    public int crosshairColour = 0;     // 0 white, 1 gold, 2 green, 3 cyan, 4 magenta (always with a dark outline).
    public int gore = 1;
    public int coopPort = Coop.DefaultPort;   // Co-op: the TCP port the host listens on (voice uses the same number by UDP).

    // Co-op chat (version 2.14, see Chat.cs and VoiceChat.cs).
    public bool textChat = true;            // Send and see text messages.
    public bool chatFilter = true;          // Rude words in the partner's messages show as ***.
    public bool hidePartnerText;            // Do not show the partner's messages.
    public bool voiceChat = false;          // Off until the player turns it on.
    public int voiceMode = 0;               // 0 push to talk, 1 open mic.
    public string micDevice = "";           // "": Windows's default microphone.
    public float micVolume = 1f;            // 0.25 to 3.
    public bool autoMicLevel = true;
    public bool noiseSuppression = true;
    public float openMicLevel = -42f;       // Open mic: speech louder than this (dB) is sent.
    public float partnerVolume = 1f;        // 0 to 2.
    public bool mutePartner;
    public List<string> actions = new List<string>();   // Key bindings, as pairs: action and key.
    public List<string> keys = new List<string>();
}

public static class Settings
{
    public static SettingsData Current = new SettingsData();
    public static readonly string[] Presets = { "Low", "Medium", "High", "Ultra", "Custom" };
    static string FilePath => Path.Combine(Profiles.Folder, "settings.json"); // Each explorer has their own (see Profiles.cs).

    // ----- Loading and saving -----
    public static string Notice { get; private set; } = "";
    public static bool SaveFailed { get; private set; }
    static bool archiveOnSave;

    public static void Load()
    {
        Current = new SettingsData();
        SaveFailed = archiveOnSave = false;
        Notice = "";
        try
        {
            if (File.Exists(FilePath)) Current = ReadOptions(FilePath);
            else if (File.Exists(FilePath + ".bak")) Current = ReadOptions(FilePath + ".bak");
        }
        catch (Exception problem)
        {
            archiveOnSave = true;
            Debug.LogWarning("Could not read settings: " + problem.Message);
            try { Current = ReadOptions(FilePath + ".bak"); Notice = "Using your previous settings."; }
            catch (Exception) { Notice = "Couldn’t read settings. Using defaults for this explorer."; }
        }
        Current.actions ??= new List<string>();
        Current.keys ??= new List<string>();
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-preset") { int chosen = Array.IndexOf(new[] { "low", "medium", "high", "ultra" }, args[i + 1].ToLowerInvariant()); if (chosen >= 0) SetPreset(chosen); }
        if (Current.preset < 0)
        {
            SetPreset(DetectPreset());
            Controls.Load(Current);
            if (!archiveOnSave) Save();
        }
        else Controls.Load(Current);
        Debug.Log("[Settings] Preset " + Presets[Current.preset] + ", " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsMemorySize + " MB), ray tracing " + (SystemInfo.supportsRayTracing ? "available" : "not available"));
    }

    static SettingsData ReadOptions(string file)
    {
        // Overwrite a default instance so an older options file retains the
        // intended values of new controls (especially the ambience slider).
        var s = new SettingsData();
        JsonUtility.FromJsonOverwrite(File.ReadAllText(file), s);
        float Limit(float v, float min, float max, float other) => float.IsFinite(v) ? Mathf.Clamp(v, min, max) : other;
        s.preset = s.preset < 0 || s.preset > 4 ? -1 : s.preset;
        s.renderScale = Limit(s.renderScale, 0.5f, 1f, 1f);
        s.master = Limit(s.master, 0f, 1f, 1f);
        s.music = Limit(s.music, 0f, 1f, 0.6f);
        s.voice = Limit(s.voice, 0f, 1f, 1f);
        s.effects = Limit(s.effects, 0f, 1f, 1f);
        s.ambience = Limit(s.ambience, 0f, 1f, .8f);
        s.mouseSensitivity = Limit(s.mouseSensitivity, 0.02f, 0.4f, 0.1f);
        s.stickSensitivity = Limit(s.stickSensitivity, 60f, 300f, 140f);
        s.fieldOfView = Limit(s.fieldOfView, 55f, 100f, 70f);
        s.micVolume = Limit(s.micVolume, 0.25f, 3f, 1f);
        s.openMicLevel = Limit(s.openMicLevel, -65f, -20f, -42f);
        s.partnerVolume = Limit(s.partnerVolume, 0f, 2f, 1f);
        s.shadows = Mathf.Clamp(s.shadows, 0, 3);
        s.textures = Mathf.Clamp(s.textures, 0, 2);
        s.antialiasing = Mathf.Clamp(s.antialiasing, 0, 3);
        s.upscaler = Mathf.Clamp(s.upscaler, 0, 3);
        s.syncMode = Mathf.Clamp(s.syncMode, -1, 4);
        s.windowMode = Mathf.Clamp(s.windowMode, 0, 2);
        s.showFps = Mathf.Clamp(s.showFps, 0, 2);
        s.voiceMode = Mathf.Clamp(s.voiceMode, 0, 1);
        s.gore = Mathf.Clamp(s.gore, 0, 2);
        s.aimAssist = Mathf.Clamp(s.aimAssist, 0, 2);
        s.crosshairSize = Mathf.Clamp(s.crosshairSize, 0, 2);
        s.crosshairColour = Mathf.Clamp(s.crosshairColour, 0, Hud.CrosshairColourNames.Length - 1);
        if (s.frameCap < 20 || s.frameCap > 1000) s.frameCap = 0;
        if (s.coopPort < 1024 || s.coopPort > 65535) s.coopPort = Coop.DefaultPort;
        if (s.width < 640 || s.height < 480 || s.width > 16384 || s.height > 16384) s.width = s.height = 0;
        return s;
    }

    public static void Save()
    {
        if (Profiles.ReadOnly) { Notice = Profiles.Notice; SaveFailed = true; return; }
        Controls.Store(Current);
        try
        {
            if (archiveOnSave) GameFiles.Archive(FilePath, "damaged");
            GameFiles.Write(FilePath, JsonUtility.ToJson(Current, true), !archiveOnSave);
            SaveFailed = archiveOnSave = false;
            Notice = "";
        }
        catch (Exception problem)
        {
            Notice = "Settings couldn’t be saved. Check folder access and disk space.";
            SaveFailed = true;
            Debug.LogWarning("Could not save settings: " + problem.Message);
        }
    }

    // Picks a preset to suit the graphics card.
    public static int DetectPreset()
    {
        int memory = SystemInfo.graphicsMemorySize;
        if (GraphicsFallback.IsBuiltInGraphics()) return 0;      // Laptop graphics built into the processor.
        if (SystemInfo.supportsRayTracing && memory >= 10000) return 3;
        if (SystemInfo.supportsRayTracing || memory >= 7000) return 2;
        if (memory >= 3500) return 1;
        return 0;
    }

    public static void SetPreset(int preset)
    {
        SettingsData s = Current;
        s.preset = preset;
        if (preset > 3) return;
        s.renderScale = new[] { 0.67f, 0.85f, 1f, 1f }[preset];
        s.rayTracing = preset == 3 && SystemInfo.supportsRayTracing;
        s.reflections = preset >= 1;
        s.shadows = new[] { 1, 2, 3, 3 }[preset];
        s.volumetricFog = preset >= 1;
        s.ambientOcclusion = preset >= 1;
        s.textures = preset == 0 ? 1 : 0;
        s.antialiasing = new[] { 1, 2, 3, 3 }[preset];
        s.filmEffects = preset >= 1;
    }

    // ----- Applying -----

    public static bool DlssAvailable => HDDynamicResolutionPlatformCapabilities.DLSSDetected;

    // Applies everything that can change while playing.
    public static void Apply()
    {
        SettingsData s = Current;
        Smoothness.Apply();          // Vertical sync, frame limit, resolution and upscaler (version 2.15).
        QualitySettings.globalTextureMipmapLimit = Mathf.Clamp(s.textures, 0, 2);
        AudioListener.volume = Sound.Muted ? 0f : s.master;
        Music.SetVolume(s.music);
        foreach (Camera camera in Camera.allCameras) ApplyToCamera(camera);
        ApplyToVolume();
    }

    public static void ApplyDisplay(int requestedWidth, int requestedHeight, int windowMode)
    {
        FullScreenMode mode = windowMode == 1 ? FullScreenMode.ExclusiveFullScreen : windowMode == 2 ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
        int width = requestedWidth > 0 ? requestedWidth : Display.main.systemWidth;
        int height = requestedHeight > 0 ? requestedHeight : Display.main.systemHeight;
        if (windowMode == 2 && requestedWidth <= 0) { width = Mathf.RoundToInt(width * 0.8f); height = Mathf.RoundToInt(height * 0.8f); }
        Screen.SetResolution(width, height, mode);
    }

    // Per-camera options: which HDRP features are drawn, anti-aliasing and DLSS.
    public static void ApplyToCamera(Camera camera)
    {
        if (camera == null) return;
        SettingsData s = Current;
        HDAdditionalCameraData data = camera.GetComponent<HDAdditionalCameraData>();
        if (data == null) data = camera.gameObject.AddComponent<HDAdditionalCameraData>();
        data.antialiasing = s.antialiasing == 3 ? HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing
                          : s.antialiasing == 2 ? HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing
                          : s.antialiasing == 1 ? HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing
                          : HDAdditionalCameraData.AntialiasingMode.None;
        Smoothness.ApplyToCamera(data);
        data.customRenderingSettings = true;
        void Feature(FrameSettingsField field, bool on)
        {
            data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = true;
            data.renderingPathCustomFrameSettings.SetEnabled(field, on);
        }
        Feature(FrameSettingsField.RayTracing, s.rayTracing && SystemInfo.supportsRayTracing);
        Feature(FrameSettingsField.SSR, s.reflections || (s.rayTracing && SystemInfo.supportsRayTracing));
        Feature(FrameSettingsField.SSAO, s.ambientOcclusion);
        Feature(FrameSettingsField.Volumetrics, s.volumetricFog);
        Feature(FrameSettingsField.ShadowMaps, s.shadows > 0);
        Feature(FrameSettingsField.ContactShadows, s.shadows >= 3);
        Feature(FrameSettingsField.Decals, true);                // Blood and ichor stains (Blood.cs).
        if (camera.GetComponentInParent<PlayerController>() != null) camera.fieldOfView = s.fieldOfView;
    }

    // Options kept in the scene's look profile: ray-traced or screen-space
    // reflections, shadow distance, and the film effects.
    static void ApplyToVolume()
    {
        SettingsData s = Current;
        foreach (Volume volume in UnityEngine.Object.FindObjectsByType<Volume>())
        {
            if (!volume.isGlobal) continue;
            VolumeProfile profile = volume.profile;     // A copy for this run; the asset is not changed.
            if (profile.TryGet(out ScreenSpaceReflection reflection))
                reflection.tracing.Override(s.rayTracing && SystemInfo.supportsRayTracing ? RayCastingMode.RayTracing : RayCastingMode.RayMarching);
            // Version 2.17: mirrors show the explorer, but not the arms and weapons carried at the
            // camera (PlayerController.CarriedLayer), which would float in front of him.
            if (reflection != null) reflection.layerMask.Override(~(1 << PlayerController.CarriedLayer));
            if (profile.TryGet(out ScreenSpaceAmbientOcclusion occlusion))
            {
                occlusion.rayTracing.Override(s.rayTracing && SystemInfo.supportsRayTracing);
                occlusion.layerMask.Override(~(1 << PlayerController.MirrorOnlyLayer));   // The unseen first-person body casts no shade.
            }
            if (!profile.TryGet(out HDShadowSettings shadows)) shadows = profile.Add<HDShadowSettings>(true);
            shadows.maxShadowDistance.Override(new[] { 0f, 25f, 45f, 90f }[Mathf.Clamp(s.shadows, 0, 3)]);
            if (profile.TryGet(out Fog fog)) fog.enableVolumetricFog.Override(s.volumetricFog);
            if (profile.TryGet(out Bloom bloom)) bloom.active = s.filmEffects;
            if (profile.TryGet(out FilmGrain grain)) grain.active = s.filmEffects;
            if (profile.TryGet(out Vignette vignette)) vignette.active = s.filmEffects;
        }
    }

    // Whether a light may cast shadows at the current shadow setting
    // (torches and glows only on Medium and above; the lamp and daylight on Low too).
    public static bool AllowShadows(bool important) => Current.shadows >= (important ? 1 : 2);
}

// Keyboard bindings for the actions that can be changed in the settings.
public static class Controls
{
    public static readonly string[] Actions = { "Forward", "Back", "Left", "Right", "Run", "Use", "Jump / swim up", "Dash", "Crouch", "Swim down", "Potion", "Lamp", "View", "Map", "Journal", "Hint", "Inventory", "Next weapon", "Previous weapon", "Weapon wheel (hold)", "Push to talk", "Text chat" };
    static readonly Key[] Defaults = { Key.W, Key.S, Key.A, Key.D, Key.LeftShift, Key.E, Key.Space, Key.LeftAlt, Key.LeftCtrl, Key.C, Key.R, Key.L, Key.V, Key.M, Key.J, Key.H, Key.I, Key.Q, Key.Z, Key.G, Key.B, Key.Enter };
    static readonly Dictionary<string, Key> bound = new Dictionary<string, Key>();

    public static Key KeyFor(string action) => bound.TryGetValue(action, out Key key) ? key : Defaults[Mathf.Max(0, Array.IndexOf(Actions, action))];

    public static string Rebind(string action, Key key)
    {
        if (key == Key.None || key == Key.Escape || key == Key.Backquote || key == Key.Tab || key == Key.F2 || key == Key.F10 || key == Key.F12)
            return "That key is reserved. Choose a different key.";
        Key previous = KeyFor(action);
        if (key == previous) return "";
        string other = Array.Find(Actions, item => KeyFor(item) == key);
        if (other != null) bound[other] = previous;
        bound[action] = key;
        return other == null ? action + " now uses " + KeyLabel(key) + "." : "Swapped keys for " + action + " and " + other + ".";
    }

    public static void ResetAll() => bound.Clear();

    public static bool Held(string action)
    {
        Keyboard keys = Keyboard.current;
        return GameController.Instance?.CommandLineOpen != true && keys != null && keys[KeyFor(action)].isPressed;
    }

    public static bool Pressed(string action)
    {
        Keyboard keys = Keyboard.current;
        return GameController.Instance?.CommandLineOpen != true && keys != null && keys[KeyFor(action)].wasPressedThisFrame;
    }

    // What to press for an action, for prompts: the key, or the pad button while a
    // controller is in use (PadInput.Active).
    static readonly Dictionary<Key, string> labels = new Dictionary<Key, string>();
    public static string KeyLabel(Key key)
    {
        if (!labels.TryGetValue(key, out string text))
        {
            text = key.ToString();
            if (text.Length > 1) text = System.Text.RegularExpressions.Regex.Replace(text, @"(?<=[a-z])(?=[A-Z])", " ");
            labels[key] = text;
        }
        return text;
    }
    public static string Name(string action) => PadInput.Active ? PadInput.Label(action) : KeyLabel(KeyFor(action));

    public static void Load(SettingsData data)
    {
        bound.Clear();
        // Replay swaps so a custom Alt or Ctrl binding from an older save
        // moves the new action to a free key instead of firing both at once.
        for (int i = 0; i < data.actions.Count && i < data.keys.Count; i++)
        {
            string action = data.actions[i];
            if (!Enum.TryParse(data.keys[i], out Key key) || key == Key.None || !Enum.IsDefined(typeof(Key), key)) continue;
            if (action == "Dodge / swim up") action = key == Key.Space ? "Jump / swim up" : "Dash";
            if (Array.IndexOf(Actions, action) >= 0) Rebind(action, key);
        }
    }

    public static void Store(SettingsData data)
    {
        data.actions = new List<string>(bound.Keys);
        data.keys = new List<string>();
        foreach (string action in data.actions) data.keys.Add(bound[action].ToString());
    }
}
