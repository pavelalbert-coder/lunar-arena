using Lunar.Simulation;
namespace Lunar.Transport
{
    using System;
    using System.IO;
    using System.Collections.Generic;
    using static Lunar.Transport.LanWire;

    internal sealed class LanReplication
    {
        private readonly BinaryWriter frameWriter = new BinaryWriter(new MemoryStream(2048));
        private readonly List<LanFrame.Cue> cues = new List<LanFrame.Cue>();
        private float nextFrame, nextKeys;
        private int previousKeys = -1, blockedFire;

        internal void Reset()
        {
            previousKeys = -1;
            blockedFire = 0;
            nextFrame = nextKeys = 0;
            cues.Clear();
        }

        internal void Capture(string code, float x, float z, int id) =>
            cues.Add(new LanFrame.Cue { code = code, x = x, z = z, id = id });

        internal byte[] Frame(float now, float elapsed, Duel duel)
        {
            if (now < nextFrame && duel.winner < 0) return null;
            // Don't skip the last frame. Preserve the host cadence after a late tick.
            nextFrame = Math.Max(nextFrame + 1f / 60, now + .001f);
            BeginPacket(frameWriter, Msg.Frame);
            frameWriter.Write(elapsed);
            LanFrame.Write(frameWriter, duel, cues);
            var packet = FinishPacket(frameWriter);
            cues.Clear();
            return packet;
        }

        // The host received neutral input during the pause. Only the guest can tell
        // which fire buttons are still physically held on the first resumed frame.
        internal void Resume()
        {
            blockedFire = LanRoom.FireButtons;
            previousKeys = -1;
        }

        internal byte[] Drive(float now, int keys)
        {
            keys = LanRoom.WaitForRelease(keys, ref blockedFire);
            if (keys == previousKeys && now <= nextKeys) return null;
            previousKeys = keys;
            nextKeys = now + .1f;
            return Packet(Msg.Drive, writer => writer.Write(keys));
        }
    }
}
