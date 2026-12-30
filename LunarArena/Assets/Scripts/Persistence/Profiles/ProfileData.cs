using Lunar.Simulation;
namespace Lunar.Profiles
{
    using System.Collections.Generic;

    [System.Serializable]
    internal sealed class Profile
    {
        public string name;
        public ProfileStats stats = new ProfileStats();
        public int model, color, icon, pattern;

        public Profile Copy() => (Profile)MemberwiseClone();
        public bool Matches(Profile other) => name == other.name && model == other.model &&
            color == other.color && icon == other.icon && pattern == other.pattern;
    }

    [System.Serializable]
    internal sealed class MatchLog
    {
        public string date, planet;
        public int a, b, map, humans, rounds;
        public int[] points, rebounds;
        public string[] names;
        public int[] sides, models, kills, damage, shots, hits, deaths;

        public bool PrepareForDisplay()
        {
            int count = names?.Length ?? 0;
            if (count < 2 || count > GameRules.MaxTanks || humans < 0 || humans > count ||
                sides == null || sides.Length < count || models == null || models.Length < count ||
                kills == null || kills.Length < count || damage == null || damage.Length < count ||
                shots == null || shots.Length < count || hits == null || hits.Length < count ||
                deaths == null || deaths.Length < count) return false;
            for (int i = 0; i < count; i++)
                if (models[i] < 0 || models[i] >= GameRules.ModelCount || sides[i] < 0 || sides[i] > 1)
                    return false;
            // Use the compact table when points and rebound totals are unavailable.
            if (points == null || rebounds == null || points.Length == 0 || rebounds.Length == 0)
                points = rebounds = null;
            return points == null || (points.Length >= count && rebounds.Length >= count);
        }
    }

    [System.Serializable]
    internal sealed class Store
    {
        public List<Profile> users = new List<Profile>();
        public const int Limit = 8;
        // Match indices remain contiguous, even if a single player uses keyboard 2.
        public bool soloSecond;
        public int Keyboard(int index) => users.Count == 1 && soloSecond ? 1 : index;
        public int Find(string name) => users.FindIndex(p => p.name == name);
        public bool CanPlay(string[] names, int count) => count == 0 ||
            (count >= 1 && count <= 2 && names.Length >= count && Find(names[0]) >= 0 &&
             (count == 1 || (names[1] != names[0] && Find(names[1]) >= 0)));

        public int SeatOf(string[] names, string name)
        {
            int i = System.Array.IndexOf(names,name);
            return i < 0 ? -1 : Keyboard(i);
        }

        public void NormalizeSeats(string[] names)
        {
            if (Find(names[0]) < 0) names[0] = "";
            if (Find(names[1]) < 0 || names[1] == names[0]) names[1] = "";
            if (users.Count == 1)
            {
                if (names[1] != "") soloSecond = true;
                names[0] = users[0].name;
                names[1] = "";
                return;
            }
            if (soloSecond && users.Count == 2 && names[1] == "")
            {
                names[1] = names[0];
                names[0] = "";
            }
            soloSecond = false;
            foreach (var p in users)
            {
                if (p.name == names[0] || p.name == names[1]) continue;
                if (names[0] == "") names[0] = p.name;
                else if (names[1] == "") names[1] = p.name;
                else break;
            }
        }

        public void Assign(string[] names, int seat, string name)
        {
            if (Find(name) < 0) return;
            if (users.Count == 1) soloSecond = seat == 1;
            else
            {
                if (names[1-seat] == name) names[1-seat] = names[seat];
                names[seat] = name;
            }
        }

        public static Profile NewProfile(System.Random random) => new Profile {
            name = "", model = random.Next(GameRules.ModelCount), color = random.Next(8),
            pattern = random.Next(3), icon = random.Next(8)
        };

        public bool SaveProfile(string[] seats, int index, Profile value)
        {
            string name = value.name.Trim();
            int found = Find(name);
            if (name.Length == 0 || name.Length > 12 ||
                (found >= 0 && found != index)) return false;
            var copy = value.Copy();
            copy.name = name;
            if (index < 0)
            {
                if (users.Count >= Limit) return false;
                copy.stats = new ProfileStats();
                users.Add(copy);
                NormalizeSeats(seats);
            }
            else
            {
                UpdateReferences(seats, users[index].name, name);
                copy.stats = users[index].stats;
                users[index] = copy;
            }
            return true;
        }

        public bool DeleteProfile(string[] seats, int index)
        {
            if (index < 0 || index >= users.Count) return false;
            UpdateReferences(seats, users[index].name, null);
            users.RemoveAt(index);
            NormalizeSeats(seats);
            return true;
        }

        private static void UpdateReferences(string[] seats, string old, string replacement)
        {
            for (int i = 0; i < seats.Length; i++)
                if (seats[i] == old)
                {
                    seats[i] = replacement ?? "";
                }
        }

        public void Record(string owner, MatchLog game, int player, bool online)
        {
            int index = Find(owner);
            if (index >= 0) users[index].stats.Add(ProfileResult.From(game, player, online));
        }

        public bool Repair()
        {
            bool changed = users == null;
            if (users == null) users = new List<Profile>();
            changed |= users.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.name)) > 0;
            foreach (var p in users)
            {
                if (p.stats == null) p.stats = new ProfileStats();
                p.stats.Normalize();
                if (p.model < 0 || p.model >= GameRules.ModelCount) { p.model = 0; changed = true; }
                if (p.color < 0 || p.color > 7) { p.color = 0; changed = true; }
                if (p.pattern < 0 || p.pattern > 2) { p.pattern = 0; changed = true; }
                if (p.icon < 0 || p.icon > 7) { p.icon = 0; changed = true; }
            }
            return changed;
        }
    }
}
