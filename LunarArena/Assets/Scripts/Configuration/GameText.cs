using Lunar.Simulation;
namespace Lunar.Settings
{
    internal readonly struct Translation<T> where T : class
    {
        readonly T czech, english;

        internal Translation(T czech, T english)
        {
            this.czech = czech;
            this.english = english;
        }

        internal T Get(bool useEnglish) => useEnglish ? english : czech ?? english;
    }

    // Shared catalogue only. Language selection belongs to each match, never to this table.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class GameText
    {
        internal static readonly Translation<string> MissingTeam = new Translation<string>("Tým {0} nemá žádného hráče.", "Team {0} has no players.");
        internal static readonly Translation<string> ABlueTeamBRedTeam = new Translation<string>("A    /    MODRÝ TÝM                           B    /    ČERVENÝ TÝM", "A    /    BLUE TEAM                          B    /    RED TEAM");
        internal static readonly Translation<string> Adapter = new Translation<string>("Síťové rozhraní", "Adapter");
        internal static readonly Translation<string> AdapterUnavailable = new Translation<string>("Rozhraní není dostupné.", "Adapter unavailable.");
        internal static readonly Translation<string[]> BotPersonalities = new Translation<string[]>("Agresor|Odstřelovač|Taktik|Lovec|Predátor|Vyvážený|Alkoholik|Vlastizrádce|Sebevrah|Strašpytel|Spáč|Sběratel|Zmatkář|Náhodná".Split('|'), "Aggressor|Sniper|Tactician|Hunter|Predator|Balanced|Drunk|Traitor|Reckless|Coward|Sleeper|Collector|Scatterbrain|Random".Split('|'));
        internal static readonly Translation<string> All = new Translation<string>("Všechny", "All");
        internal static readonly Translation<string> AllPlayersAreReady = new Translation<string>("Všichni hráči jsou připraveni.", "All players are ready.");
        internal static readonly Translation<string> ApplyBack = new Translation<string>("POUŽÍT A ZPĚT", "APPLY & BACK");
        internal static readonly Translation<string> ApplyToAll = new Translation<string>("POUŽÍT NA VŠECHNY", "APPLY TO ALL");
        internal static readonly Translation<string> Automatic = new Translation<string>("Automaticky", "Automatic");
        internal static readonly Translation<string[]> AutomaticSmallMediumLarge = new Translation<string[]>("Automatická|Malá|Střední|Velká".Split('|'), "Automatic|Small|Medium|Large".Split('|'));
        internal static readonly Translation<string> BackToLan = new Translation<string>("ZPĚT NA LAN", "BACK TO LAN");
        internal static readonly Translation<string> BankAndBreachCountsIncludeAttemptedShotsThatMi = new Translation<string>("Odrazy a průlomy udávají počet plánovaných výstřelů, včetně minutých.", "Bank and breach counts include attempted shots that missed.");
        internal static readonly Translation<string> Camouflage = new Translation<string>("Maskování", "Camouflage");
        internal static readonly Translation<string> Cancel = new Translation<string>("ZRUŠIT", "CANCEL");
        internal static readonly Translation<string> CannotHostCheckThePortAndAdapter = new Translation<string>("Nelze založit místnost. Zkontroluj port a rozhraní.", "Cannot host. Check the port and adapter.");
        internal static readonly Translation<string> CheckNameAndRoomCapacity = new Translation<string>("Zkontroluj název a kapacitu místnosti.", "Check name and room capacity.");
        internal static readonly Translation<string> ChooseAnotherName = new Translation<string>("Zvol jinou přezdívku.", "Choose another name.");
        internal static readonly Translation<string> ClickAOrBToSwitchTeams = new Translation<string>("Kliknutím na A nebo B změníš tým.", "Click A or B to switch teams.");
        internal static readonly Translation<string> CloseRoom = new Translation<string>("UKONČIT MÍSTNOST", "CLOSE ROOM");
        internal static readonly Translation<string> CoOp = new Translation<string>("SPOLUPRÁCE", "CO-OP");
        internal static readonly Translation<string> Colour = new Translation<string>("Barva", "Colour");
        internal static readonly Translation<string> CompareTanks = new Translation<string>("Porovnání tanků", "Compare tanks");
        internal static readonly Translation<string> CompareTanks2 = new Translation<string>("POROVNAT TANKY", "COMPARE TANKS");
        internal static readonly Translation<string> Configure = new Translation<string>("NASTAVIT", "CONFIGURE");
        internal static readonly Translation<string> ConfirmExit = new Translation<string>("Potvrzovat ukončení", "Confirm exit");

        internal static readonly Translation<string> Connecting = new Translation<string>("PŘIPOJOVÁNÍ", "CONNECTING");
        internal static readonly Translation<string> ConnectionFailedOrLost = new Translation<string>("Spojení se nezdařilo nebo bylo přerušeno.", "Connection failed or lost.");
        internal static readonly Translation<string> ControlHints = new Translation<string>("Nápověda v pauze", "Pause controls");
        internal static readonly Translation<string> Cover = new Translation<string>("Překážky", "Cover");
        internal static readonly Translation<string[]> CreateGameFindGameDirectConnection = new Translation<string[]>("Vytvořit hru|Najít hru|Přímé připojení".Split('|'), "Create game|Find game|Direct connection".Split('|'));
        internal static readonly Translation<string> CreateRoom = new Translation<string>("VYTVOŘIT MÍSTNOST", "CREATE ROOM");
        internal static readonly Translation<string> Crew = new Translation<string>("POSÁDKA", "CREW");
        internal static readonly Translation<string> DefaultKeys = new Translation<string>("VÝCHOZÍ KLÁVESY", "DEFAULT KEYS");
        internal static readonly Translation<string> Difficulty = new Translation<string>("OBTÍŽNOST", "DIFFICULTY");
        internal static readonly Translation<string> DifficultyAffectsAimAndReactionTimePersonality = new Translation<string>("Obtížnost určuje přesnost a reakce. Osobnost určuje taktiku.", "Difficulty affects aim and reaction time. Personality shapes tactics.");
        internal static readonly Translation<string> DirectConnection = new Translation<string>("PŘÍMÉ PŘIPOJENÍ", "DIRECT CONNECTION");
        internal static readonly Translation<string> Disconnect = new Translation<string>("ODPOJIT", "DISCONNECT");
        internal static readonly Translation<string> DiscoveryUnavailableTryDirectIp = new Translation<string>("Vyhledávání není dostupné. Zkus připojení přes IP.", "Discovery unavailable. Try direct IP.");
        internal static readonly Translation<string> Display = new Translation<string>("Režim obrazovky", "Display");
        internal static readonly Translation<string> Draw = new Translation<string>("REMÍZA", "DRAW");
        internal static readonly Translation<string> Emblem = new Translation<string>("Znak", "Emblem");
        internal static readonly Translation<string> EnterSelect = new Translation<string>("ENTER   POTVRDIT", "ENTER   SELECT");
        internal static readonly Translation<string> Environment = new Translation<string>("PROSTŘEDÍ", "ENVIRONMENT");
        internal static readonly Translation<string> EscBack = new Translation<string>("ESC   ZPĚT", "ESC   BACK");
        internal static readonly Translation<string[]> FastFlankingAndEscapesLightArmourBalancedSpeed = new Translation<string[]>("Rychlé obchvaty a úniky. Slabší pancíř.|Vyvážená pohyblivost a palebná síla.|Odolný pancíř a silné dělo. Delší přebíjení.|Rychlé přepady a ústup. Velmi lehký pancíř.|Drtivá palba a silné čelo. Pomalé otáčení.".Split('|'), "Fast flanking and escapes. Light armour.|Balanced speed and firepower.|Strong armour and gun. Slow reload.|Hit and run. Very light armour.|Devastating firepower. Slow turning.".Split('|'));
        internal static readonly Translation<string[]> ForwardReverseLeftRightFire = new Translation<string[]>("Vpřed|Couvání|Doleva|Doprava|Střelba".Split('|'), "Forward|Reverse|Left|Right|Fire".Split('|'));
        internal static readonly Translation<string> FpsCap = new Translation<string>("Limit FPS", "FPS cap");
        internal static readonly Translation<string[]> FullscreenWindowed = new Translation<string[]>("Celá obrazovka|Okno".Split('|'), "Fullscreen|Windowed".Split('|'));
        internal static readonly Translation<string> GenerateNewMap = new Translation<string>("GENEROVAT NOVOU MAPU", "GENERATE NEW MAP");
        internal static readonly Translation<string[]> GraphicsAudioControlsGameNetworkLanguageReset = new Translation<string[]>("GRAFIKA|ZVUK|OVLÁDÁNÍ|HRA|SÍŤ|JAZYK|OBNOVIT".Split('|'), "GRAPHICS|AUDIO|CONTROLS|GAME|NETWORK|LANGUAGE|RESET".Split('|'));
        internal static readonly Translation<string> GunStatus = new Translation<string>("Stav děla", "Gun status");
        internal static readonly Translation<string> Hangar = new Translation<string>("Hangár", "Hangar");
        internal static readonly Translation<string[]> HealthDamageSpeedReload = new Translation<string[]>("Životy|Síla střely|Rychlost|Přebíjení".Split('|'), "Health|Damage|Speed|Reload".Split('|'));
        internal static readonly Translation<string> TankPlayerName = new Translation<string>("Jméno hráče", "Player name");
        internal static readonly Translation<string> TankHealth = new Translation<string>("Životy", "Health");
        internal static readonly Translation<string> HoldSeveralControlsTogetherDetectedKeysLightUp = new Translation<string>("Stiskni současně ovládací klávesy. Rozpoznané klávesy se rozsvítí.", "Hold several controls together. Detected keys light up.");
        internal static readonly Translation<string> Host = new Translation<string>("Hostitel", "Host");
        internal static readonly Translation<string> HostAssignsTeams = new Translation<string>("Týmy určuje hostitel.", "Host assigns teams.");
        internal static readonly Translation<string> Human = new Translation<string>("Hráč", "Human");
        internal static readonly Translation<string> IncorrectPassword = new Translation<string>("Nesprávné heslo.", "Incorrect password.");
        internal static readonly Translation<string> InvalidIpv4Address = new Translation<string>("Neplatná IPv4 adresa.", "Invalid IPv4 address.");
        internal static readonly Translation<string> IpAddress = new Translation<string>("Adresa IP", "IP address");
        internal static readonly Translation<string> Join = new Translation<string>("PŘIPOJIT", "JOIN");
        internal static readonly Translation<string> Kick = new Translation<string>("Odebrat", "Kick");
        internal const string EnglishName = "English";
        internal const string CzechName = "Čeština";
        internal static string DefaultLanguageName => MatchOptions.DefaultEnglish ? EnglishName : CzechName;

        internal static readonly Translation<string> Language = new Translation<string>("Jazyk", "Language");
        internal static readonly Translation<string> LateArrivalsWaitUntilTheLobbyReopens = new Translation<string>("Pozdní příchozí čekají na návrat do místnosti.", "Late arrivals wait until the lobby reopens.");
        internal static readonly Translation<string> LateJoin = new Translation<string>("Pozdní příchod", "Late join");
        internal static readonly Translation<string> ListRoom = new Translation<string>("Veřejná místnost", "List room");
        internal static readonly Translation<string> LoadingArena = new Translation<string>("PŘÍPRAVA BOJIŠTĚ", "LOADING ARENA");
        internal static readonly Translation<string> Lobby = new Translation<string>("Herní místnost", "Lobby");
        internal static readonly Translation<string> Lobby2 = new Translation<string>("V místnosti", "Lobby");
        internal static readonly Translation<string> Lobby3 = new Translation<string>("HERNÍ MÍSTNOST", "LOBBY");
        internal static readonly Translation<string> Lobby4 = new Translation<string>("NASTAVENÍ HRY", "LOBBY");
        internal static readonly Translation<string> Local = new Translation<string>("Místní", "Local");
        internal static readonly Translation<string> LocalPlayLan = new Translation<string>("LOKÁLNÍ HRA + LAN", "LOCAL PLAY + LAN");
        internal static readonly Translation<string> LocalPlayers = new Translation<string>("Místní hráči", "Local players");
        internal static readonly Translation<string> Locked = new Translation<string>("Heslo   ", "Locked   ");
        internal static readonly Translation<string[]> LowMediumHighUltra = new Translation<string[]>("Nízká|Střední|Vysoká|Ultra".Split('|'), "Low|Medium|High|Ultra".Split('|'));
        internal static readonly Translation<string[]> LowNormalHigh = new Translation<string[]>("Málo|Normálně|Hodně".Split('|'), "Low|Normal|High".Split('|'));
        internal static readonly Translation<string[]> LowNormalHigh2 = new Translation<string[]>("Nízká|Normální|Vysoká".Split('|'), "Low|Normal|High".Split('|'));
        internal static readonly Translation<string> MainMenu = new Translation<string>("HLAVNÍ MENU", "MAIN MENU");
        internal static readonly Translation<string> MatchRules = new Translation<string>("PRŮBĚH ZÁPASU", "MATCH RULES");
        internal static readonly Translation<string> MatchStillRunning = new Translation<string>("ZÁPAS POKRAČUJE", "MATCH STILL RUNNING");
        internal static readonly Translation<string> SaveBusy = new Translation<string>(
            "Tuto pozici používá jiná hra. Změny se v tomto okně neuloží.",
            "Another game is using this save. Changes in this window will not be saved.");
        internal static readonly Translation<string> ReadOnlySave = new Translation<string>(
            "Hra běží bez ukládání. Původní soubor zůstane zachován.",
            "Saving is disabled. Your original save file will be preserved.");
        internal static readonly Translation<string> SaveFailed = new Translation<string>(
            "Postup se nepodařilo uložit. Zkontrolujte volné místo a oprávnění k zápisu.",
            "Progress could not be saved. Check free space and write permissions.");
        internal static readonly Translation<string> Mine = new Translation<string>("MINA", "MINE");
        internal static readonly Translation<string> Mines = new Translation<string>("Miny", "Mines");
        internal static readonly Translation<string> Mode = new Translation<string>("Režim", "Mode");
        internal static readonly Translation<string> Model = new Translation<string>("MODEL", "MODEL");
        internal static readonly Translation<string> MoveAPlayerToTheOtherTeam = new Translation<string>("Přesuň někoho do druhého týmu.", "Move a player to the other team.");
        internal static readonly Translation<string[]> MovingCoverFlankingSuppliesPortalEvadingAiming = new Translation<string[]>("Přesun|Krytí|Obchvat|Zásoby|Teleport|Úhyb|Míření|Odraz|Průlom|Vyproštění".Split('|'), "Moving|Cover|Flanking|Supplies|Portal|Evading|Aiming|Bank shot|Breaching|Recovery".Split('|'));
        internal static readonly Translation<string> Mud = new Translation<string>("Bahno", "Mud");
        internal static readonly Translation<string> NetworkPlay = new Translation<string>("Síťová hra", "Network play");
        internal static readonly Translation<string> NetworkRooms = new Translation<string>("MÍSTNOSTI V SÍTI", "NETWORK ROOMS");
        internal static readonly Translation<string> NewMap = new Translation<string>("NOVÁ MAPA", "NEW MAP");
        internal static readonly Translation<string> NewMapEveryRound = new Translation<string>("Nová mapa každé kolo", "New map every round");
        internal static readonly Translation<string> NewProfile = new Translation<string>("NOVÝ PROFIL", "NEW PROFILE");
        internal static readonly Translation<string> NextRoundIn = new Translation<string>("DALŠÍ KOLO ZA ", "NEXT ROUND IN ");
        internal static readonly Translation<string> Nickname = new Translation<string>("Přezdívka", "Nickname");
        internal static readonly Translation<string> No = new Translation<string>("Ne", "No");
        internal static readonly Translation<string[]> NoneLowMediumHigh = new Translation<string[]>("Žádné|Málo|Normálně|Hodně".Split('|'), "None|Low|Medium|High".Split('|'));
        internal static readonly Translation<string> NotEnoughFreeSeats = new Translation<string>("Pro zvolený počet hráčů není místo.", "Not enough free seats.");
        internal static readonly Translation<string> NotReady = new Translation<string>("ZRUŠIT PŘIPRAVENOST", "NOT READY");
        internal static readonly Translation<string> NpcCount = new Translation<string>("Počet NPC", "NPC count");
        internal static readonly Translation<string> NpcTactics = new Translation<string>("TAKTIKA NPC", "NPC TACTICS");
        internal static readonly Translation<string> Off = new Translation<string>("VYP", "OFF");
        internal static readonly Translation<string> On = new Translation<string>("ZAP", "ON");
        internal static readonly Translation<string> OneOrTwoPlayersPerComputerUseATrustedLocalNetw = new Translation<string>("Jeden nebo dva hráči na každém počítači. Použij důvěryhodnou místní síť.", "One or two players per computer. Use a trusted local network.");
        internal static readonly Translation<string> Opponent = new Translation<string>("Soupeř", "Opponent");
        internal static readonly Translation<string> Out = new Translation<string>("Vyřazen", "Out");
        internal static readonly Translation<string> PPauseEscMenuMSound = new Translation<string>("P   PAUZA     /     ESC   MENU     /     M   ZVUK", "P   PAUSE     /     ESC   MENU     /     M   SOUND");
        internal static readonly Translation<string> ParticleEffects = new Translation<string>("Částicové efekty", "Particle effects");
        internal static readonly Translation<string> Password = new Translation<string>("Heslo", "Password");
        internal static readonly Translation<string> Pause = new Translation<string>("PAUZA", "PAUSE");
        internal static readonly Translation<string> Paused = new Translation<string>("PAUZA", "PAUSED");
        internal static readonly Translation<string> PausedByHost = new Translation<string>("HOSTITEL POZASTAVIL HRU", "PAUSED BY HOST");
        internal static readonly Translation<string> Personality = new Translation<string>("OSOBNOST", "PERSONALITY");
        internal static readonly Translation<string> Player = new Translation<string>("HRÁČ ", "PLAYER ");
        internal static readonly Translation<string> Player1 = new Translation<string>("Hráč 1", "Player 1");
        internal static readonly Translation<string> Player2 = new Translation<string>("Hráč 2", "Player 2");
        internal static readonly Translation<string> PlayerProfiles = new Translation<string>("Profily hráčů", "Player profiles");
        internal static readonly Translation<string[]> PlayerTanksHistory = new Translation<string[]>("PŘEHLED|TANKY|HISTORIE".Split('|'), "OVERVIEW|TANKS|HISTORY".Split('|'));
        internal static readonly Translation<string[]> PlayerTeamTankKillsDamageAccuracyDeaths = new Translation<string[]>("Hráč|Tým|Tank|Zničeno|Poškození|Přesnost|Úmrtí".Split('|'), "Player|Team|Tank|Kills|Damage|Accuracy|Deaths".Split('|'));
        internal static readonly Translation<string[]> PlayersRulesMapNpc = new Translation<string[]>("ÚČASTNÍCI|PRAVIDLA|MAPA|NPC".Split('|'), "PLAYERS|RULES|MAP|NPC".Split('|'));
        internal static readonly Translation<string> PlayersVsNpcs = new Translation<string>("Hráči společně proti NPC", "Players vs NPCs");
        internal static readonly Translation<string> PlayersVsNpcs2 = new Translation<string>("Hráči proti NPC", "Players vs NPCs");
        internal static readonly Translation<string> PlayersVsPlayers = new Translation<string>("Hráči proti hráčům", "Players vs players");
        internal static readonly Translation<string> Playing = new Translation<string>("V boji", "Playing");
        internal static readonly Translation<string> Portals = new Translation<string>("Teleporty", "Portals");
        internal static readonly Translation<string> Quality = new Translation<string>("Kvalita", "Quality");
        internal static readonly Translation<string[]> HomeTitles = new Translation<string[]>("LOKÁLNÍ HRA|SÍŤOVÁ HRA|SIMULACE|HANGÁR|PROFILY HRÁČŮ|STATISTIKY|NASTAVENÍ|UKONČIT HRU".Split('|'), "LOCAL PLAY|NETWORK PLAY|SIMULATION|HANGAR|PROFILES|STATISTICS|SETTINGS|QUIT GAME".Split('|'));
        internal static readonly Translation<string> Quit = new Translation<string>("UKONČIT", "QUIT");
        internal static readonly Translation<string> QuitGame = new Translation<string>("UKONČIT HRU?", "QUIT GAME?");
        internal static readonly Translation<string> RRepeat = new Translation<string>("R   OPAKOVÁNÍ", "R   REPEAT");
        internal static readonly Translation<string> Random = new Translation<string>("Náhodný", "Random");
        internal static readonly Translation<string> Ready = new Translation<string>("Připraven", "Ready");
        internal static readonly Translation<string> Ready2 = new Translation<string>("POTVRDIT PŘIPRAVENOST", "READY");
        internal static readonly Translation<string> Rematch = new Translation<string>("ODVETA", "REMATCH");
        internal static readonly Translation<string> RemovedByHost = new Translation<string>("Hostitel tě odebral z místnosti.", "Removed by host.");
        internal static readonly Translation<string> Repeat = new Translation<string>("Opakovat", "Repeat");
        internal static readonly Translation<string> ReservedKey = new Translation<string>("Rezervovaná klávesa", "Reserved key");
        internal static readonly Translation<string> Resolution = new Translation<string>("Rozlišení", "Resolution");
        internal static readonly Translation<string> RestoreDefaults = new Translation<string>("OBNOVIT VÝCHOZÍ NASTAVENÍ", "RESTORE DEFAULTS");
        internal static readonly Translation<string> RestorePreferencesProfilesWillBeKept = new Translation<string>("Obnovit nastavení? Profily zůstanou zachované.", "Restore preferences? Profiles will be kept.");
        internal static readonly Translation<string> Results = new Translation<string>("VÝSLEDKY", "RESULTS");
        internal static readonly Translation<string> Results2 = new Translation<string>("Výsledky", "Results");
        internal static readonly Translation<string> Resume = new Translation<string>("POKRAČOVAT", "RESUME");
        internal static readonly Translation<string[]> ResumeRosterMatchStatsSettingsRestartMatchLobb = new Translation<string[]>("Pokračovat|Přehled hráčů|Statistiky zápasu|Nastavení|Restartovat zápas|Herní místnost|Hlavní menu|Ukončit hru".Split('|'), "Resume|Roster|Match stats|Settings|Restart match|Lobby|Main menu|Quit".Split('|'));
        internal static readonly Translation<string> RightCtrl = new Translation<string>("PRAVÝ CTRL", "RIGHT CTRL");
        internal static readonly Translation<string[]> BotDifficulties = new Translation<string[]>("Kadet|Junior|Voják|Veterán|Elita|Legenda|Náhodná".Split('|'), "Cadet|Junior|Soldier|Veteran|Elite|Legend|Random".Split('|'));
        internal static readonly Translation<string> RoomName = new Translation<string>("Název místnosti", "Room name");
        internal static readonly Translation<string> Roster = new Translation<string>("Přehled hráčů", "Roster");
        internal static readonly Translation<string> Round = new Translation<string>("Kolo ", "Round ");
        internal static readonly Translation<string> RoundCount = new Translation<string>("Počet kol", "Number of rounds");
        internal static readonly Translation<string> Physics = new Translation<string>("Fyzika", "Physics");
        internal static readonly Translation<string[]> PhysicsLevels = new Translation<string[]>(
            "Bez fyziky|Jednoduchá|Standardní|Silná|Chaos".Split('|'),
            "Off|Simple|Standard|Strong|Chaos".Split('|'));
        internal static readonly Translation<string> Save = new Translation<string>("ULOŽIT", "SAVE");
        internal static readonly Translation<string[]> ScoutGeneralPurposeHeavy = new Translation<string[]>("PRŮZKUMNÝ|UNIVERZÁLNÍ|TĚŽKÝ|ULTRALEHKÝ|SUPERTĚŽKÝ".Split('|'), "SCOUT|GENERAL PURPOSE|HEAVY|ULTRALIGHT|SUPERHEAVY".Split('|'));
        internal static readonly Translation<string> SearchingTheLan = new Translation<string>("Vyhledávám místnosti v LAN…", "Searching the LAN…");
        internal static readonly Translation<string> Select = new Translation<string>("VÝBĚR", "SELECT");
        internal static readonly Translation<string> Series = new Translation<string>("Série", "Series");
        internal static readonly Translation<string> Settings = new Translation<string>("Nastavení", "Settings");
        internal static readonly Translation<string> Shadows = new Translation<string>("Stíny", "Shadows");
        internal static readonly Translation<string> Simulation = new Translation<string>("Simulace", "Simulation");
        internal static readonly Translation<string> Simulation2 = new Translation<string>("SIMULACE", "SIMULATION");
        internal static readonly Translation<string> SimulationReport = new Translation<string>("Vyhodnocení simulace", "Simulation report");
        internal static readonly Translation<string> Size = new Translation<string>("Velikost", "Size");
        internal static readonly Translation<string> Space = new Translation<string>("MEZERNÍK", "SPACE");
        internal static readonly Translation<string> EnterToStartNow = new Translation<string>("Stisknutím Enteru spustíš další kolo hned", "Press Enter to start the next round now");
        internal static readonly Translation<string[]> StandardStripesDigital = new Translation<string[]>("Základní|Pruhy|Digitální".Split('|'), "Standard|Stripes|Digital".Split('|'));
        internal static readonly Translation<string> StartMatch = new Translation<string>("ZAHÁJIT ZÁPAS", "START MATCH");
        internal static readonly Translation<string> StartSimulation = new Translation<string>("SPUSTIT SIMULACI", "START SIMULATION");
        internal static readonly Translation<string> Statistics = new Translation<string>("Statistiky", "Statistics");
        internal static readonly Translation<string> Symmetry = new Translation<string>("Symetrie", "Symmetry");
        internal static readonly Translation<string> SimulationControls = new Translation<string>("+ −   rychlost     /     R   opakování", "+ −   speed     /     R   repeat");
        internal static readonly Translation<string[]> TankMatchesWinsKillsDamageAccuracy = new Translation<string[]>("Tank|Zápasy|Výhry|Zničeno|Poškození|Přesnost".Split('|'), "Tank|Matches|Wins|Kills|Damage|Accuracy".Split('|'));
        internal static readonly Translation<string[]> TankTeamModelLevelPersonalityOrderBanksBreache = new Translation<string[]>("Tank|Tým|Model|Úroveň|Osobnost|Rozkaz|Odrazy|Průlomy".Split('|'), "Tank|Team|Model|Level|Personality|Order|Banks|Breaches".Split('|'));
        internal static readonly Translation<string> TeamASize = new Translation<string>("V týmu A", "Team A size");
        internal static readonly Translation<string> TheMatchHasAlreadyStarted = new Translation<string>("Zápas už probíhá.", "The match has already started.");
        internal static readonly Translation<string> TotalCapacity = new Translation<string>("Kapacita celkem", "Total capacity");
        internal static readonly Translation<string> Unlimited = new Translation<string>("Bez limitu", "Unlimited");
        internal static readonly Translation<string> UsePort1To65535 = new Translation<string>("Port musí být 1 až 65535.", "Use port 1 to 65535.");
        internal static readonly Translation<string> View = new Translation<string>("PROHLÉDNOUT", "VIEW");
        internal static readonly Translation<string> VisibleOnLan = new Translation<string>("Viditelnost v LAN", "Visible on LAN");
        internal static readonly Translation<string> VsComputer = new Translation<string>("PROTI POČÍTAČI", "VS COMPUTER");
        internal static readonly Translation<string> Waiting = new Translation<string>("Čeká", "Waiting");
        internal static readonly Translation<string> WaitingForAnotherPlayer = new Translation<string>("Čekáme na dalšího hráče.", "Waiting for another player.");
        internal static readonly Translation<string> WaitingForConfirmation = new Translation<string>("Čekáme na potvrzení připravenosti", "Waiting for confirmation");
        internal static readonly Translation<string> WaitingForTheHostToStart = new Translation<string>("Čekáme na zahájení hostitelem.", "Waiting for the host to start.");
        internal static readonly Translation<string> WaitingForTheNextMatch = new Translation<string>("ČEKÁNÍ NA DALŠÍ ZÁPAS", "WAITING FOR THE NEXT MATCH");
        internal static readonly Translation<string> WinnerTeam = new Translation<string>("VÍTĚZÍ TÝM ", "WINNER   /   TEAM ");
        internal static readonly Translation<string> Yes = new Translation<string>("Ano", "Yes");
        internal static readonly Translation<string> YouCanStartTheMatch = new Translation<string>("Zápas můžeš zahájit.", "You can start the match.");
    }
}
