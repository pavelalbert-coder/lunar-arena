namespace Lunar.Simulation
{
    using System;

    // Surface rotation has its own RNG so it never changes spawns, NPCs or scatter.
    internal sealed class PlanetDeck
    {
        internal const int Count = 6;
        private static readonly string[] Names = { "Tycho", "Ares", "Europa", "Vulcan", "Titan", "Viridis" };
        internal static string Name(int id) => Names[id];
        internal static string TexturePath(int id) => id == 0 ? "Regolith" : "Planets/" + Name(id);

        private readonly Random random;
        private readonly int[] order = new int[Count];
        private int cursor = Count;

        internal PlanetDeck(Random random)
        {
            this.random = random;
            for (int i = 0; i < Count; i++) order[i] = i;
        }

        private void Swap(int a, int b)
        {
            int value = order[a];
            order[a] = order[b];
            order[b] = value;
        }

        internal int Draw()
        {
            if (cursor == Count)
            {
                int last = order[Count-1];
                for (int i = Count-1; i > 0; i--)
                    Swap(i, random.Next(i+1));
                if (order[0] == last && started)
                    Swap(0, random.Next(1, Count));
                cursor = 0;
                started = true;
            }
            return order[cursor++];
        }

        private bool started;
    }
}
