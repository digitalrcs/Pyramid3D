// The title offers a verified, opt-in Windows update. Steam handles its own
// releases. Offline, test and editor sessions do not need a network response.
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

public class Updater : MonoBehaviour
{
    const string LatestReleaseUrl = "https://api.github.com/repos/digitalrcs/Pyramid3D/releases/latest";
    static UpdatePackage package;
    static bool cancelled;
#if PYRAMID_QA
    internal static void ShowForTest(UpdatePackage value) { if (RunOptions.Regression) package = value; }
#endif
    public static string AvailableVersion => package?.Number;
    public static string Status { get; private set; } = "";
    public static bool Busy { get; private set; }
    public static bool CanCancel { get; private set; }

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

    IEnumerator Start()
    {
        if (IsSteamBuild || Application.isEditor || RunOptions.TestProfiles || RunOptions.Has("-noupdate")) yield break;
        using (var request = UnityWebRequest.Get(LatestReleaseUrl))
        {
            request.SetRequestHeader("User-Agent", "Pyramid3D/" + Application.version);
            request.timeout = 15;
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success)
                package = UpdatePackage.Select(request.downloadHandler.text, Application.version);
        }
    }

    public static void Begin(GameController host)
    {
        if (IsSteamBuild || Application.isEditor || RunOptions.TestProfiles || Busy || package == null ||
            !host || !host.TitleOpen || Coop.Active || IntroFilm.Playing) return;
        host.StartCoroutine(Install(package));
    }

    public static void Cancel()
    {
        if (CanCancel) cancelled = true;
    }

    public static void ClearStatus()
    {
        if (!Busy) Status = "";
    }

    // Unity otherwise ends a throwing coroutine without clearing the UI.
    // Keep a single owner of the temporary file through all failure paths.
    sealed class Attempt
    {
        internal string folder, path;
        internal bool started;
    }

    static IEnumerator Install(UpdatePackage release)
    {
        Busy = CanCancel = true;
        cancelled = false;
        var attempt = new Attempt();
        var steps = DownloadAndCheck(release, attempt);
        try
        {
            while (true)
            {
                bool next;
                try { next = steps.MoveNext(); }
                catch (Exception ex)
                {
                    UnityEngine.Debug.Log("[Update] " + ex.GetType().Name);
                    Status = "Couldn’t finish the update. Your existing game is unchanged.";
                    break;
                }
                if (!next) break;
                yield return steps.Current;
            }
        }
        finally
        {
            CanCancel = false;
            Busy = attempt.started;
            (steps as IDisposable)?.Dispose();
            if (!attempt.started && attempt.folder != null)
            {
                try
                {
                    if (attempt.path != null) File.Delete(attempt.path);
                    Directory.Delete(attempt.folder, false);
                }
                catch (Exception ex) { UnityEngine.Debug.Log("[Update] Cleanup " + ex.GetType().Name); }
            }
        }
    }

    static IEnumerator DownloadAndCheck(UpdatePackage release, Attempt attempt)
    {
        string folder = Path.Combine(Path.GetTempPath(), "Pyramid3D-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        attempt.folder = folder;
        string path = attempt.path = Path.Combine(folder, release.Name);
        Status = "Starting download…";
        using (var request = new UnityWebRequest(release.Url, UnityWebRequest.kHttpVerbGET))
        {
            request.downloadHandler = new DownloadHandlerFile(path) { removeFileOnAbort = true };
            request.SetRequestHeader("User-Agent", "Pyramid3D/" + Application.version);
            request.timeout = 900;
            var operation = request.SendWebRequest();
            int percent = -1;
            while (!operation.isDone && !cancelled && request.downloadedBytes <= (ulong)release.Size)
            {
                int progress = (int)(request.downloadedBytes * 100d / release.Size);
                if (percent != progress)
                {
                    percent = progress;
                    Status = "Downloading version " + release.Number + "    " + percent + "%";
                }
                yield return null;
            }
            CanCancel = false;
            if (!operation.isDone) request.Abort();
            if (cancelled) { Status = "Download cancelled."; yield break; }
            if (request.result != UnityWebRequest.Result.Success || request.downloadedBytes != (ulong)release.Size)
            {
                Status = "Download incomplete. Check your connection and try again.";
                yield break;
            }
        }

        Status = "Checking the download and publisher…";
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var check = Task.Run(() => release.Verify(file));
            while (!check.IsCompleted) yield return null;
            string problem = check.GetAwaiter().GetResult();
            if (problem != null) { Status = problem + " Nothing was installed."; yield break; }
            if (!GameController.Instance || !GameController.Instance.TitleOpen || Coop.Active)
            {
                Status = "Return to the title screen to update.";
                yield break;
            }
            Status = "Installing " + release.Number + ". The game will restart.";
            yield return new WaitForSecondsRealtime(.7f);
            var setup = new ProcessStartInfo(path, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS")
            {
                UseShellExecute = true,
                WorkingDirectory = folder
            };
            using (var installer = Process.Start(setup))
            {
                if (installer == null) { Status = "Windows could not open the installer."; yield break; }
                attempt.started = true;
            }
        }
        Application.Quit();
    }
}
