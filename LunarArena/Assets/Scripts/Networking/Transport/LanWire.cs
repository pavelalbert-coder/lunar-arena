namespace Lunar.Transport
{
    using System;
    using System.IO;
    using System.Net;
    using System.Net.Sockets;
    using System.Text;
    using System.Collections.Generic;
    using System.Net.NetworkInformation;
    using System.Security.Cryptography;

    // Transport has no Unity references. LunarArena.ResetLanDiagnostics clears this
    // single event at SubsystemRegistration. ReleaseValidation tests two starts.
#pragma warning disable UAL0010
    public static partial class LanWire
    {
#pragma warning restore UAL0010
#pragma warning disable UAL0013
        public static event Action<Exception> Diagnostic;
#pragma warning restore UAL0013
        internal static void ResetDiagnostics() => Diagnostic = null;
        internal static void Report(Exception error) => Diagnostic?.Invoke(error);
        // 1.1.0 adds HoldRound. Older peers cannot keep the countdown in sync.
        public const int Version = 0x1841554C, Discovery = 39771;
        public enum Msg : byte
        {
            Challenge,
            Hello,
            Welcome,
            Reject,
            Ping,
            Room,
            Ready,
            Load,
            Loaded,
            Go,
            Drive,
            Frame,
            Pause,
            Return,
            Wait,
            SkipRound,
            ProfileUpdate,
            HoldRound
        }

        public static byte[] Packet(Msg kind, Action<BinaryWriter> payload = null)
        {
            using (var s = new MemoryStream())
                using (var w = new BinaryWriter(s))
                {
                    BeginPacket(w, kind);
                    payload?.Invoke(w);
                    return FinishPacket(w);
                }
        }

        internal static void BeginPacket(BinaryWriter writer, Msg kind)
        {
            writer.BaseStream.SetLength(0);
            writer.Write(0);
            writer.Write(Version);
            writer.Write((byte)kind);
        }

        internal static byte[] FinishPacket(BinaryWriter writer)
        {
            var stream = (MemoryStream)writer.BaseStream;
            if (stream.Length > 262144) throw new InvalidDataException();
            stream.Position = 0;
            writer.Write((int)stream.Length);
            // Only this copy may outlive the next write while queued on slow peers.
            return stream.ToArray();
        }

        public static int Number(this BinaryReader r, int max, int min = 0)
        {
            int value = r.ReadInt32();
            if (value < min || value > max)
                throw new InvalidDataException();
            return value;
        }

        public static string Label(this BinaryReader r, int max)
        {
            string value = r.ReadString().Trim();
            if (value.Length > max || value.Length < 1)
                throw new InvalidDataException();
            foreach (char c in value)
                if (char.IsControl(c))
                    throw new InvalidDataException();
            return value;
        }

        public static byte[] Nonce()
        {
            byte[] bytes = new byte[32];
            using (var g = RandomNumberGenerator.Create())
                g.GetBytes(bytes);
            return bytes;
        }

        public static byte[] Proof(string password, byte[] challenge)
        {
            using (var mac = new HMACSHA256(Encoding.UTF8.GetBytes("Tycho-LAN-10:" + password)))
                return mac.ComputeHash(challenge);
        }

        public static bool Verify(byte[] a, byte[] b)
        {
            if (a.Length != 32 || b.Length != 32)
                return false;
            int diff = 0;
            for (int i = 0; i < 32; i++)
                diff |= a[i] ^ b[i];
            return diff == 0;
        }

        public static List<IPAddress> Addresses(int adapter) => Addresses(adapter, out _);

        public static List<IPAddress> Addresses(int adapter, out string firstInterface)
        {
            firstInterface = null;
            var ips = new List<IPAddress>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;
                    if (adapter == 1 && nic.NetworkInterfaceType != NetworkInterfaceType.Ethernet || adapter == 2 && nic.NetworkInterfaceType != NetworkInterfaceType.Wireless80211)
                        continue;
                    foreach (var a in nic.GetIPProperties().UnicastAddresses)
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address))
                        {
                            firstInterface ??= nic.Name;
                            ips.Add(a.Address);
                        }
                }
            }
            catch (Exception)
            {
            }

            return ips;
        }

        public sealed class Link : IDisposable
        {
            private readonly Socket socket;
            private readonly byte[] input = new byte[262144];
            private readonly Queue<byte[]> queue = new Queue<byte[]>();
            private int count, offset, queued;
            public float last, ping, created;
            public int id = -1;
            public bool loaded, closing, dead;
            public bool VersionMismatch { get; private set; }
            public byte[] challenge;
            internal readonly DriveInput controls = new DriveInput();
            public Link(Socket s, float now)
            {
                socket = s;
                s.NoDelay = true;
                s.Blocking = false;
                created = last = ping = now;
            }

            public void Send(byte[] packet)
            {
                if (dead || closing)
                    return;
                if (queued + packet.Length > 1048576)
                {
                    Dispose();
                    return;
                }

                queue.Enqueue(packet);
                queued += packet.Length;
            }

            private static bool Busy(SocketError e) => e == SocketError.WouldBlock || e == SocketError.IOPending || e == SocketError.NoBufferSpaceAvailable;
            public void Flush()
            {
                try
                {
                    FlushQueue();
                }
                catch (SocketException)
                {
                    Dispose();
                }
                catch (ObjectDisposedException)
                {
                    Dispose();
                }
            }

            private void FlushQueue()
            {
                for (int n = 0; !dead && queue.Count > 0 && n < 64; n++)
                {
                    byte[] b = queue.Peek();
                    int sent = socket.Send(b, offset, b.Length - offset, SocketFlags.None, out SocketError err);
                    if (Busy(err))
                        return;
                    if (err != SocketError.Success || sent <= 0)
                    {
                        Dispose();
                        return;
                    }

                    queued -= sent;
                    offset += sent;
                    if (offset == b.Length)
                    {
                        queue.Dequeue();
                        offset = 0;
                    }
                }

                if (closing && queue.Count == 0)
                    Dispose();
            }

            public void Pump(float now, Action<Link, Msg, BinaryReader> receive, float loadingUntil = 0)
            {
                if (dead)
                    return;
                try
                {
                    if (now - last > 10 && now > loadingUntil)
                    {
                        Dispose();
                        return;
                    }

                    if (now - ping > 1)
                    {
                        Send(Packet(Msg.Ping));
                        ping = now;
                    }

                    Flush();
                    for (int n = 0; n < 12 && !closing && !dead && socket.Poll(0, SelectMode.SelectRead); n++)
                    {
                        int len = socket.Receive(input, count, input.Length - count, SocketFlags.None, out SocketError err);
                        if (Busy(err))
                            break;
                        if (err != SocketError.Success || len <= 0)
                        {
                            Dispose();
                            return;
                        }

                        count += len;
                        int pos = 0, frames = 0;
                        while (count - pos >= 4 && !closing && !dead)
                        {
                            int size = BitConverter.ToInt32(input, pos);
                            if (size < 9 || size > input.Length || ++frames > 512)
                                throw new InvalidDataException();
                            if (size > count - pos)
                                break;
                            using (var r = new BinaryReader(new MemoryStream(input, pos + 4, size - 4, false)))
                            {
                                if (r.ReadInt32() != Version)
                                {
                                    VersionMismatch = true;
                                    throw new InvalidDataException();
                                }
                                Msg kind = (Msg)r.ReadByte();
                                if (kind != Msg.Ping)
                                    receive(this, kind, r);
                            }

                            last = now;
                            pos += size;
                        }

                        if (pos > 0)
                        {
                            Buffer.BlockCopy(input, pos, input, 0, count - pos);
                            count -= pos;
                        }
                    }

                    Flush();
                }
                catch (Exception e)
                {
                    LanWire.Report(e);
                    Dispose();
                }
            }

            public void Dispose()
            {
                if (dead)
                    return;
                dead = true;
                queue.Clear();
                queued = offset = 0;
                socket.Close();
            }
        }

        public sealed class Listing
        {
            public string name, ip;
            public int count, cap, port;
            public bool locked, coop, playing, joinClosed;
            public int PlayerCapacity => LanRoom.HumanLimit(cap, coop);
            public int OpenSeats => joinClosed ? 0 : Math.Max(0, PlayerCapacity - count);
            public float seen;
        }

        public sealed class Radar : IDisposable
        {
            private Socket udp;
            private readonly byte[] buffer = new byte[512];
            public readonly List<Listing> found = new List<Listing>();
            public Radar(bool listen, IPAddress bind)
            {
                udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                try
                {
                    udp.EnableBroadcast = true;
                    udp.Blocking = false;
                    udp.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    udp.Bind(new IPEndPoint(bind, listen ? Discovery : 0));
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            public void Advertise(Listing l, IPAddress target = null)
            {
                byte[] data = Packet(Msg.Room, w =>
                {
                    w.Write(l.name);
                    w.Write(l.count);
                    w.Write(l.cap);
                    w.Write(l.port);
                    w.Write(l.locked);
                    w.Write(l.coop);
                    w.Write(l.playing);
                    // Older browsers read through playing and ignore optional trailing data.
                    if (l.joinClosed) w.Write(true);
                }

                );
                try
                {
                    udp.SendTo(data, new IPEndPoint(target ?? IPAddress.Broadcast, Discovery));
                }
                catch (SocketException)
                {
                }
            }

            public void Scan(float now)
            {
                found.RemoveAll(v => now - v.seen > 3.6f);
                for (int i = 0; i < 32 && udp.Poll(0, SelectMode.SelectRead); i++)
                {
                    EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                    try
                    {
                        int n = udp.ReceiveFrom(buffer, ref ep);
                        using (var r = new BinaryReader(new MemoryStream(buffer, 0, n, false)))
                        {
                            if (r.ReadInt32() != n || r.ReadInt32() != Version || r.ReadByte() != (byte)Msg.Room)
                                continue;
                            var v = new Listing{ip = ((IPEndPoint)ep).Address.ToString(), name = r.Label(16), count = r.Number(8), cap = r.Number(8, 2), port = r.Number(65535, 1), locked = r.ReadBoolean(), coop = r.ReadBoolean(), playing = r.ReadBoolean(), seen = now};
                            if (v.count > v.PlayerCapacity) continue;
                            if (v.playing && r.BaseStream.Position < n) v.joinClosed = r.ReadBoolean();
                            int k = found.FindIndex(a => a.ip == v.ip && a.port == v.port);
                            if (k >= 0)
                                found[k] = v;
                            else if (found.Count < 64)
                                found.Add(v);
                        }
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            public void Dispose()
            {
                udp?.Close();
            }
        }
    }
}
