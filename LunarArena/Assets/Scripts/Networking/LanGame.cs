using Lunar.Matches;
using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Network;
using Lunar.Settings;
using Lunar.Simulation;
using Lunar.Transport;
using System;
using System.IO;
using System.Net;
using UnityEngine;
using static UnityEngine.Mathf;
using static Lunar.Transport.LanWire;

public partial class LunarArena
{
    [NonSerialized]
    private LanSession net;
    [NonSerialized]
    private Radar radar;
    [NonSerialized]
    private MatchOptions localCopy;
    private readonly LanReplication replication = new LanReplication();
    private bool Online => net != null && net.room != null;
    private bool Server => Online && net.Host;
    private int Here => Online ? seats : matchOptions.local;
    private int MyTank(int slotIndex) => Online ? net.room.Index(net.id, slotIndex) : slotIndex;
    private float Now => Time.realtimeSinceStartup;
    private readonly MotionBuffer motion = new MotionBuffer();
    private bool oldRun, remotePause;
    private string hostRoom, hostPort;
    private bool listRoom;
    private string failure = "", hostIP = "";
    private string hostInterface;
    private bool hostHasMultipleAddresses;
    private string failedEndpoint, failedLocal;
    private bool failedAfterConnect;
    private int pageOffset;

    private void StopLan()
    {
        radar?.Dispose();
        radar = null;
        net?.Dispose();
        net = null;
        if (localCopy != null)
        {
            matchOptions = localCopy;
            localCopy = null;
            Application.runInBackground = oldRun;
        }

        password = "";
        remotePause = false;
        replication.Reset();
        mapView?.Invalidate();
    }

    private void Fail(string code)
    {
        bool guest = net != null && !net.Host && code != "listen";
        failedEndpoint = guest ? JoinAddress + ":" + net.port : null;
        failedLocal = guest ? net.LocalAddress?.ToString() : null;
        failedAfterConnect = guest && net.TcpConnected;
        StopLan();
        mode = State.Hangar;
        failure = code;
        // Keep the draft and any save prompt alive until the player leaves the editor.
        if (page == Page.Profiles && profileFromRoom)
        {
            profileFromRoom = false;
            lostWhileEditing = true;
            return;
        }
        Open(Page.Lost);
    }

    private LanRoom.Seat[] LanProfiles()
    {
        var profiles = new LanRoom.Seat[seats];
        for (int i = 0; i < seats; i++)
        {
            var p = ActiveProfile(i);
            profiles[i] = new LanRoom.Seat{name = p.name, model = p.model, color = p.color, pattern = p.pattern, icon = p.icon};
        }
        return profiles;
    }

