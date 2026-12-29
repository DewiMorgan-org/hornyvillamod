using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace VillaSetup
{
    internal sealed class Changes
    {
        readonly Stack<Action> undo = new Stack<Action>();
        readonly string backup;
        internal Changes(string home)
        {
            backup = Path.Combine(home, "VillaTools", "Backups", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        }

        internal static string Hash(byte[] bytes)
        {
            using (var algorithm = SHA256.Create())
                return BitConverter.ToString(algorithm.ComputeHash(bytes)).Replace("-", "");
        }

        internal void Write(string path, byte[] bytes, bool replace)
        {
            var folder = Path.GetDirectoryName(path);
            Directory.CreateDirectory(folder);
            bool exists = File.Exists(path);
            if (!exists && bytes == null) return;
            if (exists)
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Unexpected linked file " + path);
                if (bytes != null && Hash(File.ReadAllBytes(path)) == Hash(bytes)) return;
                if (!replace) throw new IOException("Conflicting file. Left unchanged " + path);
                Directory.CreateDirectory(backup);
                string previous = Path.Combine(backup, undo.Count + "-" + Path.GetFileName(path));
                File.Copy(path, previous);
                undo.Push(() => File.Copy(previous, path, true));
            }
            string temp = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                if (bytes == null) { File.Delete(path); return; }
                File.WriteAllBytes(temp, bytes);
                if (exists) File.Replace(temp, path, null);
                else
                {
                    File.Move(temp, path);
                    undo.Push(() => File.Delete(path));
                }
                if (Hash(File.ReadAllBytes(path)) != Hash(bytes)) throw new IOException("Verification failed " + path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal void Rollback()
        {
            var failures = new List<Exception>();
            while (undo.Count > 0)
                try { undo.Pop()(); }
                catch (Exception e) { failures.Add(e); }
            if (failures.Count > 0) throw new AggregateException("Recovery incomplete. Check " + backup, failures);
        }
    }

    // Dispatch IDs from Windows Script Host's wshom type library.
    [ComImport, Guid("41904400-BE18-11D3-A28B-00104BD35090"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    internal interface IWshShell3
    {
        [DispId(1002)] IWshShortcut CreateShortcut(string path);
    }

    [ComImport, Guid("F935DC23-1CF0-11D0-ADB9-00C04FD58A0B"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    internal interface IWshShortcut
    {
        [DispId(1000)] string Arguments { get; set; }
        [DispId(1005)] string TargetPath { get; set; }
        [DispId(1007)] string WorkingDirectory { get; set; }
        [DispId(2001)] void Save();
    }

    internal sealed class Install
    {
        internal static IWshShell3 Shell() =>
            (IWshShell3)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));

        internal const string Viewer = "ScreenFamiliars.exe";
        internal const string Plugin = @"BepInEx\plugins\HornyVillaPatches\HornyVillaPatches.dll";
        const string ViewerVersion = "1.0.0-preview.5";
        const string ViewerUrl = "https://github.com/DewiMorgan-org/ScreenFamiliars/releases/download/v" + ViewerVersion + "/ScreenFamiliars.exe";
        const string ViewerHash = "5DC419646E10673A92196686E44EA3AFEA0B4B27C3D174774614A5E77C514BB4";
        internal static bool KeepNewerViewer(string version) =>
            DesktopUpdates.ReleaseVersion.Parse(version) is Version installed &&
            installed > DesktopUpdates.ReleaseVersion.Parse(ViewerVersion);

        internal static bool CanChangeViewer(string installed, bool remove)
        {
            if (installed == null || installed == ViewerHash) return true;
            // Only upgrade known earlier releases. Removal requires a matching installer.
            return !remove && (installed == "FDA76A306792FA35AB5C93ECAD4724853433FE4CA57633CA3D19FEA28CC121EF" ||
                               installed == "A5928E467828660D9B7032A6A2B53E49D79634E3323816FD95863D8854FD4A48" ||
                               installed == "46BE439CA113F6F71CF472271F4B58E8AE1D2C1A2BB480D3794B72A024B33733" ||
                               installed == "E01116882C1824DEEF2E7DD91B34FC7967E9B96AD6CF8D910EEADFD74912F0D9");
        }
        const string LoaderUrl = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip";
        const string LoaderHash = "82F9878551030F54657792C0740D9D51A09500EEAE1FBA21106B0C441E6732C4";
        internal const string Arguments = "";
        internal const string LinkName = "ScreenFamiliars.lnk";
        internal string Game;
        internal bool Mod, Pets, Desktop, Startup, Remove;
        internal string Home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal string Menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        internal string Desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        internal string Login = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        internal string Exe => Path.Combine(Home, "Programs", "ScreenFamiliars", Viewer);
        internal Func<string, Task<byte[]>> Download = Fetch;
        internal Action<string> Status = s => { };
        internal Func<string, bool> Running = name => Process.GetProcessesByName(name).Length > 0;

        static async Task<byte[]> Fetch(string url)
        {
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
            using (var client = new HttpClient { MaxResponseContentBufferSize = 16 * 1024 * 1024 })
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("VillaToolsSetup/1.0");
                return await client.GetByteArrayAsync(url);
            }
        }

        async Task<byte[]> Verified(string url, string expected)
        {
            var bytes = await Download(url);
            if (Changes.Hash(bytes) != expected) throw new InvalidDataException("Download verification failed for " + url);
            return bytes;
        }

        static byte[] Read(Stream source)
        {
            using (source)
            using (var target = new MemoryStream()) { source.CopyTo(target); return target.ToArray(); }
        }

        static void Extract(Changes changes, string root, byte[] archive)
        {
            // Only the official, digest-verified archive reaches this point.
            using (var zip = new ZipArchive(new MemoryStream(archive)))
            foreach (var entry in zip.Entries)
            {
                string name = entry.FullName;
                if (entry.Name.Length == 0 || name == "changelog.txt") continue;
                if (!(name.StartsWith("BepInEx/core/", StringComparison.Ordinal) ||
                    name == ".doorstop_version" || name == "doorstop_config.ini" || name == "winhttp.dll")
                    || name.Contains("..") || name.Contains("\\") || name.Contains(":"))
                    throw new InvalidDataException("Unexpected archive member " + name);
                changes.Write(Path.Combine(root, name), Read(entry.Open()), false);
            }
        }

        void Link(Changes changes, string folder, bool selected, bool startup = false)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new IOException("Windows shortcut directory is unavailable.");
            string path = Path.Combine(folder, LinkName);
            if (!selected && !File.Exists(path)) return;
            var shell = Shell();
            if (File.Exists(path))
            {
                var current = shell.CreateShortcut(path);
                if (!string.Equals(current.TargetPath, Exe, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Unrelated shortcut found " + path);
            }
            if (!selected) { changes.Write(path, null, true); return; }
            string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".lnk");
            try
            {
                var link = shell.CreateShortcut(temp);
                link.TargetPath = Exe;
                link.Arguments = (Arguments + (startup ? " --startup" : "")).Trim();
                link.WorkingDirectory = Path.GetDirectoryName(Exe);
                link.Save();
                changes.Write(path, File.ReadAllBytes(temp), true);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        bool NeedsLoader()
        {
            string core = Path.Combine(Game, "BepInEx", "core", "BepInEx.dll");
            if (!File.Exists(core)) return true;
            if (AssemblyName.GetAssemblyName(core).Version.Major != 5 ||
                !File.Exists(Path.Combine(Game, "winhttp.dll")) ||
                !File.Exists(Path.Combine(Game, "doorstop_config.ini")) ||
                !File.Exists(Path.Combine(Game, "BepInEx", "core", "0Harmony.dll")))
                throw new InvalidDataException("Existing BepInEx installation is incomplete or incompatible. Check BepInEx 5 x64 first.");
            return false;
        }

        internal async Task Apply()
        {
            if (!Mod && !Pets) throw new InvalidOperationException("Select at least one component.");
            if (Mod && (string.IsNullOrWhiteSpace(Game) || !Path.IsPathRooted(Game) || !Steam.Valid(Game, "HornyVilla")))
                throw new DirectoryNotFoundException("Choose the game folder containing HornyVilla.exe.");
            if (Mod) Game = Path.GetFullPath(Game);
            byte[] loader = null, app = null;
            if (Mod && !Remove && NeedsLoader())
            {
                Status("Downloading and verifying BepInEx 5 x64…");
                loader = await Verified(LoaderUrl, LoaderHash);
            }
            bool preserve = Pets && !Remove && KeepNewerViewer(DesktopUpdates.ReleaseVersion.ViewerAt(Exe));
            if (Pets && !Remove && !preserve)
            {
                Status("Downloading and verifying ScreenFamiliars…");
                app = await Verified(ViewerUrl, ViewerHash);
            }
            if (Mod && Running("HornyVilla")) throw new IOException("Close Horny Villa before changing the mod.");
            if (Pets && Running("ScreenFamiliars")) throw new IOException("Exit ScreenFamiliars using the tray icon first.");
            var changes = new Changes(Home);
            try
            {
                Status("Applying and checking the selected files…");
                if (Mod)
                {
                    string target = Path.Combine(Game, Plugin);
                    var dll = Read(Assembly.GetExecutingAssembly().GetManifestResourceStream("VillaTools.dll"));
                    if (Remove && File.Exists(target) && Changes.Hash(File.ReadAllBytes(target)) != Changes.Hash(dll))
                        throw new IOException("The installed DLL differs. Use its matching installer to remove it.");
                    if (loader != null) Extract(changes, Game, loader);
                    changes.Write(target, Remove ? null : dll, true);
                }
                if (Pets)
                {
                    string installed = File.Exists(Exe) ? Changes.Hash(File.ReadAllBytes(Exe)) : null;
                    if (!Remove && KeepNewerViewer(DesktopUpdates.ReleaseVersion.ViewerAt(Exe)))
                        Status("Keeping newer ScreenFamiliars.");
                    else
                    {
                        if (preserve || !CanChangeViewer(installed, Remove))
                            throw new IOException("A different viewer is installed. Use its matching installer.");
                        changes.Write(Exe, app, true);
                    }
                    Link(changes, Menu, !Remove);
                    Link(changes, Desk, !Remove && Desktop);
                    Link(changes, Login, !Remove && Startup, true);
                }
            }
            catch { changes.Rollback(); throw; }
        }
    }
}
