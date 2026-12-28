using Microsoft.Win32;
using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// Also compiled by the Windows setup bootstrapper.
internal static class Steam
{
    internal static IEnumerable<string> Libraries()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string key in new[]{@"HKEY_CURRENT_USER\Software\Valve\Steam",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"})
        {
            string root;
            try { root = Registry.GetValue(key, key.Contains("CURRENT_USER") ? "SteamPath" : "InstallPath", null) as string ?? ""; }
            catch (System.Security.SecurityException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
            if (seen.Add(root)) yield return root;
            string file = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            string[] lines;
            try { lines = File.ReadAllLines(file); } catch (IOException) { continue; } catch (UnauthorizedAccessException) { continue; }
            foreach (string line in lines)
            {
                var m = Regex.Match(line, "^\\s*\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                if (!m.Success) continue;
                var lib = m.Groups[1].Value.Replace(@"\\", @"\");
                if (Directory.Exists(lib) && seen.Add(lib)) yield return lib;
            }
        }
    }
    internal static bool Valid(string path, string id)
    {
        return File.Exists(Path.Combine(path, id + ".exe")) && Directory.Exists(Path.Combine(path, id + "_Data", "StreamingAssets", "Standalone"));
    }
    internal static string Find(string app, string id)
    {
        foreach (string lib in Libraries())
        {
            var root = Path.Combine(lib, "steamapps");
            var file = Path.Combine(root, "appmanifest_" + app + ".acf");
            if (!File.Exists(file)) continue;
            string text;
            try { text = File.ReadAllText(file); } catch (IOException) { continue; } catch (UnauthorizedAccessException) { continue; }
            var m = Regex.Match(text, "\"installdir\"\\s+\"([^\"\\\\/:]+)\"", RegexOptions.IgnoreCase);
            if (!m.Success || m.Groups[1].Value == "..") continue;
            var path = Path.Combine(root, "common", m.Groups[1].Value);
            if (Valid(path, id)) return Path.GetFullPath(path);
        }
        return "";
    }
}
