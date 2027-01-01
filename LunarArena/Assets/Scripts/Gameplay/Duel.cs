namespace Lunar.Simulation
{
    using System;
    using System.Collections.Generic;
    using static System.Math;

    public partial class Duel
    {
        public static readonly string[] Names = {"Kestrel", "Orion", "Bastion", "Swift", "Titan"};
        public class Tank : ImpactBody
        {
            public Spec spec;
            public float v, vx, vz, charge, cool, kick, hit, limp, boost, loader;
            public int type, hp, id, side, kills, damage, fired, hits, killer = ExplosionRules.Unowned;
            public int points, bankHits;
            public float range;
            public bool loading, held;
            public float DX => (float)Sin(angle);
            public float DZ => (float)Cos(angle);
            public float Distance => spec.minimum + (range - spec.minimum) * Min(1, charge / spec.chargeTime);
        }

        public class Shell
        {
            public float x, z, dx, dz, left, total;
            public int owner;
            public bool bounced;
        }

        public class Pit
        {
            public float x, z, age, radius, depth = 1;
        }

        public Tank[] tanks;
        public List<Shell> shots = new List<Shell>();
        public List<Pit> holes = new List<Pit>();
        public Action<string, float, float, int> effect;
        public Field field;
        private readonly Random rng;
        public int winner = -1;

        public Duel(int a, int b, Field map, Spec[] specs, int seed): this(new[]{a, b}, 1, map, specs, seed)
        {
        }

        public Duel(int[] models, int split, Field map, Spec[] specs, int seed): this(models, split, map, specs, seed, false)
        {
        }

        public static Duel Preview(int[] models, int split, Field map, Spec[] specs, int seed) => new Duel(models, split, map, specs, seed, true);

        private Duel(int[] models, int split, Field map, Spec[] specs, int seed, bool preview)
        {
            if (models.Length < 1 || models.Length > GameRules.MaxTanks || split < 0 || split > models.Length || !preview && (split == 0 || split == models.Length))
                throw new ArgumentException("Teams");
            field = map;
            supplyRng = new Random(seed ^ 143522);
            rng = new Random(seed);
            tanks = new Tank[models.Length];
            for (int i = 0; i < tanks.Length; i++)
            {
                int m = models[i], side = i < split ? 0 : 1, index = side == 0 ? i : i - split, count = side == 0 ? split : tanks.Length - split;
                Spec c = specs[m];
                tanks[i] = new Tank{id = i, side = side, type = m, spec = c, hp = c.hp, range = Min(2 * map.w, c.maximum * map.w / 18f), x = (side * 2 - 1) * (map.w - 4), z = (2 * index - count + 1) * Min(1.65f, (map.h - 1.3f) / Max(1, count - 1)), angle = (float)PI * (.5f - side)};
            }
        }

        internal bool ResolvingRound => Alive(0) == 0 || Alive(1) == 0;

        public int Alive(int side)
        {
            int n = 0;
            foreach (var t in tanks)
                if (t.hp > 0 && t.side == side)
                    n++;
            return n;
        }

        public void Hurt(Tank t, int damage, int source, bool mine = false)
        {
            if (t.hp <= 0)
                return;
            damage = Min(t.hp, damage);
            t.hp -= damage;
            t.hit = .2f;
            // Credit actual HP removed. Unowned mines and self-damage have no scorer.
            if (source >= 0 && source != t.id)
            {
                Tank attacker = tanks[source];
                if (t.side != attacker.side)
                {
                    attacker.damage += damage;
                    attacker.points += damage;
                    if (t.hp == 0)
                    {
                        attacker.kills++;
                        attacker.points += mine ? 75 : 50;
                    }
                }
                else
                    attacker.points -= damage + (t.hp == 0 ? 100 : 0);
            }
            if (t.hp == 0)
            {
                t.killer = source;
                t.v = t.vx = t.vz = 0;
                t.loading = false;
                effect?.Invoke("wreck", t.x, t.z, t.id);
            }
        }

        private bool Room(Tank self, float x, float z, float r)
        {
            if (!field.Clear(x, z, r))
                return false;
            foreach (var t in tanks)
                if (t != self && t.hp > 0 && Dist(x, z, t) < Sq(r + .86f * t.spec.size))
                    return false;
            return true;
        }

        private static float Sq(float x) => x * x;
        private static float Dist(float x, float z, Tank t) => Sq(x - t.x) + Sq(z - t.z);

        // Instantaneous motion on the current surface. Boost affects travel but not hull rotation.
        internal const float EngineMultiplier = 1.3f;

        internal float DriveScale(Tank t, out float turnScale)
        {
            turnScale = (field.Mud(t.x, t.z) ? t.spec.mud : 1) * (t.limp > 0 ? .6f : 1);
            return t.boost > 0 ? turnScale * EngineMultiplier : turnScale;
        }

        public void Drive(int i, int move, int turn, bool fire, float dt)
        {
            if (gate != null && gate.user == i)
                return;
            Tank t = tanks[i];
            if (t.hp <= 0)
                return;
            Spec c = t.spec;
            t.cool = Max(0, t.cool - dt / (t.loader > 0 ? .6f : 1f));
            t.hit = Max(0, t.hit - dt);
            t.kick = Max(0, t.kick - dt);
            t.limp = Max(0, t.limp - dt);
            float road = DriveScale(t, out float turnScale);
            t.angle += turn * dt * c.turn * .017453293f * (Abs(t.v) > .2f ? c.movingTurn : 1) * turnScale;
            float goal = move * (move > 0 ? c.forward : c.reverse);
            float dv = dt * (move != 0 ? c.acceleration : c.braking) / c.mass;
            t.v += Max(-dv, Min(dv, goal - t.v));
            t.vx += (t.DX * t.v - t.vx) * Min(1, c.grip * dt);
            t.vz += (t.DZ * t.v - t.vz) * Min(1, c.grip * dt);
            float x = t.x + t.vx * road * dt, z = t.z + t.vz * road * dt, r = .86f * c.size;
            if (Room(t, x, t.z, r))
                t.x = x;
            if (Room(t, t.x, z, r))
                t.z = z;
            // Releasing an already charged shot would also start a new projectile.
            if (ResolvingRound)
            {
                t.loading = t.held = false;
                t.charge = 0;
                return;
            }
            if (fire && !t.held && t.cool <= 0)
                t.loading = true;
            t.held = fire;
            if (t.loading && fire)
                t.charge += dt;
            if (t.loading && (!fire || t.charge + .000001f >= c.chargeTime))
            {
                double radius = Sqrt(rng.NextDouble()) * c.spread, a = rng.NextDouble() * PI * 2;
                float dx = t.Distance * t.DX + (float)(radius * Cos(a)), dz = t.Distance * t.DZ + (float)(radius * Sin(a));
                float d = Max(.001f, (float)Sqrt(dx * dx + dz * dz)), length = Min(t.range, d);
                t.fired++;
                shots.Add(new Shell{x = t.x, z = t.z, dx = dx / d, dz = dz / d, left = length, total = length, owner = i});
                t.cool = c.reload;
                t.kick = .33f;
                t.loading = false;
                t.charge = 0;
                effect?.Invoke("fire", t.x + t.DX, t.z + t.DZ, i);
            }
        }

        private void Blast(Shell s, float time)
        {
            Spec gun = tanks[s.owner].spec;
            Prime(s.x, s.z, gun.blast, s.owner, time);
            effect?.Invoke("blast", s.x, s.z, s.owner);
            Pit old = holes.Find(h => Sq(s.x - h.x) + Sq(s.z - h.z) < .09f);
            if (old == null)
                holes.Add(new Pit{x = s.x, z = s.z, radius = gun.pitRadius});
            else
            {
                old.age = 0;
                old.depth = 1;
            }

            bool hit = false;
            foreach (var cell in field.tiles)
            {
                if (cell.hp > 0 && cell.Distance2(s.x, s.z) < Sq(gun.blast))
                {
                    cell.hp = Max(0, cell.hp - gun.structureDamage);
                    if (cell.hp == 0)
                        effect?.Invoke("debris", cell.X, cell.Z, s.owner);
                }
            }

            foreach (Tank t in tanks)
            {
                if (t.hp <= 0)
                    continue;
                Spec c = t.spec;
                float d = (float)Sqrt(Dist(s.x, s.z, t));
                if (d >= gun.blast || Shield(s.x, s.z, t.x, t.z))
                    continue;
                float dot = d < .16f ? -(s.dx * t.DX + s.dz * t.DZ) : ((s.x - t.x) * t.DX + (s.z - t.z) * t.DZ) / d;
                float plate = dot > .65f ? c.front : dot < -.65f ? c.rear : c.side;
                float fraction = Min(1, (gun.blast - d) / Max(.01f, gun.blast - 1));
                float amount = gun.power * (1 - plate) * (float)Pow(fraction, gun.falloff) * (fraction < 1 ? 1 - c.splashArmor : 1);
                Hurt(t, (int)Ceiling(amount), s.owner);
                hit |= t.side != tanks[s.owner].side;
                if (Abs(dot) <= .65f && fraction > .5f)
                    t.limp = (1 - c.trackResistance) * 2;
            }

            if (field.dynamicPhysics) Shock(s.x, s.z, s, tanks[s.owner].spec.blast + 1);
            if (hit)
            {
                var attacker = tanks[s.owner];
                attacker.hits++;
                if (s.bounced)
                {
                    attacker.bankHits++;
                    attacker.points += 25;
                }
            }
        }

        // Trace without side effects. An earlier explosion can remove a wall before a later shot reaches it.
        private readonly Shell trace = new Shell();

        private float ImpactTime(Shell s, float dt, out float step)
        {
            float speed = tanks[s.owner].spec.shellSpeed;
            step = Min(s.left, speed * dt);
            trace.x = s.x;
            trace.z = s.z;
            trace.dx = s.dx;
            trace.dz = s.dz;
            trace.bounced = false;
            bool hit = field.Travel(trace, step, null, out float distance);
            return hit || step >= s.left ? Min(dt, distance / speed) : float.PositiveInfinity;
        }

        private void AdvanceShots(float dt, float bombTime)
        {
            int last = shots.Count - 1;
            while (last >= 0)
            {
                Shell s = shots[last];
                float first = ImpactTime(s, dt, out float step);
                if (float.IsPositiveInfinity(first))
                {
                    // A clear path stays clear until AdvanceImpacts moves the obstacles.
                    s.left -= step;
                    if (trace.bounced)
                        field.Travel(s, step, effect);
                    else
                    {
                        s.x = trace.x;
                        s.z = trace.z;
                    }
                    last--;
                    continue;
                }

                // Only compare times when an impact is imminent. Break exact ties by player slot.
                int next = last;
                for (int i = last - 1; i >= 0; i--)
                {
                    float time = ImpactTime(shots[i], dt, out float candidateStep);
                    if (time < first || time == first && shots[i].owner < s.owner)
                    {
                        next = i;
                        first = time;
                        step = candidateStep;
                        s = shots[i];
                    }
                }

                // An earlier detonation can remove a wall or claim a chain. Retrace after it.
                if (events != null && DetonateDue(first, bombTime)) continue;
                field.Travel(s, step, effect);
                s.left -= step;
                shots.RemoveAt(next);
                last--;
                Blast(s, first);
            }
        }

        public void Tick(float dt)
        {
            for (int k = holes.Count - 1; k >= 0; k--)
            {
                Pit h = holes[k];
                h.age += dt;
                if (h.age >= GameRules.CraterLifetime && !Occupied(h.x, h.z, h.radius + 1.4f))
                {
                    h.depth -= dt * .8f;
                    if (h.depth <= 0)
                        holes.RemoveAt(k);
                }
            }

            float bombTime = AdvanceBombTimer(dt);
            AdvanceShots(dt, bombTime);
            EventsStep(dt, bombTime);
            if (field.dynamicPhysics && moving) AdvanceImpacts(dt);
            TickBonuses(dt);
            int a = Alive(0), b = Alive(1);
            if (a == 0 || b == 0)
            {
                bool pending = bomb != null || shots.Count != 0 || gate?.user >= 0 || (field.dynamicPhysics && moving);
                foreach (var m in mines)
                    pending |= m.fuse >= 0;
                if (!pending)
                    winner = a == b ? 2 : a > 0 ? 0 : 1;
            }
            // Existing deliveries can still help a survivor, but never delay the result.
            if (field.drops && winner < 0 && (supply != null || (a > 0 && b > 0)))
                Supplies(dt);
        }
    }
}
