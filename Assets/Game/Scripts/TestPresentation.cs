using UnityEngine;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
#endif

// Opt-in at launch for visible automated tours. Raise only our own player,
// once. Never hold focus, pin it over other apps or recapture the mouse.
static class TestPresentation
{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr order,
        int x, int y, int width, int height, uint flags);
#endif

    public static void Present()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        using (var player = System.Diagnostics.Process.GetCurrentProcess())
        {
            IntPtr window = player.MainWindowHandle;
            if (window == IntPtr.Zero) { Debug.Log("[View] Waiting for Unity window"); return; }
            // No resize or move. If Windows keeps keyboard focus with another
            // application, still bring the player into view for the spectator.
            if (GetForegroundWindow() != window && !SetForegroundWindow(window))
            {
                const uint keepBounds = 0x0001 | 0x0002;
                SetWindowPos(window, new IntPtr(-1), 0, 0, 0, 0, keepBounds);
                SetWindowPos(window, new IntPtr(-2), 0, 0, 0, 0, keepBounds);
            }
            Debug.Log(GetForegroundWindow() == window ? "[View] Foreground" : "[View] Raised without keyboard focus");
        }
#endif
    }
}
