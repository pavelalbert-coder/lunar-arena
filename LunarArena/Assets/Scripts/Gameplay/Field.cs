namespace Lunar.Simulation
{
    using System;
    using System.Collections.Generic;
    using static System.Math;

    public class Field
    {
        public enum Kind
        {
            Empty,
            Mud,
            Steel,
            Fiber,
            Crate,
            Concrete
        }

        public class Cell : ImpactBody
        {
            public int i, j, hp, initial, w = 18, h = 9;
            public float X => x;
            public float Z => z;
            public float cosine = 1, sine;
            public void RotateTo(float yaw)
            {
                angle = yaw;
                cosine = (float)Cos(yaw);
                sine = (float)Sin(yaw);
            }

            // Test a finite ray in the module's local frame.
            internal bool Intersect(Duel.Shell shot, ref float nearest)
            {
                float dx = shot.x - X, dz = shot.z - Z;
                float enter = 0, exit = nearest;
                if (!Slab(dx * cosine - dz * sine, shot.dx * cosine - shot.dz * sine, ref enter, ref exit) ||
                    !Slab(dx * sine + dz * cosine, shot.dx * sine + shot.dz * cosine, ref enter, ref exit))
                    return false;
                nearest = enter;
                return true;
            }

            private static bool Slab(float p, float v, ref float enter, ref float exit)
            {
                if (Abs(v) < 1e-7f) return Abs(p) <= 1;
                float a = (-1 - p) / v, b = (1 - p) / v;
                enter = Max(enter, Min(a, b));
                exit = Min(exit, Max(a, b));
                return enter <= exit;
            }

            public Kind kind;
            public bool Solid => kind == Kind.Steel || hp > 0;
            public float Distance2(float x, float z)
            {
                float u = x - X, v = z - Z;
                float dx = Max(0, Abs(u * cosine - v * sine) - 1);
                float dz = Max(0, Abs(u * sine + v * cosine) - 1);
                return dx * dx + dz * dz;
            }
        }

        public readonly int w, h;
        public Cell[,] grid;

        public Field(int height = 9)
        {
            h = height;
            w = h * 2;
            grid = new Cell[w, h];
        }

        public PhysicsLevel physics;
        public bool dynamicPhysics => physics != PhysicsLevel.Off;
        public bool mines = true, gates = true, drops = true;
        public bool bombs = true;
        public int initialMines = -1;
        public float bombInterval = 1, gateInterval = 1;
        public readonly float[] supplyRates = {1,1,1};
        public int mineLimit = 6;
        public float frequency = 1;
        public List<Cell> tiles = new List<Cell>();

        public void ConfigureMines(int setting)
        {
            initialMines = setting == 0 ? 0 : setting == 1 ? 2 : setting == 2 ? 4 : 5;
            mines = initialMines > 0;
        }

        public Cell At(int i, int j) => i < 0 || j < 0 || i >= w || j >= h ? null : grid[i, j];
        private bool FixedWall(int i, int j) => i < 0 || j < 0 || i >= w || j >= h ||
            (dynamicPhysics ? grid[i, j]?.kind == Kind.Steel : grid[i, j]?.Solid == true);
        public bool Wall(int i, int j) => dynamicPhysics
            ? !Clear(2 * i - w + 1, 2 * j - h + 1, .86f) : FixedWall(i, j);
        public bool Mud(float x, float z) => At((int)((x + w) / 2), (int)((z + h) / 2))?.kind == Kind.Mud;

        public void Add(int i, int j, Kind kind)
        {
            int hp = Max(0, (int)kind - 2);
            var c = new Cell{x = 2 * i - (w - 1), z = 2 * j - (h - 1), w = w, h = h, i = i, j = j, kind = kind, hp = hp, initial = hp};
            tiles.Add(c);
            grid[i, j] = c;
        }

        // A rotated 2x2 square fits inside a circle of radius sqrt(2).
        // Round up so the broad phase never rejects a corner contact.
        private const float ModuleReach = 1.415f;

        public bool Clear(float x, float z, float radius)
        {
            if (Abs(x) > w - radius || Abs(z) > h - radius)
                return false;
            foreach (Cell c in tiles)
                if (c.Solid && c.Distance2(x, z) < radius * radius)
                    return false;
            return true;
        }

        // Navigation uses two-unit spacing. Test only centres near each current
        // obstacle position, including modules pushed off their original grid.
        internal void MarkBlocked(float[] weights, float radius)
        {
            float reach = ModuleReach + radius;
            float radiusSquared = radius * radius;
            foreach (Cell cell in tiles)
            {
                if (!cell.Solid)
                    continue;

                float column = cell.X + w - 1;
                float row = cell.Z + h - 1;
                int left = Max(0, (int)Ceiling((column - reach) * .5f));
                int right = Min(w - 1, (int)Floor((column + reach) * .5f));
                int bottom = Max(0, (int)Ceiling((row - reach) * .5f));
                int top = Min(h - 1, (int)Floor((row + reach) * .5f));
                for (int j = bottom; j <= top; j++)
                    for (int i = left; i <= right; i++)
                        if (cell.Distance2(2 * i - w + 1, 2 * j - h + 1) < radiusSquared)
                            weights[j * w + i] = -1;
            }
        }

        public bool Connected()
        {
            bool[,] seen = new bool[w, h];
            Queue<int> q = new Queue<int>();
            Action<int, int> visit = (i, j) =>
            {
                if (!Wall(i, j) && !seen[i, j])
                {
                    seen[i, j] = true;
                    q.Enqueue(j * w + i);
                }
            }

            ;
            visit(1, h / 2);
            while (q.Count > 0)
            {
                int id = q.Dequeue(), i = id % w, j = id / w;
                visit(i + 1, j);
                visit(i - 1, j);
                visit(i, j + 1);
                visit(i, j - 1);
            }

            for (int i = 0; i < w; i++)
                for (int j = 0; j < h; j++)
                    if (!Wall(i, j) && !seen[i, j])
                        return false;
            return true;
        }

        public static Field Generate(int seed, int height = 9, int density = 1, int mud = 2, bool mirror = true)
        {
            var rng = new Random(seed);
            for (int attempt = 0; attempt < 80; attempt++)
            {
                var f = new Field(height);
                int h = f.h, w = f.w;
                int target = (int)Round(15 * h * h / 81.0 * (density == 0 ? .65 : density == 2 ? 1.32 : 1)) * (mirror ? 1 : 2);
                int water = Min(target / 2, (int)Round(target * .1 * mud));
                int placed = 0;
                Kind[] kinds = {Kind.Steel, Kind.Fiber, Kind.Concrete, Kind.Crate, Kind.Steel};
                int slot = 0;
                for (int tries = 0; tries < 400 && placed < target; tries++)
                {
                    var k = placed < water ? Kind.Mud : kinds[slot % kinds.Length];
                    int n = Min((k == Kind.Steel || k == Kind.Mud) ? 3 : 2, (placed < water ? water : target) - placed);
                    int dx = rng.Next(2), dz = 1 - dx;
                    int x = rng.Next(3, (mirror ? h : w - 3) - dx * (n - 1)), z = rng.Next(h - dz * (n - 1));
                    bool ok = true;
                    for (int a = 0; a < n; a++)
                        if (f.At(x + a * dx, z + a * dz) != null)
                            ok = false;
                    if (!ok)
                        continue;
                    for (int a = 0; a < n; a++)
                    {
                        int i = x + a * dx, j = z + a * dz;
                        f.Add(i, j, k);
                        if (mirror)
                            f.Add(w - 1 - i, h - 1 - j, k);
                    }

                    placed += n;
                    if (k != Kind.Mud)
                        slot++;
                }

                if (placed == target && f.Connected())
                    return f;
            }

            // Deterministic fallback for unusually dense layouts.
            return density > 0 ? Generate(seed, height, density - 1, mud, mirror) : new Field(height);
        }

        public bool Travel(Duel.Shell s, float budget, Action<string, float, float, int> fx) =>
            Travel(s, budget, fx, out _);

        // Distance includes every segment up to the first destructible hit, or the full budget.
        internal bool Travel(Duel.Shell s, float budget, Action<string, float, float, int> fx, out float distance)
        {
            distance = 0;
            float requested = budget;
            const float eps = .00001f;
            // A corner is a spatial tie. Comparing tx and tz instead amplifies the
            // accumulated float drift on shallow approaches. One tile spans two units.
            const float cornerTolerance = .0001f;
            while (budget > 0)
            {
                int sx = Sign(s.dx), sz = Sign(s.dz);
                double u = (s.x + (double)w) / 2, v = (s.z + (double)h) / 2;
                int i = Max(0, Min(w - 1, sx < 0 ? (int)Ceiling(u) - 1 : (int)Floor(u)));
                int j = Max(0, Min(h - 1, sz < 0 ? (int)Ceiling(v) - 1 : (int)Floor(v)));
                int faceX = 2 * i - (w - 1) + sx, faceZ = 2 * j - (h - 1) + sz;
                float tx = sx == 0 ? float.PositiveInfinity : Max(0, (faceX - s.x) / s.dx);
                float tz = sz == 0 ? float.PositiveInfinity : Max(0, (faceZ - s.z) / s.dz);
                float edge = Min(tx, tz), step = Min(budget, edge);
                if (dynamicPhysics)
                {
                    bool hit = false;
                    foreach (var c in tiles)
                        if (c.hp > 0 && Abs(c.X - s.x) <= step + ModuleReach && Abs(c.Z - s.z) <= step + ModuleReach)
                            hit |= c.Intersect(s, ref step);
                    if (hit)
                    {
                        s.x += s.dx * step;
                        s.z += s.dz * step;
                        distance += step;
                        return true;
                    }
                }
                s.x += s.dx * step;
                s.z += s.dz * step;
                distance += step;
                budget -= step;
                if (step < edge)
                {
                    // Avoid rounding onto the next grid cell before resolving its face.
                    if (sx != 0 && s.x == faceX)
                        s.x -= sx * eps;
                    if (sz != 0 && s.z == faceZ)
                        s.z -= sz * eps;
                    break;
                }

                bool crossX = tx <= tz || sx != 0 && Abs(s.x - faceX) <= cornerTolerance;
                bool crossZ = tz <= tx || sz != 0 && Abs(s.z - faceZ) <= cornerTolerance;
                if (crossX) s.x = faceX;
                if (crossZ) s.z = faceZ;
                bool bx = crossX && FixedWall(i + sx, j), bz = crossZ && FixedWall(i, j + sz);

                // A ray exactly on a seam touches the cells on both sides.
                if (sz == 0 && j > 0 && s.z == 2 * j - h)
                {
                    if (!dynamicPhysics && At(i + sx, j - 1)?.hp > 0) return true;
                    bx |= FixedWall(i + sx, j - 1);
                }
                if (sx == 0 && i > 0 && s.x == 2 * i - w)
                {
                    if (!dynamicPhysics && At(i - 1, j + sz)?.hp > 0) return true;
                    bz |= FixedWall(i - 1, j + sz);
                }
                if (!dynamicPhysics && (bx && At(i + sx, j)?.hp > 0 || bz && At(i, j + sz)?.hp > 0))
                    return true;
                if (crossX && crossZ)
                {
                    // A shared corner hits a destructible module before reflecting.
                    // Moving modules may no longer occupy their original grid cells.
                    if (dynamicPhysics)
                    {
                        foreach (var c in tiles)
                            if (c.hp > 0 && c.Distance2(s.x, s.z) <= cornerTolerance * cornerTolerance)
                                return true;
                    }
                    else if (At(i + sx, j + sz)?.hp > 0) return true;
                    if (!bx && !bz && FixedWall(i + sx, j + sz))
                        bx = bz = true;
                }

                if (bx)
                    s.dx = -s.dx;
                if (bz)
                    s.dz = -s.dz;
                if (bx || bz)
                {
                    s.bounced = true;
                    fx?.Invoke("bounce", s.x, s.z, s.owner);
                }
            }

            distance = requested;
            return false;
        }
    }
}
