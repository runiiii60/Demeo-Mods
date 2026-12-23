using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

// Answers the page's file requests (host.js). The page can only read .json and .log files
// and only write .json files: a mode downloaded from someone else must never reach the rest of the disk.
static class Bridge
{
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    public static Func<string, string> AskSavePath; // suggested name -> chosen path, null when cancelled

    public static string Handle(string request)
    {
        object id = null;
        try
        {
            var m = Json.Deserialize<Dictionary<string, object>>(request);
            id = m["id"];
            var args = ((System.Collections.IEnumerable)m["args"]).Cast<string>().ToArray();
            return Json.Serialize(new { id, value = Run((string)m["op"], args) });
        }
        catch (Exception e)
        {
            return Json.Serialize(new { id, error = e.Message });
        }
    }

    static object Run(string op, string[] a)
    {
        switch (op)
        {
            case "exists":
                return File.Exists(Full(a[0])) || Directory.Exists(Full(a[0]));
            case "stat":
                var info = new FileInfo(Full(a[0]));
                if (!info.Exists) throw new FileNotFoundException("Fichier introuvable : " + a[0]);
                return new { size = info.Length, mtimeMs = (info.LastWriteTimeUtc - new DateTime(1970, 1, 1)).TotalMilliseconds };
            case "readdir":
                return new DirectoryInfo(Full(a[0])).GetFileSystemInfos().Select(f => new { name = f.Name, isFile = f is FileInfo }).ToArray();
            case "readFile":
                // ReadWrite: the game keeps its logs open while it runs
                using (var s = new FileStream(Only(a[0], ".json", ".log"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(s, Encoding.UTF8))
                    return r.ReadToEnd();
            case "writeFile":
                File.WriteAllText(Only(a[0], ".json"), a[1]);
                return true;
            case "copyFile":
                File.Copy(Only(a[0], ".json"), Only(a[1], ".json"), true);
                return true;
            case "mkdir":
                Directory.CreateDirectory(Full(a[0]));
                return true;
            case "save":
                var path = AskSavePath(a[0]);
                if (path == null) return false;
                File.WriteAllText(path, a[1]);
                return true;
        }
        throw new InvalidOperationException("Action inconnue : " + op);
    }

    static string Full(string path)
    {
        if (path.StartsWith("~"))
            path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + path.Substring(1);
        return Path.GetFullPath(path);
    }

    static string Only(string path, params string[] extensions)
    {
        var full = Full(path);
        if (!extensions.Contains(Path.GetExtension(full).ToLowerInvariant()))
            throw new UnauthorizedAccessException("Type de fichier refusé : " + Path.GetFileName(full));
        return full;
    }
}
