using Lunar.Settings;
using Lunar.Simulation;
namespace Lunar.Storage
{
    using System;
    using UnityEngine;

    // Repair only persisted settings. Wire validation stays strict.
    internal static class SaveRepair
    {
        private static int Range(int n, int min, int max, int fallback) =>
            n < min || n > max ? fallback : n;

        private static int[] Slots(int[] input, int[] defaults, int max)
        {
            if (input != null)
                for (int i = 0; i < Math.Min(input.Length, defaults.Length); i++)
                    defaults[i] = Range(input[i], 0, max, defaults[i]);
            return defaults;
        }

        private static KeyCode[] Controls(KeyCode[] keys)
        {
            var defaults = TankInput.Defaults();
            var result = new KeyCode[defaults.Length];
            // Reserve valid bindings first. A fallback must never displace another custom key.
            for (int i = 0; keys != null && i < Math.Min(result.Length, keys.Length); i++)
                if (keys[i] != KeyCode.None && Enum.IsDefined(typeof(KeyCode), keys[i]) &&
                    Array.IndexOf(result, keys[i]) < 0)
                    result[i] = keys[i];
            for (int i = 0; i < result.Length; i++)
                if (result[i] == KeyCode.None)
                    result[i] = Array.IndexOf(result, defaults[i]) < 0 ? defaults[i] :
                        Array.Find(defaults, key => Array.IndexOf(result, key) < 0);
            return result;
        }

        internal static void Normalize(MatchOptions o, bool simulation)
        {
            var d = new MatchOptions();
            o.local = simulation ? 0 : Range(o.local, 1, GameRules.LocalSeats, d.local);
            o.bots = Mathf.Clamp(o.bots, 2 - o.local, GameRules.MaxTanks - o.local);
            o.split = Range(o.split, 1, GameRules.MaxTanks - 1, d.split);
            o.roundCount = Range(o.roundCount, 1, GameRules.MaxRounds, d.roundCount);
            o.size = Range(o.size, 0, 3, d.size);
            o.density = Range(o.density, 0, 2, d.density);
            o.mud = Range(o.mud, 0, 3, d.mud);
            o.mines = Range(o.mines, 0, 3, d.mines);
            o.rate = Range(o.rate, 0, 2, d.rate);
            if ((uint)o.Physics > (uint)PhysicsLevel.Chaos) o.Physics = d.Physics;
            o.model = Slots(o.model, d.model, GameRules.RandomModel);
            if (!simulation) Array.Fill(d.level, MatchOptions.DefaultOpponentSkill, o.local, GameRules.MaxTanks - o.local);
            o.level = Slots(o.level, d.level, GameRules.RandomSkill);
            o.style = Slots(o.style, d.style, GameRules.RandomStyle);
            for (int i = 0; i < o.style.Length; i++)
                o.style[i] = GameRules.NormalizePersonality(o.style[i]);
            o.color = Slots(o.color, d.color, 7);
            o.pattern = Slots(o.pattern, d.pattern, 2);
            for (int i = 0; o.names != null && i < Math.Min(o.names.Length, d.names.Length); i++)
                d.names[i] = o.names[i] ?? "";
            o.names = d.names;
            o.keys = Controls(o.keys);
            var original = o.bonuses;
            var bonuses = o.Bonuses;
            for (int i = 0; i < bonuses.Length; i++)
            {
                if (original != null && i < original.Length) bonuses[i] = original[i];
                bonuses[i].rate = Range(bonuses[i].rate, 0, 2, 1);
            }
        }
    }
}
