namespace Lunar.Sound
{
    using UnityEngine;

    /// <summary>Linked output protection when detonations coincide. No allocations on the audio thread.</summary>
    public sealed class PeakGuard : MonoBehaviour
    {
        private float gain = 1;
        private float recovery;
        internal volatile bool Night, Silent;

        private void Awake()
        {
            recovery = 1 - Mathf.Exp(-1f / (.075f * Mathf.Max(8000, AudioSettings.outputSampleRate)));
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (Silent)
            {
                System.Array.Clear(data, 0, data.Length);
                return;
            }
            float ceiling = Night ? .37f : .91f;
            for (int i = 0; i < data.Length; i += channels)
            {
                float peak = 0;
                for (int j = 0; j < channels; j++)
                {
                    float sample = data[i + j];
                    float magnitude = sample < 0 ? -sample : sample;
                    if (magnitude > peak) peak = magnitude;
                }
                gain += (1 - gain) * recovery;
                if (peak * gain > ceiling) gain = ceiling / peak;
                for (int j = 0; j < channels; j++) data[i + j] *= gain;
            }
        }
    }
}
