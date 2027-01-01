using Lunar.Matches;
using Lunar.Settings;
using Lunar.Simulation;
using Lunar.Transport;
namespace Lunar.Network
{
    using System.IO;
    using static Lunar.Transport.LanWire;

    // Match start and subsequent round loads have the same wire format.
    internal static class RoundCodec
    {
        internal static byte[] PacketFor(MatchController match, MatchOptions matchOptions)
        {
            return Packet(Msg.Load, w =>
            {
                w.Write(match.MapSeed);
                w.Write(matchOptions.planet);
                w.Write(match.Round);
                w.Write(match.Score[0]);
                w.Write(match.Score[1]);
                for (int i = 0; i < matchOptions.Count; i++)
                {
                    w.Write(match.Models[i]);
                    w.Write(match.Skills[i]);
                    w.Write(match.Personalities[i]);
                }
            });
        }

        internal static void Read(BinaryReader r, MatchController match, MatchOptions matchOptions)
        {
            match.MapSeed = r.Number(99999999, 1);
            matchOptions.planet = r.Number(PlanetDeck.Count-1);
            match.Round = r.Number(matchOptions.roundCount - 1);
            match.Score[0] = r.Number(10);
            match.Score[1] = r.Number(10);
            if (match.Round == 0)
            {
                match.ResetStats();
            }

            for (int i = 0; i < matchOptions.Count; i++)
            {
                match.Models[i] = r.Number(GameRules.ModelCount-1);
                match.Skills[i] = r.Number(GameRules.RandomSkill - 1);
                match.Personalities[i] = GameRules.NormalizePersonality(r.Number(GameRules.RandomStyle - 1));
            }
        }
    }
}
