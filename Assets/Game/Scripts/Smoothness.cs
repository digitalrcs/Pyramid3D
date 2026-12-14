// Smoothness.cs
// Version 2.15: keeps the picture smooth and free of tearing, the way big games do.
//
//   Vertical sync    How frames are handed to the monitor (Settings.Current.syncMode):
//     0 Off            as fast as possible; the picture can tear.
//     1 On             every frame waits for the monitor; no tearing, but a frame that
//                      misses the monitor's refresh waits for the next one (60 can drop to 30).
//     2 Adaptive       (default) like On while the PC keeps up; if it keeps falling behind,
//                      sync is let go for a moment rather than halving the frame rate,
//                      as NVIDIA's "adaptive" mode does.
//     3 Half rate      waits for every second refresh: a steady 30 on a 60 Hz monitor.
//     4 G-Sync/FreeSync  for monitors with variable refresh: sync off, frames limited to just
//                      under the monitor's rate so the monitor follows the game with no tearing.
//
//   Hold frame rate  (Settings.Current.dynamicResolution) The 3D view's resolution is lowered
//                    a little when the graphics card can't finish a frame in time, and raised
//                    again when it has time to spare. The upscaler (DLSS, FSR 2 or Unity's STP)
//                    rebuilds a sharp full-size picture, so the change is hard to see.
//                    Measured with the graphics card's own frame time, so a slow processor
//                    doesn't make the picture blurry for nothing.
//
//   Upscaler         (Settings.Current.upscaler) 0 Automatic (below 100% render scale: DLSS on
//                    NVIDIA RTX, otherwise FSR 2; at 100%: STP), 1 DLSS, 2 FSR 2, 3 STP.
//
//   Clean memory at level start: the level's building leaves garbage behind; it is collected
//   while the level appears rather than in the middle of a fight.
//
//   Performance overlay (Settings.Current.showFps): 0 off, 1 frame rate, 2 frame rate with
//   the processor and graphics card times and the resolution in use.
//
// Testing aids on the command line (for this run; saved only if the settings screen is used):
//   -sync off|on|adaptive|half|vrr    -holdfps on|off    -upscaler auto|dlss|fsr|stp    -showfps

