namespace Lunar.Transport
{
    using System;
    using System.IO;
    using System.Net;
    using System.Net.Sockets;
    using System.Collections.Generic;
    using static Lunar.Transport.LanWire;

    // All callbacks run on the game thread. No Unity objects are touched by socket callbacks.
    public sealed class LanSession : IDisposable
    {
        public LanRoom room;
        public bool Host => listener != null;
        public bool playing, loading, queued, closed;
        public int id = -1, port;
        public int skipRound = -1;
        public string error = "";
        public bool TcpConnected { get; private set; }
        public IPAddress LocalAddress { get; private set; }

        public static string ConnectionError(Exception exception)
        {
            if (!(exception is SocketException socket)) return "connection";
            switch (socket.SocketErrorCode)
            {
                case SocketError.ConnectionRefused: return "refused";
                case SocketError.TimedOut: return "timeout";
                case SocketError.AccessDenied: return "denied";
                case SocketError.HostUnreachable:
                case SocketError.NetworkUnreachable:
                case SocketError.NetworkDown: return "unreachable";
                default: return "connection";
            }
        }
        public Action Changed, Started, Returned;
        public Action<Msg, BinaryReader> GameMessage;
        public Action<BinaryWriter> WriteRules;
        public Action<BinaryReader> ReadRules;
        public LanRoom.Seat[] profiles;
        public string[] names { set => profiles = Array.ConvertAll(value, n => new LanRoom.Seat{name = n}); }
        public string password;
        private Socket listener, connecting;
        private IAsyncResult pending;
        private float since, beacon, deadline;
        private int serial;
        private Radar radar;
        private readonly List<Link> peers = new List<Link>();
        private readonly Dictionary<Link, LanRoom.Seat[]> waiting = new Dictionary<Link, LanRoom.Seat[]>();
        private Link server;
        public int Waiting => waiting.Count;

        public void Listen(IPAddress bind, int portNumber, LanRoom config, bool visible, float now)
        {
            room = config;
            port = portNumber;
            id = 0;
            if (!room.Add(0, profiles))
                throw new ArgumentException("Room cannot accept host profiles.", nameof(config));
            listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            listener.Bind(new IPEndPoint(bind, port));
            listener.Listen(12);
            listener.Blocking = false;
            port = ((IPEndPoint)listener.LocalEndPoint).Port;
            if (visible)
                radar = new Radar(false, bind);
            since = now;
            Changed?.Invoke();
        }

        public void Connect(IPAddress ip, int portNumber, float now)
        {
            since = now;
            port = portNumber;
            connecting = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            pending = connecting.BeginConnect(ip, port, null, null);
        }

        public void SendNow(byte[] packet)
        {
            Send(packet);
            // Pump runs before simulation. Don't wait for the following game tick.
            if (Host)
            {
                foreach (var p in peers)
                    if (p.id >= 0 && !waiting.ContainsKey(p))
                        p.Flush();
            }
            else
                server?.Flush();
        }

        public void Send(byte[] packet)
        {
            if (Host)
            {
                foreach (var p in peers)
                    if (p.id >= 0 && !waiting.ContainsKey(p))
                        p.Send(packet);
            }
            else
                server?.Send(packet);
        }

        private static void Reject(Link p, string why)
        {
            p.Send(Packet(Msg.Reject, w => w.Write(why)));
            p.closing = true;
        }

        public void Sync(bool reset = true)
        {
            if (!Host || playing)
                return;
            if (reset)
                room.Change();
            Changed?.Invoke();
            Send(Packet(Msg.Room, w =>
            {
                room.Write(w);
                WriteRules?.Invoke(w);
            }

            ));
        }

        public void Ready(bool value, int slot = 0)
        {
            if (room == null || playing) return;
            if (Host)
            {
                room.Ready(0, value, room.revision, slot);
                Sync(false);
                return;
            }
            Send(Packet(Msg.Ready, w =>
            {
                w.Write(value);
                w.Write(room.revision);
                w.Write(slot);
            }));
        }

        public void UpdateProfiles(LanRoom.Seat[] updated)
        {
            if (room == null || playing || updated.Length != profiles.Length) return;
            profiles = updated;
            if (Host)
            {
                if (room.UpdateProfiles(0, updated)) Sync();
                return;
            }
            Send(Packet(Msg.ProfileUpdate, w =>
            {
                w.Write(updated.Length);
                foreach (var seat in updated) seat.WriteProfile(w);
            }));
        }

