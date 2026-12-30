using Lunar.Simulation;
namespace Lunar.Profiles
{
    using System.Collections.Generic;

    // Only the local player's row crosses the boundary from a match into persistent history.
    [System.Serializable]
    internal sealed class ProfileResult
    {
        public string date, planet;
        public bool online, pve, scored;
        public int model, side, won, lost, rounds, points, kills, deaths, hits, shots, damage, rebounds;

        public static ProfileResult From(MatchLog game, int i, bool online)
        {
            if (i < 0 || i >= game.humans) return null;
            return new ProfileResult {
                date = game.date, planet = game.planet, online = online, pve = game.humans < game.names.Length,
                model = game.models[i], side = game.sides[i], rounds = game.rounds,
                won = game.sides[i] == 0 ? game.a : game.b, lost = game.sides[i] == 0 ? game.b : game.a,
                scored = game.points != null, points = game.points?[i] ?? 0, rebounds = game.rebounds?[i] ?? 0,
                kills = game.kills[i], deaths = game.deaths[i], hits = game.hits[i], shots = game.shots[i], damage = game.damage[i]
            };
        }

        public bool Included(int filter) => filter == 0 || filter == (pve ? 2 : 1);
    }

    [System.Serializable]
    internal struct ProfileTotals
    {
        public int matches, wins, draws, kills, deaths, hits, shots, scored, rebounds;
        public long points, damage;
        public int Losses => matches - wins - draws;

        public void Add(ProfileResult result)
        {
            matches++;
            if (result.won > result.lost) wins++;
            else if (result.won == result.lost) draws++;
            if (result.scored) scored++;
            kills += result.kills;
            deaths += result.deaths;
            shots += result.shots;
            hits += result.hits;
            damage += result.damage;
            points += result.points;
            rebounds += result.rebounds;
        }

        public void Merge(ProfileTotals other)
        {
            matches += other.matches;
            wins += other.wins;
            draws += other.draws;
            scored += other.scored;
            kills += other.kills;
            deaths += other.deaths;
            hits += other.hits;
            shots += other.shots;
            damage += other.damage;
            points += other.points;
            rebounds += other.rebounds;
        }
    }

    [System.Serializable]
    internal sealed class ProfileStats
    {
        public const int HistoryLimit = 30;
        public List<ProfileResult> recent = new List<ProfileResult>();
        public ProfileTotals[] pvp = new ProfileTotals[GameRules.ModelCount];
        public ProfileTotals[] pve = new ProfileTotals[GameRules.ModelCount];

        public ProfileTotals Totals(int filter, int model = -1)
        {
            var sum = new ProfileTotals();
            for (int i = 0; i < GameRules.ModelCount; i++)
            {
                if (model >= 0 && model != i) continue;
                if (filter != 2) sum.Merge(pvp[i]);
                if (filter != 1) sum.Merge(pve[i]);
            }
            return sum;
        }

        public void Add(ProfileResult result)
        {
            if (result == null) return;
            var byTank = result.pve ? pve : pvp;
            byTank[result.model].Add(result);
            recent.Insert(0,result);
            if (recent.Count > HistoryLimit) recent.RemoveAt(HistoryLimit);
        }

        public void Normalize()
        {
            if (recent == null) recent = new List<ProfileResult>();
            recent.RemoveAll(r => r == null || r.model < 0 || r.model >= GameRules.ModelCount);
            if (recent.Count > HistoryLimit) recent.RemoveRange(HistoryLimit, recent.Count-HistoryLimit);
            if (pvp?.Length != GameRules.ModelCount) System.Array.Resize(ref pvp, GameRules.ModelCount);
            if (pve?.Length != GameRules.ModelCount) System.Array.Resize(ref pve, GameRules.ModelCount);
        }
    }
}
