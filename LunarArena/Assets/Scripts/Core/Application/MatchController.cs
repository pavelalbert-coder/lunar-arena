using Lunar.Bots;
using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Simulation;
namespace Lunar.Matches
{
    using UnityEngine;
    using static UnityEngine.Mathf;

    /// <summary>Owns resolved random choices and totals for a whole match, across rounds.</summary>
    internal sealed class MatchController
    {
        public int MapSeed, Round;
        public float Elapsed;
        public readonly int[] Score = new int[2];
        public readonly int[] Models = new int[GameRules.MaxTanks], Skills = new int[GameRules.MaxTanks], Personalities = new int[GameRules.MaxTanks];
        public readonly int[] BankShots = new int[GameRules.MaxTanks], CoverShots = new int[GameRules.MaxTanks];

        public readonly int[] Points = new int[GameRules.MaxTanks], Rebounds = new int[GameRules.MaxTanks];
        public readonly System.Collections.Generic.List<int> Winners = new System.Collections.Generic.List<int>();
        public int Winner => Score[0] == Score[1] ? 2 : Score[0] > Score[1] ? 0 : 1;

        public void ResetStats()
        {
            Winners.Clear();
            foreach (System.Array values in new System.Array[] { Points, Rebounds, BankShots, CoverShots, totals })
                System.Array.Clear(values, 0, values.Length);
        }

        public void Begin(MatchOptions opt)
        {
            Score[0] = Score[1] = Round = 0;
            ResetStats();
            for (int i = 0; i < opt.Count; i++)
            {
                Models[i] = opt[i].Model == GameRules.RandomModel ? Random.Range(0, GameRules.ModelCount) : opt[i].Model;
                Skills[i] = opt[i].Skill == GameRules.RandomSkill ? Random.Range(0, GameRules.RandomSkill) : opt[i].Skill;
                int style = GameRules.NormalizePersonality(opt[i].Style);
                Personalities[i] = style == GameRules.RandomStyle
                    ? GameRules.PersonalityAt(Random.Range(0, GameRules.PersonalityCount))
                    : style;
            }
        }

        private readonly PlayerTotals[] totals = new PlayerTotals[GameRules.MaxTanks];

        public int TotalKills(int id) => totals[id].Kills;

        public void Collect(Duel duel, BotPilot[] pilots)
        {
            if (duel.winner < 2) Score[duel.winner]++;
            Winners.Add(duel.winner);
            foreach (var t in duel.tanks)
            {
                int i = t.id;
                if (t.hp > 0) t.points += 30;
                if (t.side == duel.winner) t.points += 50;
                Points[i] += t.points;
                Rebounds[i] += t.bankHits;
                totals[i].Add(t);
                if (pilots[i] != null)
                {
                    BankShots[i] += pilots[i].Banks;
                    CoverShots[i] += pilots[i].Breaches;
                }
            }

            Round++;
        }

        internal MatchLog Snapshot(Duel duel, MatchOptions options, bool live, string date)
        {
            int n = duel.tanks.Length;
            var m = new MatchLog
            {
                a = Score[0], b = Score[1], map = MapSeed, planet = options.PlanetName,
                date = date, humans = options.local, names = new string[n],
                models = new int[n], sides = new int[n], kills = new int[n],
                damage = new int[n], shots = new int[n], hits = new int[n], deaths = new int[n]
            };
            for (int i = 0; i < n; i++)
            {
                var t = duel.tanks[i];
                m.names[i] = options.NameOf(i);
                m.models[i] = t.type;
                m.sides[i] = t.side;
                var player = totals[i];
                if (live) player.Add(t);
                m.kills[i] = player.Kills;
                m.damage[i] = player.Damage;
                m.shots[i] = player.Shots;
                m.hits[i] = player.Hits;
                m.deaths[i] = player.Deaths;
            }

            if (!live)
            {
                m.points = (int[])Points.Clone();
                m.rebounds = (int[])Rebounds.Clone();
                m.rounds = Round;
            }
            return m;
        }

        public bool Finished(MatchOptions opt) => Round >= opt.roundCount;

        public void AdvanceMap(MatchOptions opt)
        {
            if (opt.newMap)
                MapSeed = Random.Range(1, 100000000);
        }

        public Duel CreateDuel(MatchOptions opt, Spec[] specs, int split, bool forPreview)
        {
            Field f = Field.Generate(MapSeed, opt.H, opt.density, opt.mud, opt.mirror);
            var bonuses = opt.Bonuses;
            var gates = bonuses[MatchOptions.Portals];
            f.gates = gates.enabled;
            f.gateInterval = gates.Interval;
            f.drops = false;
            for (int i=0; i<f.supplyRates.Length; i++)
            {
                f.supplyRates[i] = bonuses[i].enabled ? 1f / bonuses[i].Interval : 0;
                f.drops |= bonuses[i].enabled;
            }
            f.physics = opt.Physics;
            var bombs = bonuses[MatchOptions.Bombs];
            f.bombs = bombs.enabled;
            f.bombInterval = bombs.Interval;
            f.ConfigureMines(opt.mines);
            f.frequency = Max(.65f, 1 - (opt.Count - 2) * .06f);
            var models = new int[opt.Count];
            for (int i = 0; i < models.Length; i++)
                models[i] = forPreview ? (opt[i].Model == GameRules.RandomModel ? 1 : opt[i].Model) : Models[i];
            var d = forPreview ? Duel.Preview(models, split, f, specs, MapSeed + Round * GameRules.RoundSeedStride) : new Duel(models, split, f, specs, MapSeed + Round * GameRules.RoundSeedStride);
            d.StartEvents(MapSeed);
            d.StartSupplies();
            return d;
        }
    }
}
