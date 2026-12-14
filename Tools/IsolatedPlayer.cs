using System;
using System.Diagnostics;
using System.Threading.Tasks;

// All desktop runs use a normal, visible game window. Unity itself suppresses
// the window when explicitly checking the native -batchmode renderer.
public static class IsolatedPlayer
{
    public static Task<int> BeginRun(string exe, string args, int timeout)
    {
        var info = new ProcessStartInfo(exe, "-showtest " + args) {
            WorkingDirectory = System.IO.Path.GetDirectoryName(exe),
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Normal
        };
        var player = Process.Start(info);
        return Task.Run(() => {
            using (player) {
                if (player.WaitForExit(timeout)) return player.ExitCode;
                if (!player.HasExited) player.Kill();
                player.WaitForExit();
                throw new TimeoutException("Player did not exit.");
            }
        });
    }
}
