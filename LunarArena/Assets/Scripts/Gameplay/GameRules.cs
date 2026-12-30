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
        Cadet, Junior, Soldier, Veteran, Elite, Legend, Random
    }

    internal enum Personality
    {
        Aggressor = 0,
        Sniper = 1,
        Tactician = 2,
        Hunter = 3,
        Predator = 4,
        Balanced = 5,
        Drunk, Traitor, Reckless, Coward, Sleeper, Collector, Confused, Random
    }

    // Serialized by RoomCodec. Order also matches the rules menu.
    public enum PhysicsLevel { Off, Simple, Standard, Strong, Chaos }

    internal static class GameRules
    {
        public const int MaxTanks = 8, LocalSeats = 2, ModelCount = (int)TankModel.Random;
        public const int RandomModel = (int)TankModel.Random, RandomSkill = (int)Difficulty.Random, RandomStyle = (int)Personality.Random;
        public const int DefaultRounds = 5, MaxRounds = 10;
        public const int RoundSeedStride = 433;
        public const float CraterLifetime = 20f, RoundDelay = 5f;
        public const int SubstepsPerSecond = 120;
        public const string DefaultPort = "7777";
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
