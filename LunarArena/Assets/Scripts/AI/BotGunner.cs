using Lunar.Simulation;
namespace Lunar.Bots
{
    using System;
    using static System.Math;
    using Tank = Lunar.Simulation.Duel.Tank;

    public sealed partial class BotPilot
    {
        private readonly Duel.Shell probe = new Duel.Shell();
        private struct Aim
        {
            public int axis; // zero for direct, 1 for X, 2 for Z
            public float face, range, angle, x, z, score;
            public bool breach;
        }

        private Aim aim;
        private float noiseX, noiseZ;
        private static float Len(float x, float z) => (float)Sqrt(x * x + z * z);
        private static float Dist(float x, float z, Tank u) => Len(x - u.x, z - u.z);
        private static float Angle(float x, float z) => (float)Atan2(x, z);
        private static float Wrap(float angle) => (float)IEEERemainder(angle, 2 * PI);

        private void Trace(float x, float z, float dx, float dz, float range)
        {
            probe.x = x;
            probe.z = z;
            probe.dx = dx;
            probe.dz = dz;
            field.Travel(probe, range, null);
        }

        private bool ClearShot(float x, float z, float u, float v)
        {
            float r = Len(u - x, v - z);
            if (r < .01f)
                return true;
            Trace(x, z, (u - x) / r, (v - z) / r, r);
            return Len(probe.x - u, probe.z - v) < .18f;
        }

        private bool Friendly(float x, float z, float seconds)
        {
            foreach (var u in game.tanks)
                if (u.side == me.side && u.hp > 0)
                {
                    float t = Min(.55f, seconds);
                    if (Dist(x, z, u) < me.spec.blast + .17f || Len(x - u.x - u.vx * t, z - u.z - u.vz * t) < me.spec.blast)
                        return true;
                    foreach (var m in game.mines)
                        if (Len(x - m.x, z - m.z) < me.spec.blast && Dist(m.x, m.z, u) < 2.1f)
                            return true;
                }

            return false;
        }

        private Aim Estimate(int axis, float face, float ex, float ez)
        {
            float x = enemy.x + ex, z = enemy.z + ez, dx = 0, dz = 0, r = 0;
            float road = field.Mud(enemy.x, enemy.z) ? enemy.spec.mud : 1;
            float vx = enemy.vx * road, vz = enemy.vz * road;
            for (int n = 0; n < 3; n++)
            {
                dx = (axis == 1 ? 2 * face - x : x) - me.x;
                dz = (axis == 2 ? 2 * face - z : z) - me.z;
                r = Len(dx, dz);
                if (n == 2)
                    break;
                var c = me.spec;
                float load = Max(0, (r - me.Distance) * c.chargeTime / Max(.01f, me.range - c.minimum));
                // Account for the slow turretless Titan turning before it can charge.
                float turnDelay = titan && !me.loading && level > 0
                    ? Min(.65f, Abs(Wrap(Angle(dx,dz) - me.angle)) / (c.turn * .017453293f)) : 0;
                float time = Min(1.65f, r / c.shellSpeed + load + turnDelay) * Max(0, .16f + .21f * level);
                x = enemy.x + ex;
                z = enemy.z + ez;
                for (int i = 1; i <= 5; i++)
                {
                    float a = enemy.x + vx * time * i / 5, b = enemy.z + vz * time * i / 5;
                    if (!field.Clear(a, b, .86f * enemy.spec.size))
                        break;
                    x = a + ex;
                    z = b + ez;
                }
            }

            return new Aim{axis = axis, face = face, angle = Angle(dx, dz), range = r, x = x, z = z};
        }

        private void Consider(int axis, float face, ref Aim best)
        {
            var a = Estimate(axis, face, 0, 0);
            if (a.range > me.range + .4f || a.range < me.spec.minimum - .45f)
                return;
            float dx = (float)Sin(a.angle), dz = (float)Cos(a.angle);
            probe.x = me.x;
            probe.z = me.z;
            probe.dx = dx;
            probe.dz = dz;
            bool obstacle = field.Travel(probe, a.range, null);
            float miss = Len(probe.x - a.x, probe.z - a.z);
            if (miss > 1.15f)
            {
                if (!obstacle || axis != 0 || Dist(probe.x, probe.z, me) < 3.15f)
                    return;
                a.breach = true;
            }

            if (Friendly(probe.x, probe.z, a.range / me.spec.shellSpeed))
                return;
            a.score = 100 - .42f * a.range - Abs(Wrap(a.angle - me.angle)) * 4 - (a.breach ? 43 : miss * 10) - (axis == 0 ? 0 : 4);
            if (a.score > best.score)
                best = a;
        }

        private bool PlanShot()
        {
            Aim best = default;
            Consider(0, 0, ref best);
            if ((best.score <= 0 || best.breach) && level >= 1)
            {
                Consider(1, field.w, ref best);
                Consider(1, -field.w, ref best);
                Consider(2, field.h, ref best);
                Consider(2, -field.h, ref best);
                if (level >= 2)
                    foreach (var c in field.tiles)
                        if (c.kind == Field.Kind.Steel)
                        {
                            float sx = Sign(me.x - c.X), sz = Sign(me.z - c.Z);
                            if ((enemy.x - c.X) * sx > 1 && Abs(me.x - c.X) > 1)
                                Consider(1, c.X + sx, ref best);
                            if ((enemy.z - c.Z) * sz > 1 && Abs(me.z - c.Z) > 1)
                                Consider(2, c.Z + sz, ref best);
                        }
            }

            if (best.score <= 0)
                return false;
            float error = (.06f + .13f * (4 - level) * (4 - level)) * (.48f + best.range / 36);
            if (trait == Personality.Drunk) error = Max(4, error * 1.6f);
            noiseX = RandomSign() * error;
            noiseZ = RandomSign() * error;
            aim = best;
            Adjust();
            return true;
        }

        private void Adjust()
        {
            bool breach = aim.breach;
            aim = Estimate(aim.axis, aim.face, noiseX, noiseZ);
            aim.breach = breach;
            aim.range = Min(me.range, Max(me.spec.minimum, aim.range));
        }

        private bool CanRelease(float range)
        {
            Trace(me.x, me.z, me.DX, me.DZ, range);
            return !Friendly(probe.x, probe.z, range / me.spec.shellSpeed);
        }

        private bool Threat(out float hazardX, out float hazardZ)
        {
            hazardX = hazardZ = 0;
            if (level <= 0)
                return false;
            float soon = 1.45f;
            foreach (var s in game.shots)
            {
                float flight = s.left / game.tanks[s.owner].spec.shellSpeed;
                if (flight >= soon)
                    continue;
                Trace(s.x, s.z, s.dx, s.dz, s.left);
                if (Dist(probe.x, probe.z, me) > game.tanks[s.owner].spec.blast + .15f)
                    continue;
                soon = flight;
                hazardX = probe.x;
                hazardZ = probe.z;
            }

            return soon < 1.45f;
        }
    }
}
