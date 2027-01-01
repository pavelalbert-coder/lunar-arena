using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.Win32;

internal sealed class Plan
{
    internal string Root, Game, BuildId;
    internal bool SelectedGameFolder;
    internal bool CanRemove
    {
        get { return Root != Game && Previous == new Version(Release.Version) && BuildId == Release.BuildId; }
    }
    internal Version Previous;
    internal bool IsOlder { get { return Previous != null && Previous > new Version(Release.Version); } }
    internal string Action
    {
        get
        {
            if (Previous == null) return "Install";
            if (IsOlder) return "Older version";
            return Previous == new Version(Release.Version) ? "Reinstall" : "Update";
        }
    }
}

internal static class Package
{
    // Keep installer metadata separate from the game's Unity PlayerPrefs.
    private const string Settings = @"Software\Lunar Arena Project\Setup";
    private const string Product = "Lunar Arena";
    private static readonly Dictionary<string, Version> Catalog = ReadBuilds();

    internal static Stream Resource(string name)
    {
        return typeof(Package).Assembly.GetManifestResourceStream(name);
    }

    private static Dictionary<string, Version> ReadBuilds()
    {
        var builds = new Dictionary<string, Version>(StringComparer.OrdinalIgnoreCase);
        using (var reader = new StreamReader(Resource("catalog")))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0) continue;
                var fields = line.Split(' ');
                builds.Add(fields[0], new Version(fields[1]));
            }
        }
        return builds;
    }

    internal static string DefaultPath()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Settings))
            {
                var last = key == null ? null : key.GetValue("Path") as string;
                if (Directory.Exists(last)) return last;
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (System.Security.SecurityException) { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Lunar Arena Project", Product);
    }

    internal static void Remember(Plan p)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(Settings))
        {
            key.SetValue("Path", p.Root);
            key.SetValue("Version", Release.Version);
            key.SetValue("Build", Release.BuildId);
        }
    }

    internal static bool HasGame(string path)
    {
        return File.Exists(Path.Combine(path, "LunarArena.exe")) || Directory.Exists(Path.Combine(path, "LunarArena_Data"));
    }

    internal static string FromPicker(string parent)
    {
        if (HasGame(parent) || HasGame(Path.Combine(parent, "Game")) ||
            File.Exists(Path.Combine(parent, "Uninstall.exe")) ||
            ParentHasUninstaller(parent) ||
            String.Equals(Path.GetFileName(parent), Product, StringComparison.OrdinalIgnoreCase)) return parent;
        return Path.Combine(parent, Product);
    }

    private static bool ParentHasUninstaller(string path)
    {
        return String.Equals(Path.GetFileName(path), "Game", StringComparison.OrdinalIgnoreCase) &&
            File.Exists(Path.Combine(Path.GetDirectoryName(path), "Uninstall.exe"));
    }

    private static bool HasPortableLauncher(string path)
    {
        // The original 1.0.0 ZIP shipped command scripts instead of executable launchers.
        return File.Exists(Path.Combine(path, "Launch-LAN.exe")) ||
            File.Exists(Path.Combine(path, "Launch-Two-Windows.exe")) ||
            File.Exists(Path.Combine(path, "Launch-LAN.cmd")) ||
            File.Exists(Path.Combine(path, "Launch-Two-Windows.cmd"));
    }

    private static bool MatchesUninstaller(string file, Version version)
    {
        var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(file);
        return version != null && info.CompanyName == "Lunar Arena Project" &&
            info.ProductName == Product && info.FileDescription == "Lunar Arena Uninstaller" &&
            (info.ProductVersion == version.ToString() || info.ProductVersion == Release.Version);
    }

    private static IOException Incomplete(string reason)
    {
        return new IOException(reason + "\nUse Setup in a new empty folder. Profiles, history and settings will be kept.");
    }

    // Keep removal available for an identified game even if a foreign tool blocks repair.
    internal static bool HasToolConflict(Plan plan)
    {
        if (plan.Root == plan.Game) return false;
        string file = Path.Combine(plan.Root, "Uninstall.exe");
        EnsureLocalPath(plan.Root, file);
        return Directory.Exists(file) || (File.Exists(file) && !MatchesUninstaller(file, plan.Previous));
    }

    private static void ResolveLayout(Plan plan)
    {
        string root = plan.Root;
        if (!HasGame(root))
        {
            if (HasPortableLauncher(plan.Game))
                throw new IOException("Select the portable folder containing LunarArena.exe directly.");
            return;
        }
        if (HasGame(plan.Game))
            throw new IOException("Multiple game folders found. Choose a separate empty folder.");
        // A portable ZIP may also be extracted into a folder named Game. Never adopt
        // its parent solely on the strength of the folder name or the player's ID.
        if (ParentHasUninstaller(root))
        {
            string parent = Path.GetDirectoryName(root);
            if (parent.Length < 4 || HasGame(parent) || HasPortableLauncher(root))
                throw new IOException("Ambiguous game location. Choose a separate empty folder.");
            EnsureLocalPath(parent, Path.Combine(parent, "Uninstall.exe"));
            plan.Root = parent;
            plan.Game = Path.Combine(parent, "Game");
            plan.SelectedGameFolder = true;
        }
        else plan.Game = root;
    }

    internal static Plan Inspect(string path)
    {
        path = path.Trim().Trim('"');
        if (path.Length < 4 || path[1] != ':' || (path[2] != '\\' && path[2] != '/'))
            throw new IOException("Enter a full path on a local drive.");
        string root = Path.GetFullPath(path).TrimEnd('\\');
        if (root.Length < 4 || root.Length > 135)
            throw new IOException("Choose a shorter folder path below the drive root.");
        if (File.Exists(root)) throw new IOException("Choose a folder instead of a file.");
        var plan = new Plan { Root = root, Game = Path.Combine(root, "Game") };
        EnsureLocalPath(root, plan.Game);
        if (!Directory.Exists(root) || Directory.GetFileSystemEntries(root).Length == 0)
        {
            if (ParentHasUninstaller(root))
                throw Incomplete("The Game folder is missing or empty. Check the installation folder.");
            return plan;
        }
        ResolveLayout(plan);
        string data = Path.Combine(plan.Game, "LunarArena_Data");
        string info = Path.Combine(data, "app.info");
        string boot = Path.Combine(data, "boot.config");
        EnsureLocalPath(root, info);
        EnsureLocalPath(root, boot);
        if (!File.Exists(info))
        {
            if (HasGame(plan.Game) || File.Exists(Path.Combine(root, "Uninstall.exe")))
                throw Incomplete("Cannot verify Lunar Arena. The app.info file is missing.");
            throw new IOException("This folder contains other files. Choose a separate empty folder.");
        }
        if (File.ReadAllText(info).Replace("\r","").Trim() != "Lunar Arena Project\nLunar Arena")
            throw Incomplete("The app.info file is damaged or belongs to another application.");
        string id = null;
        if (File.Exists(boot))
            foreach (var line in File.ReadLines(boot))
                if (line.StartsWith("build-guid=", StringComparison.Ordinal))
                {
                    if (id != null) throw Incomplete("Conflicting game identities in boot.config.");
                    id = line.Substring(11).Trim();
                }
        if (String.IsNullOrEmpty(id)) throw Incomplete("Missing or incomplete boot.config. Cannot verify the game build.");
        plan.BuildId = id;
        Version version;
        if (Catalog.TryGetValue(id, out version)) plan.Previous = version;
        else
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Settings))
            {
                if (key != null && String.Equals(plan.Root, key.GetValue("Path") as string, StringComparison.OrdinalIgnoreCase)
                    && id == key.GetValue("Build") as string
                    && Version.TryParse(key.GetValue("Version") as string, out version)) plan.Previous = version;
            }
        }
        if (plan.Previous == null)
            throw Incomplete("Unknown game build. Check that you have the matching Setup.");
        if (plan.SelectedGameFolder && !MatchesUninstaller(Path.Combine(plan.Root, "Uninstall.exe"), plan.Previous))
            throw Incomplete("Cannot verify Uninstall.exe in the parent folder.");
        if (plan.Root == plan.Game && String.Equals(Path.GetFileName(root), "Game", StringComparison.OrdinalIgnoreCase)
            && !HasPortableLauncher(root))
            throw new IOException("Select the installation folder above Game. For a portable copy, extract the full ZIP into an empty folder.");
        return plan;
    }

    internal static void EnsureLocalPath(string root, string file)
    {
        if (!file.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
        for (string p = file; p != null; p = Path.GetDirectoryName(p))
            if ((Directory.Exists(p) || File.Exists(p)) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("The path contains a folder link. Choose a regular folder.");
    }

    internal static void Install(Plan requested, Action<int> progress)
    {
        var p = Inspect(requested.SelectedGameFolder ? requested.Game : requested.Root);
        if (p.IsOlder) throw new IOException("A newer version is installed. Use its installer.");
        if (requested.Root != p.Root || requested.Previous != p.Previous || requested.Game != p.Game || requested.BuildId != p.BuildId)
            throw new IOException("The folder contents changed. Check the selected location.");
        var disk = new DriveInfo(Path.GetPathRoot(p.Root));
        if (disk.AvailableFreeSpace < Release.Size + 10485760)
            throw new IOException("There is not enough free space on the selected drive.");
        using (var data = Resource("game"))
        {
            VerifyPayload(data);
            progress(1);
            string stage = Path.Combine(Path.GetDirectoryName(p.Root), ".lunar-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            bool retainBackup = false;
            try
            {
                var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                long total = 0;
                int percent = 1;
                byte[] buffer = new byte[131072];
                using (var archive = new ZipArchive(data, ZipArchiveMode.Read, true))
                {
                    foreach (var entry in archive.Entries)
                    {
                        string name = entry.FullName.Replace('/', '\\');
                        string file = Path.GetFullPath(Path.Combine(stage, name));
                        EnsureLocalPath(stage, file);
                        string dest = Path.GetFullPath(Path.Combine(p.Game, name));
                        EnsureLocalPath(p.Root, dest);
                        if (File.Exists(dest))
                        {
                            if (p.Previous == null) throw new IOException("The destination already contains files.");
                            try { using (File.Open(dest, FileMode.Open, FileAccess.Read, FileShare.None)) { } }
                            catch (IOException) { throw new IOException("Close all game windows and try again."); }
                        }
                        files.Add(dest, file);
                        Directory.CreateDirectory(Path.GetDirectoryName(file));
                        using (var input = entry.Open())
                        using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            int read;
                            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                output.Write(buffer, 0, read);
                                total += read;
                                int next = 1 + (int)(91 * total / Release.Size);
                                if (next != percent) progress(percent = next);
                            }
                            if (output.Length != entry.Length) throw new InvalidDataException();
                        }
                    }
                }
                if (total != Release.Size || !files.ContainsKey(Path.Combine(p.Game, "LunarArena.exe")))
                    throw new InvalidDataException();
                if (p.Game != p.Root)
                {
                    string dest = Path.Combine(p.Root, "Uninstall.exe");
                    if (HasToolConflict(p)) throw Incomplete("Uninstall.exe does not match this installation.");
                    string staged = Path.Combine(stage, Guid.NewGuid().ToString("N"));
                    using (var input = Resource("Uninstall.exe"))
                    using (var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        input.CopyTo(output);
                    files.Add(dest, staged);
                }
                ApplyStagedFiles(p.Root, stage, files, ref retainBackup);
                progress(100);
            }
            finally
            {
                if (!retainBackup)
                {
                    try { Directory.Delete(stage, true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
    }

    internal static void ApplyStagedFiles(string root, string stage, IEnumerable<KeyValuePair<string, string>> files,
        ref bool retainBackup)
    {
        var undo = new Stack<Action>();
        try
        {
            foreach (var item in files)
            {
                string dest = item.Key;
                EnsureLocalPath(root, dest);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                if (File.Exists(dest))
                {
                    string old = Path.Combine(stage, "backup", dest.Substring(root.Length + 1));
                    Directory.CreateDirectory(Path.GetDirectoryName(old));
                    File.Move(dest, old);
                    undo.Push(delegate { File.Move(old, dest); });
                }
                File.Move(item.Value, dest);
                undo.Push(delegate { File.Delete(dest); });
            }
        }
        catch
        {
            while (undo.Count > 0)
            {
                try { undo.Pop()(); }
                catch { retainBackup = true; }
            }
            if (retainBackup) throw new IOException("Manually restore the remaining backup files from " + stage);
            throw;
        }
    }

    private static void VerifyPayload(Stream data)
    {
        using (var sha = SHA256.Create())
            if (BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "") != Release.Digest)
                throw new InvalidDataException("The installer is damaged. Copy it again.");
        data.Position = 0;
    }

    internal static void Forget(Plan p)
    {
        using (var key = Registry.CurrentUser.OpenSubKey(Settings, true))
        {
            if (key == null || !String.Equals(p.Root, key.GetValue("Path") as string, StringComparison.OrdinalIgnoreCase)
                || p.BuildId != key.GetValue("Build") as string) return;
            foreach (string name in new[] { "Path", "Version", "Build" }) key.DeleteValue(name, false);
            if (key.ValueCount != 0 || key.SubKeyCount != 0) return;
        }
        Registry.CurrentUser.DeleteSubKey(Settings, false);
    }

    internal static void RemoveLink(string folder, Plan p)
    {
        if (String.IsNullOrEmpty(folder)) return;
        string file = Path.Combine(folder, Product + ".lnk");
        EnsureLocalPath(folder, file);
        if (File.Exists(file) && String.Equals(ReadLink(file)[0], Path.Combine(p.Game, "LunarArena.exe"),
            StringComparison.OrdinalIgnoreCase)) File.Delete(file);
    }

    // Only take files that still match this exact package. Never recursively delete the target.
    internal static bool Remove(Plan requested)
    {
        var p = Inspect(requested.SelectedGameFolder ? requested.Game : requested.Root);
        if (!p.CanRemove || !requested.CanRemove || p.Root != requested.Root || p.Game != requested.Game)
            throw new IOException("Use the matching installer for this installation.");
        using (var payload = Resource("game"))
            if (payload != null) VerifyPayload(payload);
        var files = new List<string>();
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool unchanged = true;
        using (var inventory = new StreamReader(Resource("inventory")))
        using (var sha = SHA256.Create())
        {
            string line;
            while ((line = inventory.ReadLine()) != null)
            {
                if (line.Length < 66 || line[64] != ' ') throw new InvalidDataException();
                string dest = Path.GetFullPath(Path.Combine(p.Game, line.Substring(65)));
                EnsureLocalPath(p.Game, dest);
                if (File.Exists(dest))
                {
                    using (var local = File.Open(dest, FileMode.Open, FileAccess.Read, FileShare.None))
                    {
                        if (BitConverter.ToString(sha.ComputeHash(local)).Replace("-", "") == line.Substring(0, 64))
                            files.Add(dest);
                        else unchanged = false;
                    }
                }
                for (string dir = Path.GetDirectoryName(dest); dir.Length >= p.Game.Length; dir = Path.GetDirectoryName(dir))
                    folders.Add(dir);
            }
            // Setup can remove the matching uninstaller here. The standalone EXE is still in use.
            string tool = Path.Combine(p.Root, "Uninstall.exe");
            EnsureLocalPath(p.Root, tool);
            using (var embedded = Resource("Uninstall.exe"))
            if (embedded != null && File.Exists(tool))
            using (var local = File.Open(tool, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                if (System.Linq.Enumerable.SequenceEqual(sha.ComputeHash(embedded), sha.ComputeHash(local)))
                    files.Add(tool);
                else unchanged = false;
            }
        }
        string backup = Path.Combine(Path.GetDirectoryName(p.Root), ".lunar-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(backup);
        int moved = 0;
        try
        {
            for (; moved < files.Count; moved++)
            {
                EnsureLocalPath(p.Root, files[moved]);
                File.Move(files[moved], Path.Combine(backup, moved.ToString()));
            }
        }
        catch
        {
            bool failed = false;
            while (moved > 0)
            {
                moved--;
                try { File.Move(Path.Combine(backup, moved.ToString()), files[moved]); }
                catch { failed = true; }
            }
            if (failed) throw new IOException("Recover remaining files from " + backup);
            Directory.Delete(backup);
            throw;
        }
        for (int i = 0; i < moved; i++) File.Delete(Path.Combine(backup, i.ToString()));
        Directory.Delete(backup);
        var ordered = new List<string>(folders);
        ordered.Sort((a,b) => b.Length.CompareTo(a.Length));
        foreach (string dir in ordered)
        {
            try { EnsureLocalPath(p.Root, dir); Directory.Delete(dir); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return unchanged;
    }

    // IShellLinkW keeps paths outside the Windows system code page intact.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, IntPtr findData, uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int command);
        void SetShowCmd(int command);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    private static IShellLinkW ShellLink()
    {
        var id = new Guid("00021401-0000-0000-C000-000000000046");
        return (IShellLinkW)Activator.CreateInstance(Type.GetTypeFromCLSID(id, true));
    }

    internal static string[] ReadLink(string file)
    {
        var link = ShellLink();
        try
        {
            ((IPersistFile)link).Load(file, 0);
            var path = new StringBuilder(1024);
            var icon = new StringBuilder(1024);
            int index;
            link.GetPath(path, path.Capacity, IntPtr.Zero, 4);
            link.GetIconLocation(icon, icon.Capacity, out index);
            return new[] {path.ToString(), icon.ToString(), index.ToString()};
        }
        finally { Marshal.ReleaseComObject(link); }
    }

    internal static void CreateLink(string folder, Plan p)
    {
        if (String.IsNullOrEmpty(folder)) throw new IOException("Shortcut folder unavailable.");
        string file = Path.Combine(folder, Product + ".lnk");
        EnsureLocalPath(folder, file);
        string exe = Path.Combine(p.Game, "LunarArena.exe");
        if (File.Exists(file) && !String.Equals(ReadLink(file)[0], exe, StringComparison.OrdinalIgnoreCase))
            throw new IOException("The shortcut already exists.");
        var link = ShellLink();
        try
        {
            link.SetPath(exe);
            link.SetIconLocation(exe, 0);
            link.SetWorkingDirectory(p.Game);
            ((IPersistFile)link).Save(file, true);
        }
        finally { Marshal.ReleaseComObject(link); }
    }
}
