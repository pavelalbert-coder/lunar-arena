using Lunar.Settings;
using Lunar.Simulation;
using Lunar.Transport;
namespace Lunar.Network
{
    using System.IO;
    using static Lunar.Transport.LanWire;

    // Field order must match LanWire.Version.
    internal static class RoomCodec
    {
        public static void Write(BinaryWriter w, MatchOptions opt, int seed)
        {
            w.Write(seed);
            w.Write(opt.planet);
            w.Write(opt.roundCount);
            w.Write(opt.size);
            w.Write(opt.density);
            w.Write(opt.mud);
            w.Write(opt.mines);
            w.Write(opt.mirror);
            w.Write(opt.newMap);
            w.Write((int)opt.Physics);
            foreach (var bonus in opt.Bonuses)
            {
                w.Write(bonus.enabled);
                w.Write(bonus.rate);
            }
            w.Write(opt.bots);
            for (int i = opt.local; i < opt.Count; i++)
            {
                w.Write(opt[i].Model);
                w.Write(opt[i].Skill);
                w.Write(opt[i].Style);
                w.Write(opt.NameOf(i));
            }
        }

        public static int Read(BinaryReader r, MatchOptions opt, LanRoom room)
        {
            int seed = r.Number(99999999, 1);
            opt.planet = r.Number(PlanetDeck.Count-1);
            opt.roundCount = r.Number(GameRules.MaxRounds, 1);
            opt.size = r.Number(3);
            opt.density = r.Number(2);
            opt.mud = r.Number(3);
            opt.mines = r.Number(3);
            opt.mirror = r.ReadBoolean();
            opt.newMap = r.ReadBoolean();
            opt.Physics = (PhysicsLevel)r.Number((int)PhysicsLevel.Chaos);
            for (int i=0; i<MatchOptions.BonusCount; i++)
                opt.Bonuses[i] = new BonusSetting(r.ReadBoolean(), r.Number(2));
            opt.local = room.people.Count;
            opt.bots = r.Number(room.coop ? room.cap - opt.local : 0, room.coop ? 1 : 0);
            for (int i = opt.local; i < opt.Count; i++)
            {
                opt[i].Model = r.Number(GameRules.RandomModel);
                opt[i].Skill = r.Number(GameRules.RandomSkill);
                opt[i].Style = GameRules.NormalizePersonality(r.Number(GameRules.RandomStyle));
                opt.Bots.Receive(i-opt.local, r.Label(12));
            }

            return seed;
        }
    }
}
