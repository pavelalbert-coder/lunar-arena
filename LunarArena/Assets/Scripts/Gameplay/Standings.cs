namespace Lunar.Simulation
{
    internal static class Standings
    {
        internal struct Standing
        {
            internal int Player;
            internal int Place;
        }

        // Stable ordering for equal scores. Tied players share a rank and any awards.
        internal static Standing[] Rank(int[] points, int count)
        {
            var order = new Standing[count];
            for (int i = 0; i < count; i++)
            {
                int j = i;
                while (j > 0 && points[order[j-1].Player] < points[i])
                {
                    order[j] = order[j-1];
                    j--;
                }
                order[j].Player = i;
            }
            for (int i = 0; i < count; i++)
                order[i].Place = i > 0 && points[order[i].Player] == points[order[i-1].Player]
                    ? order[i-1].Place : i+1;
            return order;
        }
    }
}
