using Lunar.Matches;
using Lunar.Interface;
using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Simulation;
using Lunar.Storage;
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
using System.Collections;
using UnityEngine;

namespace Lunar.Diagnostics
{
    internal sealed class UiCapture
    {
        private readonly IBattleView battleView;
        private readonly IMenuHost menuHost;
        private readonly IMatchHost matchHost;
        private readonly IAudioHost audioHost;

        internal UiCapture(IBattleView battleView, IMenuHost menuHost, IMatchHost matchHost, IAudioHost audioHost)
        {
            this.battleView = battleView;
            this.menuHost = menuHost;
            this.matchHost = matchHost;
            this.audioHost = audioHost;
        }

        private static void EndUiCheck(bool passed)
        {
            if (passed)
                Debug.Log("UI CHECK OK");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(passed ? 0 : 1);
#endif
        }

        // A paused or finished fixture cannot provide a battle screenshot.
        // Fail explicitly instead of resuming play or accepting a different bomb.
        private static string BombCheckError(State mode, bool resolving, Duel.Bomb tracked,
            Duel.Bomb bomb, int digit, float waited, float advanced)
        {
            if (mode == State.Paused) return "game paused";
            if (mode != State.Fight) return "battle ended";
            if (tracked != null && tracked != bomb) return "original bomb gone";
            if (bomb == null && resolving) return "round resolving before spawn";
            if (bomb != null && bomb.eta <= 0 && bomb.remaining <= digit - 1)
                return "countdown digit missed";
            if (waited < 9f) return null;
            if (advanced <= 0) return "simulation did not advance";
            if (bomb == null) return "spawn timeout";
            return bomb.eta > 0 ? "landing timeout" : "countdown timeout";
        }

