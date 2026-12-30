using Lunar.Simulation;
namespace Lunar.Settings
{
    [System.Serializable]
    internal sealed class Preferences
    {
        public int res = 1, display = 0, quality = 2, fps = 1, adapter;
        public bool shadows = true, effects = true, confirm = true, visible = true;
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
