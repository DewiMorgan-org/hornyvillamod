using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace VillaSetup
{
    internal sealed class Window : Form
    {
        readonly TextBox path = new TextBox();
        readonly CheckBox mod = Choice("Villa Tools · includes BepInEx 5 if needed", true);
        readonly CheckBox pets = Choice("ScreenFamiliars · optional desktop viewer", false);
        readonly CheckBox desktop = Choice("Desktop shortcut", false);
        readonly CheckBox login = Choice("Start at Windows sign-in", false);
        readonly Label status = new Label();
        readonly Button apply = new Button();
        readonly Button remove = new Button();
        readonly Button browse = new Button();
        bool working;
        static CheckBox Choice(string text, bool value) => new CheckBox { Text = text, Checked = value, AutoSize = true };

        [STAThread] static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Window());
        }

        internal Window()
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Text = "Villa Tools setup";
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(642, 454);
            BackColor = Color.FromArgb(247, 248, 244);
            ForeColor = Color.FromArgb(27, 57, 60);
            void Place(Control c, int x, int y, int width, int height)
            {
                c.SetBounds(x, y, width, height);
                Controls.Add(c);
            }
            Place(new Label { Text = "Choose components", Font = new Font(Font.FontFamily, 17, FontStyle.Bold) }, 24, 18, 570, 40);
            Place(mod, 26, 73, 540, 28);
            path.Text = Steam.Find("2903690", "HornyVilla");
            Place(path, 46, 106, 464, 30);
            browse.Text = "Browse…";
            Place(browse, 519, 103, 99, 32);
            browse.Click += (_, e) =>
            {
                using (var picker = new FolderBrowserDialog { SelectedPath = path.Text, Description = "Folder containing HornyVilla.exe" })
                    if (picker.ShowDialog(this) == DialogResult.OK) path.Text = picker.SelectedPath;
            };
            Place(new Label { Text = "Check the Steam folder above. Close the game before updating the DLL." }, 46, 141, 574, 40);
            Place(pets, 26, 187, 530, 28);
            Place(new Label { Text = "Installs per user with a Start menu shortcut. May display adult artwork." }, 46, 216, 570, 24);
            var runtime = new LinkLabel { Text = "Requires Microsoft .NET 10 Desktop Runtime (x64)" };
            runtime.LinkClicked += (_, e) => System.Diagnostics.Process.Start("https://dotnet.microsoft.com/en-us/download/dotnet/10.0");
            Place(runtime, 46, 243, 555, 26);
            Place(desktop, 46, 278, 210, 25);
            Place(login, 267, 278, 307, 25);
            Place(status, 26, 321, 584, 56);
            remove.Text = "Remove selected";
            apply.Text = "Install or repair";
            apply.FlatStyle = FlatStyle.Flat;
            apply.BackColor = Color.FromArgb(19, 92, 83);
            apply.ForeColor = Color.White;
            Place(remove, 26, 390, 165, 40);
            Place(apply, 424, 390, 194, 40);
            remove.Click += (_, e) => Run(true);
            apply.Click += (_, e) => Run(false);
            pets.CheckedChanged += (_, e) => UpdateChoices();
            mod.CheckedChanged += (_, e) => UpdateChoices();
            FormClosing += (_, e) => e.Cancel = working;
            UpdateChoices();
        }

        void UpdateChoices()
        {
            path.Enabled = browse.Enabled = mod.Checked;
            login.Enabled = desktop.Enabled = pets.Checked;
            remove.Enabled = apply.Enabled = mod.Checked || pets.Checked;
            status.Text = "Only selected components will change. Saves, settings and other mods are kept.";
        }

        async void Run(bool uninstall)
        {
            if (working) return;
            var plan = new Install { Game = path.Text.Trim().Trim('"'), Mod = mod.Checked, Pets = pets.Checked,
                Desktop = desktop.Checked, Startup = login.Checked, Remove = uninstall, Status = s => status.Text = s };
            string details = (uninstall ? "Remove" : "Install or replace") + " the following files?\n";
            if (plan.Mod) details += "\n" + plan.Game + "\\" + Install.Plugin;
            if (plan.Pets) details += "\n" + plan.Exe + "\nScreenFamiliars shortcuts";
            if (MessageBox.Show(this, details, Text, MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            working = true;
            Enabled = false;
            try
            {
                await plan.Apply();
                status.Text = uninstall ? "Removed the selected files. BepInEx and settings were retained." :
                    "Installation verified." + (plan.Mod ? " Open Villa Tools with F8." : "") +
                    (plan.Pets ? " Open ScreenFamiliars from Start." : "");
            }
            catch (Exception ex)
            {
                status.Text = "Setup could not finish. " + ex.Message;
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { Enabled = true; working = false; }
        }
    }
}
