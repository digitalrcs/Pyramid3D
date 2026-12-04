// Parental.cs
// Version 2.14: parental controls, protected by a parent's PIN.
//
// A parent sets a PIN (4 to 8 digits) in Settings > Family and chooses what to
// lock. Locked options cannot be changed without the PIN:
//   Carnage      blood, gore and broken bodies are off (Settings > Gameplay > Carnage).
//   Fighting     every expedition is Peaceful: no enemies, and Anubis lets the
//                explorers pass once they are ready. Puzzles, relics and treasure stay.
//   Text chat    co-op text chat is off.
//   Voice chat   co-op voice chat is off (the microphone is never opened).
//   Co-op        playing together over the network is off.
//   Cheats       the developer console and its cheats cannot be opened.
//
// The settings belong to the PC, not to one explorer, so making a new explorer
// does not get round them. They are kept in Windows's registry for this game
// (HKEY_CURRENT_USER\Software\DigitalRCS\Pyramid 3D), never in plain text:
//   - the PIN is stored only as a salted PBKDF2-SHA256 hash (100,000 rounds),
//   - a seal over the settings notices hand edits; edited settings lock everything,
//   - five wrong PINs in a row make the game wait a minute (longer each time).
// When the PIN is set, the game shows a recovery code once. If the PIN is
// forgotten, the recovery code lets the parent choose a new one.
//
// Testing aid: "-parentaltest" keeps the test's settings apart from the real ones.

using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

public static class Parental
{
    public enum Lock { Carnage, Fighting, TextChat, VoiceChat, Coop, Cheats }
    public static readonly string[] LockNames =
    {
        "No blood or gore (Carnage off)",
        "No fighting (Peaceful expeditions only)",
        "No text chat",
        "No voice chat",
        "No co-op play over the network",
        "No developer console or cheats",
    };
    const int Rounds = 100000;
    const string RecoveryLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // No 0/O or 1/I to mix up.

    [Serializable]
    class Data
    {
        public bool on;
        public string salt = "", hash = "", recoverySalt = "", recoveryHash = "";
        public bool[] locks = new bool[6];
        public int failures;
        public long waitUntil;            // UTC ticks: no PIN tries before this.
        public string seal = "";
    }

    static Data data;
    public static bool Unlocked;          // The parent has entered the PIN on the Family page (until it closes).
    public static string Message = "";

    static string Key => Array.IndexOf(Environment.GetCommandLineArgs(), "-parentaltest") >= 0 ? "parental_test" : "parental";

    static Data Current
    {
        get
        {
            if (data != null) return data;
            data = new Data();
            string saved = PlayerPrefs.GetString(Key, "");
            if (saved.Length > 0)
            {
                try { data = JsonUtility.FromJson<Data>(saved) ?? new Data(); } catch (Exception) { data = new Data { on = true }; }
                if (data.locks == null || data.locks.Length != 6) data.locks = new bool[6];
                if (data.seal != Seal(data))
                {
                    // Changed outside the game: lock everything (the PIN still unlocks it).
                    Debug.LogWarning("[Parental] The saved settings were changed outside the game; everything is locked.");
                    data.on = true;
                    for (int i = 0; i < data.locks.Length; i++) data.locks[i] = true;
                    Save();
                }
            }
            return data;
        }
    }

    public static bool Enabled => Current.on;
    public static bool Blocks(Lock what) => Current.on && Current.locks[(int)what];
    public static bool IsLocked(Lock what) => Current.locks[(int)what];

    // ----- Setting up and changing -----

    // Sets (or changes) the PIN, and returns a new recovery code to show the parent once.
    public static string SetPin(string pin)
    {
        Data d = Current;
        d.salt = NewSalt();
        d.hash = Hash(pin, d.salt);
        string code = NewRecoveryCode();
        d.recoverySalt = NewSalt();
        d.recoveryHash = Hash(code.Replace("-", ""), d.recoverySalt);
        if (!d.on)
        {
            d.on = true;
            // A sensible start: chat and online play off, carnage off. The parent can change any of them.
            d.locks = new[] { true, false, true, true, true, true };
        }
        d.failures = 0;
        d.waitUntil = 0;
        Unlocked = true;
        Save();
        Debug.Log("[Parental] PIN set.");
        return code;
    }

