using Lunar.Interface;
using Lunar.Matches;
using Lunar.Profiles;
using Lunar.Settings;
using static Lunar.Interface.ArenaUi;
using UnityEngine;

public partial class LunarArena
{
    private Store data;

    private bool CanStart(int humans) => data.CanPlay(matchOptions.names, humans);

    private Profile ActiveProfile(int index)
    {
        string name = (localCopy ?? matchOptions).names[index];
        return data.users.Find(p => p.name == name);
    }

    private void ApplyProfiles()
    {
        var options = localCopy ?? matchOptions;
        for (int i = 0; i < options.local; i++)
        {
            Profile profile = ActiveProfile(i);
            if (profile == null) continue;
            options[i].Model = profile.model;
            options[i].Color = profile.color;
            options[i].Pattern = profile.pattern;
            options.icons[i] = profile.icon;
        }
    }

    private void Record()
    {
        var game = match.Snapshot(duel, matchOptions, false, System.DateTime.Now.ToString("dd.MM.yyyy  HH:mm"));
        var owners = Online ? localCopy.names : matchOptions.names;
        for (int i = 0; i < Here; i++)
            data.Record(owners[i], game, MyTank(i), Online);
        Save();
    }

    private bool orders;

    // Paused and completed matches do not advance while the table is open.
    private sealed class ResultView
    {
        internal readonly string Header, Series;
        internal readonly Scoreboard Scores;
        internal readonly string[][] Observers;

        internal ResultView(LunarArena arena, Page page)
        {
            var options = arena.matchOptions;
            var match = arena.match;
            string planet = options.PlanetName;
            Header = (string.IsNullOrEmpty(planet) ? "TYCHO" : planet) + "    /    A   " + match.Score[0] + " : " + match.Score[1] + "   B";
            if (page == Page.Roster || page == Page.Report)
                Observers = arena.ObserverRows(page == Page.Roster);
            if (page == Page.Report)
                Series = GameText.Series.Get(options.en) + "   " + arena.series[0] + " : " + arena.series[1];
            if (page != Page.Roster)
                Scores = new Scoreboard(match.Snapshot(arena.duel, options, page == Page.Detail, null), options.en);
        }
    }

    private void RoundBoard()
    {
        bool en = matchOptions.en;
        float y = Scoreboard.DrawRound(match, duel, hud, Online, en);
        if (RoundButton(y))
        {
            if (Online) NetworkContinue();
            else ContinueRound();
            return;
        }
        if (Online && !Finished && widgets.Button(508,y+73,584,46,Server ? GameText.Lobby3.Get(en) : GameText.Disconnect.Get(en)))
        {
            if (Server) net.Return();
            else ExitRoom();
        }
    }

    private void Results()
    {
        if (MenuNavigation.IsStats(page))
        {
            Stats();
            return;
        }

        if (page == Page.Pause)
        {
            Panel(462, 89, 676, 721);
            Text(480, 111, 640, 77, GameText.Paused.Get(matchOptions.en), 40, gold);
            string[] actions = GameText.ResumeRosterMatchStatsSettingsRestartMatchLobb.Get(matchOptions.en);
            for (int i = 0; i < 8; i++)
                if (widgets.Button(501, 203 + i * 73, 598, 56, actions[i].ToUpper(), i == 0))
                {
                    if (i == 0)
                        mode = State.Fight;
                    else if (i == 1)
                        Open(Page.Roster);
                    else if (i == 2)
                        Open(Page.Detail);
                    else if (i == 3)
                        Open(Page.Graphics);
                    else if (i == 4)
                        Play();
                    else if (i == 5)
                        Lobby();
                    else if (i == 6)
                        MainMenu();
                    else
                        Open(Page.Exit);
                    return;
                }

            return;
        }

        if (page == Page.Round)
        {
            RoundBoard();
            return;
        }

        var view = screens.Result;
        Title(page == Page.Roster ? GameText.Roster.Get(matchOptions.en) : page == Page.Report ? GameText.SimulationReport.Get(matchOptions.en) : GameText.Results2.Get(matchOptions.en));
        Panel(56, 143, 1488, 636);
        Left(86, 166, 1350, view.Header, 27, gold);
        if (page == Page.Roster)
        {
            ObserverTable(view.Observers);
            return;
        }

        if (page == Page.Report)
        {
            if (widgets.Button(1118, 164, 376, 46, orders ? GameText.Results.Get(matchOptions.en) : GameText.NpcTactics.Get(matchOptions.en)))
                orders = !orders;
            Left(756, 166, 320, view.Series, 19, dim);
        }

        if (page == Page.Report && orders)
            ObserverTable(view.Observers);
        else
            view.Scores.Draw();

        if (Online)
        {
            if (Server)
            {
                if (widgets.Button(1060, 828, 484, 52, GameText.Lobby3.Get(matchOptions.en), true))
                    net.Return();
            }
            else
            {
                if (Time.unscaledTime >= statusUntil)
                    Left(280, 830, 900, matchOptions.en ? "Waiting for the host to return everyone to the lobby" :
                         "Čeká se, až hostitel vrátí všechny do místnosti", 20, cyan);
                if (widgets.Button(1200, 828, 344, 52, GameText.Disconnect.Get(matchOptions.en)))
                {
                    ExitRoom();
                    GUIUtility.ExitGUI();
                }
            }
            return;
        }

        if (mode == State.End)
        {
            if (widgets.Button(345, 828, 300, 52, GameText.MainMenu.Get(matchOptions.en)))
                MainMenu();
            if (widgets.Button(655, 828, 300, 52, GameText.Lobby4.Get(matchOptions.en)))
                Lobby();
            if (widgets.Button(965, 828, 280, 52, GameText.NewMap.Get(matchOptions.en)))
            {
                Roll();
                Play();
            }

            if (widgets.Button(1255, 828, 289, 52, GameText.Rematch.Get(matchOptions.en), true))
            {
                DrawPlanet();
                Play();
            }
        }
    }
}
