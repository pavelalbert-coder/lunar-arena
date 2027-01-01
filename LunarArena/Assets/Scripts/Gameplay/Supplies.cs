namespace Lunar.Simulation
{
    using System;
    using static System.Math;

    public partial class Duel
    {
        public enum Bonus
        {
            Repair,
            Engine,
            Loader
        }

        public class Drop
        {
            public Bonus kind;
            public const float FallTime = 3;
            internal const float PickupRadius = 1.15f;
            public float x, z, eta = FallTime, life = 16;
        }

        public Drop supply;
        public float wait = 7;
        private Random supplyRng;
        public int pickup = -1;
        public float notice;
        public Bonus received;

        // One pod can occupy the arena. Each eligible type contributes its own
        // rate to the next draw. Identical rates preserve the original cadence.
        private float SupplyPool(out int first, out int count)
        {
            first = 1;
            foreach (var t in tanks)
                if (t.hp > 0 && t.hp < t.spec.hp) { first = 0; break; }
            float total = 0;
            count = 0;
            for (int i = first; i < field.supplyRates.Length; i++)
            {
                total += field.supplyRates[i];
                if (field.supplyRates[i] > 0) count++;
            }
            return total;
        }

        private float SupplyInterval()
        {
            float total = SupplyPool(out _, out int count);
            // Repair may be the only enabled drop, even while all tanks are intact.
            if (total == 0) return field.supplyRates[0] > 0 ? 1f / field.supplyRates[0] : 1f;
            return count / total;
        }

        public void StartSupplies() => wait = 7 * SupplyInterval();

        // Active effects still expire while the last explosions resolve.
        private void TickBonuses(float dt)
        {
            notice = Max(0, notice - dt);
            foreach (var t in tanks)
            {
                t.boost = Max(0, t.boost - dt);
                t.loader = Max(0, t.loader - dt);
            }
        }

        private bool OpenLanding(float x, float z) =>
            !Special(x, z, 1.1f) && !field.Mud(x, z) && field.Clear(x, z, .94f);

        // A module may slide or rotate over the beacon during the fall. Keep the
        // original drop and choose the nearest legal centre without another draw.
        private bool Land(Drop drop)
        {
            if (OpenLanding(drop.x, drop.z)) return true;

            float best = float.PositiveInfinity, targetX = drop.x, targetZ = drop.z;
            for (int i = 1; i < W - 1; i++)
                for (int j = 1; j < H - 1; j++)
                {
                    float x = 2 * i - W + 1, z = 2 * j - H + 1;
                    float distance = Delta(drop.x, drop.z, x, z);
                    if (distance >= best || !OpenLanding(x, z)) continue;
                    best = distance;
                    targetX = x;
                    targetZ = z;
                }
            if (float.IsPositiveInfinity(best)) return false;
            drop.x = targetX;
            drop.z = targetZ;
            return true;
        }

        private void Supplies(float dt)
        {
            if (supply == null)
            {
                wait -= dt;
                if (wait > 0)
                    return;
                float total = SupplyPool(out int first, out _);
                if (total <= 0) { wait = 1; return; }
                // Bias the pool toward cells with similar travel distances for both tanks.
                float best = float.MaxValue;
                for (int i = 1; i < field.w - 1; i++)
                    for (int j = 1; j < field.h - 1; j++)
                    {
                        float x = 2 * i - field.w + 1, z = 2 * j - field.h + 1;
                        if ((!field.dynamicPhysics && field.At(i, j) != null) || !OpenLanding(x, z))
                            continue;
                        double a = 999, b = 999;
                        foreach (var u in tanks)
                            if (u.hp > 0)
                            {
                                double r = Sqrt(Dist(x, z, u));
                                if (u.side == 0)
                                    a = Min(a, r);
                                else
                                    b = Min(b, r);
                            }

                        if (Min(a, b) < 3.5)
                            continue;
                        float cost = (float)(Abs(a - b) + supplyRng.NextDouble() * 8 + .17 * (a + b));
                        if (cost >= best)
                            continue;
                        best = cost;
                        supply = new Drop{x = x, z = z};
                    }

                if (supply == null)
                {
                    wait = 1;
                    return;
                }

                double pick = supplyRng.NextDouble() * total;
                for (int i = first; i < field.supplyRates.Length; i++)
                {
                    if (field.supplyRates[i] <= 0) continue;
                    supply.kind = (Bonus)i;
                    pick -= field.supplyRates[i];
                    if (pick < 0) break;
                }
                effect?.Invoke("signal", supply.x, supply.z, (int)supply.kind);
                return;
            }

            var d = supply;
            if (d.eta > 0)
            {
                d.eta = Max(0, d.eta - dt);
                if (d.eta > 0)
                    return;
                if (!Land(d))
                {
                    supply = null;
                    wait = 1;
                    return;
                }
                effect?.Invoke("land", d.x, d.z, (int)d.kind);
            }

            float closest = Drop.PickupRadius * Drop.PickupRadius;
            int id = -1, tied = 0;
            for (int i = 0; i < tanks.Length; i++)
            {
                var t = tanks[i];
                if (t.hp == 0)
                    continue;
                if (d.kind == Bonus.Repair && t.hp >= t.spec.hp)
                    continue;
                float r = Dist(d.x, d.z, t);
                if (r < closest)
                {
                    id = i;
                    closest = r;
                    tied = 1;
                }
                else if (r == closest && tied > 0)
                {
                    // Each of the equally close eligible tanks gets the same chance.
                    tied++;
                    if (supplyRng.Next(tied) == 0) id = i;
                }
            }

            if (id >= 0)
            {
                var t = tanks[id];
                switch (d.kind)
                {
                    case Bonus.Repair:
                        t.hp = Min(t.spec.hp, t.hp + (int)Round(t.spec.hp * .2));
                        break;
                    case Bonus.Engine:
                        t.boost = 8;
                        break;
                    case Bonus.Loader:
                        t.loader = 8;
                        break;
                }

                pickup = id;
                received = d.kind;
                notice = 1.7f;
                effect?.Invoke("pickup", d.x, d.z, (int)d.kind);
            }

            d.life -= dt;
            if (id >= 0 || d.life <= 0)
            {
                supply = null;
                wait = (8 + supplyRng.Next(5)) * field.frequency * SupplyInterval();
            }
        }
    }
}
