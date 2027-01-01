using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Reflection;
using System.Windows.Forms;

// No executable payload or administrative helpers are linked into this probe.
internal static class LanFirewall
{
    internal static string Add(Plan plan, IPAddress address) { throw new InvalidOperationException("Unexpected firewall request"); }
}

internal sealed class UninstallDialog : IDisposable
{
    internal UninstallDialog(Plan plan, string desktop) { throw new InvalidOperationException("Unexpected removal request"); }
    internal bool Removed { get { return false; } }
    internal void ShowDialog(Form owner) { throw new InvalidOperationException("Unexpected dialog"); }
    public void Dispose() { }
}

internal static class SetupUiTests
{
    private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    private static int checks;

    private static void Check(bool ok, string step)
    {
        if (!ok) throw new InvalidOperationException(step);
        checks++;
    }

    private static T Field<T>(Setup form, string name)
    {
        return (T)typeof(Setup).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
    }

    // Control.Visible also checks the parent. Inspect the local WinForms visibility bit
    // so the top-level window never has to be shown, even while capturing a preview.
    private static bool Shown(Control control)
    {
        return (bool)typeof(Control).GetMethod("GetState", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(control, new object[] { 2 });
    }

    private static void Capture(Setup form, string file)
    {
        using (var image = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
        {
            using (var g = Graphics.FromImage(image)) g.Clear(form.BackColor);
            foreach (Control control in form.Controls)
                if (Shown(control)) control.DrawToBitmap(image, control.Bounds);
            image.Save(Path.Combine(Root, file), ImageFormat.Png);
        }
    }

    private static string Fixture(string build, bool portable)
    {
        string folder = Path.Combine(Root, portable ? "Portable" : build);
        string data = Directory.CreateDirectory(Path.Combine(portable ? folder : Path.Combine(folder, "Game"), "LunarArena_Data")).FullName;
        File.WriteAllText(Path.Combine(data, "app.info"), "Lunar Arena Project\nLunar Arena\n");
        File.WriteAllText(Path.Combine(data, "boot.config"), "build-guid=" + build);
        return folder;
    }

    private static IEnumerable<KeyValuePair<string, string>> InterruptedFiles(string target, string stage)
    {
        string first = Path.Combine(target, "first");
        yield return new KeyValuePair<string, string>(first, Path.Combine(stage, "replacement"));
        Check(File.ReadAllText(first) == "new", "First file was actually replaced");
        // The second move fails only after the previous target has been backed up.
        yield return new KeyValuePair<string, string>(Path.Combine(target, "second"), Path.Combine(stage, "missing"));
    }

    private static void CheckRollback()
    {
        string target = Directory.CreateDirectory(Path.Combine(Root, "target")).FullName;
        string stage = Directory.CreateDirectory(Path.Combine(Root, "stage")).FullName;
        string first = Path.Combine(target, "first"), second = Path.Combine(target, "second");
        var old = new byte[] { 0, 7, 255 };
        File.WriteAllBytes(first, old);
        File.WriteAllText(second, "unchanged");
        File.WriteAllText(Path.Combine(stage, "replacement"), "new");
        bool retained = false, failed = false;
        try { Package.ApplyStagedFiles(target, stage, InterruptedFiles(target, stage), ref retained); }
        catch (FileNotFoundException) { failed = true; }
        Check(failed && !retained && System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(first), old) &&
            File.ReadAllText(second) == "unchanged", "Rollback after a partial replacement");
    }

    private static void CheckOptions(Setup form, string root, bool shortcut = false, string ip = null)
    {
        Plan plan;
        IPAddress network;
        bool desktop;
        bool allowed = form.TryGetInstallOptions(out plan, out network, out desktop);
        if (root == null) Check(!allowed, "Invalid choices accepted");
        else Check(allowed && plan.Root == root && desktop == shortcut &&
            (network == null ? null : network.ToString()) == ip, "Final installation choices");
    }

    private static void Exercise(bool capture)
    {
        string desktop = Path.Combine(Root, "Desktop");
        // Keep the example locations short enough to read in the optional captures.
        string parent = capture ? Path.GetDirectoryName(Root.TrimEnd(Path.DirectorySeparatorChar)) : Root;
        string target = Path.Combine(parent, "Lunar Arena");
        string custom = Path.Combine(parent, "Custom & Ω");
        if (Directory.Exists(target) || Directory.Exists(custom) || File.Exists(target) || File.Exists(custom))
            throw new IOException("Choose a scratch folder without existing sample locations");
        int scans = 0;
        using (var form = new Setup(desktop, target, delegate {
            scans++;
            return new[] {
                new Setup.NetworkChoice { Name = "Example LAN", Address = IPAddress.Parse("192.168.9.4") },
                new Setup.NetworkChoice { Name = "Public", Address = IPAddress.Parse("192.0.2.4") },
                new Setup.NetworkChoice { Name = "Loopback", Address = IPAddress.Loopback }
            };
        }))
        {
            // Create native controls before selecting an adapter. No form is shown or activated.
            var controls = new Control[form.Controls.Count];
            form.Controls.CopyTo(controls, 0);
            foreach (var control in controls) { var handle = control.Handle; }
            var express = Field<RadioButton>(form, "express");
            var expert = Field<RadioButton>(form, "expert");
            var path = Field<TextBox>(form, "path");
            var browse = Field<Button>(form, "browse");
            var lan = Field<CheckBox>(form, "lan");
            var networks = Field<ComboBox>(form, "networks");
            var shortcut = Field<CheckBox>(form, "desktop");
            var remove = Field<Button>(form, "remove");
            var primary = Field<Button>(form, "primary");
            Check(!form.Visible && Shown(express) && Shown(expert) && express.Checked && !expert.Checked, "Express default");
            Check(path.Text == target && !Shown(path) && !Shown(browse) && !path.Enabled && !browse.Enabled, "Express path");
            Check(Shown(shortcut) && shortcut.Enabled && !shortcut.Checked, "Optional desktop shortcut");
            Check(!Shown(lan) && !Shown(networks) && !lan.Enabled && !networks.Enabled && !lan.Checked, "Express hides LAN");
            Check(primary.Enabled && primary.Text == "Install" && form.AcceptButton == primary && !Shown(remove), "New installation plan");
            CheckOptions(form, target);
            if (capture) Capture(form, "Express.png");
            shortcut.Checked = true;
            expert.Checked = true;
            Check(!express.Checked && Shown(path) && Shown(browse) && path.Enabled && browse.Enabled, "Expert path");
            Check(Shown(lan) && lan.Enabled && !lan.Checked && !Shown(networks) && scans == 0, "LAN requires opt-in");
            path.Text = "relative";
            Check(!primary.Enabled && !lan.Enabled && Field<Plan>(form, "selected") == null, "Reject relative paths");
            CheckOptions(form, null);
            path.Text = Path.Combine(Root, new string('x', 136));
            CheckOptions(form, null);
            path.Text = custom;
            Check(primary.Enabled && lan.Enabled && Field<Plan>(form, "selected").Root == custom, "Custom target");
            CheckOptions(form, custom, true);
            if (capture) Capture(form, "Expert.png");
            lan.Checked = true;
            Check(scans == 1 && Shown(networks) && networks.Enabled && networks.Items.Count == 2 &&
                networks.SelectedIndex == 0, "Only private IPv4 choices, no automatic selection");
            CheckOptions(form, null);
            networks.SelectedIndex = 1;
            Check(((Setup.NetworkChoice)networks.SelectedItem).Address.Equals(IPAddress.Parse("192.168.9.4")) &&
                networks.Text.Contains("Example LAN"), "Selected adapter");
            CheckOptions(form, custom, true, "192.168.9.4");
            express.Checked = true;
            CheckOptions(form, target, true);
            Check(!expert.Checked && path.Text == target && Field<Plan>(form, "selected").Root == target, "Restore default target");
            Check(!Shown(path) && !Shown(lan) && !lan.Checked && !Shown(networks) && networks.SelectedIndex == -1 &&
                networks.Items.Count == 0 && !networks.Enabled && shortcut.Checked, "Clear LAN, preserve shortcut");
            expert.Checked = true;
            Check(path.Text == target && !lan.Checked && !Shown(networks) && scans == 1, "Do not revive expert selections");
            string installed = Fixture("test", false);
            path.Text = installed;
            Check(primary.Text == "Reinstall" && primary.Enabled && Shown(remove), "Matching installation");
            using (var repair = new Setup(desktop, installed, delegate { throw new Exception("Unexpected adapter scan"); }))
            {
                Check(Field<RadioButton>(repair, "express").Checked && Shown(Field<Button>(repair, "remove")) &&
                    Field<Button>(repair, "primary").Text == "Reinstall", "Repair is also available in Express");
            }
            path.Text = Fixture("previous", false);
            Check(primary.Text == "Update" && primary.Enabled && !Shown(remove), "Upgrade path");
            lan.Checked = true;
            networks.SelectedIndex = 1;
            path.Text = Fixture("test", true);
            Check(primary.Enabled && !Shown(remove) && !lan.Enabled && !lan.Checked, "Portable path cannot request LAN");
            Check(!Shown(networks) && !networks.Enabled && networks.Items.Count == 0, "Portable plan cleared the adapter");
            path.Text = Fixture("future", false);
            Check(!primary.Enabled && !lan.Enabled && !Shown(remove), "Prevent downgrades");
            CheckOptions(form, null);
            express.Checked = true;
            Check(primary.Enabled && primary.Text == "Install" && !Shown(remove) && scans == 2, "Restore fresh plan");
            Check(!form.Visible && !Directory.Exists(desktop) && !Directory.Exists(target) && !Directory.Exists(custom) &&
                Registry.Setup.ValueCount == 0, "No installation side effects");
        }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            Release.Version = args[0];
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            CheckRollback();
            Exercise(bool.Parse(args[1]));
            Console.WriteLine("SETUP UI OK: " + checks + " checks, hidden form, synthetic paths and adapters");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