        internal IEnumerator CheckUi()
        {
            string folder = "UI-" + System.Guid.NewGuid().ToString("N");
#if UNITY_EDITOR
            folder = System.IO.Path.Combine("Library", folder);
#endif
            var output = System.IO.Directory.CreateDirectory(folder);
            Debug.Log("UI check " + output.FullName);
            menuHost.Data = new Store();
            menuHost.Data.users.Add(new Profile { name = "Nova", model = 1 });
            menuHost.Data.users.Add(new Profile { name = "MoonWalker42", color = 4, model = 3, pattern = 1, icon = 6 });
            menuHost.Data.users.Add(new Profile { name = "Martin", color = 1, model = 4, icon = 3 });
            menuHost.Data.users.Add(new Profile { name = "Eva", color = 2, model = 2, icon = 5 });
            menuHost.Data.NormalizeSeats(matchHost.MatchOptions.names);
            // Only the isolated screenshot fixture uses sample results.
            for (int j = 0; j < 42; j++)
            {
                int kills = (j*7)%11;
                var result = new ProfileResult { date = new System.DateTime(2026,12,1,18,0,0).AddHours(j*3).ToString("dd.MM.yyyy  HH:mm"),
                    model = (j/3)%5, won = (j*3)%5, lost = 4-(j*3)%5, rounds = 4, side = j%2,
                    planet = PlanetDeck.Name(j%PlanetDeck.Count), pve = j%3 == 0, online = j%4 < 2,
                    kills = kills, deaths = j%5, points = kills*135+30, damage = kills*84+105,
                    hits = kills*2+5, shots = kills*4+12, rebounds = j%3, scored = true };
                menuHost.Data.users[0].stats.Add(result);
                if (j%3 == 0) menuHost.Data.users[1].stats.Add(result);
                if (j%2 == 0) menuHost.Data.users[2].stats.Add(result);
            }
            menuHost.Open(Page.Home);
            float start = Time.realtimeSinceStartup;
            while (!menuHost.Widgets.HasPaintedButtons && Time.realtimeSinceStartup-start < 8) yield return null;
            yield return new WaitForSecondsRealtime(.35f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Home.png"));
            yield return new WaitForSecondsRealtime(.25f);
            if (!menuHost.Widgets.HasPaintedButtons)
            {
                Debug.LogError("UI CHECK FAILED: No rendered menu. Use a visible Game view or a visible Windows player.");
                EndUiCheck(false);
                yield break;
            }
            menuHost.Widgets.Activate();
            yield return new WaitForSecondsRealtime(.35f);
            if (menuHost.Page != Page.Local || matchHost.Mode != State.Hangar)
            {
                Debug.LogError("HOME CHECK FAILED");
                EndUiCheck(false);
                yield break;
            }
            Debug.Log("HOME CHECK OK");
            menuHost.Selected = (int)TankModel.Titan;
            menuHost.ShowRoomExamples();
            matchHost.MatchOptions.model = new[]{3,4,0,1,2,3,4,0};
            foreach (Page screen in new[] { Page.Local, Page.LAN, Page.Host, Page.Browse, Page.IP,
                                            Page.Hangar, Page.Compare, Page.Profiles, Page.Stats, Page.TankStats, Page.History,
                                            Page.Graphics, Page.Audio, Page.Keys, Page.Game, Page.Network, Page.Language, Page.Defaults,
                                            Page.Room, Page.Rules, Page.Map, Page.Battle })
            {
                if (screen == Page.Room)
                {
                    matchHost.MatchOptions.local = 2;
                    matchHost.MatchOptions.bots = 6;
                    matchHost.Lobby();
                    menuHost.EditSeat(1);
                    if (menuHost.Draft.name != matchHost.MatchOptions.names[1]) throw new System.Exception("Incorrect local seat");
                    menuHost.Back();
                    if (menuHost.Page != Page.Room) throw new System.Exception("Local room lost");
                    var original = matchHost.MatchOptions;
                    matchHost.MatchOptions = original.Copy();
                    matchHost.MatchOptions.Format(0,8);
                    menuHost.Open(Page.Simulation);
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Simulation.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    menuHost.Open(Page.Bots);
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Bots.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    matchHost.MatchOptions = original;
                }
                if (screen == Page.Rules)
                {
                    matchHost.MatchOptions.roundCount = 4;
                    matchHost.MatchOptions.mines = 2;
                    var settings = matchHost.MatchOptions.Bonuses;
                    settings[0] = new BonusSetting(true,1);
                    settings[1] = new BonusSetting(false,1);
                    settings[2] = new BonusSetting(true,2);
                    settings[MatchOptions.Portals] = new BonusSetting(true,1);
                    settings[MatchOptions.Bombs] = new BonusSetting(true,0);
                }
                if (screen == Page.Battle)
                {
                    matchHost.MatchOptions.bots = 6;
                    matchHost.MatchOptions.style[2] = 7;
                    matchHost.Begin();
                }
                menuHost.Open(screen);
                if (screen == Page.Audio)
                {
                    foreach (var channel in new[] { Bus.Motors, Bus.Guns, Bus.Explosions })
                    {
                        audioHost.Sound.Preview(channel);
                        yield return new WaitForSecondsRealtime(.2f);
                    }
                }
                yield return new WaitForSecondsRealtime(.35f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-" + screen + ".png"));
                yield return new WaitForSecondsRealtime(.25f);
                if (screen == Page.Keys)
                {
                    // Enter the first player's fire binding through the same buttons as keyboard navigation.
                    int fire = MenuNavigation.Settings.Length + 4;
                    var original = matchHost.MatchOptions.keys[4];
                    menuHost.Widgets.Move(fire);
                    menuHost.Widgets.Activate();
                    yield return new WaitForSecondsRealtime(.25f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-KeysEdit.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    menuHost.Back();
                    if (menuHost.Page != Page.Keys || !menuHost.Widgets.IsFocused(fire) || matchHost.MatchOptions.keys[4] != original)
                        throw new System.InvalidOperationException("Cancelling a binding changed the menu, focus or key");
                    Debug.Log("BINDING CANCEL CHECK OK");
                }
                if (screen == Page.Browse)
                {
                    menuHost.SelectRoomExample();
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Join.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    menuHost.CheckRoomExample();
                    Debug.Log("LAN BROWSER CHECK OK");
                }
                if (screen == Page.IP)
                {
                    menuHost.ShowConnectionTimeout();
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Timeout.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    menuHost.Back();
                    if (menuHost.Page != Page.LAN) throw new System.InvalidOperationException("LAN error navigation failed.");
                }
                if (screen == Page.Game)
                {
                    menuHost.SettingFocus = 2;
                    var tank = battleView.Specs[(int)TankModel.Bastion];
                    foreach (bool charge in new[] { true, false })
                    {
                        float target = charge ? tank.chargeTime * .65f : tank.chargeTime + tank.reload * .65f;
                        float period = tank.chargeTime + tank.reload + .45f;
                        yield return new WaitForSecondsRealtime((period + target - Time.unscaledTime % period) % period);
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, charge ? "Check-Charge.png" : "Check-Reload.png"));
                        yield return new WaitForSecondsRealtime(.25f);
                    }
                }
                if (screen == Page.Profiles)
                {
                    yield return new WaitForSecondsRealtime(1.5f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Rotated.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    menuHost.SelectProfile(1);
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Striped.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    menuHost.SelectProfile(0);
                }
                if (screen == Page.Battle)
                {
                    matchHost.Mode = State.Paused;
                    menuHost.Open(Page.Pause);
                    menuHost.CheckResultViews();
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Pause.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    menuHost.Open(Page.Exit);
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Exit.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    if (menuHost.Page != Page.Exit) throw new System.InvalidOperationException("Exit prompt missing.");
                    menuHost.SimulateSaveFailure = true;
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-ExitSave.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    menuHost.Widgets.Move(1);
                    menuHost.Widgets.Activate();
                    yield return new WaitForSecondsRealtime(.15f);
                    if (menuHost.Page != Page.Exit || !menuHost.Widgets.IsFocused(0))
                        throw new System.InvalidOperationException("Save retry did not return to Cancel.");
                    menuHost.Widgets.Activate();
                    yield return new WaitForSecondsRealtime(.15f);
                    menuHost.SimulateSaveFailure = false;
                    if (menuHost.Page != Page.Pause || matchHost.Mode != State.Paused)
                        throw new System.InvalidOperationException("Exit cancellation did not return to pause.");
                    Debug.Log("EXIT SAVE CHECK OK");
                    menuHost.Back();
                    var duel = battleView.Duel;
                    // Request a drop only in a live round. A pending bomb may still
                    // finish normally while the game resolves the last elimination.
                    if (duel != null && matchHost.Mode == State.Fight && !duel.ResolvingRound && duel.bomb == null)
                        duel.bombClock = 0;

                    Duel.Bomb tracked = duel?.bomb;
                    for (int digit = 3; digit >= 1; digit--)
                    {
                        float started = Time.realtimeSinceStartup;
                        float initialTime = battleView.Match.Elapsed;
                        while (true)
                        {
                            var current = battleView.Duel;
                            var bomb = current?.bomb;
                            float waited = Time.realtimeSinceStartup - started;
                            float elapsed = battleView.Match.Elapsed;
                            bool resolving = current != null && current.ResolvingRound;
                            string error = current == null || current != duel ? "round changed" :
                                BombCheckError(matchHost.Mode, resolving, tracked, bomb, digit, waited, elapsed - initialTime);
                            if (error != null)
                            {
                                Debug.LogError($"UI BOMB FAILED: {error}; digit={digit} mode={matchHost.Mode} " +
                                    $"focus={Application.isFocused} resolving={resolving} winner={current?.winner} " +
                                    $"wait={waited:F2}s simulation={elapsed:F2}s advanced={elapsed-initialTime:F2}s " +
                                    $"enabled={current?.field.bombs} clock={current?.bombClock:F2} present={bomb != null} " +
                                    $"eta={bomb?.eta:F2} remaining={bomb?.remaining:F2}");
                                EndUiCheck(false);
                                yield break;
                            }
                            if (bomb != null)
                            {
                                tracked = bomb;
                                if (bomb.eta <= 0 && bomb.remaining <= digit - .1f)
                                    break;
                            }
                            yield return null;
                        }
                        Debug.Log($"UI BOMB CAPTURE digit={digit} remaining={tracked.remaining:F2} simulation={battleView.Match.Elapsed:F2}");
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Bomb-" + digit + ".png"));
                        yield return new WaitForSecondsRealtime(.25f);
                    }
                    yield return new WaitForSecondsRealtime(1);
                    battleView.Duel.tanks[1].hp = 0;
                    battleView.Duel.tanks[5].hp = 0;
                    yield return new WaitForSecondsRealtime(.25f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Out.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                }
                if (screen == Page.Profiles)
                {
                    menuHost.SelectProfile(3);
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-Unassigned.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    var oldData = menuHost.Data;
                    var oldNames = matchHost.MatchOptions.names;
                    menuHost.Data = new Store();
                    matchHost.MatchOptions.names = new string[2];
                    menuHost.Data.NormalizeSeats(matchHost.MatchOptions.names);
                    menuHost.Open(Page.Home);
                    bool valid = menuHost.Page == Page.Profiles && menuHost.Draft.name == "";
                    menuHost.Back();
                    valid &= menuHost.Page == Page.Profiles && menuHost.Data.users.Count == 0;
                    menuHost.Draft.name = "   ";
                    menuHost.SaveDraft();
                    valid &= menuHost.Page == Page.Profiles && menuHost.Data.users.Count == 0;
                    menuHost.Draft.name = "";
                    menuHost.StatusUntil = 0;
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-FirstProfile.png"));
                    yield return new WaitForSecondsRealtime(.25f);
                    menuHost.Draft.name = "Pilot";
                    menuHost.SaveDraft();
                    valid &= menuHost.Page == Page.Profiles && menuHost.ProfileID == 0 && menuHost.CanStart(1) && !menuHost.CanStart(2);
                    menuHost.Back();
                    valid &= menuHost.Page == Page.Home;
                    menuHost.Data.Assign(matchHost.MatchOptions.names,1,"Pilot");
                    menuHost.Data = SaveRepository.Decode<Store>(JsonUtility.ToJson(menuHost.Data));
                    menuHost.Data.NormalizeSeats(matchHost.MatchOptions.names);
                    valid &= TankInput.Offset(menuHost.Data.Keyboard(0)) == 5;
                    menuHost.StatusUntil = 0;
                    foreach (Page single in new[]{Page.Profiles,Page.Local,Page.Host,Page.IP})
                    {
                        menuHost.Open(single);
                        yield return new WaitForSecondsRealtime(.35f);
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(output.FullName, "Check-One-" + single + ".png"));
                        yield return new WaitForSecondsRealtime(.25f);
                        if (single == Page.Local)
                        {
                            menuHost.Widgets.ActivateCard(0);
                            yield return new WaitForSecondsRealtime(.15f);
                            valid &= menuHost.Page == Page.Local && !menuHost.ModeAvailable(false,0) && menuHost.ModeAvailable(false,1) && !menuHost.ModeAvailable(false,2);
                        }
                    }
                    menuHost.Open(Page.Profiles);
                    menuHost.SelectProfile(-1);
                    menuHost.Draft.name = "Eva";
                    menuHost.SaveDraft();
                    valid &= menuHost.CanStart(2) && matchHost.MatchOptions.names[0] == "Eva" && matchHost.MatchOptions.names[1] == "Pilot";
                    valid &= menuHost.Data.DeleteProfile(matchHost.MatchOptions.names,menuHost.Data.Find(matchHost.MatchOptions.names[0])) &&
                             menuHost.Data.Keyboard(0) == 1 && matchHost.MatchOptions.names[0] == "Pilot";
                    valid &= menuHost.Data.DeleteProfile(matchHost.MatchOptions.names,0) && !menuHost.CanStart(1);
                    menuHost.BeginProfiles();
                    menuHost.Back();
                    valid &= menuHost.Page == Page.Profiles && menuHost.ProfileID == -1;
                    if (!valid)
                    {
                        Debug.LogError("PROFILE CHECK FAILED");
                        EndUiCheck(false);
                        yield break;
                    }
                    Debug.Log("PROFILE CHECK OK");
                    menuHost.StatusUntil = 0;
                    menuHost.Data = oldData;
                    matchHost.MatchOptions.names = oldNames;
                    matchHost.MatchOptions.model = new[]{3,4,0,1,2,3,4,0};
                }
            }
            EndUiCheck(true);
        }
    }
}
#endif
