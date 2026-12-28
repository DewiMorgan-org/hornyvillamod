using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;

namespace HornyVillaPatches;

internal static class DesktopViewer
{
    private const string ReleaseHash = "A5928E467828660D9B7032A6A2B53E49D79634E3323816FD95863D8854FD4A48";
    private static string Folder => Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "Programs", "ScreenFamiliars");
    private static string Viewer => Path.Combine(Folder, "ScreenFamiliars.exe");
    internal static bool Installed => File.Exists(Viewer);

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
