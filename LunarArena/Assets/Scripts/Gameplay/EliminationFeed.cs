namespace Lunar.Simulation
{
    // Newest first. Later eliminations never extend the life of earlier ones.
    internal sealed class EliminationFeed
    {
        private const float Lifetime = 2f;
        internal readonly struct Entry
        {
            public readonly string Source, Victim;
            public readonly bool Award;

            public Entry(string source, string victim, bool award)
            {
                Source = source;
                Victim = victim;
                Award = award;
            }
        }

        private readonly Entry[] lines = new Entry[3];
        private readonly float[] expires = new float[3];
        public int Count { get; private set; }
        public Entry this[int age] => lines[age];

        public void Add(string source, string victim, bool award, float now)
        {
            Expire(now);
            if (Count < lines.Length) Count++;
            for (int i = Count - 1; i > 0; i--)
            {
                lines[i] = lines[i - 1];
                expires[i] = expires[i - 1];
            }
            lines[0] = new Entry(source, victim, award);
            expires[0] = now + Lifetime;
        }

        public void Expire(float now)
        {
            while (Count > 0 && expires[Count - 1] <= now)
                lines[--Count] = default;
        }

        public void Clear()
        {
            System.Array.Clear(lines, 0, Count);
            Count = 0;
        }
    }
}
