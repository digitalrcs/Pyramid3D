using System;
using System.IO;
using System.Text;

// Store the old version beside the replacement. A failed write never truncates the live file.
internal static class GameFiles
{
    public static void Write(string path, string text, bool keepPrevious = true)
    {
        string folder = Path.GetDirectoryName(path);
        Directory.CreateDirectory(folder);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.Write(text);
                writer.Flush();
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temp, path, keepPrevious ? path + ".bak" : null);
            else File.Move(temp, path);
        }
        finally
        {
            if (File.Exists(temp))
            {
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    // Keep source files during migration, recovery, and explicit replacement of a run.
    public static void Archive(string file, string reason)
    {
        if (!File.Exists(file)) return;
        string folder = Path.Combine(Path.GetDirectoryName(file), "history");
        Directory.CreateDirectory(folder);
        string name = reason + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + "-" + Path.GetFileName(file);
        File.Copy(file, Path.Combine(folder, name));
    }

    public static bool Linked(string path) =>
        (File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
}