    public static void SetLock(Lock what, bool locked)
    {
        if (!Unlocked) return;
        Current.locks[(int)what] = locked;
        Save();
        if (what == Lock.Carnage && locked) Settings.Current.gore = 0;
    }

    public static void TurnOff()
    {
        if (!Unlocked) return;
        data = new Data();
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        Unlocked = false;
        Debug.Log("[Parental] Parental controls turned off.");
    }

    // ----- Checking the PIN -----

    public static int SecondsToWait => Mathf.Max(0, Mathf.CeilToInt((float)TimeSpan.FromTicks(Current.waitUntil - DateTime.UtcNow.Ticks).TotalSeconds));

    public static bool TryPin(string pin) => Try(pin, Current.salt, Current.hash, "PIN");

    public static bool TryRecoveryCode(string code)
    {
        string plain = (code ?? "").ToUpperInvariant().Replace("-", "").Replace(" ", "");
        return Try(plain, Current.recoverySalt, Current.recoveryHash, "recovery code");
    }

    static bool Try(string attempt, string salt, string hash, string what)
    {
        Data d = Current;
        if (SecondsToWait > 0) { Message = "Too many wrong tries. Wait " + SecondsToWait + " seconds."; return false; }
        if (string.IsNullOrEmpty(attempt) || string.IsNullOrEmpty(hash)) { Message = "Enter the " + what + "."; return false; }
        if (FixedTimeEquals(Hash(attempt, salt), hash))
        {
            d.failures = 0;
            Unlocked = true;
            Message = "";
            Save();
            return true;
        }
        d.failures++;
        if (d.failures % 5 == 0) d.waitUntil = DateTime.UtcNow.AddSeconds(60 * (d.failures / 5)).Ticks;
        Message = "That " + what + " is not right." + (SecondsToWait > 0 ? " Wait " + SecondsToWait + " seconds before trying again." : "");
        Save();
        return false;
    }

    // ----- Storage -----

    static void Save()
    {
        Data d = Current;
        d.seal = Seal(d);
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(d));
        PlayerPrefs.Save();
    }

    // A fingerprint of everything that matters, so an edit by hand is noticed.
    static string Seal(Data d)
    {
        StringBuilder all = new StringBuilder("pyramid3d-parental|");
        all.Append(d.on).Append('|').Append(d.salt).Append('|').Append(d.hash).Append('|').Append(d.recoverySalt).Append('|').Append(d.recoveryHash).Append('|');
        foreach (bool locked in d.locks) all.Append(locked ? '1' : '0');
        using (SHA256 sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(all.ToString())));
    }

    static string NewSalt()
    {
        byte[] salt = new byte[16];
        using (RandomNumberGenerator random = RandomNumberGenerator.Create()) random.GetBytes(salt);
        return Convert.ToBase64String(salt);
    }

    static string Hash(string secret, string salt)
    {
        using (Rfc2898DeriveBytes derive = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(secret), Convert.FromBase64String(salt), Rounds, HashAlgorithmName.SHA256))
            return Convert.ToBase64String(derive.GetBytes(32));
    }

    static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        int difference = 0;
        for (int i = 0; i < a.Length; i++) difference |= a[i] ^ b[i];
        return difference == 0;
    }

    static string NewRecoveryCode()
    {
        byte[] bytes = new byte[10];
        using (RandomNumberGenerator random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
        StringBuilder code = new StringBuilder();
        for (int i = 0; i < bytes.Length; i++)
        {
            if (i == 5) code.Append('-');
            code.Append(RecoveryLetters[bytes[i] % RecoveryLetters.Length]);
        }
        return code.ToString();
    }
}
