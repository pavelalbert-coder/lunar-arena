using Lunar.Interface;
using Lunar.Simulation;
using Lunar.Transport;
using System;
using System.IO;

internal static class ArchitectureTests
{
    private static void Check(bool success, string contract)
    {
        if (!success) throw new Exception(contract);
        Console.WriteLine("OK " + contract);
    }

    private static void Main()
    {
        var order = Standings.Rank(new[] { -5, 14, 14, 40, -5, 999 }, 5);
        Check(order.Length == 5 && order[0].Player == 3 && order[0].Place == 1, "active players only");
        Check(order[1].Player == 1 && order[2].Player == 2 && order[1].Place == 2 &&
              order[2].Place == 2 && order[3].Place == 4 && order[4].Place == 4, "stable ties and negatives");
        Check(MenuNavigation.Parent(Page.Room) == Page.Local && MenuNavigation.Parent(Page.Join) == Page.Browse &&
              MenuNavigation.Parent(Page.Browse) == Page.LAN && MenuNavigation.Parent(Page.Home) == Page.Exit,
              "local and network return paths");
        Check(MenuNavigation.Parent(Page.Detail) == Page.History && MenuNavigation.Parent(Page.Defaults) == Page.Graphics &&
              MenuNavigation.Parent(Page.Compare) == Page.Hangar, "history, settings and garage routes");

        var specs = new[] {Spec.Default(0), Spec.Default(1), Spec.Default(2)};
        var duel = new Duel(1,1,new Field(),specs,77);
        var tank = duel.tanks[0];
        tank.kills = 2;
        tank.damage = 145;
        tank.fired = 5;
        tank.hits = 3;
        var totals = new PlayerTotals();
        totals.Add(tank);
        var live = totals;
        live.Add(tank);
        Check(totals.Kills == 2 && live.Kills == 4 && live.Damage == 290 &&
              live.Shots == 10 && live.Hits == 6 && live.Deaths == 0, "live report is a copy");

        var lan = new LanReplication();
        Check(lan.Drive(0, 5) != null && lan.Drive(.05f, 5) == null &&
              lan.Drive(.06f, 4) != null && lan.Drive(.17f, 4) != null, "changes and heartbeat");
        var queued = lan.Frame(0, 0, duel);
        var expected = LanWire.Packet(LanWire.Msg.Frame, w =>
        {
            w.Write(0f);
            LanFrame.Write(w, duel, new System.Collections.Generic.List<LanFrame.Cue>());
        });
        Check(queued != null && lan.Frame(.005f, 0, duel) == null, "host cadence");
        lan.Capture("blast", 1, 2, 0);
        duel.winner = 0;
        var guest = new Duel(1,1,new Field(),specs,77);
        int cues = 0;
        for (int i = 0; i < 2; i++)
        {
            byte[] packet = lan.Frame(.006f, 3.25f, duel);
            Check(System.Linq.Enumerable.SequenceEqual(queued, expected), "queued frame retains exact bytes");
            using (var stream = new MemoryStream(packet))
            using (var reader = new BinaryReader(stream))
            {
                Check(reader.ReadInt32() == packet.Length && reader.ReadInt32() == LanWire.Version &&
                      reader.ReadByte() == (byte)LanWire.Msg.Frame && reader.ReadSingle() == 3.25f,
                      "final frame bypasses cadence");
                LanFrame.Read(reader, guest, (code,x,z,id) => { if (code == "blast" && x == 1 && z == 2 && id == 0) cues++; });
                Check(stream.Position == stream.Length && guest.winner == 0 && cues == 1, "effect delivered once");
            }
        }
        lan.Reset();
        duel.winner = -1;
        Check(lan.Drive(0, 4) != null && lan.Frame(0, 0, duel) != null, "fresh round has no stale deadlines");
    }
}
