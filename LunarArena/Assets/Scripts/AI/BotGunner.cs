using Lunar.Simulation;
namespace Lunar.Bots
{
    using System;
    using static System.Math;
    using Tank = Lunar.Simulation.Duel.Tank;

    public sealed partial class BotPilot
    {
        private readonly Duel.Shell probe = new Duel.Shell();
        private const float FriendlyClearance = .17f;
        private struct Aim
        {
            public int axis; // zero for direct, 1 for X, 2 for Z
            public float face, range, angle, x, z, score;
            public bool breach;
        }

        private Aim aim;
        private float noiseX, noiseZ;
        private float chargeDelaySeconds, releaseOffset;
        private static float Len(float x, float z) => (float)Sqrt(x * x + z * z);
        private static float Dist(float x, float z, Tank u) => Len(x - u.x, z - u.z);
        private static float Angle(float x, float z) => (float)Atan2(x, z);
        private static float Wrap(float angle) => (float)IEEERemainder(angle, 2 * PI);

        private bool Trace(float x, float z, float dx, float dz, float range, out float distance)
        {
            probe.x = x;
            probe.z = z;
            probe.dx = dx;
            probe.dz = dz;
            return field.Travel(probe, range, null, out distance);
        }

        private bool ClearShot(float x, float z, float u, float v)
        {
            float r = Len(u - x, v - z);
            if (r < .01f)
                return true;
            Trace(x, z, (u - x) / r, (v - z) / r, r, out _);
            return Len(probe.x - u, probe.z - v) < .18f;
        }

        private void GroundVelocity(Tank tank, out float vx, out float vz)
        {
            float road = game.DriveScale(tank, out _);
            vx = tank.vx * road;
            vz = tank.vz * road;
        }

        private bool Friendly(float x, float z, float seconds, bool sample = false, float nominal = 0)
        {
            foreach (var u in game.tanks)
                if (u.side == me.side && u.hp > 0)
                {
                    // Keep the shooter's short movement buffer even if a wall cuts the flight short.
                    // Project teammates to the actual impact time.
                    float t = u == me ? Min(.55f, Max(seconds, nominal)) : seconds;
                    float vx = u.vx, vz = u.vz;
                    if (u != me) GroundVelocity(u, out vx, out vz);
                    // While charging, leave room for the random spread applied on release.
                    float margin = !sample && u != me && me.loading ? me.spec.spread : 0;
                    if (Dist(x, z, u) < me.spec.blast + FriendlyClearance ||
                        Len(x - u.x - vx * t, z - u.z - vz * t) < me.spec.blast + margin)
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
            // Extrapolate the current ground velocity without looking ahead to effect expiry.
            float lead = .16f + .21f * level;
            if (role == Personality.Sniper && axis == 0 && level > 0) lead += .15f;
            GroundVelocity(enemy, out float vx, out float vz);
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
                float time = Min(1.65f, r / c.shellSpeed + load + turnDelay) * Max(0, lead);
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
            bool obstacle = Trace(me.x, me.z, dx, dz, a.range, out float distance);
            float miss = Len(probe.x - a.x, probe.z - a.z);
            if (miss > 1.15f)
            {
                if (!obstacle || axis != 0 || Dist(probe.x, probe.z, me) < 3.15f)
                    return;
                a.breach = true;
            }

            if (Friendly(probe.x, probe.z, distance / me.spec.shellSpeed, nominal: a.range / me.spec.shellSpeed))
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
            // Snipers are better at ranging direct shots but still make errors at every rank.
            float scale = role == Personality.Sniper && best.axis == 0 && !best.breach ? 72 : 36;
            float error = (.06f + .13f * (4 - level) * (4 - level)) * (.48f + best.range / scale);
            noiseX = RandomSign() * error;
            noiseZ = RandomSign() * error;
            if (level < 0)
            {
                // Beginners take a moment to commit after lining up, especially on the opening shot.
                // Swift pilots skip only the follow-up pause to keep pace with their quick reload.
                chargeDelaySeconds = me.fired == 0 ? (level == -2 ? .8f : .5f) : swift ? 0 : .15f;
                // Sample once per shot. Tracking the target must not reroll the release timing.
                float timingSeconds = RandomSign() * .05f;
                releaseOffset = timingSeconds * (me.range - me.spec.minimum) / me.spec.chargeTime;
            }
            aim = best;
            Adjust();
            if (best.axis != 0 && me.spec.spread > 0)
                ClearBankCorner();
            return true;
        }

        // A bank can graze cover right beside the muzzle. Shift once toward the clear
        // side in mirrored target space, then keep the correction while charging.
        private void ClearBankCorner()
        {
            float dx = (float)Sin(aim.angle), dz = (float)Cos(aim.angle);
            float spread = me.spec.spread;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float x = dx * aim.range + dz * sign * spread;
                float z = dz * aim.range - dx * sign * spread;
                float length = Len(x, z);
                if (!Trace(me.x, me.z, x / length, z / length, me.spec.blast + FriendlyClearance, out _))
                    continue;
                float shift = (aim.axis == 1 ? sign : -sign) * spread * .6f;
                noiseX += dz * shift;
                noiseZ += dx * shift;
                Adjust();
                break;
            }
        }

