using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;

internal static class LanFirewall
{
    // Keep Windows paths entirely out of PowerShell syntax, including Unicode quotation marks.
    internal static string Command(string mode, string game, IPAddress address)
    {
        if (mode != "Check" && mode != "Add" && mode != "Remove") throw new ArgumentException("Invalid action");
        string script;
        using (var reader = new StreamReader(Package.Resource("lanRules"))) script = reader.ReadToEnd();
        if (script.Contains("\"")) throw new InvalidDataException("Unexpected quotes in firewall resource.");
        string path = Convert.ToBase64String(Encoding.UTF8.GetBytes(game));
        return "-NoProfile -NonInteractive -Command \"$ErrorActionPreference='Stop'\n" +
            "$env:PSModulePath=Join-Path $PSHOME 'Modules'\n" +
            "Import-Module NetSecurity,NetTCPIP,NetConnection\n" + script +
            "\n$game=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + path + "'))\n" +
            "try { exit (Invoke-LunarRules '" + mode + "' $game '" + address + "') } catch { exit 10 }\"";
    }

    private static int Run(string mode, Plan plan, IPAddress address)
    {
        string game = Path.Combine(plan.Game, "LunarArena.exe");
        Package.EnsureLocalPath(plan.Root, game);
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            Arguments = Command(mode, game, address), WorkingDirectory = Environment.SystemDirectory,
            UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden
        };
        if (mode != "Check") start.Verb = "runas";
        using (var process = Process.Start(start))
        {
            process.WaitForExit();
            return process.ExitCode;
        }
    }

    internal static string Add(Plan plan, IPAddress address)
    {
        try
        {
            switch (Run("Add", plan, address))
            {
                case 0: return "LAN rules configured for the selected network.";
                case 2: return "Existing firewall blocks may override the LAN rules. Check Windows Firewall.";
                case 3: return "Setup rules already exist for a different network or are disabled. Check Windows Firewall.";
            }
        }
        catch (Exception) { }
        return "LAN setup canceled or unavailable. You can still play locally.";
    }

    internal static bool Remove(Plan plan)
    {
        try
        {
            int check = Run("Check", plan, null);
            return check == 0 || (check == 4 && Run("Remove", plan, null) == 0);
        }
        catch (Exception) { return false; }
    }
}
