// Updater.cs
// Checks GitHub for a newer release of Pyramid 3D when the game starts.
// If one exists, the menu and title screen offer to update. When the player
// agrees, the installer is downloaded, its SHA-256 checksum is checked
// against the one GitHub publishes, and it is run quietly; it closes the
// game, installs over it and starts the new version.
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

        Status = "Installing version " + AvailableVersion + ". The game will restart.";
        yield return new WaitForSeconds(1f);
        // Inno Setup: show progress only, close this game, then start the new version.
        Process.Start(new ProcessStartInfo(path, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS") { UseShellExecute = true });
        Application.Quit();
    }
}
