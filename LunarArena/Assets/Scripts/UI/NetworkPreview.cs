using Lunar.Matches;
using Lunar.Graphics;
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

    private bool OneSeatLeft => page == Page.Join && selectedRoom?.OpenSeats == 1 &&
        address == selectedRoom.ip && int.TryParse(joinPort, out int targetPort) && targetPort == selectedRoom.port;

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
        Frame(start,y,54,44,cyan);
        Text(start,y,54,44,"1",19,cyan);
        DisabledButton(start+62,y,width*.55f-62,44,"2");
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
            FitText(350, 407, 900, 58, Server ? hostIP : address, 21, dim);
            if (widgets.Button(600, 514, 400, 55, GameText.Disconnect.Get(matchOptions.en)))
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

        Panel(56, 157, 1010, 616);
        NetworkGuide();
        if (page == Page.Host)
        {
            preferences.room = widgets.InputBox(90, 225, 454, GameText.RoomName.Get(matchOptions.en), preferences.room);
            password = widgets.InputBox(90, 303, 454, GameText.Password.Get(matchOptions.en), password, 18, true);
            seats = LocalSeats(90,381,454);
            capacity = 2 + widgets.Row(90, 459, 454, GameText.TotalCapacity.Get(matchOptions.en), capacity - 2, RangeNames(2, 8));
            preferences.port = widgets.InputBox(90, 537, 454, "TCP", preferences.port, 5);
            networkMode = widgets.Row(574, 225, 458, GameText.Mode.Get(matchOptions.en), networkMode, "PvP", "PvE");
            preferences.visible = Toggle(574, 303, 458, GameText.ListRoom.Get(matchOptions.en), preferences.visible);
            late = Toggle(574, 381, 458, GameText.LateJoin.Get(matchOptions.en), late);
            HostNetworkSample();
            if (widgets.Button(574, 664, 458, 62, GameText.CreateRoom.Get(matchOptions.en), true))
                StartLan(true);
        }
        else if (page == Page.IP || page == Page.Join)
        {
            address = widgets.InputBox(112, 264, 900, GameText.IpAddress.Get(matchOptions.en), address, 42);
            joinPort = widgets.InputBox(112, 338, 900, "TCP", joinPort ?? preferences.port, 5);
            password = widgets.InputBox(112, 412, 900, GameText.Password.Get(matchOptions.en), password, 18, true);
            seats = LocalSeats(112,486,900,OneSeatLeft ? 1 : 2);
            if (widgets.Button(281, 645, 560, 60, GameText.Join.Get(matchOptions.en), true))
                StartLan(false);
        }
        else if (page == Page.Browse)
        {
            Left(90, 178, 940, GameText.NetworkRooms.Get(matchOptions.en), 23, cyan);
            var list = radar?.found ?? sampleRooms;
            if (list == null || list.Count == 0)
                Text(82, 390, 958, 75, GameText.SearchingTheLan.Get(matchOptions.en), 24, dim);
            else
            {
                TableHeader(BrowseColumns,245,matchOptions.en ? BrowseEn : BrowseCs);
                int pages = (list.Count + 5) / 6;
                pageOffset = Clamp(pageOffset, 0, pages - 1);
                for (int j = 0; j < 6 && 6 * pageOffset + j < list.Count; j++)
                {
                    var item = list[6 * pageOffset + j];
                    int y = 297 + j * 63;
                    TableCell(BrowseColumns,0,y,item.name,19,paper);
                    TableCell(BrowseColumns,1,y,item.ip + ":" + item.port,18,dim);
                    TableCell(BrowseColumns,2,y,item.coop ? "PvE" : "PvP",18,paper);
                    TableCell(BrowseColumns,3,y,item.count + " / " + item.PlayerCapacity,18,paper);
                    TableCell(BrowseColumns,4,y,(item.locked ? GameText.Locked.Get(matchOptions.en) : "") +
                        (item.playing ? GameText.Playing.Get(matchOptions.en) : GameText.Lobby2.Get(matchOptions.en)),17,gold);
                    if (item.OpenSeats == 0)
                        DisabledButton(868, y, 166, 45, item.joinClosed ? LocalText("UZAVŘENO","CLOSED") : LocalText("PLNO","FULL"));
                    else if (widgets.Button(868, y, 166, 45, GameText.Join.Get(matchOptions.en)))
                    {
                        SelectRoom(item);
                        return;
                    }
                }

                if (pages > 1)
                    pageOffset = widgets.Choice(90, 691, 320, pageOffset, RangeNames(1, pages));
            }

            if (widgets.Button(534, 690, 500, 49, GameText.DirectConnection.Get(matchOptions.en)))
                Open(Page.IP);
        }
        else
        {
            Text(70, 235, 982, 100, FailureText(), 26, paper);
            if (failedEndpoint != null)
            {
                FitText(70, 356, 982, 44, LocalText("Hostitel", "Host") + "   " + failedEndpoint, 22, cyan);
                Text(70, 412, 982, 44, failedAfterConnect
                    ? LocalText("TCP spojení navázáno", "TCP connection established")
                    : LocalText("TCP spojení nenavázáno", "TCP connection not established"), 20, gold);
                if (failedLocal != null)
                    Text(70, 466, 982, 44, LocalText("Místní IP", "Local IP") + "   " + failedLocal, 19, dim);
            }
            else if (failure == "listen" || failure == "discovery")
                Text(70, 356, 982, 44, failure == "listen" ? "TCP   " + preferences.port : "UDP   " + LanWire.Discovery, 22, cyan);
            if (widgets.Button(249, 640, 624, 60, GameText.BackToLan.Get(matchOptions.en)))
                Open(Page.LAN);
        }
    }

    private void NetworkGuide()
    {
        int art = page == Page.Host ? 0 : page == Page.Browse || page == Page.Join ? 1 : 2;
        Panel(1082, 157, 462, 616);
        RectFill(1106, 185, 8, 8, cyan);
        Left(1124, 167, 390, LocalText("SÍŤOVÁ HRA", "NETWORK PLAY") + "   /   LAN", 16, cyan);
        NetworkImage(art, new Rect(1106, 218, 414, 350));
        RectFill(1106, 588, 414, 1, slate);
        string title = page == Page.Join ? GameText.Join.Get(matchOptions.en)
            : page == Page.Lost ? LocalText("Potíže s připojením","Connection issues")
            : GameText.CreateGameFindGameDirectConnection.Get(matchOptions.en)[art];
        Left(1106, 596, 414, title, 23);
        if (page == Page.Host)
        {
            if (Event.current.type == EventType.Repaint) RefreshLocalAddress();
            string modeName = networkMode == 0 ? GameText.PlayersVsPlayers.Get(matchOptions.en) : GameText.PlayersVsNpcs.Get(matchOptions.en);
            Left(1104, 630, 420, (networkMode == 0 ? "PvP" : "PvE") + " · " + modeName, 18, cyan, 30);
            string details = preferences.visible
                ? LocalText("Místnost je v seznamu.", "The room is listed.")
                : LocalText("Skrytá hra. Sděl hráčům IP a port.", "Hidden room. Share the IP and port.");
            if (networkMode == 1) details += LocalText(" Jedno místo patří NPC.", " One seat is reserved for an NPC.");
            if (multipleAddresses || localIp == null)
                details += LocalText(" Ověř rozhraní v Nastavení → Síť.", " Check the adapter in Settings → Network.");
            if (late) details += " " + GameText.LateArrivalsWaitUntilTheLobbyReopens.Get(matchOptions.en);
            HelpParagraph(new Rect(1104, 665, 420, 102), details);
            return;
        }
        string hint = page switch
        {
            Page.Browse => LocalText("Chybí místnost? Zkus přímé připojení. Ověř stejnou síť a verzi hry. Pro hledání musí firewall na tomto PC povolit hře příchozí UDP 39771.",
                                     "Room missing? Try a direct connection. Check the network and game version. Discovery needs inbound UDP 39771 for the game on this PC."),
            Page.Join when OneSeatLeft => LocalText("V místnosti zbývá jedno místo pro hráče. Adresa a port jsou ze seznamu. Pokud je třeba, doplň heslo.",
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
        HelpParagraph(new Rect(1104, 642, 420, 120), hint);
    }

    private void NetworkRoom()
    {
        var room = net.room;
        Panel(56, 202, 880, 595);
        Panel(952, 202, 592, 595);
        FitLeft(78, 211, 580, room.name + "    /    " + (room.coop ? "PvE" : "PvP"), 25, gold);
        Left(713, 211, 199, matchOptions.Count + " / " + room.cap, 21, cyan);
        TableHeader(LanColumns,268,matchOptions.en ? LanEn : LanCs);
        for (int i = 0; i < matchOptions.Count; i++)
        {
            float y = 313 + i * 59;
            bool human = i < matchOptions.local;
            var a = human ? room.people[i] : null;
            RectFill(76, y, 840, 54, Workshop.Hex(i % 2 == 0 ? "162D42" : "102336"));
            RectFill(76, y, 6, 54, PaintFor(i));
            TableCell(LanColumns,0,y+5,NameOf(i),17,paper);
            if (human && a.owner == net.id && ProfileButton(y,a.slot,true)) return;
            string side = human && a.side == 0 ? "A" : "B";
            if (Server && human && !room.coop)
            {
                if (widgets.Button(261, y + 5, 60, 44, side))
                {
                    a.side = 1 - a.side;
                    net.Sync();
                    return;
                }
            }
            else
                TableCell(LanColumns,1,y+5,side,19,cyan);
            TableCell(LanColumns,2,y+5,TankChoices[ModelIndex(matchOptions[i].Model)],16,paper);
            bool hostSeat = human && a.owner == 0 && a.slot == 0;
            var tint = !human ? paints[4] : hostSeat ? cyan : a.ready ? green : gold;
            string state = !human ? "NPC" : hostSeat ? GameText.Host.Get(matchOptions.en) : a.ready ? GameText.Ready.Get(matchOptions.en) : GameText.Waiting.Get(matchOptions.en);
            RectFill(474, y + 10, 146, 34, new Color(tint.r, tint.g, tint.b, .12f));
            RectFill(484, y + 23, 8, 8, tint);
            Text(502,y+5,115,44,state,16,tint,false);
            if (human && a.owner == net.id)
            {
                Text(634, y + 5, 145, 44, (matchOptions.en ? "Local player " : "Místní hráč ") + (a.slot + 1), 16, dim,false);
            }
            else if (human)
            {
                Text(642, y + 5, Server ? 147 : 270, 44, a.owner == 0 ? "PC 1" : "PC " + (a.owner + 1), 16, dim,false);
                if (Server && widgets.Button(802, y + 5, 102, 44, GameText.Kick.Get(matchOptions.en), false, 14))
                {
                    net.Kick(a.owner);
                    return;
                }
            }
            else
                NpcDetails(LanColumns[4], LanColumns[5], y+5, i);
        }

        if (Server)
        {
            FitLeft(975, 209, 400, hostIP + ":" + net.port, 19, cyan, 28);
            string source = hostInterface == null ? LocalText("Pouze tento počítač", "This PC only")
                : hostHasMultipleAddresses ? LocalText("První IPv4", "First IPv4") + " · " + hostInterface
                : hostInterface;
            FitLeft(975, 237, 400, source, 16, hostInterface == null || hostHasMultipleAddresses ? gold : dim, 25);
        }
        else
            FitLeft(975, 215, 400, address + ":" + net.port, 19, cyan);
        mapView.Draw(978, 268, 536);
        Text(1380, 215, 134, 44, matchOptions.PlanetName, 17, gold, true, TextAnchor.MiddleRight);
        if (Server && room.coop)
        {
            int bots = 1 + widgets.Row(977, 556, 539, GameText.NpcCount.Get(matchOptions.en), matchOptions.bots - 1, RangeNames(1, room.cap - matchOptions.local));
            if (bots != matchOptions.bots)
            {
                matchOptions.bots = bots;
                net.Sync();
                return;
            }
        }
        Left(978, 600, 536, room.coop ? GameText.PlayersVsNpcs2.Get(matchOptions.en) : Server ? GameText.ClickAOrBToSwitchTeams.Get(matchOptions.en) : GameText.HostAssignsTeams.Get(matchOptions.en), 17, dim);
        RoomStatus(room);
        if (Server)
        {
            string launch = GameText.StartMatch.Get(matchOptions.en);
            if (room.CanStart)
            {
                if (widgets.Button(1120, 825, 424, 56, launch, true))
                {
                    LaunchRound(true);
                    return;
                }
            }
            else
            {
                RectFill(1120, 825, 424, 56, Workshop.Hex("192939"));
                Frame(1120, 825, 424, 56, Workshop.Hex("42576B"));
                Text(1120, 825, 424, 56, launch, 19, Workshop.Hex("8496A7"));
            }
        }
        if (!Server)
        {
            var seat = room.people[MyTank(0)];
            string action = seat.ready ? GameText.NotReady.Get(matchOptions.en) : GameText.Ready2.Get(matchOptions.en);
            string who = seats == 2 ? LocalText("Tento počítač", "This PC") : seat.name;
            if (widgets.Button(1060, 825, 484, 56, who + "   /   " + action, !seat.ready, 18))
                net.Ready(!seat.ready);
        }
    }

    private void RoomStatus(LanRoom room)
    {
        var tint = room.CanStart ? green : gold;
        RectFill(978, 652, 536, 125, new Color(tint.r, tint.g, tint.b, .08f));
        RectFill(978, 652, 4, 125, tint);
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
