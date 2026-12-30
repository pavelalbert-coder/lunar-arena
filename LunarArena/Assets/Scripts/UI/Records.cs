using Lunar.Matches;
using Lunar.Interface;
using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Simulation;
using static Lunar.Interface.ArenaUi;
using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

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

    private MatchLog Snapshot(bool live) =>
        match.Snapshot(duel, matchOptions, live, System.DateTime.Now.ToString("dd.MM.yyyy  HH:mm"));

    private void Record()
    {
        var game = Snapshot(false);
        var owners = Online ? localCopy.names : matchOptions.names;
        for (int i = 0; i < Here; i++)
            data.Record(owners[i], game, MyTank(i), Online);
        Save();
    }

    private bool orders;

    private void RoundBoard()
    {
        bool en = matchOptions.en;
        float y = Scoreboard.DrawRound(match, duel, hud, Online, en);
        SkipHint(y);
        if (RoundButton(y+37))
        {
            if (Online) NetworkContinue();
            else ContinueRound();
            return;
        }
        if (Online && !Finished && widgets.Button(508,y+110,584,46,Server ? GameText.Lobby3.Get(en) : GameText.Disconnect.Get(en)))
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

        MatchLog match = Snapshot(mode == State.Paused);
        Title(page == Page.Roster ? GameText.Roster.Get(matchOptions.en) : page == Page.Report ? GameText.SimulationReport.Get(matchOptions.en) : GameText.Results2.Get(matchOptions.en));
        Panel(56, 143, 1488, 636);
        Left(86, 166, 1350, (string.IsNullOrEmpty(match.planet) ? "TYCHO" : match.planet) + "    /    A   " + match.a + " : " + match.b + "   B", 27, gold);
        if (page == Page.Roster)
        {
            ObserverTable(true);
            return;
        }

        if (page == Page.Report)
        {
            if (widgets.Button(1118, 164, 376, 46, orders ? GameText.Results.Get(matchOptions.en) : GameText.NpcTactics.Get(matchOptions.en)))
                orders = !orders;
            Left(756, 166, 320, GameText.Series.Get(matchOptions.en) + "   " + series[0] + " : " + series[1], 19, dim);
        }

        if (page == Page.Report && orders)
            ObserverTable(false);
        else if (match.points != null && match.rebounds != null)
            Scoreboard.DrawFinal(match, matchOptions.en);
        else
        {
            string[] heads = GameText.PlayerTeamTankKillsDamageAccuracyDeaths.Get(matchOptions.en);
            for (int j = 0; j < 7; j++)
                Left(86 + j * 205, 224, 198, heads[j], 17, dim);
            for (int i = 0; i < match.names.Length; i++)
            {
                var cells = new[]{match.names[i], match.sides[i] == 0 ? "A" : "B", Duel.Names[match.models[i]], match.kills[i].ToString(), match.damage[i].ToString(), Ratio(match.hits[i], match.shots[i]), match.deaths[i].ToString()};
                for (int j = 0; j < 7; j++)
                    Left(86 + j * 205, 284 + 58 * i, 198, cells[j], 19, j == 1 ? cyan : paper);
            }
        }

        if (Online)
        {
            if (Server)
            {
                if (widgets.Button(1060, 828, 484, 52, GameText.Lobby3.Get(matchOptions.en), true))
                    net.Return();
            }
            else
                Left(490, 830, 1030, matchOptions.en ? "Waiting for host to return everyone to the lobby" :
                     "Po návratu hostitele se všichni vrátíte do místnosti", 20, cyan);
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
