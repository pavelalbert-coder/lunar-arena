using UnityEngine;

namespace Lunar.Settings
{
    internal static class RunMode
    {
        // Process-only override. Never change preferences or the device volume.
        internal static readonly bool Automated = IsAutomated(System.Environment.GetCommandLineArgs());
        private static bool IsAutomated(string[] args)
        {
            if (Application.isBatchMode) return true;
            foreach (var arg in args)
                switch (arg)
                {
                    case "-silentTest": case "-uiCheck": case "-measureDrive":
                    case "-localLanCheck": case "-performanceCheck": case "-audioStress": return true;
                }
            return false;
        }
    }
}
