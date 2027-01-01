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

    private static void CheckBufferedInput()
    {
        var controls = new DriveInput();
        int idle = LanRoom.Idle;
        int fire = LanRoom.Input(0, 0, true);
        int both = fire | (fire << 5);
        var game = new Duel(0, 1, new Field(), new[]{Spec.Default(0), Spec.Default(1)}, 90);
        controls.Receive(both, 0);
        controls.Receive(both, .01f);
        controls.Receive(idle, .02f);
        for (int slot = 0; slot < 2; slot++)
        {
            for (int step = 0; step < 3; step++)
                LanRoom.Drive(game, slot, controls.Next(slot), slot, .01f);
            Check(game.tanks[slot].fired == 1, "one buffered tap on slot " + slot);
        }

        game = new Duel(0, 1, new Field(), new[]{Spec.Default(0), Spec.Default(1)}, 90);
        int moving = LanRoom.Input(1, -1, true) | (fire << 5);
        controls.Receive(moving, 1);
        LanRoom.Drive(game, 0, controls.Next(0), 0, .01f);
        Check(game.tanks[0].loading && game.tanks[0].v > 0, "remote charge and drive");
        controls.Expire(1.6f);
        int stale = controls.Next(0);
        LanRoom.Drive(game, 0, stale, 0, .01f);
        Check((stale & 1023) == idle && !game.tanks[0].loading && game.tanks[0].charge == 0 &&
            game.tanks[0].fired == 0, "stale input stops motion without releasing a shot");
        controls.Receive(moving, 2);
        LanRoom.Drive(game, 0, controls.Next(0), 0, .01f);
        Check(!game.tanks[0].loading && game.tanks[0].fired == 0, "held fire after recovery does not rearm");
        controls.Receive(idle, 2.01f);
        controls.Receive(both, 2.02f);
        LanRoom.Drive(game, 0, controls.Next(0), 0, .01f);
        Check(game.tanks[0].loading, "fresh press after recovery");
        controls.Reset();
        Check(controls.Next(0) == idle && controls.Next(1) == idle, "new round clears all inputs");

        var local = new Duel(0, 1, new Field(), new[]{Spec.Default(0), Spec.Default(1)}, 90);
        var remote = new Duel(0, 1, new Field(), new[]{Spec.Default(0), Spec.Default(1)}, 90);
        for (int step = 0; step < 80; step++)
        {
            float time = step * .01f;
            controls.Expire(time);
            if (step % 10 == 0) controls.Receive(step < 70 ? both : idle, time);
            for (int slot = 0; slot < 2; slot++)
            {
                local.Drive(slot, 0, 0, step < 70, .01f);
                LanRoom.Drive(remote, slot, controls.Next(slot), slot, .01f);
            }
        }
        Check(remote.shots.Count == 2 && remote.shots.Select(s => s.total).SequenceEqual(local.shots.Select(s => s.total)),
            "held fire with periodic refresh matches local range on both seats");
    }

    private static void CheckResumeInput()
    {
        var client = new LanReplication();
        var server = new DriveInput();
        var game = new Duel(0, 1, new Field(), new[]{Spec.Default(0), Spec.Default(1)}, 90);
        float time = 0;
        void Drive(bool fireOne, bool fireTwo, bool paused = false)
        {
            time += .12f;
            int keys = paused ? LanRoom.Idle :
                LanRoom.Input(1, 0, fireOne) | (LanRoom.Input(-1, 0, fireTwo) << 5);
            byte[] packet = client.Drive(time, keys);
            server.Receive(BitConverter.ToInt32(packet, packet.Length - sizeof(int)), time);
            if (paused) return;
            for (int i = 0; i < 2; i++) LanRoom.Drive(game, i, server.Next(i), i, .01f);
        }

        Drive(true, true);
        Check(game.tanks.All(t => t.loading), "both guest fire buttons held before pause");
        Drive(true, true, paused: true);
        server.Cancel();
        client.Resume();
        Drive(true, true);
        Drive(true, true);
        Check(game.tanks.All(t => !t.loading && t.fired == 0) && game.tanks[0].v > 0 && game.tanks[1].v < 0,
            "resume blocks both held fire buttons but keeps motion");
        Drive(false, true);
        Drive(true, true);
        Check(game.tanks[0].loading && !game.tanks[1].loading, "guest fire buttons rearm independently");
        Drive(false, false);
        Drive(false, true);
        Drive(false, false);
        Check(game.tanks.All(t => t.fired == 1), "only deliberate presses fire after a host pause");
    }

    private static void CheckLoadingDeadline(int delay, bool disconnect = false)
    {
        using (var h = new LanSession { names = new[]{"Host"}, password = "" })
        using (var g = new LanSession { names = new[]{"Guest"}, password = "" })
        {
            h.Listen(IPAddress.Loopback, 0, new LanRoom { name = "Timing", cap = 2 }, false, 0);
            g.Connect(IPAddress.Loopback, h.port, 0);
            bool ready = false;
            for (int i = 0; i < 1000 && !g.loading; i++)
            {
                if (!ready && g.room != null) { g.Ready(true); ready = true; }
                if (!h.loading && h.room.CanStart) h.Load(Packet(Msg.Load), 0);
                h.Tick(0);
                g.Tick(0);
                Thread.Sleep(1);
            }
            Check(g.loading && h.loading, "awaiting load acknowledgement");
            if (disconnect)
            {
                g.Dispose();
                for (int i = 0; i < 500 && h.playing; i++)
                {
                    h.Tick(delay);
                    Thread.Sleep(1);
                }
                Check(!h.playing && !h.loading && !h.closed && h.room.people.Count == 1,
                    "guest disconnect during load returns host to lobby before deadline");
                return;
            }
            // Both game threads stall with Loaded in transit. No real-time delay is needed.
            for (int i = 0; i < 500 && h.playing && g.loading; i++)
            {
                h.Tick(delay);
                g.Tick(delay);
                Thread.Sleep(1);
            }
            Check(delay <= 15 ? h.playing && !h.loading && g.playing && !g.loading && !g.closed :
                !h.playing && h.room.people.Count == 1, "load barrier after " + delay + " seconds");
        }
    }

    private static void CheckRoomIdentity()
    {
        foreach (bool coop in new[]{false,true})
            for (int cap = 2; cap <= 8; cap++)
            {
                var room = new LanRoom{cap = cap, coop = coop};
                var listing = new Listing{cap = cap, coop = coop};
                int limit = cap - (coop ? 1 : 0);
                for (int i = 0; i < limit; i++)
                {
                    if (!room.Add(i, new[]{"Pilot"})) throw new Exception("Free seat refused");
                    listing.count = room.people.Count;
                    if (listing.OpenSeats != limit - i - 1) throw new Exception("Wrong seat count");
                }
                Check(listing.PlayerCapacity == limit && !room.Add(limit, new[]{"Extra"}), "listing matches admission " + coop + "/" + cap);
            }

        var lobby = new LanRoom{cap = 5};
        var pair = new[]{new LanRoom.Seat{name="pilot"}, new LanRoom.Seat{name="PILOT"}};
        Check(lobby.Add(0, new[]{"Pilot"}) && lobby.Add(1, pair), "two case variants joined");
        string first = lobby.people[lobby.Index(1,0)].name;
        string second = lobby.people[lobby.Index(1,1)].name;
        Check(first == "pilot 2" && second == "PILOT 3" && lobby.UpdateProfiles(1, pair, out bool changed) && !changed &&
            lobby.people[lobby.Index(1,0)].name == first && lobby.people[lobby.Index(1,1)].name == second &&
            pair[0].name == "pilot" && pair[1].name == "PILOT", "stable room aliases leave local profiles intact");
        Check(lobby.Add(2, new[]{"ABCDEFGHIJKL","abcdefghijkl"}) &&
            lobby.people[lobby.Index(2,1)].name.Length <= 12, "room alias fits the wire label");
        lobby.people.RemoveAll(p => p.owner == 0);
        Check(lobby.UpdateProfiles(1, pair, out bool restored) && restored &&
            lobby.people[lobby.Index(1,0)].name == "pilot" && lobby.people[lobby.Index(1,1)].name == "PILOT 2",
            "a freed room alias restores the original nickname");
    }

    private static void CheckGuestEditing()
    {
        int revision = host.room.revision;
        host.UpdateProfiles(host.profiles);
        guest.UpdateProfiles(guest.profiles);
        bool confirmed = false;
        guest.Changed = () => confirmed = true;
        guest.Ready(true); // The room echo follows both profile messages.
        Until(() => confirmed, "unchanged profile updates processed");
        guest.Changed = null;
        Check(host.room.revision == revision && guest.room.revision == revision &&
            host.room.CanStart && guest.room.CanStart, "identical profiles preserve room readiness");

        int opens = 0;
        guest.EditWhenUnready(() => opens++);
        Check(opens == 0, "ready guest waits for host before editing");
        Until(() => opens == 1 && !host.room.CanStart && !guest.room.CanStart, "unready confirmation opens editor");
        host.Load(Packet(Msg.Load), now);
        Check(!host.playing, "confirmed editor blocks a racing launch");
        guest.Ready(true);
        guest.EditWhenUnready(() => opens++);
        Check(opens == 1, "pending readiness also defers editor");
        Until(() => opens == 2 && !host.room.CanStart, "editor waits through the in-flight readiness echo");
        guest.EditWhenUnready(() => opens++);
        Check(opens == 3, "already unready guest edits immediately");
        guest.Ready(true);
        Until(() => guest.room.CanStart && host.room.CanStart, "both ready before color change");
        guest.profiles[0].color = 5;
        guest.UpdateProfiles(guest.profiles);
        Until(() => guest.room.revision == revision + 1 && guest.room.people[guest.room.Index(guest.id,0)].color == 5,
            "color change reaches the roster");
        Check(!host.room.CanStart && !guest.room.CanStart, "color change resets readiness");
        guest.Ready(true);
        Until(() => guest.room.CanStart && host.room.CanStart, "ready after color change");
    }

    private static void Main()
    {
        CheckRoomIdentity();
        CheckBufferedInput();
        CheckResumeInput();
        foreach (int delay in new[]{9, 11, 15, 16}) CheckLoadingDeadline(delay);
        CheckLoadingDeadline(1, disconnect: true);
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
                Check(a.found[0].OpenSeats == 6, "original UDP listing without extension");
                b.Advertise(new Listing{name = "Arena", count = 1, cap = 3, port = 7777, coop = true, playing = true, joinClosed = true}, IPAddress.Loopback);
                for (int i = 0; i < 100 && !a.found[0].joinClosed; i++)
                {
                    Thread.Sleep(2);
                    a.Scan(0);
                }
                Check(a.found.Count == 1 && a.found[0].joinClosed && a.found[0].PlayerCapacity == 2 &&
                    a.found[0].OpenSeats == 0, "running closed co-op room does not accept joins");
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
        CheckGuestEditing();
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
        bool lateEditor = false;
        guest.EditWhenUnready(() => lateEditor = true);
        host.Load(Packet(Msg.Load, w => w.Write(81)), now);
        Until(() => running && !host.loading, "load barrier");
        Check(!lateEditor, "start before withdrawal cancels editor");
        host.Send(Packet(Msg.HoldRound, w => w.Write(2)));
        Until(() => heldRound == 2, "host holds the round countdown");
        guest.Send(Packet(Msg.SkipRound, w => w.Write(2)));
        Until(() => host.skipRound == 2, "guest requests next round on host");
        int keys = LanRoom.Input(1, -1, true) | (LanRoom.Input(-1, 1, false) << 5);
        guest.Send(Packet(Msg.Drive, w => w.Write(keys)));
        Until(() => host.DriveKeys(guest.id, 0) == keys, "remote input");
        LanRoom.Drive(game, 2, keys, 0, .01f);
        LanRoom.Drive(game, 1, keys, 1, .01f);
        Check(game.tanks[2].loading && game.tanks[2].v > 0 && game.tanks[1].v < 0, "independent keyboards");
        guest.SendNow(Packet(Msg.Drive, w => w.Write(LanRoom.Idle)));
        now += .6f;
        Step();
        LanRoom.Drive(game, 2, host.DriveKeys(guest.id, 0), 0, .01f);
        Check(!game.tanks[2].loading && game.tanks[2].fired == 0, "late release after host stall cancels charge");

        host.Pause(true);
        guest.Send(Packet(Msg.Drive, w => w.Write(keys)));
        guest.Send(Packet(Msg.Drive, w => w.Write(LanRoom.Idle)));
        guest.Send(Packet(Msg.SkipRound, w => w.Write(3)));
        Until(() => host.skipRound == 3, "tap received while paused");
        host.Pause(false);
        for (int step = 0; step < 3; step++)
            LanRoom.Drive(game, 2, host.DriveKeys(guest.id, 0), 0, .01f);
        Check(!game.tanks[2].loading && game.tanks[2].fired == 0, "no buffered shot after host resumes");

        var withdrawn = Client("orbit", "Withdrawn");
        Until(() => withdrawn.queued && host.Waiting == 1, "late guest queued");
        Check(host.Advertisement().OpenSeats == 0 && host.Advertisement().count == 4, "queued seats are reserved");
        withdrawn.Dispose();
        Until(() => host.Waiting == 0, "queued guest disconnect frees the slot");
        Check(host.Advertisement().OpenSeats == 1, "discovery frees the queued seat");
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
        Check(!lateEditor, "cancelled edit does not reopen on return");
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
