#if PYRAMID_QA
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;

// Offline fixtures exercise release selection and the actual Windows verifier.
// No update in this suite downloads, launches or installs anything.
public partial class GameController
{
    IEnumerator CheckUpdates()
    {
        const string version = "90.12.15";
        const string name = "Pyramid3D-Setup-90.12.15.exe";
        const string url = "https://github.com/digitalrcs/Pyramid3D/releases/download/v90.12.15/" + name;
        string digest = new string('5', 64);
        string item = "{\"name\":\"" + name + "\",\"state\":\"uploaded\",\"size\":3,\"browser_download_url\":\"" +
            url + "\",\"digest\":\"sha256:" + digest + "\"}";
        string json = "{\"tag_name\":\"v" + version + "\",\"assets\":[" + item + "]}";
        const string current = "90.9.45";
        var release = UpdatePackage.Select(json, current);
        Require(release != null && release.Name == name && release.Number == version && release.Url == url &&
            release.Digest == digest && release.Size == 3, "Precise Windows installer");
        Require(!UpdatePackage.Newer(version, version) && !UpdatePackage.Newer(current, version) &&
            UpdatePackage.Newer("90.12.16", version) && !UpdatePackage.Newer("90.12.16-dev", version), "Compare stable versions");
        int id = 0;
        foreach (var wrong in new[] {
            "", "{", "{}", json.Replace(version, "90.12.15-rc1"), json.Replace(version, "090.12.15"),
            json.Replace("v90", "vv90"), json.Replace("v90", "90"), json.Replace(name, "Other-Setup.exe"),
            json.Replace(url, url+"?other=1"), json.Replace("https://", "http://"), json.Replace("github.com", "example.test"),
            json.Replace("digitalrcs", "another-owner"), json.Replace("sha256:", ""), json.Replace(digest, ""),
            json.Replace(digest, new string('g', 64)), json.Replace("uploaded", "pending"), json.Replace("size\":3","size\":0"),
            json.Replace(item, item + "," + item), json.Insert(1, "\"prerelease\":true,"), json.Insert(1, "\"draft\":true,")
        })
            Require(UpdatePackage.Select(wrong, current) == null, "Reject release fixture " + ++id);

        Updater.ShowForTest(release);
        yield return new WaitForSecondsRealtime(.8f);
        ScreenCapture.CaptureScreenshot(Path.Combine(RunOptions.DataRoot, "offer.png"));
        yield return new WaitForSecondsRealtime(.8f);
        GetComponent<Hud>().Preview("update");
        yield return new WaitForSecondsRealtime(.8f);
        ScreenCapture.CaptureScreenshot(Path.Combine(RunOptions.DataRoot, "install-choice.png"));
        Updater.Begin(this);
        Require(!Updater.Busy && TitleOpen, "No installs from test runs");

        string checkFile = Path.Combine(RunOptions.DataRoot, "A sample's checksum.bin");
        File.WriteAllText(checkFile, "abc", new System.Text.UTF8Encoding(false));
        string fixture = RunOptions.Value("-signedfixture");
        var test = Task.Run(() =>
        {
            using (var f = File.OpenRead(checkFile))
            {
                if (release.Verify(f) != "The download failed its checksum.") return "checksum";
            }
            File.WriteAllText(checkFile, "abcd");
            using (var f = File.OpenRead(checkFile))
                if (release.Verify(f) != "The download is incomplete.") return "size";
            string unsigned = UpdatePackage.VerifyPublisher(checkFile);
            if (unsigned != "The signature or timestamp is missing or invalid.") return "unsigned " + unsigned;
            return null;
        });
        while (!test.IsCompleted) yield return null;
        string problem = test.GetAwaiter().GetResult();
        Require(problem == null, "Reject damaged and unsigned files " + problem);
        if (!string.IsNullOrEmpty(fixture))
        {
            long size = new FileInfo(fixture).Length;
            string hash;
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(fixture))
                hash = System.BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
            var correct = UpdatePackage.Select(json.Replace("size\":3", "size\":" + size).Replace(digest, hash), current);
            var signed = Task.Run(() =>
            {
                using (var f = File.OpenRead(fixture)) return correct.Verify(f);
            });
            while (!signed.IsCompleted) yield return null;
            problem = signed.GetAwaiter().GetResult();
            Require(problem == null, "Signed fixture " + problem);
            Debug.Log("[QA] Verified matching digest and timestamped Windows publisher");
        }
        Require(GetComponent<Hud>().GoBack() && TitleOpen, "Back from installer returns to title");
        Updater.ShowForTest(null);
    }
}
#endif
