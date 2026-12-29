using System;
using System.IO;
using System.Threading.Tasks;
using DesktopUpdates;
using UnityEngine.UI;

namespace HornyVillaPatches;

internal sealed partial class VillaPanel
{
    private Button updates = null!;
    private bool checking;

    private async Task CheckUpdates()
    {
        if (checking) return;
        checking = true;
        updates.interactable = false;
        Feedback("Checking for updates…");
        try
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "VillaTools", "Updates");
            var v = typeof(Plugin).Assembly.GetName().Version!;
            var mod = FetchUpdate("hornyvillamod", v.ToString(3), root, ReleaseClient.PublicFile, "VillaToolsSetup.exe", "HornyVillaPatches.dll");
            var viewer = FetchUpdate(ReleaseVersion.Viewer, null, root, ReleaseClient.PublicFile, ReleaseVersion.ViewerExe);
            var results = await Task.WhenAll(mod, viewer);
            if (!this) return;
            string Describe(int index)
            {
                var (path, status) = results[index];
                return UiText.T(status) + (path == null ? "" : " " + Path.GetFileName(Path.GetDirectoryName(path)));
            }
            Feedback("Villa Tools · " + Describe(0) + "\nScreenFamiliars · " + Describe(1));
            messageUntil = UnityEngine.Time.unscaledTime + 15f;
            string? one = results[0].path ?? results[1].path;
            if (one == null) return;
            string? target = results[0].path != null && results[1].path != null ? root :
                Path.GetDirectoryName(one);
            if (target != null)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) { Log(ex.Message); if (this) Feedback("Update check failed"); }
        finally { checking = false; if (updates) updates.interactable = true; }
    }

    private static async Task<(string? path, string status)> FetchUpdate(string repository, string? version,
        string root, Func<string, bool, Task<byte[]>> fetch, params string[] names)
    {
        try
        {
            if (version == null)
            {
                if (!DesktopViewer.Installed) return (null, "Not installed");
                version = ReleaseVersion.ViewerAt(DesktopViewer.Viewer);
                if (version == null) return (null, "Unknown version");
            }
            string? path = await Task.Run(() => ReleaseClient.Download(repository, version, root, fetch, names));
            return path == null ? (null, "Up to date") : (path, "Downloaded");
        }
        catch (Exception ex)
        {
            Log(repository + " update: " + ex.GetType().Name);
            return (null, "Update check failed");
        }
    }
}
