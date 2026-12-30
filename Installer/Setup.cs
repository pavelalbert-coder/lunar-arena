using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class Setup : Form
{
    private readonly TextBox path = new TextBox();
    private readonly CheckBox desktop = new CheckBox();
    private readonly ProgressBar bar = new ProgressBar();
    private readonly Label title, message;
    private readonly Button browse, primary, close, remove;
    private readonly string desktopFolder;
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

    public Setup() : this(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)) { }

    internal Setup(string desktopFolder)
    {
        this.desktopFolder = desktopFolder;
        Text = "Lunar Arena   /   Setup " + Release.Version;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(typeof(Setup).Assembly.Location);
        ClientSize = new Size(640, 464);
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
        title = Caption("Where should we install Lunar Arena?", 165, 36, 16, ForeColor, true);
        Caption("INSTALLATION FOLDER", 213, 23, 9, blue, true);
        path.SetBounds(29, 243, 450, 29);
        path.Font = new Font("Segoe UI", 11);
        path.Text = Package.DefaultPath();
        path.BackColor = panel;
        path.ForeColor = ForeColor;
        Controls.Add(path);
        browse = ActionButton("Browse…", 492, 237, 118, panel);
        browse.Click += Browse;
        desktop.SetBounds(28, 288, 398, 28);
        desktop.Text = "Create a desktop shortcut";
        Controls.Add(desktop);
        remove = ActionButton("Uninstall", 443, 282, 167, panel);
        remove.Click += Uninstall;
        bar.SetBounds(29, 294, 581, 14);
        bar.Visible = false;
        Controls.Add(bar);
        message = Caption("Setup will create a folder. Space required: " +
            ((Release.Size + 1048575) / 1048576 + 10) + " MB.", 331, 54, 10, Color.FromArgb(184, 203, 222), false);
        var news = ActionButton("What's new in " + Release.Version, 28, 399, 232, panel);
        news.ForeColor = blue;
        news.Click += ShowNotes;
        close = ActionButton("Cancel", 311, 399, 118, panel);
        close.Click += delegate { Close(); };
        primary = ActionButton("Install", 443, 399, 167, gold);
        primary.Click += InstallOrPlay;
        AcceptButton = primary;
        CancelButton = close;
        FormClosing += delegate(object sender, FormClosingEventArgs e) { e.Cancel = busy; };
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        path.TextChanged += delegate { if (!busy && !installed) RefreshPlan(); };
        RefreshPlan();
    }

    private void Browse(object sender, EventArgs e)
    {
        if (installed)
        {
            try { Process.Start(new ProcessStartInfo(path.Text) { UseShellExecute = true }); }
            catch (Exception ex) { message.Text = ex.Message; }
            return;
        }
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

    private void RefreshPlan()
    {
        remove.Visible = false;
        try
        {
            selected = Package.Inspect(path.Text);
            remove.Visible = selected.CanRemove;
            primary.Text = selected.Action;
            primary.Enabled = !selected.IsOlder;
            title.Text = selected.Previous == null ? "Where should we install Lunar Arena?" :
                "Found Lunar Arena " + selected.Previous;
            if (selected.Previous != null)
                message.Text = selected.IsOlder ? "A newer version is installed. Setup cannot downgrade it." :
                    "Version " + selected.Previous + "  →  " + Release.Version +
                    "     •     Profiles, history and settings will be kept.\nClose the game before continuing.";
            else
                message.Text = "Space required: " + ((Release.Size + 1048575) / 1048576 + 10) +
                    " MB. Launch the game from this folder or the shortcut.";
        }
        catch (Exception ex)
        {
            selected = null;
            primary.Text = "Install";
            primary.Enabled = false;
            title.Text = "Choose a game folder";
            message.Text = ex.Message;
        }
    }

    private async void Uninstall(object sender, EventArgs e)
    {
        if (busy || installed || selected == null || !selected.CanRemove) return;
        var plan = selected;
        using (var dialog = new Form { Text = "Uninstall Lunar Arena", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(550, 196), BackColor = BackColor, ForeColor = ForeColor, Font = Font,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
        {
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, BackColor = panel };
            var confirm = new Button { Text = "Uninstall", DialogResult = DialogResult.OK, BackColor = panel };
            cancel.SetBounds(258, 143, 125, 36);
            confirm.SetBounds(398, 143, 125, 36);
            dialog.Controls.Add(new Label { Left = 24, Top = 18, Width = 500, Height = 120, UseMnemonic = false,
                Text = "Remove game files and matching shortcuts? Profiles, settings and modified files will stay on this PC.\n\n" + plan.Game });
            dialog.Controls.AddRange(new Control[] { cancel, confirm });
            dialog.CancelButton = dialog.AcceptButton = cancel;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
        }
        busy = true;
        path.ReadOnly = true;
        browse.Enabled = primary.Enabled = close.Enabled = desktop.Visible = remove.Visible = false;
        message.Text = "Checking installed files…";
        string result;
        bool removed = false;
        try
        {
            await Task.Run(delegate { Package.Remove(plan); });
            removed = true;
            bool clean = true;
            foreach (string folder in new[] { plan.Root, desktopFolder })
                try { Package.RemoveLink(folder, plan); } catch (Exception) { clean = false; }
            try { Package.Forget(plan); } catch (Exception) { clean = false; }
            result = clean ? "Uninstalled. Profiles and settings were kept. Any remaining files were left in place." :
                "Game removed. Some shortcuts or setup settings could not be cleared.";
        }
        catch (Exception ex) { result = "Uninstall failed. " + ex.Message; }
        finally
        {
            busy = path.ReadOnly = false;
            browse.Enabled = close.Enabled = desktop.Visible = true;
            RefreshPlan();
        }
        if (removed)
        {
            title.Text = "Lunar Arena removed";
            close.Text = "Close";
        }
        message.Text = result;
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
            if (!ShowDocument(true)) return;
            var plan = selected;
            busy = true;
            path.Text = plan.Root;
            path.ReadOnly = true;
            primary.Enabled = close.Enabled = browse.Enabled = desktop.Visible = remove.Visible = false;
            bar.Visible = true;
            bar.Value = 0;
            title.Text = "Preparing the game…";
            message.Text = "Checking the installer…";
            IProgress<int> progress = new Progress<int>(delegate(int n) {
                if (!busy) return;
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
                if (desktop.Checked) Package.CreateLink(desktopFolder, plan);
            }
            catch (Exception)
            {
                message.Text = "Could not create a shortcut. Run " + Path.Combine(plan.Game, "LunarArena.exe");
            }
        }
        catch (Exception ex)
        {
            if (!installed) title.Text = "Installation failed";
            message.Text = ex is UnauthorizedAccessException ? "Cannot write to this folder. Choose a different one." : ex.Message;
        }
        finally
        {
            busy = false;
            primary.Enabled = close.Enabled = browse.Enabled = true;
            path.ReadOnly = installed;
            bar.Visible = false;
            desktop.Visible = !installed;
            remove.Visible = !installed && selected != null && selected.CanRemove;
        }
    }
}
