using Lunar.Matches;
using Lunar.Interface;
using Lunar.Network;
using Lunar.Settings;
using Lunar.Simulation;
using Lunar.Sound;
using Lunar.Transport;
#if UNITY_EDITOR
using System;
using System.IO;
using System.Net;
using System.Collections;
using UnityEngine;
using static Lunar.Transport.LanWire;

// Play-mode regression using an ephemeral loopback listener. No discovery, saved settings or external peer.
namespace Lunar.Diagnostics
{
    internal sealed partial class ArenaDiagnostics
    {
        internal IEnumerator CheckLan()
        {
            int oldSeats = matchHost.Seats, oldSeed = battleView.Match.MapSeed;
            var oldName = networkHost.Address;
            using (var peer = new LanSession{names = new[]{"Test LAN"}, password = "test"})
            {
                try
                {
                    matchHost.OldRun = Application.runInBackground;
                    Application.runInBackground = true;
                    matchHost.LocalCopy = matchHost.MatchOptions;
                    matchHost.MatchOptions = new MatchOptions{names = new string[8], local = 0, bots = 0};
                    matchHost.Seats = 2;
                    matchHost.Roll();
                    networkHost.Net = new LanSession{password = "test", names = new[]{"Local 1", "Local 2"}, Changed = networkHost.RosterChanged, WriteRules = networkHost.WriteSettings, Started = matchHost.Go, Returned = matchHost.ToRoom};
                    networkHost.Net.Listen(IPAddress.Loopback, 0, new LanRoom{cap = 4, name = "Test LAN"}, false, battleView.Now);
                    matchHost.Lobby();
                    int frames = 0, n = 0, layout = 0;
                    Duel copy = null;
                    var remoteOptions = new MatchOptions();
                    peer.ReadRules = r => layout = RoomCodec.Read(r, remoteOptions, peer.room);
                    peer.GameMessage = (msg, r) =>
                    {
                        if (msg == Msg.Load)
                        {
                            if (r.ReadInt32() != layout || r.ReadInt32() != remoteOptions.planet)
                                throw new InvalidDataException();
                            copy = matchHost.BuildDuel();
                        }
                        else if (msg == Msg.Frame)
                        {
                            r.ReadSingle();
                            LanFrame.Read(r, copy, null);
                            frames++;
                            peer.Send(Packet(Msg.Drive, w => w.Write(LanRoom.Input(frames < 12 ? 1 : 0, 0, frames < 25))));
                        }
                    }

                    ;
                    peer.Connect(IPAddress.Loopback, networkHost.Net.port, battleView.Now);
                    float end = battleView.Now + 16;
                    bool started = false, passed = false;
                    while (battleView.Now < end && !peer.closed && networkHost.Net != null)
                    {
                        peer.Tick(battleView.Now);
                        if (peer.room != null && n == 0)
                        {
                            foreach (var a in networkHost.Net.room.people)
                                a.side = a.owner == 0 ? 0 : 1;
                            networkHost.Net.Sync();
                            networkHost.Net.Ready(true, 1);
                            n = 1;
                        }
                        else if (n == 1 && peer.room.Split == 2 && peer.room.Index(peer.id, 0) == 2)
                        {
                            peer.Ready(true);
                            n = 2;
                        }
                        else if (n == 2 && networkHost.Net.room.CanStart && !started)
                        {
                            started = true;
                            matchHost.LaunchRound(true);
                        }

                        if (frames >= 45 && copy != null && copy.tanks[2].fired > 0 && copy.tanks[2].x < copy.field.w - 4.01f)
                        {
                            passed = true;
                            break;
                        }

                        yield return null;
                    }

                    if (!passed)
                    {
                        Debug.LogError("LAN test failed at phase " + n + " after " + frames + " frames. " + peer.error);
                        yield break;
                    }

                    int snapshotCount = frames;
                    peer.Dispose();
                    networkHost.Net.Dispose();
                    using (var other = new LanSession{names = new[]{"Host"}, password = "test"})
                    {
                        var hostOptions = new MatchOptions { newMap = true };
                        other.WriteRules = w => RoomCodec.Write(w, hostOptions, layout);
                        other.Listen(IPAddress.Loopback, 0, new LanRoom{cap = 4, name = "Test RX"}, false, battleView.Now);
                        other.Started = () =>
                        {
                            copy = matchHost.BuildDuel();
                            copy.tanks[1].hp = 37;
                            copy.tanks[2].hp = 41;
                            copy.holes.Add(new Duel.Pit{x = 0, z = 2, radius = 1.6f});
                            other.Send(Packet(Msg.Frame, w =>
                            {
                                w.Write(1f);
                                LanFrame.Write(w, copy, new System.Collections.Generic.List<LanFrame.Cue>());
                            }

                            ));
                        }

                        ;
                        networkHost.Net = new LanSession{names = new[]{"Guest 1", "Guest 2"}, password = "test", Changed = networkHost.RosterChanged, ReadRules = networkHost.ReadSettings, GameMessage = networkHost.ReceiveGame, Started = matchHost.Go, Returned = matchHost.ToRoom};
                        matchHost.Seats = 2;
                        networkHost.Address = "127.0.0.1";
                        matchHost.Mode = State.Hangar;
                        menuHost.Open(Page.Waiting);
                        networkHost.Net.Connect(IPAddress.Loopback, other.port, battleView.Now);
                        end = battleView.Now + 12;
                        n = 0;
                        while (battleView.Now < end && networkHost.Net != null && !other.closed)
                        {
                            other.Tick(battleView.Now);
                            if (networkHost.Net.room != null && n == 0)
                            {
                                networkHost.Net.Ready(true);

                                n = 1;
                            }

                            if (n == 1 && other.room.CanStart)
                            {
                                n = 2;
                                other.Load(Packet(Msg.Load, w =>
                                {
                                    w.Write(layout);
                                    w.Write(hostOptions.planet);
                                    w.Write(0);
                                    w.Write(0);
                                    w.Write(0);
                                    for (int i = 0; i < 3; i++)
                                    {
                                        w.Write(i);
                                        w.Write(2);
                                        w.Write(1);
                                    }
                                }

                                ), battleView.Now);
                            }

                            if (n == 2 && matchHost.Mode == State.Fight && battleView.Duel.tanks[1].hp == 37 && battleView.Duel.tanks[2].hp == 41 && battleView.Duel.holes.Count == 1)
                            {
                                n = 3;
                                break;
                            }

                            yield return null;
                        }

                        if (n != 3)
                        {
                            Debug.LogError("LAN client check failed at " + n);
                            yield break;
                        }
                    }

                    Debug.Log("LAN OK - Unity host + client, 2+1, network controls and fire, " + snapshotCount + " snapshots.");
                }
                finally
                {
                    networkHost.StopLan();
                    matchHost.Mode = State.Hangar;
                    menuHost.Open(Page.Home);
                    matchHost.Seats = oldSeats;
                    battleView.Match.MapSeed = oldSeed;
                    networkHost.Address = oldName;
                    audioHost.Guard.Silent = GameAudio.Automated;
                    audioHost.Sound.SilenceTests(false);
                }
            }
        }
    }
}
#endif
