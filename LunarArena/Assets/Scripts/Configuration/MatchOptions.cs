using Lunar.Simulation;
namespace Lunar.Settings
{
    using UnityEngine;
    using static UnityEngine.Mathf;

    [System.Serializable]
    internal struct BonusSetting
    {
        public bool enabled;
        public int rate;
        public BonusSetting(bool enabled, int rate) { this.enabled=enabled; this.rate=rate; }
        public float Interval => rate == 0 ? 1.6f : rate == 1 ? 1f : .6f;
    }

    [System.Serializable]
    internal sealed class MatchOptions
    {
        public int local = 2, bots = 0, split = 2, size = 0, density = 1, mud = 2, mines = GameRules.DefaultMineSetting, rate = 1;
        public int roundCount = GameRules.DefaultRounds;
        public PhysicsLevel Physics = PhysicsLevel.Standard;

        public bool mirror = true, gates = true, drops = true, newMap = false, health = true, bars = true;
        public const bool DefaultEnglish = true;
        public const int DefaultOpponentSkill = (int)Difficulty.Private;
        public bool en = DefaultEnglish;
        // Missing in older saves, so names are visible on upgrade as well.
        public bool hideTankNames;
        // Use drops, gates and rate when per-item settings are absent. First three slots match Duel.Bonus.
        public const int Bombs = 3, Portals = 4, BonusCount = 5;
        public BonusSetting[] bonuses;
        public BonusSetting[] Bonuses
        {
            get
            {
                if (bonuses == null || bonuses.Length != BonusCount)
                {
                    bonuses = new BonusSetting[BonusCount];
                    for (int i=0; i<3; i++) bonuses[i] = new BonusSetting(drops, rate);
                    bonuses[Bombs] = new BonusSetting(true, 1);
                    bonuses[Portals] = new BonusSetting(gates, 1);
                }
                return bonuses;
            }
        }
        public int[] model = {2, 1, 5, 5, 5, 5, 5, 5}, color = {0, 3, 3, 3, 3, 3, 3, 3}, pattern = new int[8], level = RandomDefaults(GameRules.RandomSkill), style = RandomDefaults(GameRules.RandomStyle);
        [System.NonSerialized] private int[] emblemIds;
        public int[] icons => emblemIds ?? (emblemIds = new int[GameRules.MaxTanks]);
        private static int[] RandomDefaults(int value) => new[]{value,value,value,value,value,value,value,value};

        public string[] names = {"", ""};
        public KeyCode[] keys = TankInput.Defaults();
        [System.NonSerialized] private BotRoster roster;
        internal BotRoster Bots => roster ?? (roster = new BotRoster());
        internal void ResetBotNames() => roster = null;
        public string NameOf(int i) => i < local ? this[i].Name : Bots.Get(i-local, names, local);
        public int Count => local + bots;
        [System.NonSerialized]
        public int teamCount = -1;
        [System.NonSerialized]
        public int planet;
        public string PlanetName => PlanetDeck.Name(planet).ToUpperInvariant();
        public int A => teamCount > 0 ? teamCount : local == 0 ? Clamp(split, 1, bots - 1) : bots == 0 ? 1 : local;
        public int H => size == 0 ? (Count <= 3 ? 9 : Count <= 5 ? 11 : 13) : 7 + 2 * size;
        // Serialized arrays are the original save contract. These lightweight views
        // always dereference the current arrays, even after loading a simulation.
        [System.NonSerialized]
        private ParticipantSettings[] participants;
        public ParticipantSettings this[int index]
        {
            get
            {
                if (participants == null)
                    participants = new ParticipantSettings[GameRules.MaxTanks];
                return participants[index] ?? (participants[index] = new ParticipantSettings(this, index));
            }
        }

        public MatchOptions Copy() => JsonUtility.FromJson<MatchOptions>(JsonUtility.ToJson(this));

        public static bool ValidRoster(MatchOptions o)
        {
            if (o == null || o.local < 0 || o.local > GameRules.LocalSeats ||
                o.bots < 0 || o.bots > GameRules.MaxTanks || o.Count < 2 || o.Count > GameRules.MaxTanks ||
                o.names?.Length != GameRules.LocalSeats || o.keys?.Length != 10 ||
                (uint)o.Physics > (uint)PhysicsLevel.Chaos ||
                o.roundCount < 1 || o.roundCount > GameRules.MaxRounds || o.size < 0 || o.size > 3 || o.density < 0 || o.density > 2 ||
                o.mud < 0 || o.mud > 3 || o.mines < 0 || o.mines > 3 || o.rate < 0 || o.rate > 2)
                return false;
            foreach (var bonus in o.Bonuses)
                if ((uint)bonus.rate > 2) return false;
            return InRange(o.model, GameRules.RandomModel) && InRange(o.level, GameRules.RandomSkill) &&
                   InRange(o.style, GameRules.RandomStyle) && InRange(o.color, 7) && InRange(o.pattern, 2);
        }

        private static bool InRange(int[] values, int max)
        {
            if (values?.Length != GameRules.MaxTanks) return false;
            foreach (int value in values)
                if (value < 0 || value > max) return false;
            return true;
        }

        public void Format(int local, int bots)
        {
            if (local == this.local && bots == this.bots)
                return;
            this.local = local;
            this.bots = bots;
            this.split = Max(1, bots / 2);

            for (int i = local; i < GameRules.MaxTanks; i++)
            {
                this.model[i] = GameRules.RandomModel;
                pattern[i] = 0;
                this.level[i] = local == 0 ? GameRules.RandomSkill : DefaultOpponentSkill;
                this.style[i] = GameRules.RandomStyle;
            }

            for (int i = 0; i < local; i++)
                if (this.model[i] >= GameRules.ModelCount)
                    this.model[i] = i == 0 ? 2 : 1;
        }
    }
}
