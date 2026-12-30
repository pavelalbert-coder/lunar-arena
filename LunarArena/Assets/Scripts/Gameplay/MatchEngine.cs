namespace Lunar.Simulation
{
    using System;

    internal static class MatchEngine
    {
        // Preserve the single-precision boundary of Mathf.CeilToInt on Mono.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int StepCount(float steps) => Math.Max(1, (int)Math.Ceiling(steps));

        public static void Advance(Duel duel, float dt, Action<int, float> control)
        {
            int n = StepCount(dt * GameRules.SubstepsPerSecond);
            for (int j = 0; j < n && duel.winner < 0; j++)
            {
                for (int i = 0; i < duel.tanks.Length; i++)
                    if (duel.tanks[i].hp > 0)
                        control(i, dt / n);

                duel.Tick(dt / n);
            }
        }
    }
}
