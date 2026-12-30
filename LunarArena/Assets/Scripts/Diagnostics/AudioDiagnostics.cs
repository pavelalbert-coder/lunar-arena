using Lunar.Matches;
using Lunar.Interface;
using Lunar.Settings;
#if UNITY_EDITOR
using System.Collections;
using UnityEngine;
using UnityEditor;

namespace Lunar.Diagnostics
{
    internal sealed partial class ArenaDiagnostics
    {
        internal IEnumerator MeterAudio()
        {
            audioTest = true;
            var original = matchHost.MatchOptions;
            var originalPreferences = audioHost.Preferences;
            var wasMuted = audioHost.Muted;
            var buffer = new float[2048];
            string report = "";
            try
            {
                audioHost.Muted = false;
                audioHost.Preferences = new Preferences();
                audioHost.Preferences.volumes[0] = 26;
                audioHost.ApplyAudio();
                for (int section = 0; section < 4; section++)
                {
                    if (section == 1)
                    {
                        menuHost.Open(Page.Audio);
                        yield return new WaitForSecondsRealtime(1);
                        matchHost.MatchOptions = new MatchOptions { local = 0, bots = 8, split = 4 };
                        matchHost.Begin();
                        menuHost.Open(Page.Watch);
                        audioHost.Preferences.volumes[6] = 0;
                    }
                    if (section == 2)
                    {
                        audioHost.Muted = true;
                        audioHost.ApplyAudio();
                    }
                    if (section == 3)
                    {
                        audioHost.Muted = false;
                        audioHost.Preferences.volumes[6] = 42;
                        audioHost.ApplyAudio();
                    }
                    yield return new WaitForSecondsRealtime(.9f);
                    float peak = 0;
                    double sum = 0;
                    for (int i = 0; i < 50; i++)
                    {
                        AudioListener.GetOutputData(buffer, 0);
                        foreach (float sample in buffer)
                        {
                            peak = Mathf.Max(peak, Mathf.Abs(sample));
                            sum += sample*sample;
                        }
                        yield return null;
                    }
                    report += $"section {section} peak={peak:F6} rms={System.Math.Sqrt(sum/(50*buffer.Length)):F6} focus={Application.isFocused} volume={AudioListener.volume} mixer={audioHost.Sound.Validate()}\n";
                    System.IO.File.WriteAllText("Library/ArenaAudioCheck.txt",report);
                }
                Debug.Log(report);
            }
            finally
            {
                audioHost.Preferences = originalPreferences;
                audioHost.Muted = wasMuted;
                matchHost.MatchOptions = original;
                audioHost.ApplyAudio();
                matchHost.Mode = State.Hangar;
                menuHost.Open(Page.Home);
                audioTest = false;
            }
        }
    }
}
#endif
