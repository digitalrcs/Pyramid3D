// One command-line interpretation for startup, QA, benchmarks and saving.
using System;
using System.IO;
using UnityEngine;

public static class RunOptions
{
    static readonly string[] args = Environment.GetCommandLineArgs();

    public static bool Has(string key) => Array.IndexOf(args, key) >= 0;
    public static string Value(string key)
    {
        int i = Array.IndexOf(args, key);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : "";
    }

    public static readonly bool Playtest = Has("-playtest");
    public static readonly bool Benchmark = Has("-perfbench");
#if PYRAMID_QA
    public static readonly bool Regression = Has("-regression") && Has("-savetest") &&
        System.Text.RegularExpressions.Regex.IsMatch(Value("-testslot"), @"\Aqa-[0-9a-f]{32}(-host|-guest)?\z");
#else
    public static readonly bool Regression = false;
#endif
    public static readonly bool IntroOnly = Has("-playintro");
    public static readonly bool Automated = Playtest || Benchmark || IntroOnly || Has("-capture") || Has("-captureintro") ||
        Has("-captureending") || Has("-recordintro") || Has("-run") || Has("-parentaltest") || Has("-regression");
    public static readonly bool TestProfiles = Has("-savetest") || Automated;
    public static readonly bool ShowTest = Automated && Has("-showtest") && !Application.isBatchMode;
    public static readonly int Seed = int.TryParse(Value("-seed"), out int n) && n > 0 ? n : 0;

    // Test slots can only create subfolders of the game's dedicated test directory.
    public static string DataRoot
    {
        get
        {
            string root = Application.persistentDataPath;
            if (!TestProfiles) return root;
            string slot = Value("-testslot");
            if (slot.Length > 0 && slot.Length <= 48 && System.Text.RegularExpressions.Regex.IsMatch(slot, @"\A[a-zA-Z0-9_-]+\z"))
                return Path.Combine(root, "savetest", "slot-" + slot);
            return Path.Combine(root, Has("-savetest") ? "savetest" : "automation");
        }
    }
}
