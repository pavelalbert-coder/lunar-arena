using Lunar.Simulation;
namespace Lunar.Bots
{
    using System;
    using static System.Math;

    // Weighted navigation over the same two-unit cells as the collision grid.
    public sealed class BotRoute
    {
        private readonly Field f;
        private readonly int[] parent, heap, slot;
        private readonly float[] cost, weight;
        private int count, start;

        public BotRoute(Field map)
        {
            f = map;
            int n = f.w * f.h;
            parent = new int[n];
            heap = new int[n];
            slot = new int[n];
            cost = new float[n];
            weight = new float[n];
        }

        public int Cell(float x, float z) => Max(0, Min(f.w - 1, (int)((x + f.w) / 2))) + f.w * Max(0, Min(f.h - 1, (int)((z + f.h) / 2)));
        public float X(int k) => 2 * (k % f.w) - f.w + 1;
        public float Z(int k) => 2 * (k / f.w) - f.h + 1;
        public float Cost(int k) => cost[k];

        private void Set(int p, int k)
        {
            heap[p] = k;
            slot[k] = p;
        }

        private void Push(int k)
        {
            int i = slot[k] < 0 ? count++ : slot[k];
            while (i > 0 && cost[heap[(i - 1) / 2]] > cost[k])
            {
                Set(i, heap[(i - 1) / 2]);
                i = (i - 1) / 2;
            }

            Set(i, k);
        }

        private int Pop()
        {
            int k = heap[0], last = heap[--count], i = 0;
            while (2 * i + 1 < count)
            {
                int j = 2 * i + 1;
                if (j + 1 < count && cost[heap[j + 1]] < cost[heap[j]])
                    j++;
                if (cost[heap[j]] >= cost[last])
                    break;
                Set(i, heap[j]);
                i = j;
            }

            if (count > 0)
                Set(i, last);
            slot[k] = -2;
            return k;
        }

        private void Expand(int a, int b)
        {
            if (slot[b] == -2 || weight[b] < 0)
                return;
            float c = cost[a] + weight[b];
            if (c >= cost[b])
                return;
            cost[b] = c;
            parent[b] = a;
            Push(b);
        }

        private void Avoid(float x, float z, float radius, float penalty)
        {
            int c = Cell(x, z);
            int span = (int)Ceiling(radius * .5f);
            for (int j = Max(0, c / f.w - span); j <= Min(f.h - 1, c / f.w + span); j++)
                for (int i = Max(0, c % f.w - span); i <= Min(f.w - 1, c % f.w + span); i++)
                {
                    int k = j * f.w + i;
                    float a = x - X(k), b = z - Z(k);
                    if (weight[k] >= 0 && a * a + b * b < radius * radius)
                        weight[k] += penalty;
                }
        }

        public void Build(Duel d, Duel.Tank t, BotPilot[] team, int level)
        {
            start = Cell(t.x, t.z);
            count = 0;
            bool dynamicMap = f.dynamicPhysics;
            float radius = .86f * t.spec.size;
            float mudCost = 4 + level * .5f;
            for (int k = 0; k < cost.Length; k++)
            {
                cost[k] = float.PositiveInfinity;
                slot[k] = -1;
                parent[k] = -1;
                var cell = f.grid[k % f.w, k / f.w];
                bool blocked = dynamicMap
                    ? Abs(X(k)) > f.w - radius || Abs(Z(k)) > f.h - radius
                    : cell != null && cell.Solid;
                weight[k] = blocked ? -1 : cell?.kind == Field.Kind.Mud ? mudCost : 2;
            }

            if (dynamicMap)
                f.MarkBlocked(weight, radius);

            if (d.bomb != null) Avoid(d.bomb.x, d.bomb.z, d.bomb.Radius + .45f, 50);
            foreach (var m in d.mines)
                Avoid(m.x, m.z, 1.58f, 25 + 8 * level);
            foreach (var u in d.tanks)
                if (u != t && u.hp > 0)
                {
                    Avoid(u.x, u.z, 1.9f, 10);
                    var ally = team[u.id];
                    if (level > -2 && ally != null && u.side == t.side && ally.Next >= 0)
                        Avoid(X(ally.Next), Z(ally.Next), 1, 3);
                }

            cost[start] = 0;
            Push(start);
            while (count != 0)
            {
                int k = Pop();
                if (k % f.w > 0)
                    Expand(k, k - 1);
                if (k % f.w < f.w - 1)
                    Expand(k, k + 1);
                if (k >= f.w)
                    Expand(k, k - f.w);
                if (k + f.w < cost.Length)
                    Expand(k, k + f.w);
            }
        }

        public bool Safe(Duel d, Duel.Tank t, float x, float z)
        {
            float dx = x - t.x, dz = z - t.z;
            int n = Max(1, (int)Ceiling(Sqrt(dx * dx + dz * dz) * 2.5));
            for (int i = 1; i <= n; i++)
            {
                float a = t.x + dx * i / n, b = t.z + dz * i / n;
                if (!f.Clear(a, b, .86f * t.spec.size))
                    return false;
                var bomb = d.bomb;
                if (bomb != null && (bomb.x-t.x)*dx + (bomb.z-t.z)*dz > 0 &&
                    (bomb.x-a)*(bomb.x-a) + (bomb.z-b)*(bomb.z-b) < (bomb.Radius+.3f)*(bomb.Radius+.3f)) return false;
                foreach (var m in d.mines)
                {
                    float u = m.x - a, v = m.z - b;
                    if (u * u + v * v < 1.38f && (m.x - t.x) * dx + (m.z - t.z) * dz > 0)
                        return false;
                }
            }

            return true;
        }

        public int NextStep(Duel d, Duel.Tank t, int end)
        {
            if (end == start || parent[end] < 0)
                return start;
            int last = end;
            while (parent[last] != start)
                last = parent[last];
            for (int k = end; k != last; k = parent[k])
                if (cost[k] <= 6 && Safe(d, t, X(k), Z(k)))
                    return k;
            return Safe(d, t, X(last), Z(last)) ? last : start;
        }
    }
}
