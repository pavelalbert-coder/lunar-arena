using Lunar.Simulation;
namespace Lunar.Transport
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using static Lunar.Transport.LanWire;

    public class LanRoom
    {
        public class Seat
        {
            public string name;
            public int owner, slot, side, model, color, pattern, icon;
            public void WriteProfile(BinaryWriter w)
            {
                w.Write(name);
                w.Write(model);
                w.Write(color);
                w.Write(pattern);
                w.Write(icon);
            }

            public static Seat ReadProfile(BinaryReader r) => new Seat
            {
                name = r.Label(12), model = r.Number(GameRules.ModelCount-1), color = r.Number(7),
                pattern = r.Number(2), icon = r.Number(7)
            };
            public bool ready;
            public void Write(BinaryWriter w)
            {
                WriteProfile(w);
                w.Write(owner);
                w.Write(slot);
                w.Write(side);
                w.Write(ready);
            }

            public static Seat Read(BinaryReader r)
            {
                var a = ReadProfile(r);
                a.owner = r.Number(1000000);
                a.slot = r.Number(1);
                a.side = r.Number(1);
                a.ready = r.ReadBoolean();
                return a;
            }
        }

        public List<Seat> people = new List<Seat>();
        public string name;
        public bool coop, late;
        public int cap, revision;
        // Capacity counts all tanks. Co-op must retain at least one opponent.
        internal static int HumanLimit(int capacity, bool cooperative) => capacity - (cooperative ? 1 : 0);
        public int PlayerCapacity => HumanLimit(cap, coop);
        public int Split
        {
            get
            {
                int n = 0;
                foreach (var seat in people)
                    if (seat.side == 0)
                        n++;
                return n;
            }
        }

        public string MissingTeam => Split == 0 ? "A" : !coop && Split == people.Count ? "B" : "";
        public bool Pending(Seat seat) => seat.owner != 0 && seat.slot == 0 && !seat.ready;
        public bool CanStart => MissingTeam == "" && !people.Exists(Pending);
        public int Index(int id, int slot) => people.FindIndex(a => a.owner == id && a.slot == slot);
        public int Slots(int id) => people.FindAll(a => a.owner == id).Count;

        public void Change()
        {
            revision++;
            foreach (var a in people)
                a.ready = a.owner == 0;
            people.Sort((a, b) => a.side != b.side ? a.side - b.side : a.owner != b.owner ? a.owner - b.owner : a.slot - b.slot);
        }

        public void Ready(int id, bool value, int version, int slot = 0)
        {
            if (id == 0 || version != revision || slot != 0) return;
            foreach (var seat in people)
                if (seat.owner == id) seat.ready = value;
        }

        private HashSet<string> OtherNames(int owner)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var seat in people)
                if (seat.owner != owner) used.Add(seat.name);
            return used;
        }

        private static string RoomName(HashSet<string> used, string name)
        {
            if (used.Add(name)) return name;
            int length = Math.Min(9, name.Length);
            if (length > 0 && char.IsHighSurrogate(name[length - 1])) length--;
            string prefix = name.Substring(0, length) + " ";
            int n = 2;
            while (!used.Add(prefix + n)) n++;
            return prefix + n;
        }

        // Compare the visible roster after resolving aliases. An accepted edit need not change it.
        public bool UpdateProfiles(int owner, Seat[] updates) => UpdateProfiles(owner, updates, out _);

        internal bool UpdateProfiles(int owner, Seat[] updates, out bool changed)
        {
            changed = false;
            if (updates.Length != Slots(owner) || updates.Length < 1 || updates.Length > 2) return false;
            var used = OtherNames(owner);
            for (int i = 0; i < updates.Length; i++)
                if (Index(owner, i) < 0 || string.IsNullOrWhiteSpace(updates[i].name)) return false;
            for (int i = 0; i < updates.Length; i++)
            {
                var seat = people[Index(owner, i)];
                var profile = updates[i];
                string alias = RoomName(used, profile.name);
                if (seat.name == alias && seat.model == profile.model && seat.color == profile.color &&
                    seat.icon == profile.icon && seat.pattern == profile.pattern) continue;
                changed = true;
                seat.name = alias;
                seat.model = profile.model;
                seat.color = profile.color;
                seat.icon = profile.icon;
                seat.pattern = profile.pattern;
            }
            return true;
        }

        public bool Add(int id, string[] names) => Add(id, Array.ConvertAll(names, n => new Seat{name = n}));

        public bool Add(int id, Seat[] profiles)
        {
            if (profiles.Length < 1 || profiles.Length > 2 || people.Count + profiles.Length > PlayerCapacity || Index(id, 0) >= 0)
                return false;
            var used = OtherNames(id);
            for (int i = 0; i < profiles.Length; i++)
            {
                var profile = profiles[i];
                string nick = RoomName(used, profile.name);
                int side = coop || Split * 2 <= people.Count ? 0 : 1;
                people.Add(new Seat{owner = id, slot = i, name = nick, side = side, color = profile.color,
                    model = profile.model, pattern = profile.pattern, icon = profile.icon});
            }

            Change();
            return true;
        }

        public void Write(BinaryWriter w)
        {
            w.Write(name);
            w.Write(coop);
            w.Write(late);
            w.Write(cap);
            w.Write(revision);
            w.Write(people.Count);
            foreach (var seat in people)
                seat.Write(w);
        }

        public static LanRoom Read(BinaryReader r)
        {
            var room = new LanRoom{name = r.Label(16), coop = r.ReadBoolean(), late = r.ReadBoolean(), cap = r.Number(GameRules.MaxTanks, 2), revision = r.Number(int.MaxValue)};
            int count = r.Number(room.PlayerCapacity, 1);
            for (int i = 0; i < count; i++)
            {
                Seat a = Seat.Read(r);
                if (room.Index(a.owner, a.slot) >= 0 || room.coop && a.side != 0)
                    throw new InvalidDataException();
                room.people.Add(a);
            }

            return room;
        }

        public static int Input(int move, int turn, bool fire) => (move + 1) | ((turn + 1) << 2) | (fire ? 16 : 0);

        internal const int FireButtons = 16 | (16 << 5);

        internal static int WaitForRelease(int keys, ref int blocked)
        {
            blocked &= keys;
            return keys & ~blocked;
        }

        public static void Drive(Duel game, int index, int bits, int slot, float dt)
        {
            // Host-only marker. A normal release would fire the interrupted shot.
            if ((bits & CancelCharge) != 0)
            {
                var tank = game.tanks[index];
                tank.loading = tank.held = false;
                tank.charge = 0;
            }
            int value = (bits >> (slot * 5)) & 31;
            game.Drive(index, Math.Min(2, value & 3) - 1, Math.Min(2, (value >> 2) & 3) - 1, (value & 16) != 0, dt);
        }

        internal const int CancelCharge = 1 << 10;
        public const int Idle = 5 | (5 << 5);
    }
}
