using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace VillaSetup
{
    internal static class Checks
    {
        static void Require(bool ok, string name) { if (!ok) throw new Exception(name); }
        static void Reject(Action run, string name)
        {
            try { run(); }
            catch (InvalidDataException) { return; }
            catch (IOException) { return; }
            throw new Exception(name);
        }
        [STAThread] static void Main(string[] args)
        {
            Require(Install.KeepNewerViewer("1.0.0-preview.6") && Install.KeepNewerViewer("1.0.0") &&
                !Install.KeepNewerViewer("1.0.0-preview.5") && !Install.KeepNewerViewer(null), "prevent viewer downgrade");
            foreach (var old in new[] {
                "FDA76A306792FA35AB5C93ECAD4724853433FE4CA57633CA3D19FEA28CC121EF",
                "A5928E467828660D9B7032A6A2B53E49D79634E3323816FD95863D8854FD4A48",
                "46BE439CA113F6F71CF472271F4B58E8AE1D2C1A2BB480D3794B72A024B33733",
                "E01116882C1824DEEF2E7DD91B34FC7967E9B96AD6CF8D910EEADFD74912F0D9",
            })
            {
                Require(Install.CanChangeViewer(old, false), "upgrade older viewer");
                Require(!Install.CanChangeViewer(old, true), "preserve older viewer on uninstall");
            }
            Require(!Install.CanChangeViewer(new string('F', 64), false), "preserve unknown viewer");
            string root = Path.Combine(Path.GetTempPath(), "VillaSetup-" + Guid.NewGuid().ToString("N"));
            var plan = new Install
            {
                Home = root, Menu = Path.Combine(root, "Start"), Login = Path.Combine(root, "Login"),
                Desk = Path.Combine(root, "Desktop"), Game = Path.Combine(root, "Game"), Mod = true,
                Download = url => Task.FromResult(File.ReadAllBytes(Path.Combine(args[0], new Uri(url).Segments.Last())))
            };
            if (args[0] == "online") plan.Download = new Install().Download;
            void Apply() => plan.Apply().GetAwaiter().GetResult();
            string mod = Path.Combine(plan.Game, Install.Plugin);
            string loader = Path.Combine(plan.Game, "winhttp.dll");
            string link = Path.Combine(plan.Login, Install.LinkName);
            try
            {
                Reject(Apply, "wrong game");
                Directory.CreateDirectory(Path.Combine(plan.Game, "HornyVilla_Data", "StreamingAssets", "Standalone"));
                File.WriteAllText(Path.Combine(plan.Game, "HornyVilla.exe"), "");
                plan.Running = name => name == "HornyVilla";
                Reject(Apply, "game running");
                plan.Running = name => false;
                File.WriteAllText(loader, "another loader");
                Reject(Apply, "loader conflict");
                Require(File.ReadAllText(loader) == "another loader" && !File.Exists(mod) &&
                    !File.Exists(Path.Combine(plan.Game, "doorstop_config.ini")), "loader rollback");
                File.Delete(loader);
                var fetch = plan.Download;
                plan.Download = url => Task.FromResult(new byte[1]);
                Reject(Apply, "checksum");
                plan.Download = fetch;
                Apply();
                Require(File.Exists(mod) && File.Exists(loader) && !File.Exists(plan.Exe), "mod only");
                var installed = Changes.Hash(File.ReadAllBytes(mod));
                File.WriteAllText(mod, "changed");
                plan.Remove = true;
                Reject(Apply, "modified mod");
                plan.Remove = false;
                plan.Download = url => throw new Exception("unexpected download");
                Apply();
                Require(installed == Changes.Hash(File.ReadAllBytes(mod)), "repair");
                plan.Download = fetch;
                plan.Mod = false;
                plan.Pets = plan.Startup = plan.Desktop = true;
                Apply();
                Require(File.Exists(link) && File.Exists(plan.Exe), "viewer only");
                var shell = Install.Shell();
                var shortcut = shell.CreateShortcut(link);
                Require(shortcut.TargetPath == plan.Exe && shortcut.WorkingDirectory == Path.GetDirectoryName(plan.Exe), "startup target");
                Require(shell.CreateShortcut(Path.Combine(plan.Desk, Install.LinkName)).Arguments == Install.Arguments, "desktop mode");
                Require(shortcut.Arguments == (Install.Arguments + " --startup").Trim(), "startup mode");
                string newer = Environment.GetEnvironmentVariable("VILLATOOLS_TEST_VIEWER");
                if (!string.IsNullOrEmpty(newer))
                {
                    byte[] original = File.ReadAllBytes(plan.Exe);
                    File.Copy(newer, plan.Exe, true);
                    plan.Download = url => throw new Exception("unexpected downgrade");
                    Apply();
                    Require(System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(plan.Exe), File.ReadAllBytes(newer)), "preserve newer viewer");
                    plan.Remove = true;
                    Reject(Apply, "remove newer viewer");
                    File.WriteAllBytes(plan.Exe, original);
                    plan.Download = fetch;
                }
                plan.Remove = true;
                Apply();
                Require(!File.Exists(plan.Exe) && !File.Exists(link) && File.Exists(mod), "remove viewer");
                plan.Mod = true;
                plan.Remove = false;
                Apply();
                Require(File.Exists(mod) && File.Exists(plan.Exe), "both");
                plan.Remove = true;
                Apply();
                Require(!File.Exists(mod) && !File.Exists(plan.Exe) && File.Exists(loader), "remove both");
                Console.WriteLine("Isolated setup checks passed.");
            }
            finally
            {
                if (Directory.Exists(root) && Path.GetDirectoryName(Path.GetFullPath(root)) == Path.GetTempPath().TrimEnd('\\'))
                    Directory.Delete(root, true);
            }
        }
    }
}
