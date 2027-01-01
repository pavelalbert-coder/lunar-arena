namespace Lunar.Simulation
{
    using System;
    using System.Collections.Generic;
    using static System.Math;

    public partial class Duel
    {
        public class Mine
        {
            public int source = ExplosionRules.Unowned;
            public float x, z, fuse = -1;
        }

        public sealed class Bomb
        {
            public const float Countdown = 3f;
            public int tiles = ExplosionRules.MinTiles;
            public float Radius => ExplosionRules.DamageRadius(tiles);
            public float x, z, eta = Drop.FallTime, remaining = Countdown;
        }

        public class Pair
        {
            public float x, z, u, v, life = 15, remaining, exitX, exitZ;
            public int user = -1;
        }

        public readonly List<Mine> mines = new List<Mine>();
        public Pair gate;
        private Random events, bombSizes;
        public Bomb bomb;
        public float bombClock, gateClock;
        private static float Delta(float x, float z, float a, float b) => Sq(x - a) + Sq(z - b);

        private bool Occupied(float x, float z, float radius, int except = -1)
        {
            foreach (var t in tanks)
                if (t.id != except && t.hp > 0 && Dist(x, z, t) < Sq(radius))
                    return true;
            return false;
        }

        private int W => this.field.w;
        private int H => this.field.h;

        private bool Special(float x, float z, float margin)
        {
            if (bomb != null && Delta(x, z, bomb.x, bomb.z) < Sq(margin + .78f))
                return true;
            if (gate != null && Min(Delta(x, z, gate.x, gate.z), Delta(x, z, gate.u, gate.v)) < Sq(margin + 1.3f))
                return true;
            foreach (var m in mines)
                if (Delta(x, z, m.x, m.z) < Sq(margin + .54f))
                    return true;
            return false;
        }

        private bool Free(float x, float z, float margin)
        {
            return !Special(x, z, margin) && !field.Mud(x, z) && field.Clear(x, z, margin) && !Occupied(x, z, 3.2f) && (supply == null || Delta(x, z, supply.x, supply.z) > Sq(margin + 1));
        }

        // Sweep the largest tank along each possible link, not just at grid points.

        public bool SafeRoute()
        {
            var seen = new bool[W, H];
            var q = new Queue<int>();
            seen[1, H / 2] = true;
            q.Enqueue(W * (H / 2) + 1);
            while (q.Count > 0)
            {
                int id = q.Dequeue(), i = id % W, j = id / W;
                if (i == W - 2 && j == H / 2)
                    return true;
                for (int a = 0; a < 4; a++)
                {
                    int u = i + (a == 0 ? 1 : a == 1 ? -1 : 0), v = j + (a == 2 ? 1 : a == 3 ? -1 : 0);
                    if (field.Wall(u, v) || seen[u, v])
                        continue;
                    bool ok = true;
                    foreach (var m in mines)
                    {
                        float dx = Max(0, Abs(m.x - (i + u - (W - 1))) - Abs(i - u));
                        float dz = Max(0, Abs(m.z - (j + v - (H - 1))) - Abs(j - v));
                        if (dx * dx + dz * dz < 1.21f)
                        {
                            ok = false;
                            break;
                        }
                    }

                    if (ok)
                    {
                        q.Enqueue(v * W + u);
                        seen[u, v] = true;
                    }
                }
            }

            return false;
        }

        private bool Place(float x, float z)
        {
            if (mines.Count >= field.mineLimit || Abs(x) > W - 1.5f || Abs(z) > H - 1.2f || !Free(x, z, .56f) || Abs(x) > W - 6)
                return false;
            mines.Add(new Mine{x = x, z = z});
            if (SafeRoute())
                return true;
            mines.RemoveAt(mines.Count - 1);
            return false;
        }

        public void StartEvents(int seed)
        {
            events = new Random(seed);
            // Keep the map and event schedule independent of size rolls.
            bombSizes = new Random(seed ^ 0x5E117);
            mines.Clear();
            gate = null;
            bomb = null;
            // Keep the first random draw even with bombs off to preserve seeded mine layouts.
            bombClock = events.Next(15, 26) * field.bombInterval;
            gateClock = events.Next(20, 36) * field.gateInterval;
            if (!field.mines || field.initialMines == 0)
                return;
            bool belt = events.Next(3) != 0 && (field.initialMines < 0 || field.initialMines >= 4);
            if (belt)
                for (int attempt = 0; attempt < 80; attempt++)
                {
                    float x = events.Next(-4, 5) * 2 + 1, z = events.Next(-2, 3) * 2;
                    bool vertical = events.Next(2) == 0;
                    // 3.5 between centres minus two 0.54 rims leaves a 1.21-tile opening.
                    bool ok = true;
                    for (int n = -6; n <= 6; n++)
                    {
                        float a = x + (vertical ? 0 : n * .5f), b = z + (vertical ? n * .5f : 0);
                        if (!field.Clear(a, b, .93f) || field.Mud(a, b))
                        {
                            ok = false;
                            break;
                        }
                    }

                    if (!ok)
                        continue;
                    foreach (float d in new[]{-3.52f, -1.75f, 1.75f, 3.52f})
                        if (!Place(x + (vertical ? 0 : d), z + (vertical ? d : 0)))
                        {
                            ok = false;
                            break;
                        }

                    if (ok)
                    {
                        if (field.initialMines <= 4) return;
                        break;
                    }
                    mines.Clear();
                }

            int target = Min(field.mineLimit, field.initialMines < 0 ? events.Next(2, 4) : field.initialMines);
            for (int n = 0; n < 200 && mines.Count < target; n++)
            {
                float x = events.Next(2, W - 2) * 2 - (W - 1), z = events.Next(1, H - 1) * 2 - (H - 1);
                if (!Special(x, z, 2))
                    Place(x, z);
            }
        }

        private static bool Clip(float p, float d, ref float lo, ref float hi)
        {
            if (Abs(d) < .000001f)
                return Abs(p) <= 1;
            float a = (-1 - p) / d, b = (1 - p) / d;
            lo = Max(lo, Min(a, b));
            hi = Min(hi, Max(a, b));
            return lo <= hi;
        }

        public bool Shield(float x, float z, float u, float v)
        {
            foreach (var c in field.tiles)
                if (c.kind == Field.Kind.Steel)
                {
                    float lo = .0001f, hi = .9999f;
                    if (Clip(x - c.X, u - x, ref lo, ref hi) && Clip(z - c.Z, v - z, ref lo, ref hi))
                        return true;
                }

            return false;
        }

        private static bool MinePrecedes(Mine a, Mine b) =>
            a.x != b.x ? a.x < b.x : a.z != b.z ? a.z < b.z : a.source < b.source;

        private void Prime(float x, float z, float radius, int source, float time)
        {
            Mine nearest = null;
            float best = Sq(radius);
            foreach (var m in mines)
            {
                float r = Delta(x, z, m.x, m.z);
                if (r > best || (r == best && nearest != null && !MinePrecedes(m, nearest))) continue;
                if (Shield(x, z, m.x, m.z)) continue;
                nearest = m;
                best = r;
            }

            if (nearest == null)
                return;
            if (nearest.fuse < 0)
                nearest.source = source;
            nearest.fuse = time;
            ArmChain(x, z, radius, source, time);
        }

        private void ArmChain(float x, float z, float radius, int source, float time)
        {
            foreach (var m in mines)
                if (m.fuse < 0 && Delta(x, z, m.x, m.z) <= Sq(radius) && !Shield(x, z, m.x, m.z))
                {
                    m.source = source;
                    m.fuse = time + ExplosionRules.ChainDelay;
                }
        }

        private void Detonate(float x, float z, int source, float time, int bombTiles = ExplosionRules.MineCode)
        {
            // A chained mine always has its own one-tile radius, regardless of its source.
            float radius = ExplosionRules.DamageRadius(bombTiles);
            effect?.Invoke(ExplosionRules.Cue, x, z, bombTiles);
            var pit = holes.Find(h => Delta(h.x, h.z, x, z) < .09f);
            if (pit == null)
                holes.Add(new Pit{x = x, z = z, radius = 1.48f});
            else
            {
                pit.age = 0;
                pit.depth = 1;
            }

            foreach (var t in tanks)
                if (Dist(x, z, t) <= Sq(radius) && !Shield(x, z, t.x, t.z))
                {
                    Hurt(t, Max(1, (int)Round(t.spec.hp * ExplosionRules.DamageFraction)), source, true);
                }

            foreach (var c in field.tiles)
                if (c.hp > 0 && c.Distance2(x, z) <= Sq(radius) && !Shield(x, z, c.X, c.Z))
                {
                    if (--c.hp == 0)
                        effect?.Invoke("debris", c.X, c.Z, 0);
                }

            if (field.dynamicPhysics) Shock(x, z, null, ExplosionRules.ShockRadius(bombTiles));
            ArmChain(x, z, radius, source, time);
        }

        // Fuses are offsets from the start of this tick, including newly triggered chains.
        // On exact ties, resolve mines by position, then the bomb, then shells by player slot.
        private bool DetonateDue(float limit, float bombTime)
        {
            float first = bomb == null ? float.PositiveInfinity : bombTime;
            int next = -1;
            if (field.mines)
                for (int i = 0; i < mines.Count; i++)
                {
                    var mine = mines[i];
                    if (mine.fuse < 0 || mine.fuse > limit || mine.fuse > first) continue;
                    if (mine.fuse == first && next >= 0 && !MinePrecedes(mine, mines[next])) continue;
                    first = mine.fuse;
                    next = i;
                }

            if (next >= 0)
            {
                var mine = mines[next];
                mines.RemoveAt(next);
                Detonate(mine.x, mine.z, mine.source, first);
            }
            else if (first <= limit)
            {
                var landed = bomb;
                bomb = null;
                Detonate(landed.x, landed.z, ExplosionRules.BombSource, first, landed.tiles);
            }
            else return false;
            return true;
        }

        private void MineStep(float dt)
        {
            // Advance each surviving fuse once. Tank contacts use end-of-tick positions.
            bool contact = false;
            foreach (var m in mines)
            {
                if (m.fuse >= 0) m.fuse -= dt;
                else if (Occupied(m.x, m.z, 1.03f))
                {
                    m.fuse = 0;
                    contact = true;
                }
            }
            if (contact)
                while (DetonateDue(0, float.PositiveInfinity)) { }
        }

        private float AdvanceBombTimer(float dt)
        {
            if (events == null || !field.bombs) return float.PositiveInfinity;
            bombClock -= dt;
            if (bomb == null) return float.PositiveInfinity;
            float deadline = Min(dt, bomb.eta + bomb.remaining);
            if (bomb.eta > 0)
            {
                bomb.eta -= dt;
                if (bomb.eta > .00001f) return float.PositiveInfinity;
                dt = Max(0, -bomb.eta);
                bomb.eta = 0;
                effect?.Invoke("touchdown", bomb.x, bomb.z, 0);
            }
            bomb.remaining -= dt;
            return bomb.remaining > .00001f ? float.PositiveInfinity : deadline;
        }

        private void SpawnBomb()
        {
            bombClock = events.Next(15, 26) * field.bombInterval;
            for (int n = 0; n < 80; n++)
            {
                float x = events.Next(1, W - 1) * 2 - (W - 1), z = events.Next(1, H - 1) * 2 - (H - 1);
                if (Abs(x) > W - 6 || !Free(x, z, .78f)) continue;
                bomb = new Bomb { x = x, z = z, tiles = ExplosionRules.SizeForRoll(bombSizes.Next(100)) };
                effect?.Invoke("warning", x, z, 0);
                break;
            }
        }

        private void GateStep(float dt)
        {
            if (gate == null)
            {
                gateClock -= dt;
                if (gateClock > 0 || ResolvingRound)
                    return;
                gateClock = 1;
                var sites = new List<int>();
                for (int j = 1; j <= H - 2; j++)
                    for (int i = 1; i <= W - 2; i++)
                    {
                        int x = i * 2 - (W - 1), z = j * 2 - (H - 1);
                        if (Free(x, z, 1.34f) && !Special(x, z, 2.1f))
                            sites.Add(j * W + i);
                    }

                for (int n = 0; n < 150 && sites.Count > 1; n++)
                {
                    int a = sites[events.Next(sites.Count)], b = sites[events.Next(sites.Count)];
                    var pair = new Pair{x = a % W * 2 - (W - 1), z = a / W * 2 - (H - 1), u = b % W * 2 - (W - 1), v = b / W * 2 - (H - 1)};
                    if (Delta(pair.x, pair.z, pair.u, pair.v) >= 196)
                    {
                        gate = pair;
                        break;
                    }
                }

                return;
            }

            Pair g = gate;
            if (g.user >= 0)
            {
                g.remaining -= dt;
                if (g.remaining > 0)
                    return;
                Tank t = tanks[g.user];
                if (t.hp > 0 && !Occupied(g.exitX, g.exitZ, 2, g.user) && field.Clear(g.exitX, g.exitZ, 1))
                {
                    t.x = g.exitX;
                    t.z = g.exitZ;
                    effect?.Invoke("arrival", t.x, t.z, g.user);
                }
                else
                    effect?.Invoke("arrival", t.x, t.z, g.user);
                gate = null;
                gateClock = events.Next(20, 36) * field.gateInterval;
                return;
            }

            g.life -= dt;
            if (g.life <= 0)
            {
                gate = null;
                gateClock = events.Next(20, 36) * field.gateInterval;
                return;
            }

            for (int i = 0; i < tanks.Length; i++)
            {
                Tank t = tanks[i];
                if (t.hp == 0)
                    continue;
                bool fromA = Dist(g.x, g.z, t) < .81f;
                if (!fromA && Dist(g.u, g.v, t) >= .81f)
                    continue;
                float x = fromA ? g.u : g.x, z = fromA ? g.v : g.z;
                if (Occupied(x, z, 2, i) || !field.Clear(x, z, 1))
                    continue;
                if (field.dynamicPhysics) t.StopImpact();
                g.user = i;
                g.remaining = .3f;
                g.exitX = x;
                g.exitZ = z;
                effect?.Invoke("warp", t.x, t.z, i);
                effect?.Invoke("collapse", x, z, i);
                break;
            }
        }

        private void EventsStep(float dt, float bombTime)
        {
            if (events == null) return;
            while (DetonateDue(dt, bombTime)) { }
            if (field.mines) MineStep(dt);
            if (field.bombs && bomb == null && float.IsPositiveInfinity(bombTime) && bombClock <= 0 && !ResolvingRound)
                SpawnBomb();
            if (field.gates) GateStep(dt);
        }
    }
}
