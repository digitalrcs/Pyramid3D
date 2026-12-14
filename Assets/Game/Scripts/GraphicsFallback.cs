// GraphicsFallback.cs
// Keeps the game starting on laptops with built-in graphics, such as Intel UHD 620.
// Their DirectX 12 drivers can show a pink screen and then a black one with HDRP, so on
// those chips the game restarts itself on DirectX 11, which they handle well.
//
// What happens before the first scene loads:
//   - Every start writes a small marker file, starting.txt, next to the settings, holding
//     the game's process number (a marker from a copy still running is not a failure). Once the
//     game has drawn frames for a few seconds the marker is removed again.
//   - The game restarts itself with "-force-d3d11" when it is running on DirectX 12 and
//       * the graphics chip is Intel's built-in graphics (not an Intel Arc card), or
//       * the marker is still there, meaning the last start never got going.
//     After a failed start it also adds "-preset low", the lightest graphics.
//   - On DirectX 11 nothing restarts, so it can never loop.
//
// Command line:
//   -force-d3d11      Unity's own switch: start on DirectX 11 (the "safe mode" shortcut uses it).
//   -nofallback       never restart (for testing the DirectX 12 path).
//   -testfallback     act as if this PC had Intel built-in graphics (for testing the restart).

using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

public static class GraphicsFallback
{
    static string MarkerPath => Path.Combine(RunOptions.DataRoot, "starting.txt");

    // True on Intel's built-in graphics (vendor 0x8086), but not on its Arc graphics cards.
    public static bool IsBuiltInGraphics()
    {
        if (HasArgument("-testfallback")) return true;
        bool intel = SystemInfo.graphicsDeviceVendorID == 0x8086 || SystemInfo.graphicsDeviceVendor.ToLowerInvariant().Contains("intel");
        return intel && !SystemInfo.graphicsDeviceName.ToLowerInvariant().Contains("arc");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    static void CheckAtStart()
    {
        if (Application.isEditor) return;
        if (!SingleCopy.Claim()) { Application.Quit(); return; }      // Already running on this PC.
        if (RunOptions.TestProfiles && !HasArgument("-testfallback"))
        {
            Debug.Log("[Graphics] Isolated run on " + SystemInfo.graphicsDeviceType);
            return;
        }
        bool failedLastTime = File.Exists(MarkerPath) && !MarkerOwnerRunning();
        bool onDirectX12 = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12;
        Debug.Log("[Graphics] " + SystemInfo.graphicsDeviceName + " on " + SystemInfo.graphicsDeviceType + (failedLastTime ? ", last start did not finish" : ""));

        if (onDirectX12 && !HasArgument("-nofallback") && (IsBuiltInGraphics() || failedLastTime))
        {
            string reason = failedLastTime ? "the last start did not finish" : "built-in graphics run better on DirectX 11";
            if (Restart(failedLastTime)) { Debug.Log("[Graphics] Restarting on DirectX 11: " + reason); Application.Quit(); return; }
        }

        // Leave the marker until the game has been drawing for a while.
        try { Directory.CreateDirectory(RunOptions.DataRoot); File.WriteAllText(MarkerPath, Process.GetCurrentProcess().Id.ToString()); }
        catch (Exception problem) { Debug.LogWarning("[Graphics] Could not write the start marker: " + problem.Message); }
        var watcher = new GameObject("GraphicsFallback");
        UnityEngine.Object.DontDestroyOnLoad(watcher);
        watcher.hideFlags = HideFlags.HideAndDontSave;
        watcher.AddComponent<StartWatcher>();
    }

    // Starts a second copy of the game on DirectX 11 with the same command line.
    static bool Restart(bool lightest)
    {
        try
        {
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            // Do not carry a forced D3D12 option into the D3D11 child.
            // Conflicting Unity renderer flags can cause a restart loop.
            var args = Environment.GetCommandLineArgs().Skip(1)
                .Where(a => !a.Equals("-force-d3d12", StringComparison.OrdinalIgnoreCase) &&
                            !a.Equals("-testfallback", StringComparison.OrdinalIgnoreCase) &&
                            !a.Equals("-restarted", StringComparison.OrdinalIgnoreCase))
                .Select(Quote).ToList();
            args.Add("-force-d3d11");
            args.Add("-restarted");                       // The new copy waits for this one's lock (SingleCopy.cs).
            if (lightest && !args.Contains("-preset")) { args.Add("-preset"); args.Add("low"); }
            if (lightest) File.Delete(MarkerPath);       // A fresh chance on DirectX 11.
            SingleCopy.Release();
            Process.Start(new ProcessStartInfo(exe, string.Join(" ", args)) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) });
            return true;
        }
        catch (Exception problem)
        {
            Debug.LogWarning("[Graphics] Could not restart on DirectX 11: " + problem.Message);
            return false;
        }
    }

    // The marker holds the number of the process that wrote it. If that copy of the game is
    // still running (two copies on one PC, as when testing co-op), it is not a failed start.
    static bool MarkerOwnerRunning()
    {
        try
        {
            int id = int.Parse(File.ReadAllText(MarkerPath).Trim());
            return Process.GetProcessById(id).ProcessName == Process.GetCurrentProcess().ProcessName;
        }
        catch (Exception) { return false; }     // Not running, or an old marker without a number.
    }

    static string Quote(string arg) => arg.Contains(" ") ? "\"" + arg + "\"" : arg;

    static bool HasArgument(string name) => Environment.GetCommandLineArgs().Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));

    // Removes the marker once the game has shown 120 frames over at least 5 seconds.
    class StartWatcher : MonoBehaviour
    {
        IEnumerator Start()
        {
            float began = Time.realtimeSinceStartup;
            int frames = 0;
            while (frames < 120 || Time.realtimeSinceStartup - began < 5f) { frames++; yield return null; }
            try { File.Delete(MarkerPath); } catch (Exception) { }
            Debug.Log("[Graphics] Started fine on " + SystemInfo.graphicsDeviceType);
            Destroy(gameObject);
        }

        // Closing the game is not a failed start.
        void OnApplicationQuit() { try { File.Delete(MarkerPath); } catch (Exception) { } }
    }
}