        // Shift a direct shot toward the far side of the target. Keep the sampled aiming error.
        private void AimAwayFromAlly()
        {
            if (aim.breach || aim.axis != 0) return;
            float radius = me.spec.blast + me.spec.spread + FriendlyClearance;
            foreach (var u in game.tanks)
            {
                if (u == me || u.side != me.side || u.hp <= 0) continue;
                float time = aim.range / me.spec.shellSpeed;
                GroundVelocity(u, out float vx, out float vz);
                float dx = aim.x - u.x - vx * time, dz = aim.z - u.z - vz * time;
                float distance = Len(dx, dz);
                if (distance >= radius || distance < .01f) continue;
                float shift = Min(me.spec.spread, radius - distance) / distance;
                aim.x += dx * shift;
                aim.z += dz * shift;
                aim.angle = Angle(aim.x - me.x, aim.z - me.z);
                aim.range = Len(aim.x - me.x, aim.z - me.z);
                // Apply one bounded correction. CanRelease still checks every friendly tank.
                break;
            }
        }

        private void Adjust()
        {
            bool breach = aim.breach;
            aim = Estimate(aim.axis, aim.face, noiseX, noiseZ);
            aim.breach = breach;
            AimAwayFromAlly();
            aim.range = ReleaseRange(aim.range);
        }

        private float ReleaseRange(float intended) =>
            Min(me.range, Max(me.spec.minimum, intended + releaseOffset));

        private bool CanRelease(float range)
        {
            float dx = me.DX, dz = me.DZ;
            Trace(me.x, me.z, dx, dz, range, out float distance);
            if (Friendly(probe.x, probe.z, distance / me.spec.shellSpeed, nominal: range / me.spec.shellSpeed)) return false;

            // A small change of angle can hit a different wall or miss a corner entirely.
            float spread = me.spec.spread;
            if (spread <= 0) return true;
            return SafeEdge(dx * range + dz * spread, dz * range - dx * spread) &&
                   SafeEdge(dx * range - dz * spread, dz * range + dx * spread);
        }

        private bool SafeEdge(float dx, float dz)
        {
            float length = Len(dx, dz);
            Trace(me.x, me.z, dx / length, dz / length, Min(length, me.range), out float distance);
            return !Friendly(probe.x, probe.z, distance / me.spec.shellSpeed, sample: true);
        }

        private bool Threat(out float hazardX, out float hazardZ) =>
            Incoming(float.PositiveInfinity, out hazardX, out hazardZ, out _);

        private bool Incoming(float deadline, out float hazardX, out float hazardZ, out float seconds)
        {
            hazardX = hazardZ = 0;
            float limit = Min(1.45f, deadline);
            seconds = limit;
            if (level <= 0)
                return false;
            foreach (var s in game.shots)
            {
                var gun = game.tanks[s.owner].spec;
                float length = Min(s.left, seconds * gun.shellSpeed);
                float reach = length + gun.blast + .15f;
                float dx = s.x - me.x, dz = s.z - me.z;
                if (dx * dx + dz * dz > reach * reach)
                    continue;
                // A wall can end a long shot early. The prediction cutoff itself is not a blast.
                bool hit = Trace(s.x, s.z, s.dx, s.dz, length, out float distance);
                if (!hit && length < s.left)
                    continue;
                float flight = distance / gun.shellSpeed;
                if (flight >= seconds || Dist(probe.x, probe.z, me) > gun.blast + .15f ||
                    game.Shield(probe.x, probe.z, me.x, me.z))
                    continue;
                seconds = flight;
                hazardX = probe.x;
                hazardZ = probe.z;
            }

            return seconds < limit;
        }
    }
}
