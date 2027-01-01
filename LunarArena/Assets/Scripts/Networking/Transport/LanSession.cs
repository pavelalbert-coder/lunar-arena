namespace Lunar.Transport
{
    using System;
    using System.IO;
    using System.Net;
    using System.Net.Sockets;
    using System.Collections.Generic;
    using static Lunar.Transport.LanWire;

    // Keep only the latest motion, but replay fire edges independently for each local seat.
    internal sealed class DriveInput
    {
        private const float StaleSeconds = .5f; // Five missed 100 ms refreshes.
        private const int Fire = 16;
        private readonly int[] edges = new int[2];
        private int latest = LanRoom.Idle, blocked, cancel;
        private float expires = float.PositiveInfinity;

        internal void Reset()
        {
            latest = LanRoom.Idle;
            edges[0] = edges[1] = blocked = cancel = 0;
            expires = float.PositiveInfinity;
        }

        internal void Receive(int bits, float now)
        {
            expires = now + StaleSeconds;
            bits = LanRoom.WaitForRelease(bits, ref blocked);
            for (int slot = 0; slot < 2; slot++)
            {
                if (((latest ^ bits) & (Fire << (5 * slot))) == 0) continue;
                // Edges always alternate. Discard a complete pair on a long backlog.
                if (++edges[slot] > 8) edges[slot] -= 2;
            }
            latest = bits;
        }

        internal void Expire(float now)
        {
            if (now >= expires) Cancel();
        }

        internal void Cancel()
        {
            // A recovered connection must not start a fresh charge from a held button.
            blocked |= latest & LanRoom.FireButtons;
            cancel = LanRoom.FireButtons;
            edges[0] = edges[1] = 0;
            latest = LanRoom.Idle;
            expires = float.PositiveInfinity;
        }

        internal int Next(int slot)
        {
            int fire = Fire << (5 * slot);
            int bits = latest;
            if (edges[slot] > 0 && (--edges[slot] & 1) != 0) bits ^= fire;
            if ((cancel & fire) == 0) return bits;
            cancel &= ~fire;
            return bits | LanRoom.CancelCharge;
        }
    }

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
        private const float LoadSeconds = 15;
        private float since, beacon, deadline, tickTime;
        private int serial;
        private int pendingReadyRevision = -1;
        private Action pendingProfileEdit;
        private Radar radar;
        private readonly List<Link> peers = new List<Link>();
        private readonly Dictionary<Link, LanRoom.Seat[]> waiting = new Dictionary<Link, LanRoom.Seat[]>();
        private Link server;
        public int Waiting => waiting.Count;

        private int ReservedSeats
        {
            get
            {
                int occupied = room.people.Count;
                foreach (var group in waiting.Values) occupied += group.Length;
                return occupied;
            }
        }

        internal Listing Advertisement() => new Listing
        {
            name = room.name, cap = room.cap, count = ReservedSeats, locked = !string.IsNullOrEmpty(password),
            coop = room.coop, playing = playing, joinClosed = playing && !room.late, port = port
        };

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
            if (value && slot == 0)
            {
                if (pendingProfileEdit != null || pendingReadyRevision == room.revision) return;
                pendingReadyRevision = room.revision;
            }
            Send(Packet(Msg.Ready, w =>
            {
                w.Write(value);
                w.Write(room.revision);
                w.Write(slot);
            }));
        }

        private bool LocalReady => room.people[room.Index(id, 0)].ready;

        // A ready request can be in flight while the displayed roster is still unready.
        // Wait for the host to withdraw readiness before letting a guest change a profile.
        internal void EditWhenUnready(Action open)
        {
            if (room == null || playing || closed) return;
            if (Host || (!LocalReady && pendingReadyRevision < 0))
            {
                open();
                return;
            }
            pendingProfileEdit = open;
            Ready(false);
        }

        private void ConfirmReadiness()
        {
            bool ready = LocalReady;
            if (ready || pendingReadyRevision != room.revision) pendingReadyRevision = -1;
            if (ready || pendingReadyRevision >= 0 || pendingProfileEdit == null) return;
            var open = pendingProfileEdit;
            pendingProfileEdit = null;
            open();
        }

        private void ApplyProfiles(int owner, LanRoom.Seat[] updated)
        {
            if (room.UpdateProfiles(owner, updated, out bool changed) && changed) Sync();
        }

        public void UpdateProfiles(LanRoom.Seat[] updated)
        {
            if (room == null || playing || updated.Length != profiles.Length) return;
            profiles = updated;
            if (Host)
            {
                ApplyProfiles(0, updated);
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
                if (playing)
                {
                    if (ReservedSeats + nick.Length > room.PlayerCapacity)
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
                    p.controls.Receive(r.Number(1023), tickTime);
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
                ApplyProfiles(p.id, updated);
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
                if (room.Slots(id) != profiles.Length || room.Index(id, 0) < 0)
                    throw new InvalidDataException();
                ReadRules?.Invoke(r);
                Changed?.Invoke();
                ConfirmReadiness();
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
                pendingProfileEdit = null;
                pendingReadyRevision = -1;
                playing = loading = true;
                deadline = tickTime + LoadSeconds;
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
            deadline = now + LoadSeconds;
            foreach (var p in peers)
            {
                p.loaded = false;
                p.controls.Reset();
            }

            Send(packet);
        }

        public int DriveKeys(int owner, int slot)
        {
            foreach (var p in peers)
                if (p.id == owner)
                    return p.controls.Next(slot);
            return LanRoom.Idle;
        }

        public void Pause(bool paused)
        {
            if (!Host) return;
            // Discard input received while simulation was suspended, including buffered taps.
            if (!paused)
                foreach (var p in peers) p.controls.Cancel();
            Send(Packet(Msg.Pause, w => w.Write(paused)));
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
            tickTime = now;
            try
            {
                if (Host)
                {
                    if (radar != null && now >= beacon)
                    {
                        beacon = now + .8f;
                        radar.Advertise(Advertisement());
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
                        bool loadingPeer = loading && p.id >= 0 && !waiting.ContainsKey(p);
                        if (loadingPeer && now > deadline && !p.loaded) p.Dispose();
                        // A release waiting in the socket must not revive an expired charge.
                        p.controls.Expire(now);
                        p.Pump(now, FromGuest, loadingPeer ? deadline : 0);
                        if (closed) return;
                        if (p.id < 0 && now - p.created > 8)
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
                        server.Pump(now, FromHost, loading ? deadline : 0);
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
            pendingProfileEdit = null;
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
