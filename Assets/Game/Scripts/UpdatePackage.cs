using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

// Only offer the versioned Windows installer from the project's published
// release. URLs and destination file names are derived from a numeric tag.
internal sealed class UpdatePackage
{
    const string Download = "https://github.com/digitalrcs/Pyramid3D/releases/download/";
    internal const string Publisher = "Daniel Roberts Jr.";
    public readonly string Number, Name, Url, Digest;
    public readonly long Size;

#pragma warning disable CS0649 // populated by JsonUtility
    [Serializable] sealed class Release
    {
        public string tag_name;
        public bool draft, prerelease;
        public Asset[] assets;
    }
    [Serializable] sealed class Asset
    {
        public string name, browser_download_url, digest, state;
        public long size;
    }
#pragma warning restore CS0649

    UpdatePackage(string version, string name, string url, Asset asset)
    {
        Number = version;
        Name = name;
        Url = url;
        Digest = asset.digest.Substring(7);
        Size = asset.size;
    }

    static bool ReadVersion(string text, out Version parsed)
    {
        parsed = null;
        return text != null && text.Length <= 32 && Version.TryParse(text, out parsed) &&
            parsed.Build >= 0 && parsed.Revision < 0 && parsed.ToString(3) == text;
    }

    public static bool Newer(string offer, string current) =>
        ReadVersion(offer, out var a) && ReadVersion(current, out var b) && a > b;

    public static UpdatePackage Select(string json, string current)
    {
        if (string.IsNullOrEmpty(json)) return null;
        Release release;
        try { release = JsonUtility.FromJson<Release>(json); }
        catch (ArgumentException) { return null; }
        if (release?.assets == null || release.draft || release.prerelease ||
            string.IsNullOrEmpty(release.tag_name) || release.tag_name[0] != 'v') return null;
        string version = release.tag_name.Substring(1);
        if (!Newer(version, current)) return null;
        string name = "Pyramid3D-Setup-" + version + ".exe";
        string url = Download + release.tag_name + "/" + name;
        UpdatePackage found = null;
        foreach (Asset asset in release.assets)
        {
            if (asset == null || asset.name != name) continue;
            if (found != null || asset.state != "uploaded" || asset.size <= 0 ||
                asset.browser_download_url != url || asset.digest == null || asset.digest.Length != 71 ||
                !asset.digest.StartsWith("sha256:", StringComparison.Ordinal)) return null;
            for (int i = 7; i < asset.digest.Length; ++i)
                if (!Uri.IsHexDigit(asset.digest[i])) return null;
            found = new UpdatePackage(version, name, url, asset);
        }
        return found;
    }

    // The caller holds an open read-only handle from hashing through launch.
    public string Verify(FileStream file)
    {
        if (file.Length != Size) return "The download is incomplete.";
        using (var sha = SHA256.Create())
        {
            file.Position = 0;
            string actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
            if (!string.Equals(Digest, actual, StringComparison.OrdinalIgnoreCase))
                return "The download failed its checksum.";
        }
        return VerifyPublisher(file.Name);
    }

    // Use the system copy of Windows PowerShell and its built-in module.
    // Pass the path as data, keep the command fixed and use only exit codes.
    // No waiting on redirected output. A stalled trust check has a deadline.
    internal static string VerifyPublisher(string path)
    {
        const string command =
            "$ErrorActionPreference='Stop';try {" +
            "Import-Module ($PSHOME+'\\Modules\\Microsoft.PowerShell.Security\\Microsoft.PowerShell.Security.psd1');" +
            "$s=Microsoft.PowerShell.Security\\Get-AuthenticodeSignature -LiteralPath $env:PYRAMID_INSTALLER;" +
            "if($s.Status -ne 'Valid' -or !$s.TimeStamperCertificate){exit 2};" +
            "$c=$s.SignerCertificate;" +
            "$dn=$c.SubjectName.Decode([System.Security.Cryptography.X509Certificates.X500DistinguishedNameFlags]::UseNewLines);" +
            "if($c.GetNameInfo('SimpleName',$false) -cne '" + Publisher + "' -or " +
            "($dn -split '\\r?\\n') -cnotcontains 'O=" + Publisher + "'){exit 3};exit 0" +
            "}catch{exit 4}";
        var shell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var start = new ProcessStartInfo(shell, "-NoLogo -NoProfile -NonInteractive -Command \"" + command + "\"")
        {
            WorkingDirectory = Environment.SystemDirectory,
            WindowStyle = ProcessWindowStyle.Hidden, UseShellExecute = false, CreateNoWindow = true
        };
        start.EnvironmentVariables["PYRAMID_INSTALLER"] = path;
        using (var check = Process.Start(start))
        {
            if (check == null) return "Windows could not check the signature.";
            if (!check.WaitForExit(30000))
            {
                if (!check.HasExited) check.Kill();
                return "The Windows signature check timed out.";
            }
            switch (check.ExitCode)
            {
                case 0: return null;
                case 2: return "The signature or timestamp is missing or invalid.";
                case 3: return "This installer was signed by a different publisher.";
                default: return "Windows could not check the signature.";
            }
        }
    }
}
