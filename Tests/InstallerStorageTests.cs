using System;
using System.Collections.Generic;
using System.IO;

// The installer tests never access the actual Windows registry.
internal sealed class Registry : IDisposable
{
    internal static readonly Registry CurrentUser = new Registry();
    internal static readonly Registry Setup = new Registry();
    internal static readonly Registry Player = new Registry();
    internal static readonly Registry Publisher = new Registry();
    internal static bool PublisherRemoved;
    internal readonly Dictionary<string, object> values = new Dictionary<string, object>();

    public Registry OpenSubKey(string path)
    {
        if (path == @"Software\Lunar Arena Project") return Publisher;
        if (path == @"Software\Lunar Arena Project\Lunar Arena") return Player;
        if (path != @"Software\Lunar Arena Project\Setup") throw new Exception("Unexpected registry access");
        return Setup;
    }

    public Registry OpenSubKey(string path, bool writable) { return OpenSubKey(path); }
    public int ValueCount { get { return values.Count; } }
    public int SubKeyCount { get { return 0; } }
    public void DeleteSubKey(string path, bool required)
    {
        var target = OpenSubKey(path);
        if (target == Publisher) PublisherRemoved = true;
        target.values.Clear();
    }
    public void DeleteValue(string name, bool required) { values.Remove(name); }
    public Registry CreateSubKey(string path) { return OpenSubKey(path); }
    public object GetValue(string name) { return values.ContainsKey(name) ? values[name] : null; }
    public void SetValue(string name, object value) { values[name] = value; }
    public void Dispose() { }
}

#if !REMOVAL_TEST
internal static class Release
{
    internal static string Version;
    internal const string BuildId = "test", Digest = "test";
    internal const long Size = 1024;
}

internal static class InstallerStorageTests
{
    static void Main(string[] args)
    {
        Release.Version = args[0];
        var scratch = Path.GetFullPath(args.Length > 1 ? args[1] : AppDomain.CurrentDomain.BaseDirectory);
        var root = Path.Combine(scratch, "setup-" + Guid.NewGuid().ToString("N").Substring(0, 12));
        if (Directory.Exists(root) || File.Exists(root)) throw new IOException("Storage test folder exists");
        var data = Path.Combine(root, "Game", "LunarArena_Data");
        var info = Path.Combine(data, "app.info");
        try
        {
            string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "Lunar Arena Project", "Lunar Arena");
            if (Package.DefaultPath() != expected || Package.Inspect(root).Previous != null)
                throw new Exception("First install");
            Directory.CreateDirectory(data);
            File.WriteAllText(Path.Combine(data, "boot.config"), "build-guid=test\n");
            File.WriteAllText(info, "Lunar Arena Project\nLunar Arena\n");
            Registry.Setup.SetValue("Unrelated", "keep");
            Package.Remember(new Plan { Root = root });
            if (Package.DefaultPath() != root || Package.Inspect(root).Action != "Reinstall" ||
                Registry.Setup.values.Count != 4 || (string)Registry.Setup.GetValue("Unrelated") != "keep")
                throw new Exception("Reinstallation");
            var active = Package.Inspect(root);
            if (!active.CanRemove) throw new Exception("Matching build");
            File.WriteAllText(Path.Combine(data, "boot.config"), "");
            bool missing = false;
            try { Package.Inspect(root); } catch (IOException) { missing = true; }
            if (!missing) throw new Exception("Stale registration");
            File.WriteAllText(Path.Combine(data, "boot.config"), "build-guid=test\n");
            Package.Forget(new Plan { Root = root + "-other", BuildId = Release.BuildId });
            if (Package.DefaultPath() != root) throw new Exception("Unrelated registration");
            Package.Forget(active);
            if (Registry.Setup.values.Count != 1 || Package.DefaultPath() != expected) throw new Exception("Cleanup");
            Package.Remember(active);
            File.WriteAllText(info, "Other Studio\nLunar Arena\n");
            bool refused = false;
            try { Package.Inspect(root); } catch (IOException) { refused = true; }
            if (!refused || File.ReadAllText(info) != "Other Studio\nLunar Arena\n")
                throw new Exception("Foreign installation");
            Console.WriteLine("INSTALLER STORAGE OK");
        }
        finally
        {
            File.Delete(info);
            File.Delete(Path.Combine(data, "boot.config"));
            if (Directory.Exists(data)) Directory.Delete(data);
            if (Directory.Exists(Path.Combine(root, "Game"))) Directory.Delete(Path.Combine(root, "Game"));
            if (Directory.Exists(root)) Directory.Delete(root);
        }
    }
}
#endif