        public void Kick(int owner)
        {
            if (owner <= 0)
                return;
            var peer = peers.Find(a => a.id == owner);
            if (peer == null)
                return;
            Reject(peer, "kick");
            Drop(peer);
        }

        private void Drop(Link p)
        {
            if (p.id < 0)
                return;
            int owner = p.id;
            p.id = -1;
            if (waiting.Remove(p))
                return;
            room.people.RemoveAll(a => a.owner == owner);
            if (playing)
                Return();
            else
                Sync();
        }

        private void Admit(Link p, LanRoom.Seat[] nick)
        {
            if (!room.Add(p.id, nick))
            {
                Reject(p, "full");
                p.id = -1;
                return;
            }

            p.Send(Packet(Msg.Welcome, w => w.Write(p.id)));
            Sync();
        }

        private void FromGuest(Link p, Msg kind, BinaryReader r)
        {
            if (p.id < 0)
            {
                if (kind != Msg.Hello || p.challenge == null)
                    throw new InvalidDataException();
                if (!Verify(Proof(password, p.challenge), r.ReadBytes(32)))
                {
                    Reject(p, "password");
                    return;
                }

                p.challenge = null;
                var nick = new LanRoom.Seat[r.Number(2, 1)];
                for (int i = 0; i < nick.Length; i++)
                    nick[i] = LanRoom.Seat.ReadProfile(r);
                if (playing && !room.late)
                {
                    Reject(p, "busy");
                    return;
                }

                p.id = ++serial;
                p.inputBits = LanRoom.Idle;
                if (playing)
                {
                    int occupied = room.people.Count;
                    foreach (var a in waiting.Values)
                        occupied += a.Length;
                    if (occupied + nick.Length > room.cap - (room.coop ? 1 : 0))
                    {
                        p.id = -1;
                        Reject(p, "full");
                        return;
                    }

                    waiting.Add(p, nick);
                    p.Send(Packet(Msg.Wait));
                    return;
                }

                Admit(p, nick);
                return;
            }

            if (waiting.ContainsKey(p))
                return;
            if (kind == Msg.SkipRound)
            {
                if (playing && !loading)
                    skipRound = r.Number(int.MaxValue, 1);
                return;
            }

            if (kind == Msg.Drive)
            {
                if (playing && !loading)
                    p.inputBits = r.Number(1023);
                return;
            }

            if (kind == Msg.Loaded)
            {
                if (loading)
                    p.loaded = true;
                return;
            }

            if (playing)
                return;
            if (kind == Msg.ProfileUpdate)
            {
                var updated = new LanRoom.Seat[r.Number(2, 1)];
                for (int i = 0; i < updated.Length; i++) updated[i] = LanRoom.Seat.ReadProfile(r);
                if (room.UpdateProfiles(p.id, updated)) Sync();
                return;
            }
            if (kind == Msg.Ready)
            {
                room.Ready(p.id, r.ReadBoolean(), r.ReadInt32(), r.Number(1));
                Sync(false);
            }
        }

        private void FromHost(Link p, Msg kind, BinaryReader r)
        {
            if (kind == Msg.Reject)
            {
                error = r.Label(40);
                p.Dispose();
                return;
            }

            if (kind == Msg.Challenge && id < 0)
            {
                byte[] nonce = r.ReadBytes(32);
                if (nonce.Length != 32)
                    throw new InvalidDataException();
                p.Send(Packet(Msg.Hello, w =>
                {
                    w.Write(Proof(password, nonce));
                    w.Write(profiles.Length);
                    foreach (var profile in profiles)
                        profile.WriteProfile(w);
                }

                ));
                password = "";
                return;
            }

            if (kind == Msg.Wait)
            {
                queued = true;
                return;
            }

            if (kind == Msg.Welcome)
            {
                id = r.Number(1000000, 1);
                queued = false;
                return;
            }

            if (id < 0)
                throw new InvalidDataException();
            if (kind == Msg.Room && !playing)
            {
                room = LanRoom.Read(r);
                if (room.Slots(id) != profiles.Length)
                    throw new InvalidDataException();
                ReadRules?.Invoke(r);
                Changed?.Invoke();
                return;
            }

            if (room == null)
                throw new InvalidDataException();
            if (kind == Msg.Return)
            {
                playing = loading = false;
                Returned?.Invoke();
                return;
            }

            if (kind == Msg.Load)
            {
                playing = loading = true;
                GameMessage?.Invoke(kind, r);
                p.Send(Packet(Msg.Loaded));
                return;
            }

            if (kind == Msg.Go && loading)
            {
                loading = false;
                Started?.Invoke();
                return;
            }

            if (playing && (kind == Msg.Frame || kind == Msg.Pause || kind == Msg.HoldRound))
                GameMessage?.Invoke(kind, r);
        }

