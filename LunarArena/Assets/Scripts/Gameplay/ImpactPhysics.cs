namespace Lunar.Simulation
{
    using System.Collections.Generic;
    using static System.Math;

    // Impulses are independent of engine velocity. One map module spans two world units.
    public abstract class ImpactBody
    {
        public float x, z, angle;
        internal float pushX, pushZ, spin, inverseMass, radius;
        internal float slideLength;
        internal bool displaced;
        internal bool Moving => pushX != 0 || pushZ != 0 || spin != 0;
        internal void StopImpact() => pushX = pushZ = spin = slideLength = 0;
    }

    public partial class Duel
    {
        private const float Drag = 5;
        private const float ContactGap = .00001f;
        // One uninterrupted slide has a shared budget across all chained blasts.
        private readonly struct ImpactProfile
        {
            public readonly float power, distance;
            public ImpactProfile(float power, float modules)
            {
                this.power = power;
                distance = modules * 2;
            }
        }

        private static readonly ImpactProfile[] Profiles =
        {
            new ImpactProfile(0, 0),     // Off
            new ImpactProfile(.5f, 1.5f),
            new ImpactProfile(1, 3),     // Reference tuning
            new ImpactProfile(1.75f, 4),
            new ImpactProfile(3, 5)
        };

        private ImpactProfile Impacts => Profiles[(int)this.field.physics];
        private readonly List<ImpactBody> bodies = new List<ImpactBody>(80);
        private bool moving;

        private static float Mass(ImpactBody body)
        {
            if (body is Tank t)
            {
                // Profile mass also scales the tuned blast weights.
                float scale = t.type == (int)TankModel.Swift ? 1.25f :
                              t.type == (int)TankModel.Titan ? 2f :
                              t.type == 0 ? 1.2f / .85f : t.type == 1 ? 1.6f : 2.2f / 1.2f;
                return Max(.1f, t.spec.mass * scale);
            }
            var c = (Field.Cell)body;
            return c.initial == 1 ? .5f : c.initial == 2 ? 1 : 1.8f;
        }

        private void Shock(float x, float z, Shell shot, float reach)
        {
            foreach (var t in tanks)
                if (t.hp > 0 && (gate == null || gate.user != t.id))
                    Impulse(t, x, z, shot, reach);
            foreach (var c in field.tiles)
                if (c.hp > 0)
                    Impulse(c, x, z, shot, reach);
        }

        private void Impulse(ImpactBody b, float x, float z, Shell shot, float reach)
        {
            float dx = b.x - x, dz = b.z - z;
            float distance = (float)Sqrt(dx * dx + dz * dz);
            if (distance >= reach || Shield(x, z, b.x, b.z)) return;

            float yaw = b.angle;
            float nx = distance > .001f ? dx / distance : shot?.dx ?? (float)Sin(yaw);
            float nz = distance > .001f ? dz / distance : shot?.dz ?? (float)Cos(yaw);
            // A central hit carries the projectile's momentum. Grazing hits push radially.
            if (shot != null && distance < .3f)
            {
                nx = shot.dx;
                nz = shot.dz;
            }
            float strength = 1 - distance / reach;
            float speed = (shot == null ? 3 : 2) * Drag * 1.6f / Mass(b) * strength * Impacts.power;
            b.pushX += nx * speed;
            b.pushZ += nz * speed;
            float side = nx * (float)Cos(yaw) - nz * (float)Sin(yaw);
            float front = nx * (float)Sin(yaw) + nz * (float)Cos(yaw);
            float lever = 2 * side * front * Min(1, distance);
            if (shot != null)
                lever += .5f * (dx * shot.dz - dz * shot.dx) / Max(1, distance);
            b.spin = Max(-9, Min(9, b.spin + lever * speed * .56f));
            moving = true;
        }

        private void AdvanceImpacts(float dt)
        {
            bodies.Clear();
            foreach (var t in tanks)
            {
                if (t.hp <= 0) continue;
                t.radius = .86f * t.spec.size;
                t.inverseMass = gate?.user == t.id ? 0 : 1 / Mass(t);
                bodies.Add(t);
            }
            foreach (var c in field.tiles)
            {
                if (!c.Solid) continue;
                c.inverseMass = c.kind == Field.Kind.Steel ? 0 : 1 / Mass(c);
                bodies.Add(c);
            }

            // MatchEngine normally supplies 120 Hz steps. Bound travel for standalone ticks too.
            int count = Max(1, (int)Ceiling(dt * 119.99f));
            float decay = (float)Exp(-Drag * dt / count);
            float step = (1 - decay) / Drag;
            for (int n = 0; n < count; n++)
            {
                moving = false;
                foreach (var b in bodies)
                {
                    b.displaced = b.Moving;
                    if (!b.Moving || b.inverseMass == 0) continue;
                    float speed2 = Sq(b.pushX) + Sq(b.pushZ);
                    // Bound the entire uninterrupted slide, even for staggered chain reactions.
                    float limit = Max(0, Impacts.distance - b.slideLength) * Drag;
                    if (speed2 > limit * limit)
                    {
                        float scale = limit / (float)Sqrt(speed2);
                        b.pushX *= scale;
                        b.pushZ *= scale;
                    }
                    b.slideLength += step * Min(limit, (float)Sqrt(speed2));
                    b.x += step * b.pushX;
                    b.z += step * b.pushZ;
                    if (b is Field.Cell c) RotateModule(c, step);
                    else b.angle += step * b.spin;
                    b.pushX *= decay;
                    b.pushZ *= decay;
                    b.spin *= decay;
                }

                // Stable ordering, including when several modules touch in a row.
                bool contact = false;
                for (int pass = 0; pass < 8; pass++)
                {
                    contact = false;
                    for (int i = 0; i < bodies.Count; i++)
                    {
                        var a = bodies[i];
                        if (!a.displaced) continue;
                        for (int j = 0; j < bodies.Count; j++)
                        {
                            var b = bodies[j];
                            if (i == j || (j < i && b.displaced) || Abs(a.x - b.x) > 2.84f || Abs(a.z - b.z) > 2.84f)
                                continue;
                            // Keep tank/box pairs in circle-first order.
                            contact |= i < j ? Resolve(a, b) : Resolve(b, a);
                        }
                    }
                    foreach (var b in bodies)
                        if (b.inverseMass > 0) contact |= Bounds(b);
                    if (!contact) break;
                }
                foreach (var b in bodies)
                {
                    if (Abs(b.pushX) + Abs(b.pushZ) + Abs(b.spin) < .085f) b.StopImpact();
                    moving |= b.Moving;
                }
                if (contact) ClearRestingTanks();
                if (!moving) break;
            }
        }

        // A chain can lose its velocity before the last overlap is resolved. Drive
        // requires strict clearance even for a move parallel to a wall. Only relax
        // resting tank positions, leaving the impulses and the modules unchanged.
        private void ClearRestingTanks()
        {
            // Bound the work even when a tank is wedged between two fixed faces.
            for (int pass = 0; pass < 48; pass++)
            {
                bool corrected = false;
                foreach (var t in tanks)
                {
                    if (t.hp <= 0 || !t.displaced || t.Moving || t.inverseMass == 0) continue;
                    foreach (var b in bodies)
                    {
                        if (t == b || Abs(t.x - b.x) > 2.84f || Abs(t.z - b.z) > 2.84f) continue;
                        corrected |= Resolve(t, b, settleTank: true);
                    }
                    Bounds(t);
                }
                if (!corrected) break;
            }
        }

        private void RotateModule(Field.Cell c, float step)
        {
            if (c.spin == 0) return;
            float old = c.angle;
            c.RotateTo(old + step * c.spin);
            float extent = Abs(c.cosine) + Abs(c.sine);
            bool blocked = Abs(c.x) + extent > field.w || Abs(c.z) + extent > field.h;
            foreach (var wall in field.tiles)
            {
                if (wall.kind != Field.Kind.Steel) continue;
                float dx = wall.X - c.X, dz = wall.Z - c.Z;
                if (Abs(dx) >= 1 + extent || Abs(dz) >= 1 + extent) continue;
                float depth = float.MaxValue, nx = 0, nz = 0;
                if (Axes(c, wall, dx, dz, ref nx, ref nz, ref depth))
                {
                    blocked = true;
                    break;
                }
            }
            if (!blocked) return;
            c.RotateTo(old);
            c.spin = 0;
        }

        private bool Bounds(ImpactBody b)
        {
            float extent = b is Field.Cell c ? Abs(c.cosine) + Abs(c.sine) : b.radius;
            bool hit = ClampEdge(ref b.x, ref b.pushX, field.w - extent);
            hit |= ClampEdge(ref b.z, ref b.pushZ, field.h - extent);
            if (hit) b.spin *= .6f;
            return hit;
        }

        private static bool ClampEdge(ref float p, ref float v, float limit)
        {
            if (Abs(p) <= limit) return false;
            p = Sign(p) * limit;
            if (p * v > 0) v *= -.18f;
            return true;
        }

        // Tanks use the same circular footprint as Drive. Modules use oriented squares.
        private static bool Resolve(ImpactBody a, ImpactBody b, bool settleTank = false)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float nx, nz, depth;
            if (a is Field.Cell box)
            {
                var other = (Field.Cell)b;
                depth = float.MaxValue;
                nx = nz = 0;
                if (!Axes(box, other, dx, dz, ref nx, ref nz, ref depth) ||
                    !Axes(other, box, dx, dz, ref nx, ref nz, ref depth)) return false;
            }
            else
            {
                if (b is Field.Cell block)
                {
                    float u = dx * block.cosine - dz * block.sine;
                    float v = dx * block.sine + dz * block.cosine;
                    u -= Max(-1, Min(1, u));
                    v -= Max(-1, Min(1, v));
                    dx = u * block.cosine + v * block.sine;
                    dz = v * block.cosine - u * block.sine;
                }
                float distance = (float)Sqrt(dx * dx + dz * dz);
                depth = a.radius + b.radius - distance;
                if (depth <= 0) return false;
                nx = distance > 0 ? dx / distance : 1;
                nz = distance > 0 ? dz / distance : 0;
                if (settleTank)
                {
                    // Two resting tanks each take a turn correcting their side.
                    bool shared = b is Tank && b.displaced && !b.Moving && b.inverseMass > 0;
                    float shift = (depth + ContactGap) * (shared ? .5f : 1);
                    a.x -= nx * shift;
                    a.z -= nz * shift;
                    return true;
                }
            }
            float total = a.inverseMass + b.inverseMass;
            if (total <= 0) return false;
            float share = (depth + ContactGap) / total;
            float speed = (a.pushX - b.pushX) * nx + (a.pushZ - b.pushZ) * nz;
            float impulse = 1.18f * Max(0, speed) / total;
            Separate(a, -nx, -nz, share, impulse);
            Separate(b, nx, nz, share, impulse);
            return true;
        }

        private static void Separate(ImpactBody b, float nx, float nz, float share, float impulse)
        {
            if (b.inverseMass == 0) return;
            b.displaced = true;
            b.x += nx * share * b.inverseMass;
            b.z += nz * share * b.inverseMass;
            b.pushX += nx * impulse * b.inverseMass;
            b.pushZ += nz * impulse * b.inverseMass;
            b.spin *= .87f;
        }

        // Separating-axis test. Both local axes have the same projected half-width.
        private static bool Axes(Field.Cell a, Field.Cell b, float dx, float dz,
            ref float nx, ref float nz, ref float depth)
        {
            float c = a.cosine, s = a.sine;
            float span = 1 + Abs(c * b.cosine + s * b.sine) + Abs(c * b.sine - s * b.cosine);
            float u = dx * c - dz * s, v = dx * s + dz * c;
            float overlap = span - Max(Abs(u), Abs(v));
            if (overlap <= 0) return false;
            if (overlap < depth)
            {
                depth = overlap;
                bool horizontal = Abs(u) > Abs(v);
                float sign = (horizontal ? u : v) < 0 ? -1 : 1;
                nx = sign * (horizontal ? c : s);
                nz = sign * (horizontal ? -s : c);
            }
            return true;
        }
    }
}
