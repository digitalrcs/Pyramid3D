// Firewall.cs
// Version 2.12.2: lets co-op through the Windows Firewall.
//
// A hosted game listens on TCP 47515 (the game) and UDP 47516 (answering "Find games on my
// home network"). Windows blocks both unless the firewall has a rule for Pyramid3D.exe. The
// rule Windows offers on first use is easy to dismiss, and it belongs to one copy of the
// game (it does not cover a new install folder), so the co-op screen checks for a rule and
// offers a button that adds one. Adding it needs administrator rights: Windows asks first.
//
// The rule is named "Pyramid 3D", allows this Pyramid3D.exe in on home and work networks
// (Private and Domain), and replaces any other inbound rule for this Pyramid3D.exe,
// including the Block rule Windows makes when its own question is cancelled.

using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using Debug = UnityEngine.Debug;

public static class Firewall
{
    const string RuleName = "Pyramid 3D";

    public static bool Checked;     // True once the check below has finished.
    public static bool Allowed;     // True if a rule lets this copy of the game in.

    static string Exe => Process.GetCurrentProcess().MainModule.FileName;

    // Looks for a rule in the background (netsh takes a moment). Reading rules needs no rights.
    public static void CheckAsync()
    {
        Checked = false;
        new Thread(() =>
        {
            try
            {
                string exe = Exe.ToLowerInvariant();
                // Our own rule, or the ones Windows made when it asked about the game. If the
                // player pressed Cancel there, Windows made a Block rule, which wins over any Allow.
                bool allow = false, block = false;
                foreach (string name in new[] { RuleName, "pyramid3d" })
                    foreach (string text in Rules(name).Split(new[] { "rule name:" }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string rule = Regex.Replace(text, @"\s+", " ");     // "Action:      Allow" becomes "action: allow".
                        if (!rule.Contains(exe) || rule.Contains("enabled: no")) continue;
                        if (rule.Contains("action: block")) block = true;
                        else if (rule.Contains("action: allow")) allow = true;
                    }
                Allowed = allow && !block;
            }
            catch (Exception problem) { Debug.LogWarning("[Firewall] Could not read the rules: " + problem.Message); Allowed = false; }
            Checked = true;
        }) { IsBackground = true }.Start();
    }

    // The text of every rule with this name, in lower case ("" if there is none).
    static string Rules(string name)
    {
        var start = new ProcessStartInfo("netsh", "advfirewall firewall show rule name=\"" + name + "\" verbose")
        { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
        using (Process netsh = Process.Start(start))
        {
            string output = netsh.StandardOutput.ReadToEnd();
            netsh.WaitForExit(5000);
            return netsh.ExitCode == 0 ? output.ToLowerInvariant() : "";
        }
    }

    // Adds the rule. Windows asks the player for permission; then the check runs again.
    public static void Allow()
    {
        new Thread(() =>
        {
            try
            {
                // Remove every inbound rule for this game (including a Block rule from a cancelled
                // Windows prompt), then add ours.
                string commands = "netsh advfirewall firewall delete rule name=all dir=in program=\"" + Exe + "\" & "
                                + "netsh advfirewall firewall add rule name=\"" + RuleName + "\" dir=in action=allow enable=yes profile=private,domain program=\"" + Exe + "\"";
                var start = new ProcessStartInfo("cmd.exe", "/c " + commands) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                using (Process admin = Process.Start(start)) admin.WaitForExit(20000);
            }
            catch (Exception problem) { Debug.LogWarning("[Firewall] Not added: " + problem.Message); }   // The player said no.
            CheckAsync();
        }) { IsBackground = true }.Start();
    }
}
