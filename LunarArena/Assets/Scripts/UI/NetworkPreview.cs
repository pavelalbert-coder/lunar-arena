using Lunar.Matches;
using Lunar.Interface;
using Lunar.Settings;
using Lunar.Transport;
using static Lunar.Interface.ArenaUi;
using UnityEngine;
using static UnityEngine.Mathf;

public partial class LunarArena
{
    private string address = "", password = "";
    // Keep the last destination together for retries, separate from the saved hosting port.
    private string joinPort;
    private LanWire.Listing selectedRoom;
    private System.Collections.Generic.List<LanWire.Listing> sampleRooms;
    private string copiedLocalIp;
    private GUIStyle ipStyle;
    private readonly GUIContent ipMeasure = new GUIContent();

    // Measure in the same logical coordinates as ArenaUi.Text. Labels and ports are not part of the link.
    private void LocalIpLink(Rect area, string ip, int size, Color ink, TextAnchor anchor = TextAnchor.MiddleRight,
        string prefix = null, string suffix = null)
    {
        if (string.IsNullOrEmpty(ip))
        {
            FitText(area.x, area.y, area.width, area.height, LocalText("Bez adresy", "No address"), size, gold, true, anchor);
            return;
        }

        ipStyle ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset(), fontStyle = FontStyle.Bold, wordWrap = false };
        ipStyle.fontSize = size;
        ipMeasure.text = ip;
        Vector2 extent = ipStyle.CalcSize(ipMeasure);
        float x = area.x;
        if (anchor == TextAnchor.MiddleRight) x = area.xMax - extent.x;
        else if (anchor == TextAnchor.MiddleCenter)
        {
            ipMeasure.text = prefix;
            float labelWidth = prefix == null ? 0 : ipStyle.CalcSize(ipMeasure).x;
            x = area.center.x + (labelWidth - extent.x) * .5f;
        }
        var link = new Rect(x, area.center.y - extent.y * .5f, extent.x, extent.y);
        if (widgets.CustomButton(link, out bool hover))
        {
            // UI fixtures and silent editor checks only exercise the in-memory copy.
            if (!RunMode.Automated && sampleRooms == null && guard && !guard.Silent && !diagnostics.measuring && !diagnostics.audioTest)
                GUIUtility.systemCopyBuffer = ip;
            copiedLocalIp = ip;
            Toast(LocalText("IP adresa zkopírována", "IP address copied") + "   " + copiedLocalIp);
        }
        if (Event.current.type != EventType.Repaint) return;
        Text(area.x, area.y, area.width, area.height, prefix + ip + suffix, size, hover ? paper : ink, true, anchor);
        RectFill(link.x, link.yMax, link.width, hover ? 2 : 1, hover ? paper : ink);
    }

    private string JoinAddress => address.Trim();
    private int JoinSeatLimit => page == Page.Join && selectedRoom?.OpenSeats == 1 &&
        JoinAddress == selectedRoom.ip &&
        Preferences.TryPort(joinPort, out int targetPort) && targetPort == selectedRoom.port ? 1 : 2;

    private void SelectRoom(LanWire.Listing item)
    {
        if (item.OpenSeats == 0) return;
        selectedRoom = item;
        address = item.ip;
        joinPort = item.port.ToString();
        password = "";
        Open(Page.Join);
    }

    private int LocalSeats(float x, float y, float width, int available = 2)
    {
        string label = GameText.LocalPlayers.Get(matchOptions.en);
        if (available >= 2 && CanStart(2)) return 1 + widgets.Row(x,y,width,label,seats-1,"1","2");
        Left(x,y,width*.45f,label,18);
        float start = x+width*.45f;
        float half = (width * .55f - 8) / 2;
        Frame(start, y, half, 44, cyan);
        Text(start, y, half, 44, "1", 19, cyan);
        DisabledButton(start + half + 8, y, half, 44, "2");
        return 1;
    }

    private int seats = 1, capacity = 4, networkMode;
    private bool late;

    private void ExitRoom()
    {
        StopLan();
        mode = State.Hangar;
        Open(Page.LAN);
    }

    private string FailureText()
    {
        switch (failure)
        {
            case "kick":
                return GameText.RemovedByHost.Get(matchOptions.en);
            case "password":
                return GameText.IncorrectPassword.Get(matchOptions.en);
            case "full":
                return GameText.NotEnoughFreeSeats.Get(matchOptions.en);
            case "busy":
                return GameText.TheMatchHasAlreadyStarted.Get(matchOptions.en);
            case "listen":
                return GameText.CannotHostCheckThePortAndAdapter.Get(matchOptions.en);
            case "discovery":
                return GameText.DiscoveryUnavailableTryDirectIp.Get(matchOptions.en);
            case "refused":
                return LocalText("Cílový počítač odmítl spojení.", "The destination refused the connection.");
            case "timeout":
                return LocalText("Hostitel včas neodpověděl.", "The host did not respond in time.");
            case "unreachable":
                return LocalText("Síť nebo hostitel nejsou dostupní.", "The network or host is unreachable.");
            case "denied":
                return LocalText("Systém nepovolil síťové spojení.", "The system denied network access.");
            case "handshake":
                return LocalText("Hostitel včas nepotvrdil vstup do hry.", "The host did not complete the game handshake in time.");
            case "version":
                return LocalText("Nekompatibilní síťový protokol.", "Incompatible network protocol.");
            case "lost":
                return LocalText("Spojení s hostitelem bylo přerušeno.", "The connection to the host was lost.");
            default:
                return GameText.ConnectionFailedOrLost.Get(matchOptions.en);
        }
    }

    private void Lan()
    {
        if (page == Page.Waiting)
        {
            Panel(330, 278, 940, 343);
            NetworkImage(2, new Rect(1284, 338, 222, 222));
            Text(345, 325, 910, 72, net.loading ? GameText.LoadingArena.Get(matchOptions.en) : net.queued ? GameText.WaitingForTheNextMatch.Get(matchOptions.en) : GameText.Connecting.Get(matchOptions.en), 32, cyan);
            if (Server) LocalIpLink(new Rect(350, 407, 900, 58), hostIP, 21, cyan, TextAnchor.MiddleCenter);
            else FitText(350, 407, 900, 58, address, 21, dim);
            if (widgets.Button(600, 514, 400, 55, "Esc   /   " + GameText.Disconnect.Get(matchOptions.en)))
                ExitRoom();
            return;
        }

        Title(GameText.NetworkPlay.Get(matchOptions.en) + "   /   LAN");
        if (page == Page.LAN)
        {
            int i = ChooseMode(true);
            if (i >= 0)
            {
                password = "";
                pageOffset = 0;
                Open(new[]{Page.Host, Page.Browse, Page.IP}[i]);
            }
            return;
        }

        Panel(56,130,1010,666);
        string title = page switch
        {
            Page.Host => LocalText("Vytvořit místnost","Create room"),
            Page.Browse => GameText.NetworkRooms.Get(matchOptions.en),
            Page.Join => GameText.Join.Get(matchOptions.en),
            Page.IP => GameText.DirectConnection.Get(matchOptions.en),
            _ => LocalText("Potíže s připojením","Connection issues")
        };
        FitLeft(76,148,970,title,22);
        RectFill(76,205,970,1,slate);
        NetworkGuide();
        switch (page)
        {
            case Page.Host: HostForm(); break;
            case Page.Join:
            case Page.IP: JoinForm(); break;
            case Page.Browse: BrowseRooms(); break;
            default: ConnectionIssue(); break;
        }
    }

    private void HostForm()
    {
        hostRoom = widgets.InputBox(76, 238, 470, GameText.RoomName.Get(matchOptions.en), hostRoom);
        password = widgets.InputBox(76, 310, 470, GameText.Password.Get(matchOptions.en), password, 18, true);
        seats = LocalSeats(76,382,470);
        capacity = 2 + widgets.Row(76, 454, 470, GameText.TotalCapacity.Get(matchOptions.en), capacity - 2, RangeNames(2, 8));
        hostPort = widgets.InputBox(76, 526, 470, GameText.TcpPort.Get(matchOptions.en), hostPort, 5);
        networkMode = widgets.Row(576, 238, 470, GameText.Mode.Get(matchOptions.en), networkMode, "PvP", "PvE");
        listRoom = Toggle(576, 310, 470, GameText.ListRoom.Get(matchOptions.en), listRoom);
        late = Toggle(576, 382, 470, GameText.LateJoin.Get(matchOptions.en), late);
        HostNetworkSample();
        if (widgets.Button(1168, 828, 376, 48, GameText.CreateRoom.Get(matchOptions.en), true))
            StartLan(true);
    }

    private void JoinForm()
    {
        address = widgets.InputBox(76, 238, 970, GameText.IpAddress.Get(matchOptions.en), address, 42);
        joinPort = widgets.InputBox(76, 310, 970, GameText.TcpPort.Get(matchOptions.en), joinPort ?? preferences.port, 5);
        password = widgets.InputBox(76, 382, 970, GameText.Password.Get(matchOptions.en), password, 18, true);
        seats = LocalSeats(76,454,970,JoinSeatLimit);
        if (widgets.Button(1168, 828, 376, 48, GameText.Join.Get(matchOptions.en), true))
            StartLan(false);
    }

    private void BrowseRooms()
    {
        var list = radar?.found ?? sampleRooms;
        if (list == null || list.Count == 0)
        {
            Text(82, 390, 958, 75, GameText.SearchingTheLan.Get(matchOptions.en), 24, dim);
            return;
        }
        TableHeader(BrowseColumns,230,matchOptions.en ? BrowseEn : BrowseCs);
        int pages = (list.Count + 5) / 6;
        pageOffset = Clamp(pageOffset, 0, pages - 1);
        for (int j = 0; j < 6 && 6 * pageOffset + j < list.Count; j++)
        {
            var item = list[6 * pageOffset + j];
            int y = 284 + j * 56;
            TableRow(76,y-4,970,j);
            TableCell(BrowseColumns,0,y,item.name,19,paper);
            TableCell(BrowseColumns,1,y,item.ip + ":" + item.port,18,dim);
            TableCell(BrowseColumns,2,y,item.coop ? "PvE" : "PvP",18,paper);
            TableCell(BrowseColumns,3,y,item.count + " / " + item.PlayerCapacity,18,paper);
            TableCell(BrowseColumns,4,y,(item.locked ? GameText.Locked.Get(matchOptions.en) : "") +
                (item.playing ? GameText.Playing.Get(matchOptions.en) : GameText.Lobby2.Get(matchOptions.en)),17,gold);
            if (item.OpenSeats == 0)
                DisabledButton(870, y, 168, 44, item.joinClosed ? LocalText("UZAVŘENO","CLOSED") : LocalText("PLNO","FULL"));
            else if (widgets.Button(870, y, 168, 44, GameText.Join.Get(matchOptions.en)))
            {
                SelectRoom(item);
                return;
            }
        }

        if (pages > 1)
            pageOffset = widgets.Choice(76, 710, 320, pageOffset, RangeNames(1, pages));
    }

    private void ConnectionIssue()
    {
        Text(70, 235, 982, 100, FailureText(), 26, paper);
        if (failedEndpoint != null)
        {
            FitText(70, 356, 982, 44, LocalText("Hostitel", "Host") + "   " + failedEndpoint, 22, cyan);
            Text(70, 412, 982, 44, failedAfterConnect
                ? LocalText("TCP spojení navázáno", "TCP connection established")
                : LocalText("TCP spojení nenavázáno", "TCP connection not established"), 20, gold);
            if (failedLocal != null)
                LocalIpLink(new Rect(70, 466, 982, 44), failedLocal, 19, cyan, TextAnchor.MiddleCenter,
                    prefix: LocalText("Místní IP   ", "Local IP   "));
        }
        else if (failure == "listen" || failure == "discovery")
            Text(70, 356, 982, 44, failure == "listen" ? "TCP   " + hostPort : "UDP   " + LanWire.Discovery, 22, cyan);
    }

    private void NetworkGuide()
    {
        int art = page == Page.Host ? 0 : page == Page.Browse || page == Page.Join ? 1 : 2;
        Panel(1082,130,462,666);
        string heading = page == Page.Host
            ? (networkMode == 0 ? GameText.PlayersVsPlayers : GameText.PlayersVsNpcs).Get(matchOptions.en)
            : page == Page.Lost ? LocalText("Kontrola připojení","Connection checks")
            : page == Page.Browse ? GameText.Discovery.Get(matchOptions.en)
            : LocalText("Připojení k hostiteli","Joining a host");
        FitLeft(1102,148,422,heading,22);
        NetworkImage(art,new Rect(1106,218,414,350));
        RectFill(1102,592,422,1,slate);
        if (page == Page.Host)
        {
            if (Event.current.type == EventType.Repaint) RefreshLocalAddress();
            Left(1102,606,422,listRoom ? LocalText("Veřejná místnost", "Listed room")
                : LocalText("Skrytá místnost", "Hidden room"),20);
            string details = listRoom
                ? LocalText("Ostatní hráči uvidí místnost v seznamu her v místní síti.", "Other players will see the room in the list of LAN games.")
                : LocalText("Sděl hráčům IP a port.", "Share the IP and port with the players.");
            if (networkMode == 1) details += LocalText(" Jedno místo patří NPC.", " One seat is reserved for an NPC.");
            if (multipleAddresses || localIp == null)
                details += LocalText(" Ověř rozhraní v Nastavení → Síť.", " Check the adapter in Settings → Network.");
            if (late) details += " " + GameText.LateArrivalsWaitUntilTheLobbyReopens.Get(matchOptions.en);
            HelpParagraph(new Rect(1102, 654, 422, 122), details);
            return;
        }
        string hint = page switch
        {
            Page.Browse => LocalText("Chybí místnost? Ověř stejnou síť a verzi hry. Pro hledání musí firewall na tomto PC povolit hře příchozí UDP 39771.",
                                     "Room missing? Check the network and game version. Discovery needs inbound UDP 39771 for the game on this PC."),
            Page.Join when JoinSeatLimit == 1 => LocalText("V místnosti zbývá jedno místo pro hráče. Adresa a port jsou ze seznamu. Pokud je třeba, doplň heslo.",
                                                    "Only one player seat remains. The address and port come from the room list. Enter the password if required."),
            Page.Join => LocalText("Adresu a port jsme převzali ze seznamu. Zvol počet hráčů u této klávesnice a případně doplň heslo od hostitele.",
                                   "The room supplied its address and port. Select the number of local players and enter the password if required."),
            Page.Lost when failure == "discovery" => LocalText("Zkus přímé připojení. Zkontroluj dostupnost UDP 39771 na tomto PC.",
                "Try direct IP. Check whether UDP 39771 is available on this PC."),
            Page.Lost when failure == "listen" => LocalText("Ověř síťový adaptér a zkus jiný volný TCP port. Sděl ho spoluhráčům.",
                "Check your network adapter and try another available TCP port. Share it with the other players."),
            Page.Lost when failure == "refused" => LocalText("Ověř IP a TCP port v místnosti hostitele. Hostitel musí mít otevřenou místnost.",
                "Check the IP and TCP port in the host's lobby. The host must keep the room open."),
            Page.Lost when failure == "version" || failure == "handshake" || failure == "lost" =>
                LocalText("Ověř stejnou verzi hry na obou PC a zkontroluj, zda je místnost stále otevřená.",
                    "Check that both PCs run the same game version and the room is still open."),
            Page.Lost when failedEndpoint != null && !failedAfterConnect => LocalText("Ověř síť, IP a port. Spojení může blokovat firewall. Na PC hostitele ověř příchozí TCP pro hru na uvedeném portu.",
                "Check the network, IP and port. A firewall may be blocking the connection. Check inbound TCP for the game on the host PC at the port shown."),
            Page.Lost => LocalText("Ověř u hostitele, že místnost stále existuje a má volná místa. Zkontroluj také adresu, port a případné heslo.",
                                   "Check with the host that the room is open and has space. Verify the address, port and password."),
            _ => LocalText("Zadej IP adresu a TCP port z místnosti hostitele. Ověř, že adresa patří vaší společné síti. Heslo vyplň jen u zamčené místnosti.",
                           "Enter the IP address and TCP port from the host’s lobby. Check that the address belongs to your shared network. Only locked rooms need a password.")
        };
        HelpParagraph(new Rect(1102, 616, 422, 160), hint);
    }

    private void NetworkRoom()
    {
        var room = net.room;
        RoomPanels();
        RosterHeading(room.coop ? GameText.PlayersVsNpcs.Get(matchOptions.en) : GameText.PlayersVsPlayers.Get(matchOptions.en),room.cap);
        TableHeader(LanColumns,268,matchOptions.en ? LanEn : LanCs);
        for (int i = 0; i < matchOptions.Count; i++)
        {
            int y = 328 + i * 56;
            bool human = i < matchOptions.local;
            var a = human ? room.people[i] : null;
            TableRow(76,y,840,i,PaintFor(i));
            TableCell(LanColumns,0,y+4,NameOf(i),19,paper);
            if (human && a.owner == net.id && ProfileButton(y,a.slot,true)) return;
            string side = human && a.side == 0 ? "A" : "B";
            if (Server && human && !room.coop)
            {
                if (widgets.Button(264, y + 4, 60, 44, side))
                {
                    a.side = 1 - a.side;
                    net.Sync();
                    return;
                }
            }
            else
                TableCell(LanColumns,1,y+4,side,20,side == "A" ? cyan : paints[3]);
            TableCell(LanColumns,2,y+4,TankChoices[ModelIndex(matchOptions[i].Model)],19,paper);
            bool hostSeat = human && a.owner == 0 && a.slot == 0;
            var tint = !human ? paints[4] : hostSeat ? cyan : a.ready ? green : gold;
            string state = !human ? "NPC" : hostSeat ? GameText.Host.Get(matchOptions.en) : a.ready ? GameText.Ready.Get(matchOptions.en) : GameText.Waiting.Get(matchOptions.en);
            RectFill(474, y + 9, 146, 34, new Color(tint.r, tint.g, tint.b, .12f));
            RectFill(484, y + 22, 8, 8, tint);
            FitText(502,y+4,115,44,state,16,tint,false);
            if (human && a.owner == net.id)
            {
                FitText(634, y + 4, 145, 44, (matchOptions.en ? "Local player " : "Místní hráč ") + (a.slot + 1), 16, dim,false);
            }
            else if (human)
            {
                FitText(642, y + 4, Server ? 132 : 270, 44, a.owner == 0 ? "PC 1" : "PC " + (a.owner + 1), 16, dim,false);
                if (Server && widgets.Button(780, y + 4, 128, 44, GameText.Kick.Get(matchOptions.en), false, 14))
                {
                    net.Kick(a.owner);
                    return;
                }
            }
            else
                NpcDetails(LanColumns[4], LanColumns[5], y+4, i);
        }

        if (Server)
        {
            LocalIpLink(new Rect(972, 209, 400, 28), hostIP, 19, cyan, TextAnchor.MiddleLeft, suffix: ":" + net.port);
            string source = hostInterface == null ? LocalText("Pouze tento počítač", "This PC only")
                : hostHasMultipleAddresses ? GameText.FirstIpv4.Get(matchOptions.en) + " · " + hostInterface
                : hostInterface;
            FitLeft(972, 237, 400, source, 16, hostInterface == null || hostHasMultipleAddresses ? gold : dim, 25);
        }
        else
            FitLeft(972, 215, 400, address + ":" + net.port, 19, cyan);
        mapView.Draw(980, 268, 536);
        FitText(1380, 215, 144, 44, matchOptions.PlanetName, 17, gold, true, TextAnchor.MiddleRight);
        if (Server && room.coop)
        {
            int bots = 1 + widgets.Row(972, 559, 552, GameText.NpcCount.Get(matchOptions.en), matchOptions.bots - 1, RangeNames(1, room.cap - matchOptions.local));
            if (bots != matchOptions.bots)
            {
                matchOptions.bots = bots;
                net.Sync();
                return;
            }
        }
        if (!room.coop)
            FitLeft(972,600,552,Server ? GameText.ClickAOrBToSwitchTeams.Get(matchOptions.en)
                : GameText.HostAssignsTeams.Get(matchOptions.en),17,dim);
        RoomStatus(room);
        if (Server)
        {
            string launch = GameText.StartMatch.Get(matchOptions.en);
            if (room.CanStart)
            {
                if (widgets.Button(1168, 828, 376, 48, launch, true))
                {
                    LaunchRound(true);
                    return;
                }
            }
            else
                DisabledButton(1168,828,376,48,launch);
        }
        if (!Server)
        {
            var seat = room.people[MyTank(0)];
            string action = seat.ready ? GameText.NotReady.Get(matchOptions.en) : GameText.Ready2.Get(matchOptions.en);
            string who = seats == 2 ? LocalText("Tento počítač", "This PC") : seat.name;
            if (widgets.Button(1168, 828, 376, 48, who + "   /   " + action, !seat.ready, 18))
                net.Ready(!seat.ready);
        }
    }

    private void RoomStatus(LanRoom room)
    {
        var tint = room.CanStart ? green : gold;
        RectFill(972, 652, 552, 125, new Color(tint.r, tint.g, tint.b, .08f));
        RectFill(972, 652, 4, 125, tint);
        string missing = room.MissingTeam;
        if (missing != "")
        {
            Left(996, 670, 501, string.Format(GameText.MissingTeam.Get(matchOptions.en), missing), 20, tint);
            Left(996, 715, 501, Server && room.people.Count > 1 ? GameText.MoveAPlayerToTheOtherTeam.Get(matchOptions.en) : GameText.WaitingForAnotherPlayer.Get(matchOptions.en), 16, dim);
        }
        else if (room.CanStart)
        {
            Left(996, 670, 504, GameText.AllPlayersAreReady.Get(matchOptions.en), 20, tint);
            Left(996, 715, 504, Server ? GameText.YouCanStartTheMatch.Get(matchOptions.en) : GameText.WaitingForTheHostToStart.Get(matchOptions.en), 16, dim);
        }
        else
        {
            Left(996, 655, 502, GameText.WaitingForConfirmation.Get(matchOptions.en), 17, tint, 32);
            int pos = 0;
            foreach (var seat in room.people)
                if (room.Pending(seat))
                {
                    FitLeft(996 + 171 * (pos % 3), 689 + 27 * (pos / 3), 166, seat.name, 14, paper, 26);
                    pos++;
                }
        }
    }

    private void NetworkOverlay()
    {
        if (mode == State.Paused)
        {
            Panel(408, 220, 784, 482);
            Text(445, 255, 710, 80, Server ? GameText.Pause.Get(matchOptions.en) : remotePause ? GameText.PausedByHost.Get(matchOptions.en) : GameText.MatchStillRunning.Get(matchOptions.en), 31, gold);
            if (!remotePause && widgets.Button(526, 377, 548, 60, GameText.Resume.Get(matchOptions.en), true))
            {
                if (Server)
                    NetPause(false);
                else
                {
                    mode = State.Fight;
                    Open(Page.Battle);
                }
            }

            if (Server && widgets.Button(526, 459, 548, 60, GameText.Lobby3.Get(matchOptions.en)))
                net.Return();
            if (widgets.Button(526, 549, 548, 60, Server ? GameText.CloseRoom.Get(matchOptions.en) : GameText.Disconnect.Get(matchOptions.en)))
                ExitRoom();
            return;
        }

        if (page == Page.Round)
            RoundBoard();
    }
}
