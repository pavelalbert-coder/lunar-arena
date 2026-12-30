using Lunar.Settings;
using Lunar.Simulation;
namespace Lunar.Sound
{
    using UnityEngine;
    using static UnityEngine.Mathf;

    internal sealed partial class GameAudio
    {
        private readonly RigAudio[] tanks = new RigAudio[GameRules.MaxTanks];
        private readonly AudioSource[] flights = new AudioSource[4];
        private Duel current;
        private int loopIndex;

        private sealed class RigAudio
        {
            public readonly AudioSource Engine, Tracks, Charge;
            public float Angle, Rpm, Cool, Hit, Jolt;
            public bool InPit, Started;

            public RigAudio(GameAudio audio)
            {
                Engine = audio.Source(Bus.Motors, true, 134);
                Tracks = audio.Source(Bus.Tracks, true, 152);
                Charge = audio.Source(Bus.Guns, true, 65);
            }

            public void Stop()
            {
                Engine.Stop();
                Tracks.Stop();
                Charge.Stop();
                Engine.volume = Tracks.volume = Charge.volume = 0;
            }
        }

        private void Loop(AudioSource src, string name, float level, float pan, float pitch, float speed)
        {
            if (src.clip != clips[name])
            {
                src.Stop();
                src.clip = clips[name];
                src.pitch = pitch;
                src.volume = 0;
            }
            src.panStereo = pan;
            src.pitch = Lerp(src.pitch, pitch, speed);
            src.volume = Lerp(src.volume, level, speed);
            if (level > 0 && !src.isPlaying)
            {
                src.Play();
                if (src.clip.length > .4f)
                    src.time = ((++loopIndex * 37) % 97) / 100f * src.clip.length;
            }
            else if (level == 0 && src.volume < .002f && src.isPlaying)
                src.Stop();
        }

        public void BeginRound(Duel game)
        {
            current = game;
            width = game.field.w;
            heat = duck = battleAge = 0;
            intense = false;
            result.Stop();
            foreach (var src in voices) src.Stop();
            for (int i = 0; i < tanks.Length; i++)
            {
                var r = tanks[i];
                r.Stop();
                r.Started = r.InPit = false;
                r.Rpm = r.Hit = r.Cool = r.Jolt = 0;
                if (i < game.tanks.Length)
                    r.Angle = game.tanks[i].angle;
            }
        }

        private void Vehicles(Duel game, bool fighting, int first, int second, float dt)
        {
            float speed = 1 - Exp(-dt*17);
            int count = fighting ? game.tanks.Length : 0;
            for (int i = 0; i < tanks.Length; i++)
            {
                var r = tanks[i];
                if (i >= count || game.tanks[i].hp <= 0)
                {
                    if (r.Engine.isPlaying || r.Tracks.isPlaying || r.Charge.isPlaying) r.Stop();
                    continue;
                }
                var t = game.tanks[i];
                bool local = i == first || i == second;
                float gain = local ? 1 : .68f / Sqrt(Max(1, count*.55f));
                float pan = Pan(t.x);
                if (!r.Started)
                {
                    r.Started = true;
                    Cue(starts[t.type], Bus.Motors, t.x, gain*.32f, 1, 120);
                    r.Engine.priority = local ? 57 : 137;
                    r.Tracks.priority = local ? 67 : 153;
                }
                float turn = Clamp01(Abs(t.angle-r.Angle) / Max(.01f, dt*2.7f));
                r.Angle = t.angle;
                float travel = Clamp01(Abs(t.v) / Max(.1f, t.spec.forward));
                r.Rpm = Lerp(r.Rpm, Max(travel, turn*.46f), speed*.69f);
                bool moving = r.Rpm > .07f;
                bool mud = game.field.Mud(t.x, t.z);
                float pitch = (.74f + r.Rpm*.46f) * Sqrt(Max(.01f, t.spec.enginePitch));
                if (mud) pitch *= .85f;
                if (t.v < -.1f) pitch *= .86f;
                Loop(r.Engine, moving ? engines[t.type] : idles[t.type],
                     gain*(moving ? .31f : .127f), pan, moving ? pitch : 1, speed);
                Loop(r.Tracks, mud ? "Mud" : "Tracks", moving ? gain*(.11f+.18f*r.Rpm) : 0,
                     pan, .53f+r.Rpm*.69f, speed);
                Loop(r.Charge, "Charge", t.loading ? gain*.33f : 0, pan,
                     .82f+1.83f*Clamp01(t.charge/Max(.01f,t.spec.chargeTime)), speed);
                if (r.Cool > 0 && t.cool <= 0)
                    Cue("Reload", Bus.Guns, t.x, .37f*gain, 1, 54);
                if (t.hit > r.Hit+.035f)
                    Cue("Hit", Bus.Tracks, t.x, .53f*gain, 1, 45);
                r.Cool = t.cool;
                r.Hit = t.hit;
                bool pit = false;
                foreach (var h in game.holes)
                {
                    float dx = t.x-h.x, dz = t.z-h.z;
                    if (dx*dx + dz*dz < h.radius*h.radius) { pit = true; break; }
                }
                r.Jolt -= dt;
                if (moving && pit != r.InPit && r.Jolt <= 0)
                {
                    Cue("Earth", Bus.Environment, t.x, .38f*gain);
                    r.Jolt = .25f;
                }
                r.InPit = pit;
            }
            for (int i = 0; i < flights.Length; i++)
            {
                var src = flights[i];
                if (!fighting || i >= game.shots.Count)
                {
                    if (src.isPlaying) src.Stop();
                    continue;
                }
                var shell = game.shots[i];
                Loop(src, "Fly", .095f, Pan(shell.x), .91f + .3f*shell.left/Max(.1f,shell.total), speed);
            }
        }
    }
}
