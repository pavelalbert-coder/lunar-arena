using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

// Copy only VERSIONINFO from the compiler-generated template. Keep the Unity icon and manifest.
public static class LunarWindowsVersion
{
    const int Version = 16, Id = 1;
    delegate bool LanguageCallback(IntPtr module, IntPtr type, IntPtr name, ushort language, IntPtr data);

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibraryEx(string path, IntPtr file, uint flags);
    [DllImport("kernel32")]
    static extern bool FreeLibrary(IntPtr module);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool EnumResourceLanguages(IntPtr module, int type, int name, LanguageCallback callback, IntPtr data);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr FindResource(IntPtr module, int name, int type);
    [DllImport("kernel32", SetLastError = true)]
    static extern uint SizeofResource(IntPtr module, IntPtr resource);
    [DllImport("kernel32", SetLastError = true)]
    static extern IntPtr LoadResource(IntPtr module, IntPtr resource);
    [DllImport("kernel32")]
    static extern IntPtr LockResource(IntPtr resource);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr BeginUpdateResource(string path, bool deleteExisting);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool UpdateResource(IntPtr update, int type, int name, ushort language, byte[] bytes, uint length);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool EndUpdateResource(IntPtr update, bool discard);

    static IntPtr OpenData(string path)
    {
        IntPtr handle = LoadLibraryEx(path, IntPtr.Zero, 2); // LOAD_LIBRARY_AS_DATAFILE
        if (handle == IntPtr.Zero) throw new Win32Exception();
        return handle;
    }

    public static void Apply(string template, string target)
    {
        byte[] bytes;
        IntPtr source = OpenData(template);
        try
        {
            IntPtr resource = FindResource(source, Id, Version);
            if (resource == IntPtr.Zero) throw new Win32Exception();
            bytes = new byte[SizeofResource(source, resource)];
            IntPtr data = LockResource(LoadResource(source, resource));
            if (data == IntPtr.Zero || bytes.Length == 0) throw new Win32Exception();
            Marshal.Copy(data, bytes, 0, bytes.Length);
        }
        finally { FreeLibrary(source); }

        var languages = new System.Collections.Generic.List<ushort>();
        IntPtr game = OpenData(target);
        try
        {
            if (!EnumResourceLanguages(game, Version, Id, (m,t,n,lang,d) => {
                languages.Add(lang);
                return true;
            }, IntPtr.Zero)) throw new Win32Exception();
        }
        finally { FreeLibrary(game); }

        IntPtr update = BeginUpdateResource(target, false);
        if (update == IntPtr.Zero) throw new Win32Exception();
        bool discard = true;
        try
        {
            foreach (ushort language in languages)
                if (!UpdateResource(update, Version, Id, language, bytes, (uint)bytes.Length))
                    throw new Win32Exception();
            discard = false;
        }
        finally
        {
            if (!EndUpdateResource(update, discard) && !discard) throw new Win32Exception();
        }
    }
}
