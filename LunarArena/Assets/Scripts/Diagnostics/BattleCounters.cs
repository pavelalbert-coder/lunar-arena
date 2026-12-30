#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Globalization;
using Unity.Profiling;
using UnityEngine;

namespace Lunar.Diagnostics
{
    // Activated only by the explicit profiling scenario. Never allocate per sample.
    internal sealed class BattleCounters : IDisposable
    {
        private readonly FrameTiming[] timing = new FrameTiming[1];
        private ProfilerRecorder draws;
        private ProfilerRecorder allocations;
        private int drawFrames, allocationFrames, gpuFrames;
        private long drawSum, allocatedSum, peakAllocated;
        private double gpuSum;
        private ulong lastFrame;
        private readonly int collections = GC.CollectionCount(0);

        internal BattleCounters()
        {
            draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            allocations = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        }

        internal void Sample()
        {
            if (draws.Valid && draws.Count > 0 && draws.LastValue > 0)
            {
                drawSum += draws.LastValue;
                drawFrames++;
            }
            if (allocations.Valid && allocations.Count > 0)
            {
                long bytes = allocations.LastValue;
                allocatedSum += bytes;
                peakAllocated = Math.Max(peakAllocated, bytes);
                allocationFrames++;
            }

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) == 0) return;
            var frame = timing[0];
            if (frame.gpuFrameTime <= 0 || frame.frameStartTimestamp == lastFrame) return;
            lastFrame = frame.frameStartTimestamp;
            gpuSum += frame.gpuFrameTime;
            gpuFrames++;
        }

        private static string Mean(double value, int count) =>
            count == 0 ? "NA" : (value / count).ToString("F3", CultureInfo.InvariantCulture);

        internal void Report()
        {
            int gc = GC.CollectionCount(0) - collections;
            Debug.Log($"BATTLE METRICS gpuMs={Mean(gpuSum, gpuFrames)} gpuN={gpuFrames} " +
                      $"drawCalls={Mean(drawSum, drawFrames)} drawN={drawFrames} " +
                      $"allocatedBytes={Mean(allocatedSum, allocationFrames)} allocN={allocationFrames} " +
                      $"peakBytes={Mean(peakAllocated, allocationFrames > 0 ? 1 : 0)} gc0={gc}");
        }

        public void Dispose()
        {
            if (allocations.Valid) allocations.Dispose();
            if (draws.Valid) draws.Dispose();
        }
    }
}
#endif