    private void StartLan(bool hosting)
    {
        if (!hosting) seats = Min(seats, JoinSeatLimit);
        if (!CanStart(seats)) return;
        if (!Lunar.Settings.Preferences.TryPort(hosting ? hostPort : joinPort, out int port))
        {
            Toast(GameText.UsePort1To65535.Get(matchOptions.en));
            return;
        }

        if (hosting && (hostRoom.Trim() == "" || capacity < seats + networkMode))
        {
            Toast(GameText.CheckNameAndRoomCapacity.Get(matchOptions.en));
            return;
        }

        IPAddress ip = IPAddress.Any;
        if (!hosting && (!IPAddress.TryParse(JoinAddress, out ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork))
        {
            Toast(GameText.InvalidIpv4Address.Get(matchOptions.en));
            return;
        }

        IPAddress bindAddress = IPAddress.Any;
        if (hosting)
        {
            var ips = Addresses(preferences.adapter, out hostInterface);
            if (preferences.adapter != 0)
            {
                if (ips.Count == 0)
                {
                    Toast(GameText.AdapterUnavailable.Get(matchOptions.en));
                    return;
                }
                bindAddress = ips[0];
            }
            hostIP = ips.Count > 0 ? ips[0].ToString() : IPAddress.Loopback.ToString();
            hostHasMultipleAddresses = preferences.adapter == 0 && ips.Count > 1;
        }

        radar?.Dispose();
        radar = null;
        localCopy = matchOptions;
        oldRun = Application.runInBackground;
        Application.runInBackground = true;
        matchOptions = localCopy.Copy();
        var profiles = LanProfiles();
        matchOptions.local = 0;
        matchOptions.bots = networkMode == 1 ? Max(1, capacity - seats) : 0;
        matchOptions.names = new string[GameRules.MaxTanks];
        matchOptions.teamCount = 0;
        for (int i = 0; i < GameRules.MaxTanks; i++)
        {
            matchOptions[i].Model = GameRules.RandomModel;
            matchOptions[i].Skill = MatchOptions.DefaultOpponentSkill;
            matchOptions[i].Style = GameRules.RandomStyle;
        }

        net = new LanSession{profiles = profiles, password = password, Changed = RosterChanged, WriteRules = WriteSettings, ReadRules = ReadSettings, GameMessage = ReceiveGame, Started = Go, Returned = ToRoom};
        password = "";
        Roll();
        try
        {
            if (hosting)
            {
                net.Listen(bindAddress, port, new LanRoom{name = hostRoom.Trim(), cap = capacity, coop = networkMode == 1, late = late}, listRoom, Now);
                preferences.room = hostRoom.Trim();
                preferences.port = hostPort;
                preferences.visible = listRoom;
                Lobby();
            }
            else
            {
                net.Connect(ip, port, Now);
                Open(Page.Waiting);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning(e.Message);
            Fail(hosting ? "listen" : LanSession.ConnectionError(e));
        }
    }

    private void RosterChanged()
    {
        var room = net.room;
        int n = room.people.Count;
        if (net.Host && n != matchOptions.local)
        {
            int keep = Min(matchOptions.bots, room.cap - n);
            foreach (var a in new[]{matchOptions.model, matchOptions.level, matchOptions.style})
                Array.Copy(a, matchOptions.local, a, n, keep);
            matchOptions.bots = room.coop ? Max(1, keep) : 0;
        }

        matchOptions.local = n;
        matchOptions.teamCount = room.Split;
        for (int i = 0; i < n; i++)
        {
            var a = room.people[i];
            matchOptions[i].Name = a.name;
            matchOptions[i].Model = a.model;
            matchOptions[i].Color = a.color;
            matchOptions[i].Pattern = a.pattern;
            matchOptions.icons[i] = a.icon;
        }

        for (int i = n; i < GameRules.MaxTanks; i++)
            matchOptions[i].Pattern = 0;
        mapView?.Invalidate();
        if (page == Page.Waiting || page == Page.Bots && matchOptions.bots == 0)
            Lobby();
    }

    private void WriteSettings(BinaryWriter w) => RoomCodec.Write(w, matchOptions, match.MapSeed);
    private void ReadSettings(BinaryReader r) => match.MapSeed = RoomCodec.Read(r, matchOptions, net.room);

    private int lobbyMap, lobbyPlanet;

    private void ToRoom()
    {
        if (Server && lobbyMap > 0)
        {
            match.MapSeed = lobbyMap;
            matchOptions.planet = lobbyPlanet;
        }
        match.Round = 0;
        replication.Reset();
        motion.Reset();
        mode = State.Hangar;
        remotePause = false;
        mapView?.Invalidate();
        Open(Page.Room);
    }

    private void Go()
    {
        roundHeld = false;
        replication.Reset();
        remotePause = false;
        mode = State.Fight;
        Open(Page.Battle);
    }

    private void LaunchRound(bool first)
    {
        if (!Server || !net.room.CanStart)
            return;
        if (first)
        {
            lobbyMap = match.MapSeed;
            lobbyPlanet = matchOptions.planet;
            Begin();
        }
        else
            NextRound();
        replication.Reset();
        Open(Page.Waiting);
        mode = State.Hangar;
        net.Load(RoundCodec.PacketFor(match, matchOptions), Now);
    }

    private void ReceiveGame(Msg type, BinaryReader r)
    {
        if (type == Msg.Load)
        {
            if (!net.room.CanStart)
                throw new InvalidDataException();
            RoundCodec.Read(r, match, matchOptions);
            ResetRound();
            Open(Page.Waiting);
            mode = State.Hangar;
            return;
        }

        if (type == Msg.HoldRound)
        {
            int round = r.ReadInt32();
            if (mode == State.End && !Finished && round == match.Round) roundHeld = true;
            return;
        }

        if (type == Msg.Pause)
        {
            motion.Reset();
            remotePause = r.ReadBoolean();
            if (!remotePause) replication.Resume();
            mode = remotePause ? State.Paused : State.Fight;
            Open(remotePause ? Page.Pause : Page.Battle);
            return;
        }

        match.Elapsed = r.ReadSingle();
        LanFrame.Read(r, duel, Burst);
        motion.Push(duel, match.Elapsed);
        if (duel.winner >= 0 && mode != State.End)
        {
            Pose();
            colony.Refresh();
            RoundOver();
        }
    }

    private void Capture(string kind, float x, float z, int id)
    {
        replication.Capture(kind, x, z, id);
        Burst(kind, x, z, id);
    }

    private void BroadcastFrame()
    {
        if (!Server) return;
        var packet = replication.Frame(Now, match.Elapsed, duel);
        if (packet != null) net.SendNow(packet);
    }

    private int ReadKeys(int j)
    {
        if (diagnostics.measuring)
            return LanRoom.Input(1, 1, false);
        if (!Application.isFocused)
            return 5;
        controls.Read(matchOptions.keys, data.Keyboard(j), out int move, out int turn, out bool fire);
        return LanRoom.Input(move, turn, fire);
    }

    private void NetDrive(int i, float dt)
    {
        var a = net.room.people[i];
        if (a.owner == 0)
            LanRoom.Drive(duel, i, ReadKeys(a.slot), 0, dt);
        else
            LanRoom.Drive(duel, i, net.DriveKeys(a.owner, a.slot), a.slot, dt);
    }

    private void NetPause(bool value)
    {
        if (!Server)
            return;
        mode = value ? State.Paused : State.Fight;
        Open(value ? Page.Pause : Page.Battle);
        net.Pause(value);
    }

    private bool LanUpdate()
    {
        // Automated screenshots must not open a LAN listener or capture nearby room names.
        if (page == Page.Browse && !RunMode.Automated)
        {
            try
            {
                if (radar == null)
                    radar = new Radar(true, IPAddress.Any);
                radar.Scan(Now);
            }
            catch (Exception)
            {
                Fail("discovery");
            }
        }
        else if (radar != null)
        {
            radar.Dispose();
            radar = null;
        }

        if (net == null)
            return false;
        net.Tick(Now);
        if (net.closed)
        {
            Fail(net.error);
            return true;
        }

        if (!Online || net.loading || !net.playing)
            return false;
        if (HasPrompt && (Server || mode == State.End)) return true;
        if (mode == State.End)
        {
            Animate(Time.deltaTime);
            bool request = Server && net.skipRound == match.Round;
            net.skipRound = -1;
            if (!Server && page == Page.Results)
            {
                if (Down(KeyCode.Escape)) Back();
                else MenuInput();
                return true;
            }
            if (!Finished && Server && Down(KeyCode.Escape))
            {
                HoldNetworkRound();
            }
            else if (EnterPressed || (Finished ? Down(KeyCode.Escape) : Server && !roundHeld && (request || RoundLeft <= 0)))
                NetworkContinue();
            return true;
        }

        if (!HasPrompt && (Down(KeyCode.Escape) || Down(KeyCode.P)))
        {
            if (Server)
                NetPause(mode == State.Fight);
            else if (!remotePause)
            {
                mode = mode == State.Fight ? State.Paused : State.Fight;
                Open(mode == State.Fight ? Page.Battle : Page.Pause);
            }

            return true;
        }

        if (Server)
            return mode != State.Fight;
        int keys = !HasPrompt && mode == State.Fight ? ReadKeys(0) | ((seats == 2 ? ReadKeys(1) : 5) << 5) : LanRoom.Idle;
        var packet = replication.Drive(Now, keys);
        if (packet != null) net.SendNow(packet);

        if (!remotePause)
        {
            motion.Step(Min(Time.unscaledDeltaTime, .06f));
            ResizeEye();
            Present(Min(Time.deltaTime, .06f));
        }

        return true;
    }

    private void HoldNetworkRound()
    {
        if (!Server || roundHeld || mode != State.End || Finished) return;
        roundHeld = true;
        net.Send(Packet(Msg.HoldRound, w => w.Write(match.Round)));
    }

    private void NetworkContinue()
    {
        if (page == Page.Round && Finished)
            Open(Page.Results);
        else if (Server)
        {
            if (Finished)
                net.Return();
            else
                LaunchRound(false);
        }
        else if (!Finished && !roundHeld && page == Page.Round)
            net.Send(Packet(Msg.SkipRound, w => w.Write(match.Round)));
    }
}
