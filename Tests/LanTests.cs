using Lunar.Simulation;
using Lunar.Transport;
using System;
using System.IO;
using System.Threading;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using static Lunar.Transport.LanWire;
using System.Collections.Generic;

class LanTests
{
    private static void Check(bool test, string name)
    {
        if (!test)
            throw new Exception(name);
        Console.WriteLine("OK " + name);
    }

    private static float now;
    private static LanSession host, guest;
    private static List<LanSession> connections = new List<LanSession>();
    private static LanSession Client(string pw, params string[] nick)
    {
        var c = new LanSession{names = nick, password = pw};
        c.profiles[0].model = 2;
        c.profiles[0].color = 6;
        c.profiles[0].icon = 7;
        c.profiles[0].pattern = 2;
        connections.Add(c);
        c.Connect(IPAddress.Loopback, host.port, now);
        return c;
    }

    private static void Step(int count = 1)
    {
        for (int j = 0; j < count; j++)
        {
            now += .008f;
            foreach (var c in connections)
                c.Tick(now);
            Thread.Sleep(1);
        }
    }

    private static void Until(Func<bool> cond, string name)
    {
        for (int j = 0; j < 320 && !cond(); j++)
            Step();
        Check(cond(), name);
    }

    private static void CheckInitialState()
    {
        var sample = new IOException("diagnostic test");
        int calls = 0;
        Action<Exception> record = error => { if (ReferenceEquals(error, sample)) calls++; };
        Diagnostic += record;
        Report(sample);
        Diagnostic -= record;
        Report(sample);
        Check(calls == 1, "LAN diagnostic subscription and removal");
        Diagnostic += record;
        ResetDiagnostics();
        Report(sample);
        Check(calls == 1, "LAN reset removes previous session listeners");

        var addresses = Addresses(0, out var first);
        Check((addresses.Count == 0) == (first == null), "adapter label follows availability");
        Check(Addresses(0).All(ip => !IPAddress.IsLoopback(ip) &&
            ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork), "only LAN IPv4 addresses");
    }

