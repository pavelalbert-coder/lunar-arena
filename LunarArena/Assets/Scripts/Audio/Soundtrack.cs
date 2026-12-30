using Lunar.Settings;
using Lunar.Simulation;
namespace Lunar.Sound
{
    using UnityEngine;
    using static UnityEngine.Mathf;

    internal sealed partial class GameAudio
    {
        private AudioSource menu, orbit, combat, finale, result;
        private float battleAge;
        private bool intense;

        private AudioSource Music(string name)
        {
            var src = Source(Bus.Music, true, 16);
            src.clip = clips[name];
            return src;
        }

        private void SetupMusic()
        {
            menu = Music("Tycho");
            orbit = Music("Orbita");
            combat = Music("Prulom");
            finale = Music("Finale");
            result = Source(Bus.Music, false, 12);
            for (int i = 0; i < flights.Length; i++)
                flights[i] = Source(Bus.Environment, true, 178);
        }

        public void EndRound(int winner, int team, bool bothSidesLocal)
        {
            result.clip = clips[winner == 2 ? "Draw" : bothSidesLocal || winner == team ? "Victory" : "Defeat"];
            result.volume = .76f;
            result.Play();
        }

        private static void Fade(AudioSource src, float target, float step)
        {
            if (target > 0 && !src.isPlaying) src.Play();
            src.volume = MoveTowards(src.volume, target, step);
            if (src.volume == 0 && target == 0 && src.isPlaying) src.Stop();
        }

        public void Update(Duel game, bool fighting, bool paused, bool home, bool hangar, int first, int second)
        {
            float dt = Min(Time.unscaledDeltaTime, .1f);
            Mix(dt);
            bool active = game != null && game == current && fighting;
            Vehicles(game, active, first, second, dt);
            if (active) battleAge += dt;
            heat = MoveTowards(heat, 0, dt*.43f);
            duck = MoveTowards(duck, 0, dt*.85f);
            bool lastPair = active && game.tanks.Length > 2 && game.Alive(0)+game.Alive(1) == 2;
            if (active)
                intense = prefs.adaptiveMusic && battleAge > 2.5f && (lastPair || heat > (intense ? .44f : 1.76f));
            float mix = (1-duck) * (active ? .71f : paused ? .26f : 0);
            float step = dt*.49f;
            Fade(menu, hangar ? (home ? .82f : .45f) : 0, step);
            Fade(orbit, !intense ? mix : 0, step);
            if (intense && mix > 0 && !combat.isPlaying)
            {
                // Both tracks share a 128 BPM downbeat and a common DSP start.
                double start = AudioSettings.dspTime + .08;
                combat.PlayScheduled(start);
                finale.PlayScheduled(start);
            }
            combat.volume = MoveTowards(combat.volume, intense ? mix : 0, step);
            finale.volume = MoveTowards(finale.volume, intense && lastPair ? mix*.67f : 0, step);
            if (combat.volume == 0 && finale.volume == 0 && combat.isPlaying)
            {
                combat.Stop();
                finale.Stop();
            }
            if (hangar && result.isPlaying)
                result.volume = MoveTowards(result.volume, 0, dt);
        }
    }
}
