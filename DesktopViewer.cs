using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace HornyVillaPatches;

internal static class DesktopViewer
{
    private const string ReleaseHash = "FDA76A306792FA35AB5C93ECAD4724853433FE4CA57633CA3D19FEA28CC121EF";
    private static string Folder => Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "Programs", "ScreenFamiliars");
    private static string Viewer => Path.Combine(Folder, "ScreenFamiliars.exe");
    internal static bool Installed => File.Exists(Viewer);

    // Gallery model IDs match the bundle folders. A skin comparison's title
    // belongs to its last model, never the original on the left.
    private static string Labels(System.Collections.Generic.IEnumerable<PanelData.Row> rows)
    {
        var labels = new System.Text.StringBuilder();
        foreach (var media in rows.Select(row => row.Media))
        {
            if (media == null || media.Models.Length == 0) continue;
            int id = media.Models[media.Models.Length - 1];
            if (id <= 0 || string.IsNullOrWhiteSpace(media.Title)) continue;
            string title = media.Title.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
            labels.Append(id.ToString(CultureInfo.InvariantCulture)).Append('\t').AppendLine(title);
        }
        return labels.ToString();
    }

    internal static void ShareNames(System.Collections.Generic.IEnumerable<PanelData.Row> rows)
    {
        try
        {
            if (!Installed) return;
            string content = Labels(rows);
            if (content.Length == 0) return;
            string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScreenFamiliars");
            Directory.CreateDirectory(home);
            string path = Path.Combine(home, "villa-names.tsv");
            if (File.Exists(path) && new FileInfo(path).Length < 1048576 && File.ReadAllText(path) == content) return;
            File.WriteAllText(path, content);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            Plugin.Trace("ScreenFamiliars labels unavailable. " + ex.Message);
        }
    }

    internal static void Open(int model)
    {
        if (model <= 0) throw new ArgumentOutOfRangeException(nameof(model));
        using var input = File.OpenRead(Viewer);
        using var digest = SHA256.Create();
        if (BitConverter.ToString(digest.ComputeHash(input)).Replace("-", "") != ReleaseHash)
            throw new InvalidOperationException("Use the matching ScreenFamiliars preview from Setup.");
        string arguments = "--villa " + model.ToString(CultureInfo.InvariantCulture);
        using var process = Process.Start(new ProcessStartInfo(Viewer, arguments)
        {
            UseShellExecute = false,
            WorkingDirectory = Folder
        });
    }
}