    private static void CheckDiagnostics()
    {
        Check(LanSession.ConnectionError(new SocketException((int)SocketError.ConnectionRefused)) == "refused", "refused port");
        Check(LanSession.ConnectionError(new SocketException((int)SocketError.NetworkUnreachable)) == "unreachable", "missing route");
        Check(LanSession.ConnectionError(new SocketException((int)SocketError.AccessDenied)) == "denied", "access denied");
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            foreach (string expected in new[] { "timeout", "handshake", "version" })
            using (var session = new LanSession())
            {
                session.Connect(IPAddress.Loopback, port, 0);
                using (var peer = listener.AcceptTcpClient())
                {
                    if (expected == "version")
                    {
                        byte[] packet = Packet(Msg.Ping, w => { });
                        packet[4] ^= 1;
                        peer.GetStream().Write(packet, 0, packet.Length);
                    }
                    for (int i = 0; expected != "timeout" && !session.closed && i < 500; i++)
                    {
                        session.Tick(1);
                        if (session.TcpConnected && expected == "handshake") break;
                        Thread.Sleep(1);
                    }
                    session.Tick(10);
                    Check(session.closed && session.error == expected && session.TcpConnected == (expected != "timeout"),
                        "connection stage " + expected);
                }
            }
        }
        finally { listener.Stop(); }
    }

    private static void Main()
    {
        CheckDiagnostics();
        CheckInitialState();
        var map = new Field();
        map.Add(7, 4, Field.Kind.Concrete);
        map.Add(10, 4, Field.Kind.Steel);
        var specs = new[]{Spec.Default(0), Spec.Default(1), Spec.Default(2)};
        int[] models = {0, 1, 2};
        for (int i = 1; i <= 8; i++)
            foreach (int side in new[]{0, 1})
            {
                var p = Duel.Preview(new int[i], side == 0 ? i : 0, Field.Generate(80 + i), specs, 30);
                p.StartEvents(80 + i);
                if (p.tanks.Length != i || p.Alive(side) != i || p.Alive(1 - side) != 0)
                    throw new Exception("extra seats");
            }

        Check(true, "preview with a vacant team, 1-8 tanks on either side");
        try
        {
            new Duel(new int[1], 1, map, specs, 90);
            throw new Exception("single tank started");
        }
        catch (ArgumentException)
        {
        }

        var game = new Duel(models, 1, map, specs, 90);
        var other = new Field();
        other.Add(7, 4, Field.Kind.Concrete);
        other.Add(10, 4, Field.Kind.Steel);
        var remote = new Duel(models, 1, other, specs, 90);
        var cues = new List<LanFrame.Cue>();
        game.effect = (code, x, z, id) => cues.Add(new LanFrame.Cue{code = code, x = x, z = z, id = id});
        using (var a = new Radar(true, IPAddress.Loopback))
            using (var b = new Radar(false, IPAddress.Loopback))
            {
                b.Advertise(new Listing{name = "Moon Ω", count = 2, cap = 8, port = 7777, locked = true}, IPAddress.Loopback);
                for (int i = 0; i < 100 && a.found.Count == 0; i++)
                {
                    Thread.Sleep(2);
                    a.Scan(0);
                }

                Check(a.found.Count == 1 && a.found[0].name == "Moon Ω" && a.found[0].locked, "UDP discovery");
                a.Scan(4);
                Check(a.found.Count == 0, "expired listing");
            }

        host = new LanSession{password = "orbit", names = new[]{"Pilot", "Scout"}};
        connections.Add(host);
        host.Listen(IPAddress.Loopback, 0, new LanRoom{cap = 4, name = "Tycho", late = true}, false, now);
        var bad = Client("wrong", "Guest");
        Until(() => bad.closed && bad.error == "password", "reject invalid password");
        Check(bad.TcpConnected && IPAddress.IsLoopback(bad.LocalAddress), "password rejection after TCP connect");
        guest = Client("orbit", "Pilot");
        Until(() => guest.room != null, "connect one remote to two locals");
        Check(guest.room.people.Count == 3 && guest.room.Index(guest.id, 0) >= 0 && guest.room.people.Select(x => x.name).Distinct().Count() == 3, "unique seats");
        var full = Client("orbit", "A", "B");
        Until(() => full.closed && full.error == "full", "capacity");
        host.room.people.ForEach(s => s.side = s.owner == 0 ? 0 : 1);
        host.Sync();
        Until(() => guest.room.Split == 2 && guest.room.Index(guest.id, 0) == 2, "host team assignment");
        host.Ready(true, 1);
        Until(() => host.room.people[2].pattern == 2 && guest.room.people[2].color == 6 && guest.room.people[2].icon == 7 && host.room.people[2].model == 2, "remote tank and skin");
        guest.Ready(true);
        Until(() => guest.room.CanStart && host.room.CanStart, "ready check");
        host.Sync();
        Until(() => !guest.room.CanStart, "ready reset");
        guest.Ready(true);
        host.Ready(true, 1);
        Until(() => guest.room.CanStart, "ready again");
        int frames = 0, events = 0, heldRound = 0;
        bool running = false;
        guest.GameMessage = (m, r) =>
        {
            if (m == Msg.HoldRound) heldRound = r.ReadInt32();
            if (m == Msg.Load)
                Check(r.ReadInt32() == 81, "host match seed");
            if (m == Msg.Frame)
            {
                LanFrame.Read(r, remote, (k, x, z, id) => events++);
                frames++;
            }
        }

        ;
        guest.Started = () => running = true;
        host.Load(Packet(Msg.Load, w => w.Write(81)), now);
        Until(() => running && !host.loading, "load barrier");
        host.Send(Packet(Msg.HoldRound, w => w.Write(2)));
        Until(() => heldRound == 2, "host holds the round countdown");
        guest.Send(Packet(Msg.SkipRound, w => w.Write(2)));
        Until(() => host.skipRound == 2, "guest requests next round on host");
        int keys = LanRoom.Input(1, -1, true) | (LanRoom.Input(-1, 1, false) << 5);
        guest.Send(Packet(Msg.Drive, w => w.Write(keys)));
        Until(() => host.Keys(guest.id) == keys, "remote input");
        LanRoom.Drive(game, 2, keys, 0, .01f);
        LanRoom.Drive(game, 1, keys, 1, .01f);
        Check(game.tanks[2].loading && game.tanks[2].v > 0 && game.tanks[1].v < 0, "independent keyboards");
        var withdrawn = Client("orbit", "Withdrawn");
        Until(() => withdrawn.queued && host.Waiting == 1, "late guest queued");
        withdrawn.Dispose();
        Until(() => host.Waiting == 0, "queued guest disconnect frees the slot");
        Check(host.playing && host.room.people.Count == 3, "queued disconnect preserves active round");
        var late = Client("orbit", "Karel");
        Until(() => late.queued, "late join waits");
        game.StartEvents(27);
        game.mines.Clear();
        game.bomb = new Duel.Bomb{x = -3, z = -4, tiles = 3};
        game.gate = new Duel.Pair{x = -8, z = 2, u = 8, v = 1};
        game.mines.Add(new Duel.Mine{x = 1, z = 4});
        game.supply = new Duel.Drop{x = 4, z = 2, kind = Duel.Bonus.Loader};
        for (int n = 0; n < 400; n++)
        {
            game.Drive(0, 0, 0, n % 90 < 32, .016f);
            game.Tick(.016f);
            if ((n < 374 && game.bomb == null) || (n == 250 && (game.bomb.eta != 0 || game.bomb.remaining >= 2)))
                throw new Exception("bomb timing " + n);
            var frame = Packet(Msg.Frame, w => LanFrame.Write(w, game, cues));
            host.Send(frame);
            cues.Clear();
            for (int i = 0; i < 60 && frames <= n; i++)
                Step();
            if (frames != n + 1 || !frame.SequenceEqual(Packet(Msg.Frame, w =>
            {
                var list = new List<LanFrame.Cue>();
                using (var reader = new BinaryReader(new MemoryStream(frame, 9, frame.Length - 9)))
                    LanFrame.Read(reader, remote, (k, x, z, id) => list.Add(new LanFrame.Cue{code = k, x = x, z = z, id = id}));
                LanFrame.Write(w, remote, list);
            }

            )))
                throw new Exception("frame " + n);
        }

        Check(remote.bomb == null && remote.holes.Exists(p => p.x == -3 && p.z == -4), "bomb removed and crater replicated");
        Check(events > 0 && remote.holes.Count > 0 && remote.supply != null && remote.gate != null && remote.mines.Count == 1, "400 gameplay snapshots, craters, mines, portal, drops and FX");
        host.Return();
        Until(() => late.room != null && guest.room.people.Count == 4, "admit on return");
        host.Kick(late.id);
        Until(() => late.closed && guest.room.people.Count == 3, "kick");
        host.Load(Packet(Msg.Load, w => w.Write(81)), now);
        Check(!host.playing && !host.room.CanStart, "unconfirmed rematch blocked");
        host.Ready(true,1);
        guest.Ready(true);
        Until(() => host.room.CanStart && guest.room.CanStart, "rematch confirmed");
        host.Load(Packet(Msg.Load, w => w.Write(81)), now);
        Check(host.skipRound == -1, "clear skip at load");
        Step(16);
        guest.Dispose();
        Until(() => !host.playing && host.room.people.Count == 2, "guest disconnect resets room");
        host.room.coop = true;
        host.room.people.ForEach(a => a.side = 0);
        var c2 = Client("orbit", "Karel");
        Until(() => c2.room != null && c2.room.Split == 3, "coop all humans in A");
        host.Dispose();
        Until(() => c2.closed, "host lost");
        host = new LanSession{names = new[]{"Host"}, password = ""};
        connections.Add(host);
        host.Listen(IPAddress.Loopback, 0, new LanRoom{cap = 8, name = "Ready"}, false, now);
        Check(host.room.MissingTeam == "B" && !host.room.CanStart, "lone PvP host waits for B");
        host.room.people[0].side = 1;
        host.Sync();
        Check(host.room.MissingTeam == "A" && !host.room.CanStart, "lone PvP host waits for A");
        host.room.people[0].side = 0;
        host.room.coop = true;
        host.Sync();
        Check(host.room.CanStart, "PvE host and NPCs need no confirmation");
        host.room.coop = false;
        host.Sync();
        var pair = Client("", "Petr", "Jana");
        var third = Client("", "Klara");
        Until(() => pair.room != null && third.room != null && pair.room.people.Count == 4 && third.room.people.Count == 4, "three computers, two remote seats on one");
        pair.Ready(true);
        Until(() => host.room.people.FindAll(host.room.Pending).Count == 1, "one remaining computer");
        Check(!host.room.CanStart && host.room.people.Where(a => a.owner == pair.id).All(a => a.ready), "both seats ready together");
        third.Ready(true);
        Until(() => pair.room.CanStart && third.room.CanStart && host.room.CanStart, "one confirmation per machine");
        Check(host.room.people.Count(a => a.color == 6) == 2, "duplicate colors allowed");
        int prior = host.room.revision;
        host.Sync();
        host.room.Ready(pair.id, true, prior);
        Until(() => third.room.revision > prior && pair.room.revision > prior, "new map or rules synchronized");
        Check(host.room.people.FindAll(host.room.Pending).Count == 2, "global change clears guests, rejects stale confirmation");
        int savedSide = host.room.people[host.room.Index(pair.id, 1)].side;
        pair.UpdateProfiles(new[]{new LanRoom.Seat{name="Host"}, new LanRoom.Seat{name="Eva",model=4,icon=3,pattern=1,color=2}});
        Until(() => third.room.people.Exists(a => a.name=="Eva"), "remote profile reaches other client");
        var edited = host.room.people[host.room.Index(pair.id,1)];
        Check(edited.side == savedSide && edited.icon == 3 && edited.pattern == 1 && edited.color == 2 && edited.model == 4, "profile preserves team");
        Check(host.room.people.Count(a=>a.name=="Host")==1 && host.room.people.Count==4, "duplicate nick handled");
        host.UpdateProfiles(new[]{new LanRoom.Seat{name="Captain",model=2}});
        Until(() => pair.room.people.Exists(a=>a.name=="Captain"), "host profile synchronized");
        Check(!host.room.UpdateProfiles(pair.id,new[]{new LanRoom.Seat{name="Invalid"}}), "cannot remove seats");
        host.Dispose();
        pair.Dispose();
        third.Dispose();
        host.Dispose();
        pair.Dispose();
        Step(2);
        Check(host.closed && pair.closed && third.closed && host.Waiting == 0, "idempotent session shutdown");
        var seats = new LanRoom{cap = 8};
        for (int i = 0; i < 4; i++)
            seats.Add(i, new[]{"H1", "H2"});
        Check(seats.people.Count == 8 && seats.Split == 4, "eight seats");
    }
}
