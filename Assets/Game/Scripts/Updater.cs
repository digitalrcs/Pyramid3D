// Updater.cs
// Checks GitHub for a newer release of Pyramid 3D when the game starts.
// If one exists, the menu and title screen offer to update. When the player
// agrees, the installer is downloaded, its SHA-256 checksum is checked
// against the one GitHub publishes, and it is run quietly; it closes the
// game, installs over it and starts the new version.
//
// Version 2.14: before it runs, Windows must also confirm that the installer
// carries a valid code signature from the game's publisher (Publisher below).
// A download that fails either check is deleted and nothing is installed.
//
// Releases live at https://github.com/digitalrcs/Pyramid3D/releases.
// Each release is tagged like "v1.2.0" and carries "Pyramid3D-Setup-1.2.0.exe".
//
// Steam builds: Steam installs and updates the game itself, and Valve does not
// allow a game to download and run its own installer. A build made with the
// STEAM_BUILD symbol (menu "Pyramid/Build Windows (Steam)") never checks
// GitHub, so AvailableVersion stays null and the Hud shows no update button.

using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Networking;

public class Updater : MonoBehaviour
{
    const string LatestReleaseUrl = "https://api.github.com/repos/digitalrcs/Pyramid3D/releases/latest";

    public static string AvailableVersion;   // Newer version found, or null.
    public static string Status = "";         // Progress text shown by the Hud.
    public static bool Busy;

    static string installerUrl, installerName, installerDigest;

    [Serializable] class Release { public string tag_name; public Asset[] assets; }
    [Serializable] class Asset { public string name; public string browser_download_url; public string digest; }

    IEnumerator Start()
    {
        // No update checks in Steam builds, in the editor or during automated tests.
        if (IsSteamBuild || Application.isEditor) yield break;
        foreach (string arg in Environment.GetCommandLineArgs())
            if (arg == "-playtest" || arg == "-capture" || arg == "-noupdate") yield break;

        using (UnityWebRequest request = UnityWebRequest.Get(LatestReleaseUrl))
        {
            request.SetRequestHeader("User-Agent", "Pyramid3D/" + Application.version);
            request.timeout = 15;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) yield break;   // Offline: just play.

            Release release = JsonUtility.FromJson<Release>(request.downloadHandler.text);
            if (release == null || string.IsNullOrEmpty(release.tag_name) || release.assets == null) yield break;
            string version = release.tag_name.TrimStart('v', 'V');
            if (!IsNewer(version, Application.version)) yield break;

            foreach (Asset asset in release.assets)
                if (asset.name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && asset.name.Contains("Setup"))
                {
                    installerUrl = asset.browser_download_url;
                    installerName = asset.name;
                    installerDigest = asset.digest;   // "sha256:..." when GitHub provides it.
                }
            if (installerUrl != null) AvailableVersion = version;
        }
    }

    // True in builds made for Steam, where Steam handles updates.
    public static bool IsSteamBuild
    {
        get
        {
#if STEAM_BUILD
            return true;
#else
            return false;
#endif
        }
    }

    // True when version "a" (such as 1.2.0) is higher than "b".
    public static bool IsNewer(string a, string b)
    {
        string[] x = a.Split('.'), y = b.Split('.');
        for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            int p = i < x.Length && int.TryParse(x[i], out int px) ? px : 0;
            int q = i < y.Length && int.TryParse(y[i], out int qy) ? qy : 0;
            if (p != q) return p > q;
        }
        return false;
    }

    // Called from the Hud when the player chooses to update.
    public static void Begin(MonoBehaviour host)
    {
        if (IsSteamBuild || Busy || AvailableVersion == null) return;
        host.StartCoroutine(DownloadAndInstall());
    }

    static IEnumerator DownloadAndInstall()
    {
        Busy = true;
        string path = Path.Combine(Path.GetTempPath(), installerName);
        Status = "Downloading version " + AvailableVersion + "...";
        using (UnityWebRequest request = UnityWebRequest.Get(installerUrl))
        {
            request.downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true };
            request.SetRequestHeader("User-Agent", "Pyramid3D/" + Application.version);
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            while (!operation.isDone)
            {
                Status = "Downloading version " + AvailableVersion + "... " + Mathf.RoundToInt(request.downloadProgress * 100f) + "%";
                yield return null;
            }
            if (request.result != UnityWebRequest.Result.Success)
            {
                Status = "The download failed. Please try again later.";
                Busy = false;
                yield break;
            }
        }

        if (!string.IsNullOrEmpty(installerDigest) && installerDigest.StartsWith("sha256:"))
        {
            string expected = installerDigest.Substring(7).ToLowerInvariant();
            string actual;
            using (SHA256 sha = SHA256.Create())
            using (FileStream file = File.OpenRead(path))
                actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
            if (actual != expected)
            {
                Status = "The download was damaged (checksum mismatch). Nothing was installed.";
                File.Delete(path);
                Busy = false;
                yield break;
            }
        }

        // Version 2.14: Windows checks the installer's code signature and publisher.
        Status = "Checking the installer's signature...";
        string problem = null;
        bool signed = false, checkedSignature = false;
        new System.Threading.Thread(() => { signed = SignedByPublisher(path, out problem); checkedSignature = true; }) { IsBackground = true }.Start();
        while (!checkedSignature) yield return null;
        if (!signed)
        {
            Status = "The download is not signed by the game's publisher (" + problem + "). Nothing was installed.";
            UnityEngine.Debug.LogWarning("[Updater] " + Status);
            try { File.Delete(path); } catch (Exception) { }
            Busy = false;
            yield break;
        }

        Status = "Installing version " + AvailableVersion + ". The game will restart.";
        yield return new WaitForSeconds(1f);
        // Inno Setup: show progress only, close this game, then start the new version.
        Process.Start(new ProcessStartInfo(path, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS") { UseShellExecute = true });
        Application.Quit();
    }

    // The publisher named in the code-signing certificate of every Pyramid 3D release.
    const string Publisher = "O=Daniel Roberts Jr.";

    // Asks Windows (Get-AuthenticodeSignature) whether a file's signature is valid and whose it is.
    static bool SignedByPublisher(string path, out string problem)
    {
        problem = "no answer from Windows";
        try
        {
            string command = "$s = Get-AuthenticodeSignature -LiteralPath '" + path.Replace("'", "''") + "'; $s.Status.ToString() + '|' + $s.SignerCertificate.Subject";
            ProcessStartInfo start = new ProcessStartInfo("powershell", "-NoProfile -NonInteractive -Command \"" + command + "\"")
            {
                UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
            };
            using (Process check = Process.Start(start))
            {
                string answer = check.StandardOutput.ReadToEnd().Trim();
                check.WaitForExit(30000);
                string[] parts = answer.Split(new[] { '|' }, 2);
                if (parts.Length < 2 || parts[0] != "Valid") { problem = "signature " + (parts.Length > 0 && parts[0].Length > 0 ? parts[0] : "missing"); return false; }
                if (!parts[1].Contains(Publisher)) { problem = "signed by someone else"; return false; }
                return true;
            }
        }
        catch (Exception error) { problem = error.Message; return false; }
    }
}