        public void Load(byte[] packet, float now)
        {
            if (!Host || !room.CanStart)
                return;
            skipRound = -1;
            playing = loading = true;
            deadline = now + 15;
            foreach (var p in peers)
            {
                p.loaded = false;
                p.inputBits = LanRoom.Idle;
            }

            Send(packet);
        }

        public int Keys(int owner)
        {
            foreach (var p in peers)
                if (p.id == owner)
                    return p.inputBits;
            return LanRoom.Idle;
        }

        public void Return()
        {
            if (!Host)
                return;
            playing = loading = false;
            Send(Packet(Msg.Return));
            Returned?.Invoke();
            foreach (var p in peers)
                if (waiting.TryGetValue(p, out var nick))
                {
                    waiting.Remove(p);
                    if (!p.dead)
                        Admit(p, nick);
                }

            Sync();
        }

        public void Tick(float now)
        {
            if (closed)
                return;
            try
            {
                if (Host)
                {
                    if (radar != null && now >= beacon)
                    {
                        beacon = now + .8f;
                        radar.Advertise(new Listing{name = room.name, cap = room.cap, count = room.people.Count, locked = password.Length > 0, coop = room.coop, playing = playing, port = port});
                    }

                    for (int n = 0; n < 4 && peers.Count < 16 && listener.Poll(0, SelectMode.SelectRead); n++)
                    {
                        var p = new Link(listener.Accept(), now)
                        {challenge = Nonce(), ping = now};
                        peers.Add(p);
                        p.Send(Packet(Msg.Challenge, w => w.Write(p.challenge)));
                    }

                    for (int n = peers.Count - 1; n >= 0; n--)
                    {
                        var p = peers[n];
                        p.Pump(now, FromGuest);
                        if (closed) return;
                        if (p.id < 0 && now - p.created > 8)
                            p.Dispose();
                        if (loading && now > deadline && !p.loaded && !waiting.ContainsKey(p))
                            p.Dispose();
                        if (p.dead)
                        {
                            peers.RemoveAt(n);
                            Drop(p);
                        }
                    }

                    if (loading && peers.TrueForAll(p => p.id < 0 || p.loaded || waiting.ContainsKey(p)))
                    {
                        loading = false;
                        Send(Packet(Msg.Go));
                        Started?.Invoke();
                    }
                }
                else
                {
                    if (!queued && room == null && now - since > 9)
                    {
                        error = TcpConnected ? "handshake" : "timeout";
                        Dispose();
                        return;
                    }

                    if (connecting != null && pending.IsCompleted)
                    {
                        connecting.EndConnect(pending);
                        TcpConnected = true;
                        LocalAddress = ((IPEndPoint)connecting.LocalEndPoint).Address;
                        server = new Link(connecting, now);
                        connecting = null;
                    }

                    if (server != null)
                    {
                        server.Pump(now, FromHost);
                        if (closed) return;
                        if (server.dead)
                        {
                            if (error == "")
                                error = server.VersionMismatch ? "version" : "lost";
                            Dispose();
                        }
                    }
                }
            }
            catch (Exception e)
            {
                LanWire.Report(e);
                error = ConnectionError(e);
                Dispose();
            }
        }

        public void Dispose()
        {
            if (closed)
                return;
            closed = true;
            listener?.Close();
            radar?.Dispose();
            server?.Dispose();
            connecting?.Close();
            foreach (var p in peers)
                p.Dispose();
            waiting.Clear();
            server = null;
            connecting = null;
            pending = null;
            password = "";
        }
    }
}
