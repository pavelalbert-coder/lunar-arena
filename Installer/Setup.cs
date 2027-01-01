using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class Setup : Form
{
    private readonly RadioButton express = new RadioButton();
    private readonly RadioButton expert = new RadioButton();
    private readonly TextBox path = new TextBox();
    private readonly CheckBox desktop = new CheckBox();
    private readonly CheckBox lan = new CheckBox();
    private readonly ComboBox networks = new ComboBox();
    private readonly ProgressBar bar = new ProgressBar();
    private readonly Label title, message, destination, hint;
    private readonly Button browse, primary, close, remove;
    private readonly string desktopFolder, defaultPath;
    private readonly Func<IEnumerable<NetworkChoice>> adapters;
    private bool busy, installed;
    private readonly Color blue = Color.FromArgb(78, 223, 247);
    private readonly Color gold = Color.FromArgb(255, 175, 27);
    private readonly Color panel = Color.FromArgb(23, 41, 58);

    [STAThread]
    private static void Main()
    {
        System.Threading.Thread.CurrentThread.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Setup());
    }

    private Label Caption(string text, int y, int height, float size, Color color, bool bold)
    {
        var label = new Label { Text = text, AutoSize = false, UseMnemonic = false, ForeColor = color,
            Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular) };
        label.SetBounds(28, y, 584, height);
        Controls.Add(label);
        return label;
    }

    private Button ActionButton(string text, int x, int y, int width, Color color)
    {
        var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 10, FontStyle.Bold), BackColor = color,
            ForeColor = color == gold ? BackColor : Color.White };
        b.SetBounds(x, y, width, 38);
        b.FlatAppearance.BorderSize = 0;
        Controls.Add(b);
        return b;
    }

    private void ModeButton(RadioButton button, string text, int x)
    {
        button.SetBounds(x, 200, 286, 38);
        button.Text = text;
        button.Appearance = Appearance.Button;
        button.TextAlign = ContentAlignment.MiddleCenter;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.CheckedBackColor = Color.FromArgb(21, 51, 73);
        button.FlatAppearance.MouseOverBackColor = panel;
        button.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        button.Cursor = Cursors.Hand;
        Controls.Add(button);
    }

    public Setup() : this(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)) { }

    internal Setup(string desktopFolder) : this(desktopFolder, Package.DefaultPath()) { }

    internal Setup(string desktopFolder, string defaultPath, Func<IEnumerable<NetworkChoice>> adapters = null)
    {
        this.desktopFolder = desktopFolder;
        this.defaultPath = defaultPath;
        this.adapters = adapters ?? LocalAdapters;
        Text = "Lunar Arena   /   Setup " + Release.Version;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(typeof(Setup).Assembly.Location);
        ClientSize = new Size(640, 548);
        BackColor = Color.FromArgb(6, 16, 29);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        var banner = new PictureBox { Size = new Size(640, 146), SizeMode = PictureBoxSizeMode.StretchImage };
        using (var stream = Package.Resource("art"))
        using (var art = Image.FromStream(stream))
        {
            var strip = new Bitmap(1280, 292);
            using (var g = Graphics.FromImage(strip))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(BackColor);
                g.DrawImage(art, new Rectangle(492, 0, 788, 292), new RectangleF(
                    art.Width * .34f, art.Height * .32f, art.Width * .66f, art.Height * .435f), GraphicsUnit.Pixel);
                using (var fade = new LinearGradientBrush(new Rectangle(490, 0, 250, 292), BackColor,
                    Color.FromArgb(0, BackColor), 0f))
                    g.FillRectangle(fade, 490, 0, 250, 292);
                g.DrawImage(art, new Rectangle(46, 54, 436, 144), new RectangleF(
                    art.Width * .031f, art.Height * .035f, art.Width * .32f, art.Height * .188f), GraphicsUnit.Pixel);
                using (var f = new Font("Segoe UI", 21, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var brush = new SolidBrush(blue))
                    g.DrawString("WINDOWS  x64     /     " + Release.Version, f, brush, 55, 220);
                using (var pen = new Pen(blue, 3)) g.DrawLine(pen, 0, 290, 1280, 290);
            }
            banner.Image = strip;
        }
        banner.Disposed += delegate { banner.Image.Dispose(); };
        Controls.Add(banner);
        title = Caption("Install Lunar Arena", 157, 36, 16, ForeColor, true);
        ModeButton(express, "Express", 28);
        ModeButton(expert, "Expert", 324);
        express.Checked = true;
        Caption("INSTALLATION FOLDER", 251, 23, 9, blue, true);
        destination = Caption(defaultPath, 277, 30, 11, ForeColor, false);
        destination.AutoEllipsis = true;
        path.SetBounds(29, 279, 450, 29);
        path.Font = new Font("Segoe UI", 11);
        path.Text = defaultPath;
        path.AccessibleName = "Installation folder";
        path.BackColor = panel;
        path.ForeColor = ForeColor;
        Controls.Add(path);
        browse = ActionButton("Browse…", 492, 273, 118, panel);
        browse.Click += Browse;
        desktop.SetBounds(28, 322, 398, 28);
        desktop.Text = "Create a desktop shortcut";
        Controls.Add(desktop);
        remove = ActionButton("Uninstall", 443, 317, 167, panel);
        remove.Click += Uninstall;
        var secondary = Color.FromArgb(184, 203, 222);
        hint = Caption("Choose Expert to change the folder or configure LAN access.", 366, 44, 10, secondary, false);
        lan.SetBounds(28, 356, 584, 27);
        lan.Text = "Allow LAN on a trusted subnet (TCP 7777, UDP 39771, admin required)";
        networks.SetBounds(29, 385, 581, 28);
        networks.DropDownStyle = ComboBoxStyle.DropDownList;
        networks.AccessibleName = "Trusted network adapter";
        Controls.AddRange(new Control[] { lan, networks });
        bar.SetBounds(29, 329, 581, 14);
        Controls.Add(bar);
        message = Caption("", 419, 62, 10, secondary, false);
        message.AutoEllipsis = true;
        var news = ActionButton("What's new in " + Release.Version, 28, 486, 232, panel);
        news.ForeColor = blue;
        news.Click += ShowNotes;
        close = ActionButton("Cancel", 311, 486, 118, panel);
        close.Click += delegate { Close(); };
        primary = ActionButton("Install", 443, 486, 167, gold);
        primary.Click += InstallOrPlay;
        AcceptButton = primary;
        CancelButton = close;
        FormClosing += delegate(object sender, FormClosingEventArgs e) { e.Cancel = busy; };
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        express.CheckedChanged += ChangeMode;
        expert.CheckedChanged += ChangeMode;
        lan.CheckedChanged += ChangeLan;
        path.TextChanged += delegate { if (!busy && !installed) RefreshPlan(); };
        RefreshPlan();
    }

    private void ChangeMode(object sender, EventArgs e)
    {
        if (busy || installed || !((RadioButton)sender).Checked) return;
        RefreshPlan();
    }

    private void UpdateControls()
    {
        bool configuring = !busy && !installed;
        bool advanced = configuring && expert.Checked;
        express.Visible = expert.Visible = configuring;
        express.FlatAppearance.BorderColor = express.Checked ? blue : panel;
        expert.FlatAppearance.BorderColor = expert.Checked ? blue : panel;
        express.ForeColor = express.Checked ? blue : ForeColor;
        expert.ForeColor = expert.Checked ? blue : ForeColor;
        destination.Visible = hint.Visible = configuring && !advanced;
        path.Visible = browse.Visible = !configuring || advanced;
        path.Enabled = !configuring || advanced;
        path.ReadOnly = !advanced;
        browse.Enabled = advanced || (installed && !busy);
        desktop.Visible = configuring;
        remove.Visible = configuring && selected != null && selected.CanRemove;
        lan.Visible = advanced;
        lan.Enabled = advanced && primary.Enabled && selected != null && selected.Root != selected.Game;
        if (configuring && !lan.Enabled) lan.Checked = false;
        networks.Visible = networks.Enabled = lan.Enabled && lan.Checked;
        bar.Visible = busy;
        close.Enabled = !busy;
        if (!configuring) primary.Enabled = !busy;
    }

    private void Browse(object sender, EventArgs e)
    {
        if (installed)
        {
            try { Process.Start(new ProcessStartInfo(path.Text) { UseShellExecute = true }); }
            catch (Exception ex) { message.Text = ex.Message; }
            return;
        }
        if (!expert.Checked || busy) return;
        using (var picker = new FolderBrowserDialog())
        {
            picker.Description = "Choose your game folder or a location for a new Lunar Arena folder.";
            if (picker.ShowDialog(this) == DialogResult.OK)
                path.Text = Package.FromPicker(picker.SelectedPath);
        }
    }

    private void ShowNotes(object sender, EventArgs e)
    {
        ShowDocument(false);
    }

    private bool ShowDocument(bool terms)
    {
        using (var dialog = new Form { Text = terms ? "Lunar Arena   /   License terms" : "Lunar Arena   /   What's new in " + Release.Version,
            StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(600, 440),
            BackColor = BackColor, ForeColor = ForeColor, Icon = Icon, MinimizeBox = false,
            MaximizeBox = false, Padding = new Padding(22), Font = Font, ShowInTaskbar = false })
        using (var reader = new StreamReader(Package.Resource(terms ? "terms" : "notes")))
        {
            var done = new Button { Dock = DockStyle.Bottom, Height = 38, Text = terms ? "Accept and continue" : "Back",
                BackColor = panel, ForeColor = blue, FlatStyle = FlatStyle.Flat, DialogResult = DialogResult.OK };
            var notes = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
                BorderStyle = BorderStyle.None, ScrollBars = ScrollBars.Vertical, BackColor = BackColor,
                ForeColor = ForeColor, Text = reader.ReadToEnd().Replace(Environment.NewLine + "•", Environment.NewLine + Environment.NewLine + "•") };
            dialog.Controls.Add(notes);
            dialog.Controls.Add(done);
            if (terms)
            {
                var cancel = new Button { Dock = DockStyle.Bottom, Height = 38, Text = "Cancel",
                    BackColor = panel, ForeColor = ForeColor, FlatStyle = FlatStyle.Flat,
                    DialogResult = DialogResult.Cancel };
                dialog.Controls.Add(cancel);
                dialog.CancelButton = cancel;
                dialog.ActiveControl = notes;
            }
            else
            {
                dialog.AcceptButton = dialog.CancelButton = done;
                dialog.ActiveControl = done;
            }
            return dialog.ShowDialog(this) == DialogResult.OK;
        }
    }

    private Plan selected;
    internal sealed class NetworkChoice
    {
        internal IPAddress Address;
        internal string Name;
        public override string ToString() { return Address + "  -  " + Name; }
    }

    private static IEnumerable<NetworkChoice> LocalAdapters()
    {
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up) continue;
            foreach (var entry in adapter.GetIPProperties().UnicastAddresses)
                yield return new NetworkChoice { Address = entry.Address, Name = adapter.Name };
        }
    }

    private void ChangeLan(object sender, EventArgs e)
    {
        networks.Items.Clear();
        networks.Visible = networks.Enabled = expert.Checked && lan.Enabled && lan.Checked;
        if (!networks.Enabled)
        {
            lan.Checked = false;
            return;
        }
        networks.Items.Add("Select a trusted adapter (also applies if Windows labels it Public)");
        networks.SelectedIndex = 0;
        try
        {
            foreach (var adapter in adapters())
            {
                if (adapter.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                var ip = adapter.Address.GetAddressBytes();
                if (ip[0] == 10 || (ip[0] == 172 && ip[1] >= 16 && ip[1] <= 31) || (ip[0] == 192 && ip[1] == 168))
                    networks.Items.Add(adapter);
            }
        }
        catch (NetworkInformationException) { }
        if (networks.Items.Count == 1) networks.Items[0] = "No private IPv4 address found. Uncheck LAN to continue.";
    }

    private void RefreshPlan()
    {
        // Express never acts on a folder left over from an Expert session.
        if (!expert.Checked && path.Text != defaultPath)
        {
            path.Text = defaultPath; // TextChanged inspects the restored path.
            return;
        }
        try
        {
            selected = Package.Inspect(path.Text);
            bool conflict = Package.HasToolConflict(selected);
            destination.Text = selected.Root;
            primary.Text = selected.Action;
            primary.Enabled = !selected.IsOlder && !conflict;
            title.Text = selected.Previous == null ? "Install Lunar Arena" :
                "Found Lunar Arena " + selected.Previous;
            if (conflict)
                message.Text = "Uninstall.exe does not match this installation. Setup will leave it in place.\n" +
                    "Choose a new empty folder. Profiles, history and settings will be kept.";
            else if (selected.Previous != null)
            {
                message.Text = selected.IsOlder ? "A newer version is installed. Setup cannot downgrade it." :
                    "Version " + selected.Previous + "  →  " + Release.Version +
                    "     •     Profiles, history and settings will be kept.\nClose the game before continuing.";
                if (selected.SelectedGameFolder)
                    message.Text += "\nSetup will use the installation folder above Game.";
            }
            else
                message.Text = "Space required: " + ((Release.Size + 1048575) / 1048576 + 10) +
                    " MB. Launch the game from this folder or the shortcut.";
        }
        catch (Exception ex)
        {
            selected = null;
            destination.Text = defaultPath;
            primary.Text = "Install";
            primary.Enabled = false;
            title.Text = "Choose a game folder";
            message.Text = ex.Message;
        }
        UpdateControls();
    }

    private void Uninstall(object sender, EventArgs e)
    {
        if (busy || installed || selected == null || !selected.CanRemove) return;
        using (var dialog = new UninstallDialog(selected, desktopFolder))
        {
            dialog.ShowDialog(this);
            if (dialog.Removed) Close();
            else RefreshPlan();
        }
    }

    // Capture the exact choices before showing the terms or starting any installation work.
    internal bool TryGetInstallOptions(out Plan plan, out IPAddress network, out bool shortcut)
    {
        plan = selected;
        network = null;
        shortcut = desktop.Checked;
        if (busy || installed || plan == null || !primary.Enabled) return false;
        if (expert.Checked && lan.Enabled && lan.Checked)
        {
            var choice = networks.SelectedItem as NetworkChoice;
            if (choice == null)
            {
                message.Text = "Select a trusted network or clear the LAN option to continue.";
                return false;
            }
            network = choice.Address;
        }
        return true;
    }

    private async void InstallOrPlay(object sender, EventArgs e)
    {
        if (busy || selected == null) return;
        try
        {
            if (installed)
            {
                Process.Start(new ProcessStartInfo(Path.Combine(selected.Game, "LunarArena.exe")) {
                    WorkingDirectory = selected.Game, UseShellExecute = true });
                Close();
                return;
            }
            Plan plan;
            IPAddress network;
            bool shortcut;
            if (!TryGetInstallOptions(out plan, out network, out shortcut)) return;
            if (!ShowDocument(true)) return;
            busy = true;
            path.Text = plan.Root;
            UpdateControls();
            bar.Value = 0;
            title.Text = "Preparing the game…";
            message.Text = "Checking the installer…";
            IProgress<int> progress = new Progress<int>(delegate(int n) {
                if (!busy || installed) return;
                bar.Value = n;
                message.Text = "Copying game files    " + n + " %";
            });
            await Task.Run(delegate { Package.Install(plan, progress.Report); });
            installed = true;
            title.Text = "Lunar Arena " + Release.Version + " is ready";
            primary.Text = "Play";
            close.Text = "Close";
            browse.Text = "Open";
            message.Text = "Select Play to launch Lunar Arena.";
            try { Package.Remember(plan); }
            catch (Exception) { message.Text = "Select this folder manually the next time you update."; }
            try
            {
                if (plan.Root != plan.Game) Package.CreateLink(plan.Root, plan);
                if (shortcut) Package.CreateLink(desktopFolder, plan);
            }
            catch (Exception)
            {
                message.Text = "Could not create a shortcut. Run " + Path.Combine(plan.Game, "LunarArena.exe");
            }
            if (network != null)
            {
                string previous = message.Text;
                message.Text = "Waiting for Windows Firewall permission…";
                string result = await Task.Run(delegate { return LanFirewall.Add(plan, network); });
                message.Text = previous + "\n" + result;
            }
        }
        catch (Exception ex)
        {
            if (!installed) title.Text = "Installation failed";
            message.Text = ex is UnauthorizedAccessException ? "Cannot write to this folder. Choose a different one." : ex.Message;
        }
        finally
        {
            if (busy)
            {
                busy = false;
                if (installed) UpdateControls();
                else
                {
                    string error = message.Text;
                    RefreshPlan();
                    title.Text = "Installation failed";
                    message.Text = error;
                }
            }
        }
    }
}
