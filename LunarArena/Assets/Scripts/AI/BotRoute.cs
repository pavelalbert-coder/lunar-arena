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
        private readonly byte[] blockedLinks;
        private const byte Right = 1, Up = 2;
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
            blockedLinks = new byte[n];
        }

        public int Cell(float x, float z) => Max(0, Min(f.w - 1, (int)((x + f.w) / 2))) + f.w * Max(0, Min(f.h - 1, (int)((z + f.h) / 2)));
        public float X(int k) => 2 * (k % f.w) - f.w + 1;
        public float Z(int k) => 2 * (k / f.w) - f.h + 1;
        public float Cost(int k) => cost[k];

        // The size is revealed on landing. Until then assume the middle size.
        internal static float BombRadius(Duel.Bomb bomb) =>
            bomb.eta > 0 ? ExplosionRules.DamageRadius(2) : bomb.Radius;

        internal static bool SafeExit(Duel d, Duel.Tank t, float x, float z)
        {
            if (!d.field.Clear(x, z, 1)) return false;
            foreach (var other in d.tanks)
                if (other != t && other.hp > 0 && (x-other.x)*(x-other.x) + (z-other.z)*(z-other.z) < 2.1f*2.1f)
                    return false;
            foreach (var mine in d.mines)
                if ((x-mine.x)*(x-mine.x) + (z-mine.z)*(z-mine.z) < 2.4f*2.4f)
                    return false;
            var bomb = d.bomb;
            if (bomb == null) return true;
            float radius = BombRadius(bomb) + .5f;
            return (x-bomb.x)*(x-bomb.x) + (z-bomb.z)*(z-bomb.z) > radius*radius || d.Shield(bomb.x,bomb.z,x,z);
        }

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

        // A rotated corner can cut across a link even when both tile centers are clear.
        // Each undirected link is stored at its left or lower endpoint.
        private void BlockCorner(float x, float z, float radius)
        {
            int k = Cell(x, z);
            float dx = x - X(k), dz = z - Z(k);
            int left = dx < 0 ? k - 1 : k;
            int lower = dz < 0 ? k - f.w : k;
            if (Abs(dz) < radius && left >= 0 && left % f.w != f.w - 1)
                blockedLinks[left] |= Right;
            if (Abs(dx) < radius && lower >= 0 && lower + f.w < blockedLinks.Length)
                blockedLinks[lower] |= Up;
        }

        private void BlockRotatedLinks(float radius)
        {
            foreach (var c in f.tiles)
            {
                if (!c.Solid || c.sine == 0) continue;
                float u = c.cosine + c.sine, v = c.cosine - c.sine;
                BlockCorner(c.X + u, c.Z + v, radius);
                BlockCorner(c.X - u, c.Z - v, radius);
                BlockCorner(c.X - v, c.Z + u, radius);
                BlockCorner(c.X + v, c.Z - u, radius);
            }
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
            bool dynamicMap = f.dynamicPhysics;
            float radius = .86f * t.spec.size;
            float mudCost = 4 + level * .5f;
            for (int k = 0; k < cost.Length; k++)
            {
                blockedLinks[k] = 0;
                var cell = f.grid[k % f.w, k / f.w];
                bool blocked = dynamicMap
                    ? Abs(X(k)) > f.w - radius || Abs(Z(k)) > f.h - radius
                    : cell != null && cell.Solid;
                weight[k] = blocked ? -1 : cell?.kind == Field.Kind.Mud ? mudCost : 2;
            }

            if (dynamicMap)
            {
                f.MarkBlocked(weight, radius);
                BlockRotatedLinks(radius);
            }

            var gate = d.gate;
            if (gate != null && gate.user < 0)
            {
                if (!SafeExit(d,t,gate.u,gate.v)) weight[Cell(gate.x,gate.z)] = -1;
                if (!SafeExit(d,t,gate.x,gate.z)) weight[Cell(gate.u,gate.v)] = -1;
            }
            if (d.bomb != null) Avoid(d.bomb.x, d.bomb.z, BombRadius(d.bomb) + .45f, 50);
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

            FindPaths();
        }

        private void FindPaths()
        {
            count = 0;
            for (int k = 0; k < cost.Length; k++)
            {
                cost[k] = float.PositiveInfinity;
                slot[k] = parent[k] = -1;
            }
            cost[start] = 0;
            Push(start);
            while (count != 0)
            {
                int k = Pop();
                if (k % f.w > 0 && (blockedLinks[k - 1] & Right) == 0)
                    Expand(k, k - 1);
                if (k % f.w < f.w - 1 && (blockedLinks[k] & Right) == 0)
                    Expand(k, k + 1);
                if (k >= f.w && (blockedLinks[k - f.w] & Up) == 0)
                    Expand(k, k - f.w);
                if (k + f.w < cost.Length && (blockedLinks[k] & Up) == 0)
                    Expand(k, k + f.w);
            }
        }

        // A shortcut can cross a portal even if neither waypoint is the entrance.
        private static bool Approaches(float x, float z, float dx, float dz)
        {
            float dot = x * dx + z * dz;
            if (dot <= 0) return false;
            float along = Min(1, dot / (dx * dx + dz * dz));
            x -= dx * along;
            z -= dz * along;
            return x*x + z*z < 1;
        }

        internal static bool CrossesUnsafePortal(Duel d, Duel.Tank t, float x, float z)
        {
            var gate = d.gate;
            if (gate == null || gate.user >= 0) return false;
            float dx = x - t.x, dz = z - t.z;
            return Approaches(gate.x-t.x, gate.z-t.z, dx, dz) && !SafeExit(d, t, gate.u, gate.v) ||
                   Approaches(gate.u-t.x, gate.v-t.z, dx, dz) && !SafeExit(d, t, gate.x, gate.z);
        }

        public bool Safe(Duel d, Duel.Tank t, float x, float z)
        {
            if (CrossesUnsafePortal(d, t, x, z)) return false;
            float dx = x - t.x, dz = z - t.z;
            float length = (float)Sqrt(dx * dx + dz * dz);
            float speed = dx * t.DX + dz * t.DZ < 0 ? t.spec.reverse : t.spec.forward;
            float seconds = length / speed;
            float look = Min(.35f, seconds);
            foreach (var other in d.tanks)
            {
                if (other == t || other.hp <= 0) continue;
                // Closest approach in relative motion. Always allow separating from contact.
                float px = other.x - t.x, pz = other.z - t.z;
                float vx = dx - other.vx * look, vz = dz - other.vz * look;
                float dot = px * vx + pz * vz;
                if (dot <= 0) continue;
                float along = Min(1, dot / (vx * vx + vz * vz));
                float gapX = px - vx * along, gapZ = pz - vz * along;
                float clearance = .86f * (t.spec.size + other.spec.size);
                if (gapX * gapX + gapZ * gapZ < clearance * clearance) return false;
            }

            foreach (var mine in d.mines)
            {
                if (mine.fuse < 0 || seconds <= 0) continue;
                float at = Min(1, mine.fuse / seconds);
                float a = t.x + dx * at, b = t.z + dz * at;
                float u = mine.x - a, v = mine.z - b;
                float radius = ExplosionRules.DamageRadius(ExplosionRules.MineCode);
                if (u * u + v * v <= radius * radius && (mine.x - t.x) * dx + (mine.z - t.z) * dz > 0 &&
                    !d.Shield(mine.x, mine.z, a, b)) return false;
            }

            var bomb = d.bomb;
            float avoid = bomb == null ? 0 : BombRadius(bomb) + .3f;
            int n = Max(1, (int)Ceiling(length * 2.5));
            for (int i = 1; i <= n; i++)
            {
                float a = t.x + dx * i / n, b = t.z + dz * i / n;
                if (!f.Clear(a, b, .86f * t.spec.size))
                    return false;
                if (bomb != null && (bomb.x-t.x)*dx + (bomb.z-t.z)*dz > 0 &&
                    (bomb.x-a)*(bomb.x-a) + (bomb.z-b)*(bomb.z-b) < avoid*avoid) return false;
                foreach (var m in d.mines)
                {
                    float u = m.x - a, v = m.z - b;
                    if (m.fuse < 0 && u * u + v * v < 1.38f && (m.x - t.x) * dx + (m.z - t.z) * dz > 0)
                        return false;
                }
            }

            return true;
        }

        private int Waypoint(Duel d, Duel.Tank t, int end)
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

        private void CheckExit(Duel d, Duel.Tank t, int neighbor, byte link)
        {
            if (weight[neighbor] >= 0 && !Safe(d, t, X(neighbor), Z(neighbor)))
                blockedLinks[Min(start, neighbor)] |= link;
        }

        public int NextStep(Duel d, Duel.Tank t, int end)
        {
            int next = Waypoint(d, t, end);
            if (next != start || end == start || parent[end] < 0) return next;

            // The tank may be off center or another tank may have entered its lane.
            // Retry once from the actual position. The next Build refreshes transient blocks.
            if (start % f.w > 0) CheckExit(d, t, start - 1, Right);
            if (start % f.w < f.w - 1) CheckExit(d, t, start + 1, Right);
            if (start >= f.w) CheckExit(d, t, start - f.w, Up);
            if (start + f.w < cost.Length) CheckExit(d, t, start + f.w, Up);
            FindPaths();
            return Waypoint(d, t, end);
        }
    }
}
