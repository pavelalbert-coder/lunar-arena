using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;

// Inspect the final bytes without loading or running the installer.
public sealed class LunarPrivacy
{
    public Dictionary<string,string> Executables { get; } = new(StringComparer.OrdinalIgnoreCase);
    public byte[] Uninstaller { get; private set; }
    readonly Dictionary<string,string> vendors = new(StringComparer.OrdinalIgnoreCase);
    readonly List<byte[]> personal = new();
    int vendorPaths, own, entries;
    long remaining = 1024L * 1024 * 1024;
    public LunarPrivacy(string inventory)
    {
        foreach (var line in File.ReadLines(inventory))
        {
            var fields = line.Split(' ');
            vendors.Add(fields[0], fields[1]);
        }
        foreach (var value in new[] { Environment.UserName, Environment.MachineName })
            if (value.Length >= 5)
                foreach (var text in new[] { value, value.ToLowerInvariant(), value.ToUpperInvariant() })
                {
                    personal.Add(Encoding.UTF8.GetBytes(text));
                    personal.Add(Encoding.Unicode.GetBytes(text));
                }
    }

    static void Reject(string name, string reason)
    {
        throw new InvalidDataException(Path.GetFileName(name) + " - " + reason);
    }

    static bool Contains(byte[] data, string text)
    {
        return data.AsSpan().IndexOf(Encoding.UTF8.GetBytes(text)) >= 0 ||
            data.AsSpan().IndexOf(Encoding.Unicode.GetBytes(text)) >= 0;
    }

    void Inspect(string name, byte[] bytes, bool setup = false, int depth = 0)
    {
        string leaf = Path.GetFileName(name);
        if (depth > 4 || bytes.Length == 0) Reject(name, "incomplete input");
        bool vendor = vendors.TryGetValue(leaf, out var hash) &&
            Convert.ToHexString(SHA256.HashData(bytes)) == hash;
        bool executable = bytes.Length > 1 && bytes[0] == 'M' && bytes[1] == 'Z';
        if (!executable && (setup || leaf.EndsWith(".dll",StringComparison.OrdinalIgnoreCase) ||
            leaf.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))) Reject(name,"invalid PE");
        if (executable)
        {
            using var pe = new PEReader(new MemoryStream(bytes, false));
            bool game = leaf.Equals("Assembly-CSharp.dll", StringComparison.OrdinalIgnoreCase) ||
                leaf.StartsWith("Lunar.", StringComparison.OrdinalIgnoreCase);
            int records = 0;
            foreach (var entry in pe.ReadDebugDirectory())
            {
                if (entry.Type == DebugDirectoryEntryType.EmbeddedPortablePdb) Reject(name,"embedded symbols");
                if (entry.Type != DebugDirectoryEntryType.CodeView) continue;
                var cv = pe.ReadCodeViewDebugDirectoryData(entry);
                records++;
                var path = cv.Path.Replace('\\','/');
                if (String.IsNullOrWhiteSpace(path) || path.Contains("../")) Reject(name,"invalid CodeView");
                if (path.StartsWith("/") || path.Contains(':'))
                {
                    // Unity stamps the icon and Windows version in the launcher.
                    bool launcher = leaf == "LunarArena.exe" &&
                        cv.Guid == new Guid("18cc2126-6d84-4e25-bd9c-b674d5352459") &&
                        path == "C:/build/output/unity/unity/artifacts/WindowsPlayer/Win_x64_VS2026_VB_MD_nondev_m_r/WindowsPlayer_player_Master_mono_x64.pdb";
                    if (!vendor && !launcher) Reject(name,"absolute CodeView path");
                    vendorPaths++;
                }
            }
            if (game)
            {
                if (records != 1) Reject(name,"missing or duplicate CodeView");
                own++;
            }
            if (setup) Resources(pe, name);
        }
        if (!vendor)
        {
            foreach (var key in personal)
                if (bytes.AsSpan().IndexOf(key) >= 0) Reject(name,"local identity");
            foreach (string marker in new[] { @"\Users\", "/Us" + "ers/", "/ho" + "me/", @"\users\", "/us" + "ers/",
                @"\Documents\", "/Documents/", "github_pat_", "-----BEGIN " + "PRIVATE KEY-----", "-----BEGIN RSA " + "PRIVATE KEY-----" })
                if (Contains(bytes, marker)) Reject(name,"private string");
        }
        if (name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase) ||
            (bytes.Length >= 4 && bytes[0]==80 && bytes[1]==75 && bytes[2]==3 && bytes[3]==4))
            Archive(bytes, depth + 1);
    }

    void Resources(PEReader pe, string name)
    {
        var md = pe.GetMetadataReader();
        var dir = pe.PEHeaders.CorHeader.ResourcesDirectory;
        var block = pe.GetSectionData(dir.RelativeVirtualAddress).GetReader(0,dir.Size);
        var required = new HashSet<string> { "game","art","catalog","terms","notes","inventory","Uninstall.exe","lanRules" };
        foreach (var handle in md.ManifestResources)
        {
            var item = md.GetManifestResource(handle);
            string key = md.GetString(item.Name);
            if (!required.Remove(key) || !item.Implementation.IsNil) Reject(name,"unexpected resource");
            block.Offset = checked((int)item.Offset);
            int length = block.ReadInt32();
            if (length <= 0 || length > block.RemainingBytes) Reject(name,"resource size");
            var content = block.ReadBytes(length);
            Inspect(key == "game" ? "game.zip" : key, content);
            if (key == "Uninstall.exe")
            {
                Uninstaller = content;
                Executables.Add(key, Convert.ToHexString(SHA256.HashData(content)));
            }
        }
        if (required.Count != 0) Reject(name,"missing resources");
    }

    void Archive(byte[] data, int depth)
    {
        using var zip = new ZipArchive(new MemoryStream(data,false),ZipArchiveMode.Read);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in zip.Entries)
        {
            var name = entry.FullName.Replace('\\','/');
            if (!seen.Add(name) || name.Contains(':') || name.Split('/').Any(s=>s=="" || s=="." || s==".."))
                Reject("archive","unsafe entry");
            if (++entries > 5000 || entry.Length > 300000000 || (remaining -= entry.Length) < 0)
                Reject(name,"archive limits");
            using var stream = entry.Open();
            var content = new byte[checked((int)entry.Length)];
            stream.ReadExactly(content);
            if (stream.ReadByte()!=-1) Reject(name,"entry length");
            Inspect(name,content,false,depth);
            if (depth == 1 && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                Executables.Add(name, Convert.ToHexString(SHA256.HashData(content)));
        }
        if (seen.Count == 0) Reject("archive","empty");
        if (depth == 1 && (!seen.Contains("LunarArena.exe") || !seen.Contains("UnityPlayer.dll") ||
            !seen.Contains("LunarArena_Data/Managed/Assembly-CSharp.dll") || !seen.Contains("LunarArena_Data/boot.config")))
            Reject("archive","incomplete runtime");
    }

    public string Verify(string file)
    {
        string name = Path.GetFileName(file);
        try
        {
            Inspect(name,File.ReadAllBytes(file),name.EndsWith("-Setup.exe",StringComparison.OrdinalIgnoreCase));
            if (entries == 0 || own != 13) Reject(name,"incomplete game assemblies");
            return $"PRIVACY OK {name} entries={entries} game={own} vendorPaths={vendorPaths}";
        }
        catch (InvalidDataException) { throw; }
        catch (Exception) { Reject(name,"inspection incomplete"); throw; }
    }
}
