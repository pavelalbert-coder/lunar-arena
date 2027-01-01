using Lunar.Matches;
using Lunar.Interface;
using Lunar.Simulation;

public partial class LunarArena
{
    private sealed class ScreenFlow
    {
        private readonly LunarArena arena;
        internal Page Current { get; private set; } = Page.Home;
        internal ResultView Result { get; private set; }

        internal ScreenFlow(LunarArena arena) => this.arena = arena;

        private void SetPage(Page page)
        {
            Current = page;
            Result = page == Page.Detail || page == Page.Roster || page == Page.Results || page == Page.Report
                ? new ResultView(arena, page) : null;
        }

        internal void Open(Page p)
        {
            if (!MenuNavigation.IsSettings(p)) arena.settingsEdit = null;
            else if (!MenuNavigation.IsSettings(Current)) arena.settingsEdit = new SettingsEdit(arena);
            if (Current == Page.History && p != Page.History) System.Array.Clear(arena.historyRows,0,arena.historyRows.Length);
            if (p == Page.Stats && !MenuNavigation.IsStats(Current)) arena.BeginStats();
            if (p == Page.Hangar && Current != Page.Compare)
                arena.selected = (int)TankModel.Swift;
            if (arena.data.users.Count == 0 && p == Page.Home) p = Page.Profiles;
            if (p == Page.Profiles && !(Current == Page.Exit && arena.data.users.Count == 0 && arena.draft != null)) arena.BeginProfiles();
            if (Current == Page.Audio && p != Current) arena.sound.StopPreview();
            if (MenuNavigation.IsSettings(p))
            {
                arena.settingFocus = 0;
                arena.widgets.StartSettingsTab();
            }
            if (p != Page.Profiles) arena.profileFromRoom = arena.lostWhileEditing = false;
            if (p == Page.Host)
            {
                arena.hostRoom = arena.preferences.room;
                arena.hostPort = arena.preferences.port;
                arena.listRoom = arena.preferences.visible;
            }
            SetPage(p);
            arena.selectedMode = p == Page.Local && !arena.CanStart(2) ? 1 : 0;
            arena.widgets.ResetFocus();
            arena.bind = -1;
        }

        internal void MainMenu()
        {
            arena.mode = State.Hangar;
            arena.StopLan();
            arena.RestoreLocal();
            Open(arena.data.users.Count == 0 ? Page.Profiles : Page.Home);
            arena.Save();
        }

        internal void Lobby()
        {
            if (!arena.Online && arena.mode != State.Hangar) arena.DrawPlanet();
            arena.mode = State.Hangar;
            Open(arena.matchOptions.local == 0 ? Page.Simulation : Page.Room);
            arena.mapView.Invalidate();
        }

        internal void Pause()
        {
            arena.mode = State.Paused;
            Open(Page.Pause);
        }

        internal void Play()
        {
            if (!arena.Online && !arena.CanStart(arena.matchOptions.local)) return;
            if (arena.matchOptions.local > 0) arena.ApplyProfiles();
            arena.Save();
            arena.Begin();
            SetPage(arena.matchOptions.local == 0 ? Page.Watch : Page.Battle);
            arena.widgets.CancelActivation();
        }

        internal void ContinueRound()
        {
            if (!arena.Finished)
            {
                arena.NextRound();
                SetPage(arena.matchOptions.local == 0 ? Page.Watch : Page.Battle);
                arena.mapView.Invalidate();
            }
            else
                Open(arena.matchOptions.local == 0 ? Page.Report : Page.Results);
        }

        internal void Back()
        {
            if (Current == Page.Exit && arena.data.users.Count == 0) { Open(Page.Profiles); return; }
            if (Current == Page.Profiles && arena.ProfileBack()) return;
            if (Current == Page.Profiles) { arena.LeaveEditor(); return; }
            if (arena.bind >= 0)
            {
                arena.bind = -1;
                return;
            }

            if (Current == Page.Waiting)
            {
                arena.ExitRoom();
                return;
            }

            if (arena.Online && arena.mode == State.End)
            {
                // Guests can review the last round without changing the shared match state.
                if (Current == Page.Results && !arena.Server)
                    Open(Page.Round);
                else
                    arena.NetworkContinue();
                return;
            }

            if (MenuNavigation.IsSettings(Current))
            {
                if (arena.EditChanged) arena.AskChanges(Back);
                else Open(arena.mode == State.Paused ? Page.Pause : Page.Home);
                return;
            }
            if (arena.mode == State.End)
            {
                if (Current == Page.Round)
                    ContinueRound();
                else
                    Lobby();
                return;
            }

            if (arena.mode == State.Paused)
            {
                if (Current == Page.Pause)
                    arena.mode = State.Fight;
                else
                    Open(Page.Pause);
                return;
            }

            switch (Current)
            {
                case Page.Rules:
                case Page.Map:
                case Page.Bots:
                    Lobby();
                    return;
                case Page.Room when arena.Online:
                    arena.ExitRoom();
                    return;
            }

            Page target = MenuNavigation.Parent(Current);
            if (target == Page.Home) MainMenu();
            else Open(target);
        }
    }
}
