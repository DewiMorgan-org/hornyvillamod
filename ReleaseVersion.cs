#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace DesktopUpdates;

// Version.Revision orders our numeric preview tags before the final release.
internal static class ReleaseVersion
{
    internal const string MinimumViewer = "1.0.0-preview.4";
    internal const string Viewer = "ScreenFamiliars";
    internal const string ViewerExe = Viewer + ".exe";

    internal static Version? Parse(string? value)
    {
        if (value == null || value.Length > 64) return null;
        var m = Regex.Match(value, @"\A([0-9]+)\.([0-9]+)\.([0-9]+)(?:-preview\.([0-9]+))?\z",
            RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        if (!m.Success || !int.TryParse(m.Groups[1].Value, out int major) ||
            !int.TryParse(m.Groups[2].Value, out int minor) ||
            !int.TryParse(m.Groups[3].Value, out int patch)) return null;
        int preview = int.MaxValue;
        if (m.Groups[4].Success && (!int.TryParse(m.Groups[4].Value, out preview) ||
            preview == 0 || preview == int.MaxValue)) return null;
        return new Version(major, minor, patch, preview);
    }

    internal static string? ViewerAt(string path)
    {
        if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return null;
        var info = FileVersionInfo.GetVersionInfo(path);
        // The SDK apphost uses the managed filename. The native launcher uses the EXE.
        if (info.ProductName != Viewer ||
            (info.OriginalFilename != ViewerExe && info.OriginalFilename != Viewer + ".dll")) return null;
        return Parse(info.ProductVersion) == null ? null : info.ProductVersion;
    }

    internal static bool Compatible(string? version) =>
        Parse(version) is Version found && found >= Parse(MinimumViewer);
}
