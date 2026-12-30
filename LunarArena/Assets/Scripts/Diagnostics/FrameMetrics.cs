using UnityEngine;

namespace Lunar.Diagnostics
{
    internal sealed partial class ArenaDiagnostics
    {
        internal bool audioTest = false;
        internal bool measuring = false;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private readonly float[] ms = new float[4096], cpu = new float[4096];
        private double priorTime;
        private float lastYaw;
        private int sampled, stalled;

        internal void MeasureFrame(long start)
        {
            float cost = 1000f * (System.Diagnostics.Stopwatch.GetTimestamp() - start) / System.Diagnostics.Stopwatch.Frequency;
            double now = Time.realtimeSinceStartupAsDouble;
            float yaw = sceneView.Shop.rigs[0, battleView.Duel.tanks[0].type].root.eulerAngles.y;
            if (battleView.Match.Elapsed > 1 && priorTime > 0 && sampled < ms.Length)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) < .001f)
                    stalled++;
                cpu[sampled] = cost;
                ms[sampled++] = (float)((now - priorTime) * 1000);
            }

            lastYaw = yaw;
            priorTime = now;
        }

        private void PrintFrames()
        {
            if (sampled < 10)
            {
                Debug.LogError("Not enough samples");
                return;
            }

            System.Array.Sort(ms, 0, sampled);
            System.Array.Sort(cpu, 0, sampled);
            float sum = 0;
            for (int i = 0; i < sampled; i++)
                sum += cpu[i];
            string movement = matchHost.MatchOptions.local == 0 ? "NPC" : $"stalled={stalled}";
            Debug.Log($"DRIVE frames={sampled} {movement} frameMedian={ms[sampled / 2]:F3} frameP95={ms[sampled * 95 / 100]:F3} frameP99={ms[sampled * 99 / 100]:F3} presentAvg={sum / sampled:F3} presentP95={cpu[sampled * 95 / 100]:F3} presentP99={cpu[sampled * 99 / 100]:F3}");
        }
#else

        internal void MeasureFrame(long start)
        {
        }
#endif
    }
}
