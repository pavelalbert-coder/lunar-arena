using Lunar.Settings;
namespace Lunar.Network
{
    using System.IO;

    // Compare the exact room data sent to peers, reusing buffers between GUI events.
    internal sealed class RoomChangeTracker
    {
        private sealed class Snapshot
        {
            private readonly MemoryStream stream = new MemoryStream(160);
            private readonly BinaryWriter writer;
            internal Snapshot()
            {
                writer = new BinaryWriter(stream);
            }

            internal System.ReadOnlySpan<byte> Capture(MatchOptions options, int seed)
            {
                stream.Position = 0;
                RoomCodec.Write(writer, options, seed);
                return new System.ReadOnlySpan<byte>(stream.GetBuffer(), 0, (int)stream.Position);
            }
        }

        private readonly Snapshot before = new Snapshot(), after = new Snapshot();
        public System.ReadOnlySpan<byte> Before(MatchOptions options, int seed) => before.Capture(options, seed);
        public bool Changed(System.ReadOnlySpan<byte> previous, MatchOptions options, int seed) => !System.MemoryExtensions.SequenceEqual(previous, after.Capture(options, seed));
    }
}
