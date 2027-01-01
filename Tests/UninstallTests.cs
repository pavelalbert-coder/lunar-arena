using System;
using System.IO;

internal static class UninstallTests
{
    private static void Check(bool ok, string step)
    {
        if (!ok) throw new Exception(step);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            string command = LanFirewall.Command("Check", @"C:\Test's & Games\Game\LunarArena.exe", null);
            Check(command.Contains("function Invoke-LunarRules") && !command.Contains("Test's"), "embedded LAN rule command");
#if UNINSTALLER
            // Use the standalone path with a locked image and no Setup payload.
            string root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            var target = Package.Inspect(root);
            Check(target.CanRemove, "standalone identity");
            string boot = Path.Combine(target.Game, @"LunarArena_Data\boot.config");
            string original = File.ReadAllText(boot);
            File.WriteAllText(boot, "build-guid=foreign");
            bool rejected = false;
            try { Removal.Run(target, "", false, null); } catch (IOException) { rejected = true; }
            Check(rejected && File.Exists(Path.Combine(target.Game, "LunarArena.exe")), "changed installation");
            File.WriteAllText(boot, original);
            string result = Removal.Run(target, "", false, null);
            Check(!Directory.Exists(target.Game) && File.Exists(Path.Combine(root, "Uninstall.exe")), result);
#else
            string empty = Directory.CreateDirectory(Path.Combine(args[0], "Fresh")).FullName;
            Registry.Setup.SetValue("Path", empty);
            using (var setup = new Setup(args[0]))
            {
                System.Windows.Forms.CheckBox lan = null;
                foreach (System.Windows.Forms.Control control in setup.Controls)
                    if (control.Text.StartsWith("Allow LAN")) lan = control as System.Windows.Forms.CheckBox;
                Check(lan != null && !lan.Checked && lan.Enabled, "LAN requires explicit opt-in");
            }
            Registry.Setup.DeleteValue("Path", false);
            CheckPlans(args[0]);
            Run(args[0], false);
            Run(args[0], true);
            Run(args[0], true, true);
            var portable = Package.Inspect(Path.Combine(args[0], "fixture"));
            Package.Install(portable, delegate { });
            Check(!portable.CanRemove && !File.Exists(Path.Combine(portable.Root, "Uninstall.exe")), "portable copy");
#endif
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

#if !UNINSTALLER
    private static void RejectPlan(string folder, bool recovery)
    {
        try { Package.Inspect(folder); }
        catch (IOException ex)
        {
            if (recovery) Check(ex.Message.Contains("new empty folder") && ex.Message.Contains("Profiles"), "recovery guidance");
            return;
        }
        throw new Exception("Unsafe installation plan accepted for " + folder);
    }

    private static void CheckPlans(string scratch)
    {
        string root = Path.Combine(scratch, "Plan");
        string game = Path.Combine(root, "Game");
        string boot = Path.Combine(game, @"LunarArena_Data\boot.config");
        string info = Path.Combine(game, @"LunarArena_Data\app.info");
        string tool = Path.Combine(root, "Uninstall.exe");
        string marker = Path.Combine(root, "notes.txt");
        var fresh = Package.Inspect(game);
        Check(fresh.Action == "Install" && fresh.Root == game && fresh.Game != game, "new folder named Game");
        Directory.CreateDirectory(root);
        Check(Package.Inspect(root).Action == "Install", "empty destination");
        File.WriteAllText(marker, "keep");
        RejectPlan(root, false);
        Check(File.ReadAllText(marker) == "keep", "unrelated folder");
        File.Delete(marker);
        Package.Install(Package.Inspect(root), delegate { });
        CheckCanceledPermission(Package.Inspect(root));
        var nested = Package.Inspect(Package.FromPicker(game));
        Check(nested.Root == root && nested.Game == game && nested.SelectedGameFolder && nested.CanRemove, "nested Game");
        File.WriteAllText(boot, "build-guid=previous");
        Registry.Setup.SetValue("Path", root);
        Registry.Setup.SetValue("Build", "previous");
        Registry.Setup.SetValue("Version", "1.2.2");
        var update = Package.Inspect(game);
        Check(update.Action == "Update" && update.Root == root && update.Game == game && !update.CanRemove, "nested update");
        Package.Install(update, delegate { });
        Package.Remember(update);
        Check(Package.DefaultPath() == root && (string)Registry.Setup.GetValue("Build") == Release.BuildId &&
            (string)Registry.Setup.GetValue("Version") == Release.Version, "upgrade refreshes registration");
        Check(Package.Inspect(root).CanRemove && Package.Inspect(game).CanRemove, "matching identity after update");
        Registry.Setup.values.Clear();
        File.WriteAllText(marker, "keep");
        foreach (string file in new[] { boot, info })
        {
            byte[] original = File.ReadAllBytes(file);
            File.Delete(file);
            RejectPlan(root, true);
            RejectPlan(game, true);
            Check(!File.Exists(file) && File.ReadAllText(marker) == "keep", "missing identity preserved");
            File.WriteAllText(file, "invalid");
            RejectPlan(root, true);
            File.WriteAllBytes(file, original);
        }
        string identity = File.ReadAllText(boot);
        File.AppendAllText(boot, "\nbuild-guid=" + Release.BuildId);
        RejectPlan(root, true);
        File.WriteAllText(boot, identity);
        File.WriteAllText(tool, "foreign");
        RejectPlan(game, true);
        var conflict = Package.Inspect(root);
        Check(Package.HasToolConflict(conflict) && conflict.CanRemove, "conflict blocks repair but permits safe removal");
        Check(File.ReadAllText(tool) == "foreign", "foreign parent tool");
        File.Delete(tool);
        RejectPlan(game, false);
        bool stale = false;
        try { Package.Install(nested, delegate { }); } catch (IOException) { stale = true; }
        Check(stale && !File.Exists(tool), "missing parent tool invalidates nested plan");
        Package.Install(Package.Inspect(root), delegate { });
        Check(Package.Inspect(game).CanRemove, "explicit root repairs missing uninstaller");
        File.Delete(tool);
        foreach (string launcher in new[] { "Launch-LAN.exe", "Launch-Two-Windows.exe", "Launch-LAN.cmd", "Launch-Two-Windows.cmd" })
        {
            string file = Path.Combine(game, launcher);
            File.WriteAllText(file, "portable launcher fixture");
            var portable = Package.Inspect(Package.FromPicker(game));
            Check(portable.Root == game && portable.Game == game && !portable.CanRemove, "portable ZIP named Game: " + launcher);
            RejectPlan(Package.FromPicker(root), false);
            Check(!File.Exists(tool) && File.ReadAllText(marker) == "keep", "portable parent untouched");
            File.Delete(file);
        }
        Console.WriteLine("PACKAGE PLANS OK");
    }

    private static void CheckCanceledPermission(Plan plan)
    {
        int checks = 0, requests = 0;
        Func<System.Diagnostics.ProcessStartInfo, int> decline = delegate(System.Diagnostics.ProcessStartInfo start)
        {
            if (start.Verb == "runas")
            {
                requests++;
                throw new System.ComponentModel.Win32Exception(1223);
            }
            checks++;
            return 4;
        };
        string message = LanFirewall.Add(plan, System.Net.IPAddress.Parse("192.168.10.18"), decline);
        Check(message.Contains("declined") && message.Contains("locally") && requests == 1 && checks == 0,
            "declined LAN permission keeps local play available");
        Check(!LanFirewall.Remove(plan, decline) && requests == 2 && checks == 1, "declined firewall cleanup reported");
        Check(Package.Inspect(plan.Root).CanRemove, "cancellation leaves installation intact");
        Console.WriteLine("SIMULATED UAC CANCELLATION OK");
    }

    private static void Run(string scratch, bool purge, bool clean = false)
    {
        string root = Path.Combine(scratch, clean ? "Clean" : purge ? "Erase" : "Keep");
        string profile = root + "-profile";
        string desktop = Path.Combine(profile, "Desktop");
        string data = Path.Combine(profile, @"AppData\LocalLow\Lunar Arena Project\Lunar Arena");
        string saves = Path.Combine(data, "Saves");
        string editor = Path.Combine(data, "EditorSaves");
        string slot = Path.Combine(saves, "player-1.json");
        string tool = Path.Combine(root, "Uninstall.exe");
        string game = Path.Combine(root, "Game", "LunarArena.exe");
        string modified = Path.Combine(root, "Game", "content.bin");
        Directory.CreateDirectory(saves);
        Directory.CreateDirectory(desktop);
        foreach (var name in new[] { slot, Path.Combine(saves, "player-8.json"), slot + ".lock",
            slot + "." + Guid.NewGuid().ToString("N") + ".bak", slot + "." + Guid.NewGuid().ToString("N") + ".tmp",
            Path.Combine(data, "Player.log"), Path.Combine(data, "Player-prev.log") })
            File.WriteAllText(name, "saved");
        Registry.Player.SetValue("volume", 42);
        Registry.PublisherRemoved = false;
        if (clean) Registry.Publisher.values.Clear();
        else Registry.Publisher.SetValue("foreign", "keep");
        Package.Install(Package.Inspect(root), delegate { });
        var plan = Package.Inspect(root);
        Check(plan.CanRemove && File.Exists(tool), "installed tool");
        using (var dialog = new UninstallDialog(plan, desktop))
        {
            int choices = 0;
            bool safe = false;
            foreach (System.Windows.Forms.Control control in dialog.Controls)
            {
                var button = control as System.Windows.Forms.RadioButton;
                if (button == null) continue;
                choices++;
                if (button.Checked) safe = button.Text == "Uninstall and keep my data";
            }
            Check(choices == 2 && safe && dialog.AcceptButton == dialog.CancelButton, "safe dialog defaults");
        }
        Check(System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(tool), File.ReadAllBytes(Path.Combine(scratch, "Uninstall.exe"))),
            "uninstaller bytes");
        Package.Install(plan, delegate { });
        Check(File.Exists(tool), "repair");
        Package.Remember(plan);
        Package.CreateLink(root, plan);
        Package.CreateLink(desktop, plan);
        if (!clean)
        {
            Directory.CreateDirectory(editor);
            File.WriteAllText(Path.Combine(editor, "player-1.json"), "editor");
            File.WriteAllText(slot + ".manual.bak", "foreign");
            File.WriteAllText(modified, "modified");
            File.WriteAllText(Path.Combine(root, "notes.txt"), "foreign");
            File.WriteAllText(tool, "foreign");
            bool rejected = false;
            try { Package.Install(plan, delegate { }); } catch (IOException) { rejected = true; }
            Check(rejected && File.ReadAllText(tool) == "foreign", "foreign tool replaced");
        }
        using (File.Open(slot + ".lock", FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            bool rejected = false;
            try { Removal.Run(plan, desktop, true, profile); } catch (IOException) { rejected = true; }
            Check(rejected && File.Exists(game) && File.Exists(slot) && Registry.Player.ValueCount == 1, "busy save");
        }
        using (File.Open(game, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            bool rejected = false;
            try { Removal.Run(plan, desktop, purge, profile); } catch (IOException) { rejected = true; }
            Check(rejected && File.Exists(game) && File.Exists(slot) && Registry.Player.ValueCount == 1, "busy game");
        }
        var result = Removal.Run(plan, desktop, purge, profile);
        Check(!File.Exists(game) && Registry.Setup.ValueCount == 0 &&
            !File.Exists(Path.Combine(root, "Lunar Arena.lnk")) && !File.Exists(Path.Combine(desktop, "Lunar Arena.lnk")),
            "game and shortcuts: " + result);
        Check(Registry.Player.ValueCount == (purge ? 0 : 1), "preferences");
        Check(Registry.PublisherRemoved == clean && (clean || Registry.Publisher.ValueCount == 1), "publisher key");
        if (clean)
            Check(!Directory.Exists(root) && !Directory.Exists(data), "complete removal: " + result);
        else
        {
            Check(File.ReadAllText(slot + ".manual.bak") == "foreign" && File.ReadAllText(tool) == "foreign" &&
                File.ReadAllText(Path.Combine(editor, "player-1.json")) == "editor" &&
                File.ReadAllText(modified) == "modified" && File.Exists(Path.Combine(root, "notes.txt")), "unrelated files");
            Check(Directory.GetFiles(saves).Length == (purge ? 1 : 6) &&
                Directory.GetFiles(data).Length == (purge ? 0 : 2) && File.Exists(slot) != purge, "data: " + result);
        }
    }
#endif
}
