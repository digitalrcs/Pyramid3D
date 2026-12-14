// PerfBench.cs
// Version 2.15: a repeatable frame-time test, for comparing builds and settings.
//
//   Pyramid3D.exe -level 1 -perfbench C:\temp\bench.txt [-perfstart 10] [-perflength 30] [-perfspin 36]
//
// After -perfstart seconds (time for the level to load and settle) it records every
// frame for -perflength seconds while the explorer turns slowly on the spot
// (-perfspin degrees a second, 0 to stand still), then writes a summary to the file,
// every frame's times to the same name with ".csv", and quits. Combine with -run
// (for example "wait 14; tp hub; wait 8; tp gallery") to move between chambers.
//
// The summary gives the average and slowest frames, the "1% low" frame rate, how many
// frames were stutters (more than twice as long as a normal frame), garbage
// collections, memory allocated per frame by scripts, and the processor (CPU) and
// graphics card (GPU) time per frame when Windows reports them.

using System;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

public class PerfBench : MonoBehaviour
{
    string file;
    float start = 10f, length = 30f, spin = 36f;
    double began = -1, ready = -1, lastFrame;
    int initialLevel, seed;
    int count;
    float[] frame, cpu, gpu, render, scale;
    long lastHeap = -1;
    long[] allocated;
    string[] shot;
    int collectionsAtStart;
    ProfilerRecorder gcRecorder;
    readonly FrameTiming[] timing = new FrameTiming[1];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartIfAsked()
    {
        string[] args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "-perfbench");
        if (at < 0 || RunOptions.Playtest) return;
        if (at + 1 >= args.Length || args[at + 1].StartsWith("-") || string.IsNullOrWhiteSpace(args[at + 1]))
        {
            Debug.LogError("[PerfBench] Supply the output file after -perfbench.");
            Application.Quit(2);
            return;
        }
        var holder = new GameObject("PerfBench");
        DontDestroyOnLoad(holder);
        PerfBench bench = holder.AddComponent<PerfBench>();
        bench.file = args[at + 1];
        bench.start = Mathf.Clamp(Number(args, "-perfstart", bench.start), 0f, 600f);
        bench.length = Mathf.Clamp(Number(args, "-perflength", bench.length), 1f, 600f);
        bench.spin = Mathf.Clamp(Number(args, "-perfspin", bench.spin), -720f, 720f);
    }

    static float Number(string[] args, string name, float fallback)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length && float.TryParse(args[at + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && float.IsFinite(value) ? value : fallback;
    }

    void Start()
    {
        Application.runInBackground = true;      // Keep measuring if another window takes the focus.
        int most = Mathf.CeilToInt(length * 1000f);   // Room for 1000 frames a second.
        frame = new float[most]; cpu = new float[most]; gpu = new float[most]; render = new float[most]; scale = new float[most];
        allocated = new long[most];
        if (RunOptions.IntroOnly)
        {
            shot = new string[most];
            spin = 0f;
        }
        gcRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
    }

    void OnDestroy() { gcRecorder.Dispose(); }

    void LateUpdate()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        GameController game = GameController.Instance;
        bool film = shot != null;
        if (game == null || game.Player == null || game.Level == null || (!film && game.Paused) || game.State.won ||
            (film && began < 0 && (IntroFilm.CurrentShot == null || IntroFilm.CurrentShot == "preparing")))
        {
            if (began >= 0 || now > start + 120)
            {
                Debug.LogError("[PerfBench] Gameplay was interrupted or failed to start. No benchmark recorded.");
                enabled = false;
                Application.Quit(2);
            }
            return;
        }
        if (ready < 0) ready = now;
        if (now - ready < start) return;
        if (began < 0)
        {
            initialLevel = game.State.level;
            seed = game.State.layoutSeed;
            began = lastFrame = now;
            collectionsAtStart = GC.CollectionCount(0);
            return;
        }
        if (count >= frame.Length)
        {
            Debug.LogError("[PerfBench] More than 1,000 fps. Set a frame limit and retry.");
            enabled = false;
            Application.Quit(2);
            return;
        }
        if (spin != 0f) game.Player.transform.Rotate(0f, spin * (float)(now - lastFrame), 0f, Space.World);
        {
            frame[count] = (float)((now - lastFrame) * 1000.0);
            if (film) shot[count] = IntroFilm.CurrentShot ?? "gameplay";
            lastFrame = now;
            // Script memory made this frame: the profiler's count in development builds; otherwise
            // the growth of the script heap (a frame with a collection in it is not counted).
            long heap = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            allocated[count] = gcRecorder.Valid && gcRecorder.LastValue > 0 ? gcRecorder.LastValue : lastHeap >= 0 && heap >= lastHeap ? heap - lastHeap : -1;
            lastHeap = heap;
            bool timed = FrameTimingManager.GetLatestTimings(1, timing) > 0;
            cpu[count] = timed ? (float)timing[0].cpuMainThreadFrameTime : -1f;
            gpu[count] = timed ? (float)timing[0].gpuFrameTime : -1f;
            render[count] = timed ? (float)timing[0].cpuRenderThreadFrameTime : -1f;
            scale[count] = DynamicResolutionHandler.instance.GetCurrentScale();
            count++;
        }
        if (now - began >= length)
        {
            enabled = false;
            Application.Quit(Write(now - began) ? 0 : 1);
        }
    }

    bool Write(double duration)
    {
        int collections = GC.CollectionCount(0) - collectionsAtStart;
        float[] sorted = new float[count];
        Array.Copy(frame, sorted, count);
        Array.Sort(sorted);
        float Percentile(float p) => count == 0 ? 0f : sorted[Mathf.Clamp(Mathf.CeilToInt(p * count) - 1, 0, count - 1)];
        double total = 0, cpuTotal = 0, gpuTotal = 0, renderTotal = 0, allocTotal = 0; int cpuN = 0, gpuN = 0, renderN = 0, allocN = 0, allocFrames = 0, stutters = 0;
        float median = Percentile(0.5f);
        for (int i = 0; i < count; i++)
        {
            total += frame[i];
            if (frame[i] > median * 2f) stutters++;
            if (cpu[i] > 0) { cpuTotal += cpu[i]; cpuN++; }
            if (gpu[i] > 0) { gpuTotal += gpu[i]; gpuN++; }
            if (render[i] > 0) { renderTotal += render[i]; renderN++; }
            if (allocated[i] >= 0) { allocTotal += allocated[i]; allocN++; if (allocated[i] > 0) allocFrames++; }
        }
        // "1% low": the average frame rate of the slowest 1% of frames.
        int worst = Mathf.Max(1, (count + 99) / 100);
        double worstTotal = 0;
        for (int i = count - worst; i < count; i++) worstTotal += sorted[i];
        // Frame-to-frame jitter: the average change between one frame's time and the next.
        double jitter = 0;
        for (int i = 1; i < count; i++) jitter += Math.Abs(frame[i] - frame[i - 1]);

        SettingsData s = Settings.Current;
        var text = new StringBuilder();
        string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        text.AppendLine("Pyramid 3D frame test, version " + Application.version + ", " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        text.AppendLine("PC: " + SystemInfo.graphicsDeviceName + " on " + SystemInfo.graphicsDeviceType + ", " + SystemInfo.processorType);
        text.AppendLine("Screen: " + Screen.width + " x " + Screen.height + " " + Screen.fullScreenMode + " at " + F(Screen.currentResolution.refreshRateRatio.value) + " Hz");
        text.AppendLine("Settings: preset " + Settings.Presets[Mathf.Clamp(s.preset, 0, 4)] + ", render scale " + F(s.renderScale) + ", vsync count " + QualitySettings.vSyncCount + ", target frame rate " + Application.targetFrameRate + ", " + Smoothness.Describe());
        text.AppendLine("Run: level " + initialLevel + ", seed " + seed + ", spin " + F(spin) + " deg/s, warm-up " + F(start) + " s, batch " + Application.isBatchMode);
        text.AppendLine("Frames: " + count + " in " + F(duration) + " s");
        text.AppendLine("Average: " + F(total / Math.Max(1, count)) + " ms (" + F(count / Math.Max(0.001, total / 1000.0)) + " fps)");
        text.AppendLine("Median: " + F(median) + " ms, 95th: " + F(Percentile(0.95f)) + " ms, 99th: " + F(Percentile(0.99f)) + " ms, slowest: " + F(count > 0 ? sorted[count - 1] : 0) + " ms");
        text.AppendLine("1% low: " + F(1000.0 / Math.Max(0.001, worstTotal / worst)) + " fps");
        text.AppendLine("Stutters (over 2x the median): " + stutters + ", frame-to-frame jitter: " + F(jitter / Math.Max(1, count - 1)) + " ms");
        text.AppendLine("CPU main thread: " + (cpuN > 0 ? F(cpuTotal / cpuN) + " ms" : "not reported") + ", GPU: " + (gpuN > 0 ? F(gpuTotal / gpuN) + " ms" : "not reported") + ", CPU render thread: " + (renderN > 0 ? F(renderTotal / renderN) + " ms" : "not reported"));
        text.AppendLine("Garbage collections: " + collections + ", estimated script memory per frame: " + (allocN > 0 ? F(allocTotal / allocN / 1024.0) + " KB (" + allocFrames + " of " + count + " frames allocate)" : "not reported"));
        float minScale = scale[0], maxScale = scale[0];
        for (int i = 1; i < count; i++) { minScale = Mathf.Min(minScale, scale[i]); maxScale = Mathf.Max(maxScale, scale[i]); }
        text.AppendLine("Render scale range: " + F(minScale) + " to " + F(maxScale));
        try
        {
            string csvPath = Path.ChangeExtension(file, ".csv");
            if (string.Equals(csvPath, file, StringComparison.OrdinalIgnoreCase)) csvPath = file + ".frames.csv";
            var csv = new StringBuilder("frame_ms,cpu_ms,gpu_ms,render_ms,gc_bytes,scale");
            csv.Append(shot == null ? "\n" : ",shot\n");
            for (int i = 0; i < count; i++)
            {
                csv.Append(F(frame[i])).Append(',').Append(F(cpu[i])).Append(',').Append(F(gpu[i])).Append(',').Append(F(render[i])).Append(',').Append(allocated[i]).Append(',').Append(F(scale[i]));
                if (shot != null) csv.Append(',').Append(shot[i]);
                csv.Append('\n');
            }
            File.WriteAllText(csvPath, csv.ToString());
            File.WriteAllText(file, text.ToString());
        }
        catch (Exception problem) { Debug.LogError("[PerfBench] Could not write " + file + ": " + problem.Message); return false; }
        Debug.Log("[PerfBench]\n" + text);
        return true;
    }
}
