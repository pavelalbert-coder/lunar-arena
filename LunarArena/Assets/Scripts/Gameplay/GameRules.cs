namespace Lunar.Simulation
{
    // Shared by saves and LAN. Changes require a migration and protocol version bump.
    internal enum TankModel
    {
        Kestrel = 0,
        Orion = 1,
        Bastion = 2,
        Swift = 3,
        Titan = 4,
        Random = 5
    }

    internal enum Difficulty
    {
        Recruit = 0, Private = 1, Corporal = 2, Sergeant = 3, Captain = 4, General = 5, Random = 6
    }

    internal enum Personality
    {
        Aggressor = 0,
        Sniper = 1,
        Tactician = 2,
        Hunter = 3,
        Predator = 4,
        Balanced = 5,
        // IDs 6–10 and 12 are retired. Keep the remaining save and LAN values stable.
        Collector = 11,
        Random = 13
    }

    // Serialized by RoomCodec. Order also matches the rules menu.
    public enum PhysicsLevel { Off, Simple, Standard, Strong, Chaos }

    internal static class GameRules
    {
        public const int MaxTanks = 8, LocalSeats = 2, ModelCount = (int)TankModel.Random;
        public const int RandomModel = (int)TankModel.Random, RandomSkill = (int)Difficulty.Random, RandomStyle = (int)Personality.Random;
        public const int DefaultRounds = 5, MaxRounds = 10;
        public const int DefaultMineSetting = 2;
        public const int RoundSeedStride = 433;
        public const float CraterLifetime = 20f, RoundDelay = 5f;
        public const int SubstepsPerSecond = 120;
        public const string DefaultPort = "7777";

        // Menu order. Random is the last option and is never drawn as a result.
        private static readonly Personality[] Personalities =
        {
            Personality.Aggressor, Personality.Sniper, Personality.Tactician, Personality.Hunter,
            Personality.Predator, Personality.Balanced, Personality.Collector, Personality.Random
        };

        public static int PersonalityCount => Personalities.Length - 1;
        public static int PersonalityAt(int index) => (int)Personalities[index];

        public static int PersonalityIndex(int style)
        {
            int index = System.Array.IndexOf(Personalities, (Personality)style);
            // Retired pilots all used Balanced tactics underneath their special behavior.
            return index >= 0 ? index : System.Array.IndexOf(Personalities, Personality.Balanced);
        }

        public static int NormalizePersonality(int style) => PersonalityAt(PersonalityIndex(style));
    }

    // The cue carries a size code. Kill attribution is independent, including chained mines.
    internal static class ExplosionRules
    {
        internal const string Cue = "mine";
        internal const int MineCode = 0, MinTiles = 1, MaxTiles = 3;
        internal const int BombSource = -2, Unowned = -1;
        internal const float ChainDelay = .15f;
        internal const double DamageFraction = .2;
        private const float TileWidth = 2f, ShockMargin = 1.5f;

        internal static int SizeForRoll(int roll) => roll < 15 ? MinTiles : roll < 50 ? 2 : MaxTiles;
        internal static int Tiles(int code) => System.Math.Max(MinTiles, System.Math.Min(code, MaxTiles));
        internal static float DamageRadius(int code) => TileWidth * Tiles(code);
        internal static float ShockRadius(int code) => DamageRadius(code) + ShockMargin;
        internal static bool FromBomb(int source) => source == BombSource;
    }
}
