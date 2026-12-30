using Lunar.Simulation;
namespace Lunar.Graphics
{
    using UnityEngine;
    using static UnityEngine.Mathf;

    // Only presentation is delayed. Damage, input, and rules always use the host state.
    public sealed class MotionBuffer
    {
        private const int Length = 8;
        private const float Delay = .034f;
        private readonly float[] stamps = new float[Length];
        private readonly Vector3[,] poses = new Vector3[Length, 8];
        private int head, count;
        private float clock;

        public void Reset()
        {
            clock = 0;
            head = count = 0;
        }

        public void Push(Duel d, float time)
        {
            if (count > 0 && (time < stamps[head] || time - stamps[head] > .15f))
                Reset();
            if (count == 0)
                clock = time - Delay;
            if (count == 0 || time > stamps[head])
            {
                head = (head + 1) % Length;
                count = Min(count + 1, Length);
            }

            stamps[head] = time;
            foreach (var t in d.tanks)
            {
                var p = new Vector3(t.x, t.z, t.angle);
                var prev = poses[(head + Length - 1) % Length, t.id];
                // A portal is a discontinuity, never draw a tank travelling through a wall.
                if (count > 1 && (Abs(p.x - prev.x) > 1.2f || Abs(p.y - prev.y) > 1.2f))
                    for (int k = 0; k < Length; k++)
                        poses[k, t.id] = p;
                poses[head, t.id] = p;
            }
        }

        public void Step(float dt)
        {
            if (count == 0)
                return;
            float latest = stamps[head];
            float target = latest - Delay;
            clock = Clamp(clock + dt + Clamp(target - clock - dt, -dt * .08f, dt * .08f), latest - .08f, latest);
        }

        public Vector3 Sample(Duel.Tank t)
        {
            if (count == 0)
                return new Vector3(t.x, t.z, t.angle);
            int b = head;
            for (int n = 1; n < count; n++)
            {
                int a = (b + Length - 1) % Length;
                if (stamps[a] <= clock)
                {
                    float f = InverseLerp(stamps[a], stamps[b], clock);
                    // Duel angles accumulate continuously in radians.
                    return Vector3.LerpUnclamped(poses[a, t.id], poses[b, t.id], f);
                }

                b = a;
            }

            return poses[b, t.id];
        }
    }
}
