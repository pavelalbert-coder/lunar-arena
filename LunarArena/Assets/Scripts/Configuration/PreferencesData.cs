using Lunar.Simulation;
namespace Lunar.Settings
{
    // A LAN window starts at 720p. Only an explicit change to a control updates its saved value.
    internal sealed class DisplaySelection
    {
        private readonly Preferences saved;
        internal int Resolution { get; private set; }
        internal int Mode { get; private set; }
        internal int Width => Resolution switch { 0 => 1280, 2 => 2560, 3 => 3840, _ => 1920 };
        internal int Height => Width * 9 / 16;

        internal DisplaySelection(Preferences saved, bool lanWindow = false)
        {
            this.saved = saved;
            Resolution = lanWindow ? 0 : saved.res;
            Mode = lanWindow ? 1 : saved.display;
        }

        internal void Select(int resolution, int mode)
        {
            if (resolution != Resolution) saved.res = Resolution = resolution;
            if (mode != Mode) saved.display = Mode = mode;
        }
    }

    [System.Serializable]
    internal sealed class Preferences
    {
        // A fresh Windows slot starts in a smaller window than an explicit reset.
        internal static Preferences FirstWindowsLaunch() => new Preferences { res = 0, display = 1 };

        public int res = 1, display = 0, quality = 2, fps = 1, adapter;
        public bool shadows = true, effects = true, visible = true;
        // Keep the first six channel indices stable in saved preferences.
        public int[] volumes = (int[])AudioProfiles.Presets[0].Clone();
        public int audioProfile;
        public bool adaptiveMusic = true, stereo = true;

        public void Normalize()
        {
            if (res < 0 || res > 3) res = 1;
            if (display < 0 || display > 1) display = 0;
            if (quality < 0 || quality > 3) quality = 2;
            if (fps < 0 || fps > 4) fps = 1;
            if (adapter < 0 || adapter > 2) adapter = 0;
            room = room ?? "Tycho";
            if (!int.TryParse(port, out int number) || number < 1 || number > 65535) port = GameRules.DefaultPort;
            NormalizeAudio();
        }

        public void NormalizeAudio()
        {
            if (volumes == null || volumes.Length != 9)
            {
                var previous = volumes;
                volumes = (int[])AudioProfiles.Presets[0].Clone();
                if (previous != null) System.Array.Copy(previous, volumes, System.Math.Min(previous.Length, volumes.Length));
                audioProfile = 0;
            }
            audioProfile = UnityEngine.Mathf.Clamp(audioProfile, 0, 4);
            for (int i = 0; i < volumes.Length; i++)
                volumes[i] = UnityEngine.Mathf.Clamp(volumes[i], 0, 100);
        }
        public string room = "Tycho", port = GameRules.DefaultPort;
    }
}
