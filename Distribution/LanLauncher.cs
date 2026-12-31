using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;

internal static class LanLauncher
{
    static int Main(string[] args)
    {
        string folder = AppDomain.CurrentDomain.BaseDirectory;
        string game = Path.Combine(folder, "LunarArena.exe");
        if (!File.Exists(game))
        {
            Console.Error.WriteLine("Missing LunarArena.exe. Extract the entire archive into one folder.");
            return 1;
        }

        string name = Path.GetFileName(Assembly.GetExecutingAssembly().Location);
        int count = 2;
        if (!name.Equals("Launch-Two-Windows.exe", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Length == 0)
            {
                Console.WriteLine("Lunar Arena - LAN play on one PC");
                Console.WriteLine("Host in the first window. Connect the others to 127.0.0.1 on port 7777.");
                Console.Write("How many windows? [1-8] ");
                count = Console.IsInputRedirected ? Console.Read() - '0' : Console.ReadKey().KeyChar - '0';
            }
            else if (args.Length != 1 || !int.TryParse(args[0], out count)) return 1;
            if (count < 1 || count > 8) return 1;
        }

        try
        {
            for (int i = 1; i <= count; i++)
            {
                string log = Path.Combine(Path.GetTempPath(), "LunarArena-" + i + ".log");
                string options = "-lanWindow -lanPlayer" + i +
                    " -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile \"" + log + "\"";
                var start = new ProcessStartInfo(game, options) { WorkingDirectory = folder, UseShellExecute = false };
                using (Process child = Process.Start(start))
                    if (child == null) return 1;
            }
            return 0;
        }
        catch (Win32Exception error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}
