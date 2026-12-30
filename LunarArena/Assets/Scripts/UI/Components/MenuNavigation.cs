namespace Lunar.Interface
{
    internal enum Page
    {
        Home,
        Local,
        LAN,
        Host,
        Browse,
        IP,
        Join,
        Room,
        Rules,
        Map,
        Bots,
        Simulation,
        Watch,
        Report,
        Hangar,
        Compare,
        Profiles,
        Stats,
        TankStats,
        History,
        Detail,
        Graphics,
        Audio,
        Keys,
        Game,
        Network,
        Language,
        Defaults,
        Battle,
        Pause,
        Roster,
        Round,
        Results,
        Exit,
        Waiting,
        Lost,
        Spectator
    }

    internal static class MenuNavigation
    {
        internal static readonly Page[] Home = {Page.Local, Page.LAN, Page.Simulation, Page.Hangar,
            Page.Profiles, Page.Stats, Page.Graphics, Page.Exit};
        internal static readonly Page[] Settings = {Page.Graphics, Page.Audio, Page.Keys, Page.Game, Page.Network, Page.Language, Page.Defaults};
        internal static readonly Page[] Stats = {Page.Stats, Page.TankStats, Page.History};
        internal static readonly Page[] Lobby = {Page.Room, Page.Rules, Page.Map, Page.Bots};
        internal static Page Parent(Page page)
        {
            switch (page)
            {
                case Page.Home: return Page.Exit;
                case Page.Room: return Page.Local;
                case Page.Compare: return Page.Hangar;
                case Page.Detail: return Page.History;
                case Page.Join: return Page.Browse;
                case Page.IP:
                case Page.Browse:
                case Page.Host:
                case Page.Lost: return Page.LAN;
                case Page.Defaults: return Page.Graphics;
                default: return Page.Home;
            }
        }

        internal static bool IsSettings(Page page) => System.Array.IndexOf(Settings, page) >= 0;
        internal static bool IsStats(Page page) => System.Array.IndexOf(Stats, page) >= 0;
    }
}
