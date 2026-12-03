// SingleCopy.cs
// Version 2.12: only one copy of Pyramid 3D runs on a PC at a time. A second copy
// brings the first one's window to the front and closes itself.
//
// The lock is a named Windows mutex held for as long as the game runs.
//   -allowmultiple   developer switch: skip the lock (two copies on one PC to test co-op).
//   -restarted       given by GraphicsFallback when it restarts the game on DirectX 11: the
//                    new copy waits a few seconds for the old one to let go of the lock.

using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

public static class SingleCopy
{
    const string LockName = "Local\\DigitalRCS.Pyramid3D";
    static Mutex held;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string className, string windowName);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);

    // True if this copy may run. Called first thing at start-up (GraphicsFallback.CheckAtStart).
    public static bool Claim()
    {
        if (Application.isEditor || Arg("-allowmultiple")) return true;
        try
        {
            held = new Mutex(false, LockName);
            int wait = Arg("-restarted") ? 15000 : 0;     // A restart waits for the old copy to close.
            if (held.WaitOne(wait)) return true;
        }
        catch (AbandonedMutexException) { return true; }   // The last copy crashed; the lock is ours now.
        catch (Exception problem) { Debug.LogWarning("[SingleCopy] " + problem.Message); return true; }

        Debug.Log("[SingleCopy] Pyramid 3D is already running; showing that window instead.");
        IntPtr window = FindWindow(null, Application.productName);
        if (window != IntPtr.Zero) { ShowWindow(window, 9); SetForegroundWindow(window); }   // 9: restore if minimised.
        held = null;
        return false;
    }

    // Lets go of the lock (before restarting on DirectX 11).
    public static void Release()
    {
        try { held?.ReleaseMutex(); } catch (Exception) { }
        held = null;
    }

    static bool Arg(string name) => Environment.GetCommandLineArgs().Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
}
