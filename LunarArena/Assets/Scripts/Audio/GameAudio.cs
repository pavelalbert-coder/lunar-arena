using Lunar.Settings;
using Lunar.Simulation;
namespace Lunar.Sound
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Audio;
    using static UnityEngine.Mathf;

    /// <summary>One local mix. Network packets carry game events only.</summary>
    internal sealed partial class GameAudio
    {
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly AudioMixer mixer;
        private readonly AudioMixerGroup[] groups = new AudioMixerGroup[9];
        private readonly string[] channels = System.Enum.GetNames(typeof(Bus));
        private readonly float[] levels = new float[9];
        private readonly GameObject root;
        private readonly AudioSource[] voices = new AudioSource[16];
        private readonly AudioHighPassFilter[] filters = new AudioHighPassFilter[16];
        private Preferences prefs;
        private bool muted, initialized;
        internal static bool Automated => RunMode.Automated;
        private bool silent;
        internal void SilenceTests(bool value)
        {
            silent = Automated || value;
            if (silent) AudioListener.volume = 0;
        }
        private int sequence;
        private float heat, duck, width = 18;
        private readonly string[] shots = {"Fire0","Fire1","Fire2","Fire3","Fire4"};
        private readonly string[] idles = {"Idle0","Idle1","Idle2","Idle3","Idle4"};
        private readonly string[] engines = {"Drive0","Drive1","Drive2","Drive3","Drive4"};
        private readonly string[] starts = {"Start0","Start1","Start2","Start3","Start4"};

        public GameAudio(GameObject owner)
        {
            SilenceTests(false);
            root = new GameObject("Local audio");
            root.transform.SetParent(owner.transform, false);
            mixer = Resources.Load<AudioMixer>("Arena");
            foreach (var clip in Resources.LoadAll<AudioClip>("Sound"))
            {
                clips.Add(clip.name, clip);
                if (clip.loadState == AudioDataLoadState.Unloaded)
                    clip.LoadAudioData();
            }
            for (int i = 1; i < groups.Length; i++)
            {
                var found = mixer.FindMatchingGroups(channels[i]);
                if (found.Length != 1)
                    throw new System.InvalidOperationException("Missing audio bus " + channels[i]);
                groups[i] = found[0];
            }
            for (int i = 0; i < voices.Length; i++)
            {
                voices[i] = Source(Bus.Effects, false, 84);
                filters[i] = voices[i].gameObject.AddComponent<AudioHighPassFilter>();
                filters[i].cutoffFrequency = 145;
                filters[i].enabled = false;
            }
            for (int i = 0; i < tanks.Length; i++)
                tanks[i] = new RigAudio(this);
            SetupMusic();
            AudioListener.volume = 0;
        }

        private AudioSource Source(Bus bus, bool loop, int priority)
        {
            var node = new GameObject(channels[(int)bus]);
            node.transform.SetParent(root.transform, false);
            var src = node.AddComponent<AudioSource>();
            src.outputAudioMixerGroup = groups[(int)bus];
            src.playOnAwake = false;
            src.loop = loop;
            src.volume = 0;
            src.priority = priority;
            src.dopplerLevel = 0;
            return src;
        }

        public void Apply(Preferences preferences, bool mute)
        {
            prefs = preferences;
            muted = mute;
        }

        private float Pan(float x) => prefs.stereo ? Clamp(x / width, -.9f, .9f) : 0;
        private AudioSource preview;

        internal void Preview(Bus bus)
        {
            if (!preview) preview = Source(bus, false, 70);
            preview.Stop();
            preview.outputAudioMixerGroup = groups[(int)bus];
            preview.clip = clips[bus == Bus.Motors ? engines[0] : bus == Bus.Guns ? shots[0] : "Blast0"];
            preview.volume = Night ? .365f : .5f;
            preview.Play();
        }

        internal void StopPreview()
        {
            if (preview) preview.Stop();
        }

        private bool Night => prefs.audioProfile == 3;

        // Apply exposed mixer gains after Awake, smoothing changes on the audio controls.
        private void Mix(float dt)
        {
            float speed = 1 - Exp(-dt * 17);
            float target = silent || muted || !Application.isFocused ? 0 : prefs.volumes[0] * .01f;
            AudioListener.volume = target == 0 ? 0 : Lerp(AudioListener.volume, target, speed);
            for (int i = 1; i < channels.Length; i++)
            {
                float goal = prefs.volumes[i] * .01f;
                if (initialized && levels[i] == goal)
                    continue;
                levels[i] = !initialized || Abs(levels[i] - goal) < .002f ? goal : Lerp(levels[i], goal, speed);
                if (!mixer.SetFloat(channels[i], 20 * Log10(Max(.0001f, levels[i]))) && !initialized)
                    Debug.LogError("Missing mixer parameter " + channels[i]);
            }
            initialized = true;
        }

        public void Click() => Cue("Click", Bus.Menu, 0, .35f);

        private void Cue(string name, Bus bus, float x, float volume, float pitch = 1, int priority = 82)
        {
            int slot = -1;
            float weakest = -1;
            for (int i = 0; i < voices.Length; i++)
            {
                var v = voices[i];
                if (!v.isPlaying) { slot = i; break; }
                if (v.priority < priority) continue;
                float age = v.time / Max(.01f, v.clip.length);
                float weight = v.priority + age;
                if (weight > weakest) { slot = i; weakest = weight; }
            }
            if (slot < 0) return;
            var src = voices[slot];
            src.Stop();
            src.clip = clips[name];
            src.priority = priority;
            src.outputAudioMixerGroup = groups[(int)bus];
            src.panStereo = Pan(x);
            src.pitch = pitch * (1 + ((sequence++ % 5) - 2) * .013f);
            filters[slot].enabled = Night && bus != Bus.Menu;
            src.volume = volume * (Night ? .73f : 1);
            src.Play();
        }

        public void Event(string kind, Duel game, float x, float z, int id)
        {
            width = game.field.w;
            switch (kind)
            {
                case "fire":
                    var gun = game.tanks[id];
                    Cue(shots[gun.type], Bus.Guns, x, .69f, Sqrt(Max(.01f, gun.spec.shotPitch)), 31);
                    heat += .65f;
                    break;
                case "blast":
                    bool near = false;
                    foreach (var tank in game.tanks)
                    {
                        float dx = x-tank.x, dz = z-tank.z;
                        if (dx*dx + dz*dz < 4) { near = true; break; }
                    }
                    Cue(near ? "Blast1" : "Blast0", Bus.Explosions, x, .48f, 1, 63);
                    duck = Max(duck, .35f);
                    heat += .47f;
                    break;
                case "wreck":
                    Cue("Blast2", Bus.Explosions, x, .65f, 1, 25);
                    duck = .66f;
                    heat += 1.5f;
                    break;
                case ExplosionRules.Cue:
                    Cue("Mine", Bus.Explosions, x, .49f, 1, 57);
                    duck = .43f;
                    heat += .75f;
                    break;
                case "bounce": Cue("Bounce", Bus.Environment, x, .42f); break;
                case "debris":
                    var cell = game.field.At((int)((x+width)/2), (int)((z+game.field.h)/2));
                    Cue(cell?.kind == Field.Kind.Fiber ? "Fiber" : cell?.kind == Field.Kind.Crate ? "Crate" : "Concrete", Bus.Environment, x, .52f);
                    break;
                case "land":
                case "touchdown": Cue("Land", Bus.Environment, x, .55f); break;
                case "pickup": Cue("Pickup", Bus.Effects, x, .42f); break;
                case "signal": Cue("Signal", Bus.Effects, x, .34f); break;
                case "warning": Cue("Warning", Bus.Effects, x, .32f); break;
                case "warp": Cue("Portal", Bus.Effects, x, .47f); break;
                case "arrival": Cue("Pickup", Bus.Effects, x, .28f, .76f); break;
            }
            heat = Min(5, heat);
        }

        public bool Validate()
        {
            if (clips.Count != 48 || !initialized) return false;
            foreach (var clip in clips.Values)
                if (clip.loadState == AudioDataLoadState.Failed) return false;
            for (int i = 1; i < channels.Length; i++)
                if (!mixer.GetFloat(channels[i], out float level) || !groups[i]) return false;
            return true;
        }
    }
}