using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public class Smoothness : MonoBehaviour
{
    public static readonly string[] SyncNames = { "Off (may tear)", "On", "Adaptive", "Half rate", "G-Sync / FreeSync" };
    public static readonly string[] UpscalerNames = { "Automatic", "NVIDIA DLSS", "AMD FSR 2", "Unity STP" };
    public static readonly string[] OverlayNames = { "Off", "Frame rate", "Detailed" };

    static Smoothness instance;
    static float percent = 100f;          // The 3D view's share of the screen now (what HDRP asks for).
    static float lowest = 50f, highest = 100f;
    static bool adaptiveSyncOff;          // Adaptive sync has let go for a moment.

    readonly FrameTiming[] timing = new FrameTiming[1];
    float gpuAverage, cpuAverage, frameAverage;   // Smoothed milliseconds.
    float lateSince = -1f, keepingUpSince;
    ScaleControl scaleControl;
    int lateFrames;
    LevelData seenLevel;
    int collectAt = -1;
    float settleUntil;            // A new level is settling until then.

    // Overlay text, rebuilt twice a second so drawing it makes no garbage.
    string overlay = "";
    float overlayAt;
    int overlayFrames;
    GUIStyle overlayStyle;
    readonly GUIContent overlayContent = new GUIContent();
    float overlayHeight = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        var holder = new GameObject("Smoothness");
        DontDestroyOnLoad(holder);
        instance = holder.AddComponent<Smoothness>();
    }

    // ----- Applying the settings (called from Settings.Apply) -----

    public static void Apply()
    {
        SettingsData s = Settings.Current;
        if (s.syncMode < 0)                               // Settings from before version 2.15.
        {
            s.syncMode = 2;                               // Adaptive: no tearing, and no halving when the PC falls behind.
            if (!s.dlss) s.upscaler = 3;                  // DLSS was turned off: Unity's own upscaler instead.
            s.dlss = true;
        }
        CommandLine(s);
        highest = Mathf.Clamp(s.renderScale, 0.5f, 1f) * 100f;
        lowest = Mathf.Min(highest, 50f);
        if (!s.dynamicResolution || percent > highest) percent = highest;
        DynamicResolutionHandler.SetDynamicResScaler(() => percent, DynamicResScalePolicyType.ReturnsPercentage);
        adaptiveSyncOff = false;
        ApplySync();
        // The Windows batch player can run DX12 without a graphics thread. Its queue
        // setter can crash natively there, before the first frame is rendered.
        if (!Application.isBatchMode && SystemInfo.graphicsMultiThreaded)
            QualitySettings.maxQueuedFrames = s.lowLatency ? 1 : 2;
    }

    static void CommandLine(SettingsData s)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            string next = i + 1 < args.Length ? args[i + 1].ToLowerInvariant() : "";
            if (args[i] == "-sync") { int mode = Array.IndexOf(new[] { "off", "on", "adaptive", "half", "vrr" }, next); if (mode >= 0) s.syncMode = mode; }
            if (args[i] == "-holdfps") s.dynamicResolution = next != "off";
            if (args[i] == "-upscaler") { int which = Array.IndexOf(new[] { "auto", "dlss", "fsr", "stp" }, next); if (which >= 0) s.upscaler = which; }
            if (args[i] == "-showfps") s.showFps = 2;
        }
    }

    static void ApplySync()
    {
        SettingsData s = Settings.Current;
        int refresh = RefreshRate;
        switch (s.syncMode)
        {
            case 0: QualitySettings.vSyncCount = 0; break;
            case 1: QualitySettings.vSyncCount = 1; break;
            case 2: QualitySettings.vSyncCount = adaptiveSyncOff ? 0 : 1; break;
            case 3: QualitySettings.vSyncCount = 2; break;
            default: QualitySettings.vSyncCount = 0; break;
        }
        int cap = s.frameCap > 0 ? s.frameCap : -1;
        if (s.syncMode == 2 && cap > 0 && cap < refresh) QualitySettings.vSyncCount = 0;
        if (s.syncMode == 4) cap = cap > 0 ? Mathf.Min(cap, refresh - 3) : refresh - 3;   // Stay inside the monitor's variable range.
        Application.targetFrameRate = cap;        // Ignored by Unity while vertical sync is on.
    }

    // Upscaler choice and resolution rules for a camera (called from Settings.ApplyToCamera).
    public static void ApplyToCamera(HDAdditionalCameraData data)
    {
        SettingsData s = Settings.Current;
        data.allowDynamicResolution = true;
        // Automatic uses DLSS only when the render scale is below 100%: at full size DLSS becomes
        // DLAA, which measured about 30% slower than STP here for little visible gain (FSR 2 likewise).
        bool upscaling = s.renderScale < 0.99f;
        data.allowDeepLearningSuperSampling = s.upscaler == 1 || (s.upscaler == 0 && upscaling);
        data.allowFidelityFX2SuperResolution = s.upscaler == 2 || (s.upscaler == 0 && upscaling);
        // Let the game choose the resolution (render scale and Hold frame rate) instead of DLSS
        // and FSR picking a fixed size of their own (DLSS would otherwise always draw at half size).
        data.deepLearningSuperSamplingUseCustomAttributes = true;
        data.deepLearningSuperSamplingUseOptimalSettings = false;
        data.deepLearningSuperSamplingSharpening = 0.35f;
        data.fidelityFX2SuperResolutionUseCustomQualitySettings = true;
        data.fidelityFX2SuperResolutionUseCustomAttributes = true;
        data.fidelityFX2SuperResolutionUseOptimalSettings = false;
        data.fidelityFX2SuperResolutionEnableSharpening = true;
        data.fidelityFX2SuperResolutionSharpening = 0.35f;
    }

    public static int RefreshRate
    {
        get
        {
            double hz = Screen.currentResolution.refreshRateRatio.value;
            return hz >= 23 ? Mathf.RoundToInt((float)hz) : 60;
        }
    }

    // The frame rate the game tries to hold.
    public static int TargetFrameRate
    {
        get
        {
            SettingsData s = Settings.Current;
            int refresh = RefreshRate;
            int target = s.syncMode == 3 ? refresh / 2 : s.syncMode == 4 ? refresh - 3 : refresh;
            if (s.frameCap > 0 && s.syncMode != 1 && s.syncMode != 3) target = Mathf.Min(target, s.frameCap);
            return Mathf.Max(20, target);
        }
    }

    public static string Describe() => "sync " + SyncNames[Mathf.Clamp(Settings.Current.syncMode, 0, 4)] + ", hold frame rate " + (Settings.Current.dynamicResolution ? "on" : "off")
        + ", upscaler " + UpscalerNames[Mathf.Clamp(Settings.Current.upscaler, 0, 3)] + ", low latency " + (Settings.Current.lowLatency ? "on" : "off");

    // ----- Every frame -----

    void Update()
    {
        FrameTimingManager.CaptureFrameTimings();
        float frameMs = Time.unscaledDeltaTime * 1000f;
        bool timed = FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0;
        float gpu = timed ? (float)timing[0].gpuFrameTime : -1f;
        float cpu = timed ? (float)timing[0].cpuMainThreadFrameTime : -1f;
        frameAverage = Mathf.Lerp(frameAverage <= 0f ? frameMs : frameAverage, frameMs, 0.1f);
        if (gpu > 0f) gpuAverage = Mathf.Lerp(gpuAverage <= 0f ? gpu : gpuAverage, gpu, 0.1f);
        if (cpu > 0f) cpuAverage = Mathf.Lerp(cpuAverage <= 0f ? cpu : cpuAverage, cpu, 0.1f);

        CleanAfterLevelLoad();
        float budget = 1000f / TargetFrameRate;
        if (Settings.Current.dynamicResolution && Time.unscaledTime >= settleUntil && GameController.Instance != null && !GameController.Instance.Paused)
            percent = scaleControl.Step(percent, lowest, highest, frameAverage, cpuAverage,
                timed ? gpuAverage : 0f, budget, Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        if (Settings.Current.syncMode == 2) AdaptSync(frameMs, budget);
        CountOverlay();
    }

    // A new level has just been built: collect its leftovers a few frames later, while
    // the level name is still on screen, so no collection lands in the middle of play.
    void CleanAfterLevelLoad()
    {
        GameController game = GameController.Instance;
        LevelData level = game != null ? game.Level : null;
        // The first seconds of a level are slow while it settles; Hold frame rate ignores them.
        if (level != seenLevel)
        {
            seenLevel = level;
            collectAt = Time.frameCount + 3;
            settleUntil = Time.unscaledTime + 6f;
            scaleControl = default;
            frameAverage = gpuAverage = cpuAverage = 0f;
        }
        if (Time.frameCount == collectAt) GC.Collect();
    }

    // A whole frame includes waiting for refresh. When GPU timing is unavailable,
    // a steady, capped frame is success and should never drive scale to the floor.
    internal struct ScaleControl
    {
        float behind, ahead;

        public float Step(float scale, float min, float max, float frame, float cpu, float gpu, float budget, float dt)
        {
            bool timed = gpu > 0f;
            bool cpuBound = timed && (gpu < frame * 0.80f || (cpu > budget && gpu < cpu * 0.80f));
            bool overloaded = timed ? !cpuBound && gpu > budget * 0.96f : frame > budget * 1.10f;
            bool spare = timed ? gpu < budget * 0.76f : frame <= budget * 1.025f;
            behind = overloaded ? behind + dt : 0f;
            ahead = spare ? ahead + dt : 0f;
            if (behind >= (timed ? 0.25f : 0.75f))
            {
                behind = 0f;
                float fraction = Mathf.Sqrt(budget * 0.89f / (timed ? gpu : frame));
                return Mathf.Max(min, scale * Mathf.Clamp(fraction, 0.94f, 0.98f));
            }
            if (ahead >= (timed ? 0.65f : 2f))
            {
                ahead = 0f;
                return Mathf.Min(max, scale * 1.03f);
            }
            return scale;
        }
    }

    // Adaptive sync: if a quarter of the frames in a second missed the monitor (the PC can't
    // keep up), let go of sync (a little tearing beats the frame rate halving); take it back
    // once frames have been on time for two seconds. A few late frames are not enough: with
    // sync on they cost less than letting go (measured).
    void AdaptSync(float frameMs, float budget)
    {
        float now = Time.unscaledTime;
        if (now < settleUntil) { lateFrames = 0; return; }
        if (!adaptiveSyncOff)
        {
            if (frameMs > budget * 1.5f) { if (lateFrames == 0) lateSince = now; lateFrames++; }
            if (lateFrames > 0 && now - lateSince > 1f) lateFrames = 0;
            if (lateFrames >= Mathf.Max(5, Mathf.RoundToInt(250f / budget))) { adaptiveSyncOff = true; lateFrames = 0; keepingUpSince = now; ApplySync(); }
        }
        else
        {
            // Back to sync once the average frame has been on time for two seconds (Unity's frame
            // limiter is a little uneven, so single frames are not judged), and never while a
            // frame is badly late.
            if (frameAverage > budget * 1.04f || frameMs > budget * 1.5f) keepingUpSince = now;
            if (now - keepingUpSince > 2f) { adaptiveSyncOff = false; ApplySync(); }
        }
    }

    // ----- Performance overlay -----

    void CountOverlay()
    {
        if (Settings.Current.showFps == 0) return;
        overlayFrames++;
        float now = Time.unscaledTime;
        if (now - overlayAt < 0.5f) return;
        float fps = overlayFrames / Mathf.Max(0.001f, now - overlayAt);
        overlayFrames = 0;
        overlayAt = now;
        overlayHeight = -1f;
        overlay = Mathf.RoundToInt(fps) + " fps";
        if (Settings.Current.showFps == 2)
            overlay += "\n" + frameAverage.ToString("0.0") + " ms frame"
                + (gpuAverage > 0f ? "\nCPU " + cpuAverage.ToString("0.0") + "  GPU " + gpuAverage.ToString("0.0") + " ms" : "")
                + "\n3D view " + Mathf.RoundToInt(percent) + "%" + (QualitySettings.vSyncCount > 0 ? "  sync" : "  no sync");
    }

    void OnGUI()
    {
        if (Settings.Current.showFps == 0 || Event.current.type != EventType.Repaint || overlay.Length == 0) return;
        int size = Mathf.RoundToInt(15 * Mathf.Max(0.75f, Screen.height / 1080f));
        if (overlayStyle == null || overlayStyle.fontSize != size)
        {
            overlayStyle = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = TextAnchor.UpperLeft };
            overlayStyle.normal.textColor = new Color(0.6f, 1f, 0.6f);
            overlayHeight = -1f;
        }
        GUI.depth = -100;
        Rect area = new Rect(Screen.width * 0.5f - 90 * size / 15f, 4, 180 * size / 15f, 90 * size / 15f);
        Color old = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.55f);
        if (overlayHeight < 0f) { overlayContent.text = overlay; overlayHeight = overlayStyle.CalcHeight(overlayContent, area.width); }
        GUI.DrawTexture(new Rect(area.x - 6, area.y, area.width, overlayHeight + 4), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(area, overlay, overlayStyle);
    }
}
