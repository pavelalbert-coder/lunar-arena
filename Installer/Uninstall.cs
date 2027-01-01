using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class UninstallDialog : Form
{
    private readonly Plan plan;
    private readonly string desktop;
    private readonly RadioButton keep, erase;
    private readonly Button cancel, remove;
    private readonly Label status;
    private bool busy;
    internal bool Removed { get; private set; }

#if UNINSTALLER
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            string exe = Application.ExecutablePath;
            var target = Package.Inspect(Path.GetDirectoryName(exe));
            if (!target.CanRemove || !String.Equals(exe, Path.Combine(target.Root, "Uninstall.exe"), StringComparison.OrdinalIgnoreCase))
                throw new IOException("Run Uninstall.exe from the matching Lunar Arena installation.");
            Package.EnsureLocalPath(target.Root, exe);
            Environment.CurrentDirectory = Environment.SystemDirectory;
            Application.Run(new UninstallDialog(target, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)));
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Cannot uninstall Lunar Arena", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
#endif

    internal UninstallDialog(Plan target, string desktopFolder)
    {
        plan = target;
        desktop = desktopFolder;
        Text = "Uninstall Lunar Arena " + Release.Version;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        BackColor = Color.FromArgb(6, 16, 29);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(596, 390);
        var blue = Color.FromArgb(78, 223, 247);
        var panel = Color.FromArgb(23, 41, 58);
        Controls.Add(new Label { Left = 24, Top = 18, Width = 548, Height = 32, ForeColor = blue,
            Font = new Font(Font.FontFamily, 15, FontStyle.Bold), Text = "Remove Lunar Arena?" });
        Controls.Add(new TextBox { Left = 26, Top = 58, Width = 544, ReadOnly = true, TabStop = false,
            BorderStyle = BorderStyle.None, BackColor = BackColor, ForeColor = ForeColor, Text = plan.Root });
        keep = new RadioButton { Left = 26, Top = 98, Width = 544, Height = 26, Checked = true,
            Text = "Uninstall and keep my data" };
        Controls.Add(new Label { Left = 46, Top = 128, Width = 522, Height = 28,
            Text = "Keep all profiles, history and settings for the next install." });
        erase = new RadioButton { Left = 26, Top = 162, Width = 544, Height = 26,
            ForeColor = Color.FromArgb(255, 175, 27), Text = "Uninstall and permanently delete my data" };
        Controls.Add(new Label { Left = 46, Top = 192, Width = 522, Height = 68,
            Text = "Delete all profiles, history, save backups, settings and player logs for this Windows account. " +
                "This also affects other installations and portable copies." });
        status = new Label { Left = 26, Top = 262, Width = 544, Height = 66, UseMnemonic = false,
            Text = "Close the game first. Both options remove matching shortcuts and Setup LAN rules (admin approval may be needed). Modified and unrelated files are kept." };
        cancel = new Button { Left = 262, Top = 334, Width = 126, Height = 36, Text = "Cancel", BackColor = panel };
        remove = new Button { Left = 400, Top = 334, Width = 170, Height = 36, Text = "Uninstall", BackColor = panel };
        Controls.AddRange(new Control[] { keep, erase, status, cancel, remove });
        AcceptButton = CancelButton = cancel;
        cancel.Click += delegate { Close(); };
        erase.CheckedChanged += delegate { remove.Text = erase.Checked ? "Uninstall and delete" : "Uninstall"; };
        remove.Click += Confirm;
        FormClosing += delegate(object sender, FormClosingEventArgs e) { e.Cancel = busy; };
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
    }

    private async void Confirm(object sender, EventArgs args)
    {
        if (busy || Removed) return;
        bool purge = erase.Checked;
        if (purge && MessageBox.Show(this,
            "Permanently delete all Lunar Arena profiles, history, save backups, settings and player logs for this Windows account?\n\n" +
            "Portable copies share this data. This cannot be undone.", "Confirm permanent deletion",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        busy = true;
        keep.Enabled = erase.Enabled = cancel.Enabled = remove.Enabled = false;
        status.Text = "Checking installed files and removing Lunar Arena…";
        try
        {
            var result = await Task.Run(delegate
            {
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string summary = Removal.Run(plan, desktop, purge, profile);
                if (!LanFirewall.Remove(plan)) summary += " Check remaining Setup rules in Windows Firewall.";
                return summary;
            });
            Removed = true;
            remove.Visible = false;
            cancel.Text = "Close";
            status.Text = result;
        }
        catch (Exception ex)
        {
            status.Text = "Uninstall stopped. " + ex.Message;
            keep.Enabled = erase.Enabled = remove.Enabled = true;
        }
        finally { cancel.Enabled = true; busy = false; }
    }
}

internal static class Removal
{
    private const string Publisher = @"Software\Lunar Arena Project";
    private const string Preferences = Publisher + @"\Lunar Arena";
    private static readonly Regex Slot = new Regex(
        @"\Aplayer-[1-8]\.json(?:\.lock|\.[a-f0-9]{32}\.(?:bak|tmp))?\z", RegexOptions.CultureInvariant);

    internal static string Run(Plan plan, string desktop, bool purge, string profile)
    {
        var held = new List<FileStream>();
        var warnings = new List<string>();
        string data = null;
        try
        {
            // Hold the save files through removal. A live slot owner must stop the operation before any changes.
            if (purge)
            {
                if (String.IsNullOrEmpty(profile)) throw new IOException("Windows profile unavailable.");
                data = Path.Combine(profile, @"AppData\LocalLow\Lunar Arena Project\Lunar Arena");
                string saves = Path.Combine(data, "Saves");
                Package.EnsureLocalPath(profile, saves);
                if (Directory.Exists(saves))
                    foreach (string file in Directory.GetFiles(saves))
                        if (Slot.IsMatch(Path.GetFileName(file))) Hold(data, file, held);
                foreach (string name in new[] { "Player.log", "Player-prev.log" })
                    Hold(data, Path.Combine(data, name), held);
                using (var key = Registry.CurrentUser.OpenSubKey(Preferences, true))
                    if (key != null && key.SubKeyCount != 0)
                        throw new IOException("Unexpected subkeys in game preferences. No files removed.");
            }
            if (!Package.Remove(plan)) warnings.Add("Modified files kept.");
            if (purge)
            {
                try
                {
                    foreach (var file in held)
                    {
                        Package.EnsureLocalPath(data, file.Name);
                        File.Delete(file.Name);
                    }
                    Registry.CurrentUser.DeleteSubKey(Preferences, false);
                }
                catch (Exception ex) { warnings.Add("Data removal incomplete. " + ex.Message); }
            }
        }
        finally { foreach (var file in held) file.Dispose(); }

        if (purge)
        {
            RemoveEmpty(Path.Combine(data, "Saves"));
            RemoveEmpty(data);
            RemoveEmpty(Path.GetDirectoryName(data));
        }
        foreach (string folder in new[] { plan.Root, desktop })
            try { Package.RemoveLink(folder, plan); } catch (Exception) { warnings.Add("Check shortcuts."); }
        try
        {
            Package.Forget(plan);
            if (purge) RemoveEmptyPublisherKey();
        }
        catch (Exception) { warnings.Add("Check Setup settings."); }
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string defaultRoot = Path.Combine(programs, @"Programs\Lunar Arena Project\Lunar Arena");
        bool defaultLocation = String.Equals(defaultRoot, plan.Root, StringComparison.OrdinalIgnoreCase);
#if UNINSTALLER
        try { DeleteAfterExit(plan.Root, defaultLocation).Dispose(); }
        catch (Exception) { warnings.Add("Delete Uninstall.exe after closing."); }
#else
        RemoveEmpty(plan.Root);
        if (defaultLocation) RemoveEmpty(Path.GetDirectoryName(plan.Root));
#endif
        string summary = purge ? "Uninstalled." : "Uninstalled. Profiles and settings kept.";
        if (purge && warnings.Count == 0) summary += " Player data deleted.";
        return summary + " " + (warnings.Count == 0 ? "Close to finish." : String.Join(" ", warnings));
    }

    private static void RemoveEmptyPublisherKey()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(Publisher))
            if (key == null || key.SubKeyCount != 0 || key.ValueCount != 0) return;
        Registry.CurrentUser.DeleteSubKey(Publisher, false);
    }

    private static void Hold(string data, string file, List<FileStream> held)
    {
        Package.EnsureLocalPath(data, file);
        if (!File.Exists(file)) return;
        if ((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0)
            throw new IOException("Read-only player data. No files removed.");
        try { held.Add(File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Delete)); }
        catch (IOException) { throw new IOException("Player data in use. Close all copies and try again."); }
    }

    private static void RemoveEmpty(string folder)
    {
        try
        {
            Package.EnsureLocalPath(Path.GetDirectoryName(folder), folder);
            if (Directory.Exists(folder)) Directory.Delete(folder);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

#if UNINSTALLER
    // Windows keeps the running image locked. Only the exact EXE may be removed after its process exits.
    private static Process DeleteAfterExit(string root, bool defaultLocation)
    {
        string exe = Path.Combine(root, "Uninstall.exe");
        Package.EnsureLocalPath(root, exe);
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory,
            Arguments = @"-NoProfile -NonInteractive -Command ""$ErrorActionPreference='Stop';
                $owner=Get-Process -Id $env:LunarOwner -ErrorAction SilentlyContinue;
                if ($owner) { $owner.WaitForExit() };
                $root=$env:LunarRoot;
                $exe=[IO.Path]::Combine($root,'Uninstall.exe');
                for ($p=$exe; $p; $p=[IO.Path]::GetDirectoryName($p)) {
                    if ([IO.File]::GetAttributes($p) -band [IO.FileAttributes]::ReparsePoint) { exit 1 }
                };
                $sha=[Security.Cryptography.SHA256]::Create();
                $hash=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($exe))).Replace('-','');
                if ($hash -ne $env:LunarHash) { exit 1 };
                [IO.File]::Delete($exe);
                if (![IO.Directory]::GetFileSystemEntries($root).Length) {
                    [IO.Directory]::Delete($root);
                    $parent=[IO.Path]::GetDirectoryName($root);
                    if ($env:LunarDefault -eq '1' -and ![IO.Directory]::GetFileSystemEntries($parent).Length) {
                        [IO.Directory]::Delete($parent)
                    }
                }"""
        };
        start.EnvironmentVariables["LunarDefault"] = defaultLocation ? "1" : "0";
        start.EnvironmentVariables["LunarRoot"] = root;
        start.EnvironmentVariables["LunarOwner"] = Process.GetCurrentProcess().Id.ToString();
        using (var sha = SHA256.Create())
        using (var file = File.OpenRead(exe))
            start.EnvironmentVariables["LunarHash"] = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
        return Process.Start(start);
    }
#endif
}
