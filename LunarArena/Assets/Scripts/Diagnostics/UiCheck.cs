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

        private static void Require(bool condition, string detail)
        {
            if (condition) return;
            Debug.LogError("UI CHECK FAILED: " + detail);
            EndUiCheck(false);
            throw new System.InvalidOperationException(detail);
        }

        private static IEnumerator Capture(string directory, string name, float before = .25f, float after = .2f)
        {
            yield return new WaitForSecondsRealtime(before);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(directory, "Check-" + name + ".png"));
            yield return new WaitForSecondsRealtime(after);
        }

        private IEnumerator ChoosePrompt(int index)
        {
            // Let the new card register its own controls before sending a keyboard command.
            yield return new WaitForSecondsRealtime(.15f);
            Require(menuHost.PromptOpen, "Expected a decision card.");
            menuHost.Widgets.ResetFocus();
            menuHost.Widgets.Move(index);
            Require(menuHost.Widgets.IsFocused(index), "Missing decision card action " + index);
            menuHost.Widgets.Activate();
            yield return new WaitForSecondsRealtime(.15f);
        }

        private IEnumerator PressSave()
        {
            // Save is the last focusable action for existing profiles and settings.
            yield return new WaitForSecondsRealtime(.15f);
            Require(menuHost.CanSave && !menuHost.PromptOpen, "Save should be available.");
            menuHost.Widgets.ResetFocus();
            menuHost.Widgets.Move(-1);
            menuHost.Widgets.Activate();
            yield return new WaitForSecondsRealtime(.15f);
        }

        private IEnumerator CheckLocalAddress(Page screen)
        {
            // Use the fixture address and the same logical hit targets as a real click.
            bool host = screen == Page.Host;
            menuHost.Click(host ? 650 : 1460, host ? 498 : 461);
            yield return new WaitForSecondsRealtime(.15f);
            Require(menuHost.TakeCopiedIp() == null, "A label or port copied an address.");
            menuHost.Click(host ? 1000 : 1460, host ? 498 : 409);
            yield return new WaitForSecondsRealtime(.15f);
            Require(menuHost.TakeCopiedIp() == "192.0.2.10" && menuHost.Page == screen && !menuHost.Dirty,
                "Copying the local address failed or changed the form on " + screen);
            menuHost.StatusUntil = 0;
        }

        private static void CheckReleaseData()
        {
            const string sample = "{\"tag_name\":\"v1.10.0\",\"draft\":false,\"prerelease\":false}";
            var version = ReleaseCheck.Parse(sample);
            Require(ReleaseCheck.IsNewer(version, "1.9.9") && !ReleaseCheck.IsNewer(version, "1.10.0") &&
                !ReleaseCheck.IsNewer(version, "2.0.0"), "Update versions must compare numerically.");
            foreach (string invalid in new[] { "v1.10.0-rc1", "v1.10.0.1", "v1.10", "v1.10.0/other", "1.10.0" })
                Require(ReleaseCheck.Parse(sample.Replace("v1.10.0", invalid)) == null, "Invalid release tag accepted.");
            Require(ReleaseCheck.Parse(sample.Replace("draft\":false", "draft\":true")) == null &&
                ReleaseCheck.Parse(sample.Replace("prerelease\":false", "prerelease\":true")) == null &&
                ReleaseCheck.Parse("{\"tag_name\":\"v1.10.0\"}") == null &&
                ReleaseCheck.Parse("not JSON") == null, "Unsafe release response accepted.");
            string cache = ReleaseCheck.Cache(100, version);
            Require(ReleaseCheck.TryCached(cache, 86499, out var saved) && saved == version &&
                !ReleaseCheck.TryCached(cache, 86500, out _) && !ReleaseCheck.TryCached(cache, 99, out _) &&
                !ReleaseCheck.TryCached("100|v9.9.9/other", 101, out _) &&
                ReleaseCheck.TryCached(ReleaseCheck.Cache(100, null), 101, out var offline) && offline == null,
                "Invalid update cache or retry interval.");
        }

        private IEnumerator CheckUpdates(string directory)
        {
            CheckReleaseData();
            var original = audioHost.Preferences.Copy();
            Require(!original.manualUpdatesOnly && !menuHost.Dirty && !menuHost.UpdateAvailable &&
                !menuHost.UpdateFailed && string.IsNullOrEmpty(menuHost.OpenedRelease),
                "The isolated player did not start with the default update settings.");

            // Both the response and the destination are isolated from the network and browser.
            menuHost.SetReleaseFixture(null);
            menuHost.Click(680, 740);
            yield return new WaitForSecondsRealtime(.15f);
            Require(menuHost.UpdateFailed && !menuHost.UpdateAvailable && !menuHost.PromptOpen &&
                !menuHost.Dirty && !menuHost.CanSave, "A failed update check affected settings or offered a release.");

            menuHost.Click(690, 668);
            yield return new WaitForSecondsRealtime(.15f);
            Require(audioHost.Preferences.manualUpdatesOnly && menuHost.CanSave, "Manual updates did not enable saving.");
            menuHost.Back();
            yield return ChoosePrompt(1);
            Require(menuHost.Page == Page.Home && audioHost.Preferences.Matches(original),
                "Discard left the update preference changed.");

            menuHost.Open(Page.Network);
            menuHost.Click(690, 668);
            yield return PressSave();
            menuHost.Back();
            Require(menuHost.Page == Page.Home && !menuHost.PromptOpen, "Saved update settings prompted again.");
            menuHost.Open(Page.Network);
            Require(audioHost.Preferences.manualUpdatesOnly && !menuHost.Dirty,
                "Manual update mode did not survive reopening settings.");
            menuHost.SetReleaseFixture("v9.9.9");
            menuHost.Click(680, 740);
            yield return new WaitForSecondsRealtime(.15f);
            Require(menuHost.UpdateAvailable && !menuHost.UpdateFailed && !menuHost.Dirty && !menuHost.CanSave &&
                string.IsNullOrEmpty(menuHost.OpenedRelease), "A manual check did not report the new release cleanly.");
            menuHost.SettingFocus = 4;
            yield return Capture(directory, "NetworkUpdate");
            menuHost.Back();
            Require(menuHost.Page == Page.Home && menuHost.UpdateAvailable && !menuHost.PromptOpen,
                "The home screen lost the available release.");
            yield return Capture(directory, "HomeUpdate");
            menuHost.Click(360, 870);
            yield return new WaitForSecondsRealtime(.15f);
            Require(menuHost.OpenedRelease == "https://github.com/pavelalbert-coder/lunar-arena/releases/tag/v9.9.9" &&
                menuHost.Page == Page.Home, "The release link targeted an unexpected destination.");

            menuHost.ResetReleaseFixture();
            menuHost.Open(Page.Defaults);
            menuHost.Click(510, 386);
            yield return new WaitForSecondsRealtime(.15f);
            Require(menuHost.Page == Page.Graphics && !audioHost.Preferences.manualUpdatesOnly &&
                menuHost.CanSave, "Reset did not stage startup checks.");
            menuHost.Back();
            yield return ChoosePrompt(1);
            Require(audioHost.Preferences.manualUpdatesOnly, "Discarding reset lost manual checks.");
            menuHost.Open(Page.Network);
            menuHost.Click(690, 668);
            yield return PressSave();
            Require(menuHost.Page == Page.Network && !menuHost.UpdateAvailable && !menuHost.UpdateFailed &&
                string.IsNullOrEmpty(menuHost.OpenedRelease) && audioHost.Preferences.Matches(original) &&
                !menuHost.Dirty && !menuHost.CanSave, "The update check left temporary state behind.");
            Debug.Log("UPDATE UI CHECK OK");
        }

        private IEnumerator CheckHangar()
        {
            menuHost.Click(1400, 728);
            yield return new WaitForSecondsRealtime(.2f);
            Require(menuHost.Page == Page.Hangar && menuHost.Selected == (int)TankModel.Titan,
                "Viewing a comparison card lost its tank.");
            menuHost.Back();
            menuHost.Open(Page.Hangar);
            Require(menuHost.Selected == (int)TankModel.Swift, "A fresh hangar visit kept the previous tank.");
        }

        private IEnumerator CheckProfileEditing(string directory)
        {
            string original = menuHost.Draft.name;
            Require(!menuHost.Dirty && !menuHost.CanSave && !menuHost.ReadOnly && !menuHost.PromptOpen,
                "Unchanged profile should not have a save action.");
            int originalColor = menuHost.Draft.color;
            menuHost.Draft.color = (originalColor + 1) % 8;
            menuHost.Back();
            yield return new WaitForSecondsRealtime(.15f);
            Require(menuHost.PromptOpen && menuHost.CanSave, "A color-only change did not open the save prompt.");
            menuHost.Click(511, 516);
            yield return new WaitForSecondsRealtime(.15f);
            Require(!menuHost.PromptOpen && menuHost.Dirty && menuHost.Draft.color != originalColor,
                "Back from a color-only change lost the draft.");
            menuHost.Draft.color = originalColor;
            menuHost.Draft.name = "Nova II";
            Require(menuHost.Dirty && menuHost.CanSave, "Profile edit did not enable saving.");
            yield return Capture(directory, "ProfileChanged");
            menuHost.Draft.name = original;
            Require(!menuHost.Dirty && !menuHost.CanSave, "Restoring the original name did not cancel the edit.");
            menuHost.Draft.name = "Nova II";
            menuHost.Back();
            yield return Capture(directory, "ProfileLeave");
            yield return ChoosePrompt(0);
            Require(menuHost.Page == Page.Profiles && !menuHost.PromptOpen && menuHost.Draft.name == "Nova II",
                "Cancelling the profile prompt lost the draft.");
            menuHost.RequestExit();
            yield return Capture(directory, "ExitSave");
            yield return ChoosePrompt(0);
            Require(!menuHost.PromptOpen && menuHost.Dirty && menuHost.Data.Find("Nova II") < 0,
                "A cancelled window close should keep the draft separate.");
            Debug.Log("EXIT SAVE CHECK OK");

            menuHost.SimulateSaveFailure = true;
            menuHost.SaveChanges();
            yield return Capture(directory, "ProfileFailure");
            for (int attempt = 0; attempt < 3; attempt++)
            {
                yield return ChoosePrompt(1);
                Require(menuHost.PromptOpen && menuHost.ReadOnly && menuHost.Dirty &&
                    menuHost.Draft.name == "Nova II" && menuHost.Data.Find(original) >= 0,
                    "A failed retry lost the previous profile or draft.");
            }
            menuHost.SimulateSaveFailure = false;
            yield return ChoosePrompt(1);
            Require(!menuHost.ReadOnly && !menuHost.Dirty && !menuHost.CanSave && !menuHost.PromptOpen &&
                menuHost.Page == Page.Profiles && menuHost.Data.Find("Nova II") == 0,
                "Retry did not commit the profile in place.");
            menuHost.Draft.name = original;
            yield return PressSave();
            Require(!menuHost.Dirty && !menuHost.CanSave && menuHost.Data.Find(original) == 0,
                "Direct profile save did not clear the edit.");
            menuHost.Draft.name = "Click";
            menuHost.Click(1419, 852);
            yield return new WaitForSecondsRealtime(.2f);
            Require(!menuHost.Dirty && menuHost.Data.Find("Click") == 0, "Mouse did not save the profile.");
            menuHost.Draft.name = original;
            yield return PressSave();
            menuHost.Draft.name = "Discard";
            menuHost.Click(200, 417);
            yield return ChoosePrompt(1);
            Require(menuHost.Draft.name == menuHost.Data.users[1].name && !menuHost.Dirty &&
                menuHost.Data.Find(original) == 0, "Switching profiles did not discard only the selected draft.");
            menuHost.SelectProfile(0);
            Debug.Log("PROFILE EDIT AND RETRY CHECK OK");

            menuHost.Back();
            menuHost.SimulateBusy = true;
            yield return Capture(directory, "Busy");
            yield return ChoosePrompt(0);
            menuHost.Open(Page.Profiles);
            menuHost.Draft.name = "ReadOnly";
            yield return Capture(directory, "ReadOnly");
            Require(!menuHost.PromptOpen && menuHost.ReadOnly && menuHost.Dirty && !menuHost.CanSave,
                "Editing in a second window enabled saving.");
            menuHost.Click(1419, 852);
            yield return new WaitForSecondsRealtime(.2f);
            Require(menuHost.Dirty && !menuHost.PromptOpen && menuHost.Data.Find("ReadOnly") < 0,
                "A click on a disabled save action changed the profile.");
            menuHost.Back();
            yield return Capture(directory, "ReadOnlyLeave");
            yield return ChoosePrompt(1);
            Require(menuHost.Page == Page.Home && menuHost.ReadOnly && menuHost.Data.Find("ReadOnly") < 0 &&
                menuHost.Data.Find(original) == 0, "Read-only discard committed a profile.");
            menuHost.Open(Page.Game);
            bool health = matchHost.MatchOptions.health;
            matchHost.MatchOptions.health = !health;
            menuHost.SaveChanges();
            Require(menuHost.Dirty && !menuHost.CanSave && !menuHost.PromptOpen,
                "A read-only settings edit allowed a save.");
            menuHost.Back();
            yield return ChoosePrompt(1);
            Require(menuHost.Page == Page.Home && menuHost.ReadOnly && matchHost.MatchOptions.health == health,
                "Discarding read-only settings did not restore the HUD.");
            menuHost.SimulateBusy = false;
            menuHost.Open(Page.Profiles);
            menuHost.Draft.name = "ReadOnly";
            menuHost.SimulateSaveFailure = true;
            menuHost.SaveChanges();
            yield return ChoosePrompt(0);
            Require(menuHost.ReadOnly && !menuHost.CanSave && !menuHost.PromptOpen &&
                menuHost.Draft.name == "ReadOnly", "Continuing without saving did not keep the draft read-only.");
            menuHost.SimulateBusy = false;
            menuHost.SelectProfile(0);
            Debug.Log("READ ONLY PROFILE CHECK OK");
            menuHost.EditSeat(0);
            menuHost.Draft.name = "Disconnect";
            menuHost.Back();
            menuHost.ShowConnectionTimeout();
            yield return null;
            Require(menuHost.Page == Page.Profiles && menuHost.PromptOpen && menuHost.Dirty &&
                menuHost.Draft.name == "Disconnect", "A disconnect interrupted an edit.");
            yield return ChoosePrompt(1);
            Require(menuHost.Page == Page.Lost && menuHost.Data.Find(original) == 0,
                "The pending disconnect was lost after discarding an edit.");
            menuHost.Open(Page.Profiles);
        }

        private IEnumerator CheckFirstProfile(string directory)
        {
            menuHost.SimulateBusy = true;
            yield return ChoosePrompt(1);
            Require(menuHost.PromptOpen && !menuHost.CanStart(1) && menuHost.ReadOnly,
                "An empty locked slot allowed play.");
            menuHost.SimulateBusy = false;
            menuHost.Draft.name = "Pilot";
            menuHost.SimulateSaveFailure = true;
            menuHost.SaveDraft();
            yield return Capture(directory, "FirstProfileFailure");
            for (int attempt = 0; attempt < 3; attempt++)
            {
                yield return ChoosePrompt(1);
                Require(menuHost.PromptOpen && menuHost.Page == Page.Profiles && menuHost.ReadOnly &&
                    !menuHost.CanStart(1) && !menuHost.CanStart(0) && menuHost.Draft.name == "Pilot", "An unsaved first profile could enter play.");
            }
            menuHost.Back();
            yield return ChoosePrompt(0);
            Require(menuHost.PromptOpen && !menuHost.CanStart(1), "Esc bypassed the first profile gate.");
            menuHost.SimulateSaveFailure = false;
            yield return ChoosePrompt(1);
            Require(!menuHost.PromptOpen && !menuHost.ReadOnly && menuHost.CanStart(1) &&
                menuHost.Data.users.Count == 1 && menuHost.Data.Find("Pilot") == 0,
                "First profile retry did not persist exactly one profile.");
            Debug.Log("FIRST PROFILE GATE CHECK OK");
        }

        private IEnumerator CheckSettingsEditing(string directory)
        {
            var original = audioHost.Preferences.Copy();
            bool english = matchHost.MatchOptions.en;
            var fire = matchHost.MatchOptions.keys[4];
            Require(!menuHost.Dirty && !menuHost.CanSave, "Settings opened dirty.");
            audioHost.Preferences.fps = original.fps == 0 ? 1 : 0;
            menuHost.SettingFocus = 5;
            yield return Capture(directory, "SettingsChanged");
            Require(menuHost.Dirty && menuHost.CanSave, "Frame limit did not enable saving.");
            menuHost.Back();
            yield return Capture(directory, "SettingsLeave");
            yield return ChoosePrompt(0);
            Require(menuHost.Page == Page.Graphics && menuHost.Dirty, "Cancel lost the frame limit.");
            audioHost.Preferences.fps = original.fps;
            Require(!menuHost.Dirty && !menuHost.CanSave, "Restoring the frame limit did not cancel the edit.");
            audioHost.Preferences.volumes[0] = original.volumes[0] == 50 ? 49 : 50;
            menuHost.Open(Page.Network);
            audioHost.Preferences.room = " ";
            Require(menuHost.Dirty && !menuHost.CanSave, "An empty room name could be saved.");
            audioHost.Preferences.room = "Edited room";
            audioHost.Preferences.port = "65536";
            Require(!menuHost.CanSave, "An invalid port could be saved.");
            audioHost.Preferences.port = original.port;
            Require(menuHost.Dirty && !menuHost.PromptOpen && menuHost.CanSave, "Tab change lost pending edits.");
            menuHost.Back();
            yield return ChoosePrompt(0);
            Require(menuHost.Page == Page.Network && menuHost.Dirty && audioHost.Preferences.room == "Edited room",
                "Cancel did not preserve the settings editor.");
            matchHost.MatchOptions.en = !english;
            matchHost.MatchOptions.keys[4] = KeyCode.F11;
            menuHost.Back();
            yield return ChoosePrompt(1);
            Require(menuHost.Page == Page.Home && !menuHost.PromptOpen && audioHost.Preferences.Matches(original) &&
                matchHost.MatchOptions.en == english && matchHost.MatchOptions.keys[4] == fire,
                "Discard left settings, language or control changes behind.");
            Debug.Log("SETTINGS DRAFT CHECK OK");
        }

        private IEnumerator CheckPausedTyping()
        {
            menuHost.Open(Page.Network);
            bool before = audioHost.Muted;
            string room = audioHost.Preferences.room;
            audioHost.Preferences.room = "";
            menuHost.Widgets.TestFocusNextInput = true;
            yield return new WaitForSecondsRealtime(.2f);
            Require(matchHost.Mode == State.Paused && menuHost.Widgets.Editing, "Room input did not gain keyboard focus.");
            audioHost.MuteShortcut();
            menuHost.Widgets.TestKey = new Event { type = EventType.KeyDown, keyCode = KeyCode.M, character = 'm' };
            yield return new WaitForSecondsRealtime(.2f);
            Require(audioHost.Preferences.room == "m" && audioHost.Muted == before, "Typing M changed mute or missed the room field.");
            menuHost.Click(350, 743);
            yield return new WaitForSecondsRealtime(.2f);
            Require(!menuHost.Widgets.Editing, "Clicking outside the room field retained keyboard focus.");
            audioHost.MuteShortcut();
            Require(audioHost.Muted != before, "Mute did not resume after leaving the room field.");
            audioHost.MuteShortcut();
            audioHost.Preferences.room = room;
            Require(audioHost.Muted == before && !menuHost.Dirty, "The input check left changes behind.");
            Debug.Log("PAUSE TEXT INPUT CHECK OK");
        }

        private IEnumerator CheckPausedSettings(string directory)
        {
            yield return CheckPausedTyping();
            menuHost.Open(Page.Graphics);
            int previous = audioHost.Preferences.fps;
            if (previous != 1)
            {
                audioHost.Preferences.fps = 1;
                menuHost.SaveChanges();
            }
            for (int attempt = 0; attempt < 2; attempt++)
            {
                menuHost.Open(Page.Graphics);
                audioHost.Preferences.fps = 0;
                menuHost.Open(Page.Defaults);
                Require(!menuHost.PromptOpen && menuHost.CanSave, "Reset tab discarded the pending frame limit.");
                menuHost.Back();
                if (attempt == 0) yield return Capture(directory, "PausedLeave");
                yield return ChoosePrompt(attempt == 0 ? 1 : 2);
                Require(menuHost.Page == Page.Pause && matchHost.Mode == State.Paused && !menuHost.PromptOpen &&
                    audioHost.Preferences.fps == (attempt == 0 ? 1 : 0) &&
                    Application.targetFrameRate == (attempt == 0 ? 60 : 30),
                    "Esc from the reset tab did not discard or apply the pending frame limit.");
            }
            menuHost.Open(Page.Graphics);
            audioHost.Preferences.fps = previous;
            if (menuHost.Dirty) yield return PressSave();
            Require(!menuHost.Dirty && !menuHost.CanSave && menuHost.Page == Page.Graphics,
                "Saving from pause did not keep the clean editor open.");
            menuHost.Back();
            Require(menuHost.Page == Page.Pause && !menuHost.PromptOpen, "Clean settings prompted on return to pause.");
            Debug.Log("PAUSE SETTINGS CHECK OK");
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

        private void PrepareProfiles()
        {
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
        }

        private IEnumerator CheckHome(string directory)
        {
            menuHost.Open(Page.Home);
            float start = Time.realtimeSinceStartup;
            while (!menuHost.Widgets.HasPaintedButtons && Time.realtimeSinceStartup-start < 8) yield return null;
            yield return Capture(directory, "Home", .35f, .25f);
            Require(menuHost.Widgets.HasPaintedButtons, "No rendered menu. Use a visible Game view or a visible Windows player.");
            menuHost.Widgets.Activate();
            yield return new WaitForSecondsRealtime(.35f);
            Require(menuHost.Page == Page.Local && matchHost.Mode == State.Hangar, "Home did not open local play.");
            Debug.Log("HOME CHECK OK");
        }

        private IEnumerator CheckRoomScreens(string directory)
        {
            matchHost.MatchOptions.Format(2, 6);
            matchHost.Lobby();
            menuHost.EditSeat(1);
            if (menuHost.Draft.name != matchHost.MatchOptions.names[1]) throw new System.Exception("Incorrect local seat");
            menuHost.Back();
            if (menuHost.Page != Page.Room) throw new System.Exception("Local room lost");
            var original = matchHost.MatchOptions;
            matchHost.MatchOptions = original.Copy();
            // Show every rank and personality, including the random choices.
            matchHost.MatchOptions.Format(0, GameRules.PersonalityCount + 1);
            for (int i = 0; i < matchHost.MatchOptions.Count; i++)
            {
                matchHost.MatchOptions[i].Style = GameRules.PersonalityAt(i);
                matchHost.MatchOptions[i].Skill = Mathf.Min(i,GameRules.RandomSkill);
            }
            menuHost.Open(Page.Simulation);
            yield return Capture(directory, "Simulation", .35f, .25f);
            menuHost.Open(Page.Bots);
            yield return Capture(directory, "Bots", .35f, .25f);
            matchHost.MatchOptions = original;
        }

        private IEnumerator CheckBindingCancel(string directory)
        {
            // Enter the first player's fire binding through the same buttons as keyboard navigation.
            int fire = 1 + MenuNavigation.Settings.Length + 4;
            var original = matchHost.MatchOptions.keys[4];
            menuHost.Widgets.Move(fire);
            menuHost.Widgets.Activate();
            yield return Capture(directory, "KeysEdit", .25f, .25f);
            menuHost.Back();
            if (menuHost.Page != Page.Keys || !menuHost.Widgets.IsFocused(fire) || matchHost.MatchOptions.keys[4] != original)
                throw new System.InvalidOperationException("Cancelling a binding changed the menu, focus or key");
            Debug.Log("BINDING CANCEL CHECK OK");
        }

        private IEnumerator CheckRoomBrowser(string directory)
        {
            menuHost.Click(1356, 852);
            yield return new WaitForSecondsRealtime(.15f);
            Require(menuHost.Page == Page.Browse, "The browser still links directly to the IP form.");
            menuHost.Back();
            Require(menuHost.Page == Page.LAN, "Back did not return to network play.");
            menuHost.Open(Page.Browse);
            menuHost.SelectRoomExample();
            yield return Capture(directory, "Join", .35f, .25f);
            menuHost.CheckRoomExample();
            Debug.Log("LAN BROWSER CHECK OK");
        }

        private IEnumerator CheckTimeout(string directory)
        {
            menuHost.ShowConnectionTimeout();
            yield return Capture(directory, "Timeout", .35f, .25f);
            menuHost.Back();
            if (menuHost.Page != Page.LAN) throw new System.InvalidOperationException("LAN error navigation failed.");
        }

        private IEnumerator CaptureIndicators(string directory)
        {
            menuHost.SettingFocus = 2;
            var tank = battleView.Specs[(int)TankModel.Bastion];
            foreach (bool charge in new[] { true, false })
            {
                float target = charge ? tank.chargeTime * .65f : tank.chargeTime + tank.reload * .65f;
                float period = tank.chargeTime + tank.reload + .45f;
                yield return new WaitForSecondsRealtime((period + target - Time.unscaledTime % period) % period);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(directory, charge ? "Check-Charge.png" : "Check-Reload.png"));
                yield return new WaitForSecondsRealtime(.25f);
            }
        }

        private IEnumerator CheckProfiles(string directory)
        {
            yield return Capture(directory, "Rotated", 1.5f, .25f);
            menuHost.SelectProfile(1);
            yield return Capture(directory, "Striped", .35f, .25f);
            menuHost.SelectProfile(0);
            yield return CheckProfileEditing(directory);
            menuHost.SelectProfile(3);
            yield return Capture(directory, "Unassigned", .35f, .25f);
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
            yield return Capture(directory, "FirstProfile", .35f, .25f);
            yield return CheckFirstProfile(directory);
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
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(directory, "Check-One-" + single + ".png"));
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
            Require(valid, "Profile creation, assignment or deletion failed.");
            Debug.Log("PROFILE CHECK OK");
            menuHost.StatusUntil = 0;
            menuHost.Data = oldData;
            matchHost.MatchOptions.names = oldNames;
            matchHost.MatchOptions.model = new[]{3,4,0,1,2,3,4,0};
        }

        private IEnumerator CheckPauseAndExit(string directory)
        {
            matchHost.Mode = State.Paused;
            menuHost.Open(Page.Pause);
            menuHost.CheckResultViews();
            yield return Capture(directory, "Pause", .35f, .25f);
            yield return CheckPausedSettings(directory);
            menuHost.Open(Page.Exit);
            yield return Capture(directory, "Exit", .35f, .25f);
            if (menuHost.Page != Page.Exit) throw new System.InvalidOperationException("Exit prompt missing.");
            menuHost.Widgets.Activate();
            yield return new WaitForSecondsRealtime(.15f);
            if (menuHost.Page != Page.Pause || matchHost.Mode != State.Paused)
                throw new System.InvalidOperationException("Exit cancellation did not return to pause.");
            menuHost.Back();
        }

        private IEnumerator CheckBombCountdown(string directory)
        {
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
                    Require(error == null, $"Bomb countdown: {error}; digit={digit} mode={matchHost.Mode} " +
                            $"focus={Application.isFocused} resolving={resolving} winner={current?.winner} " +
                            $"wait={waited:F2}s simulation={elapsed:F2}s advanced={elapsed-initialTime:F2}s " +
                            $"enabled={current?.field.bombs} clock={current?.bombClock:F2} present={bomb != null} " +
                            $"eta={bomb?.eta:F2} remaining={bomb?.remaining:F2}");
                    if (bomb != null)
                    {
                        tracked = bomb;
                        if (bomb.eta <= 0 && bomb.remaining <= digit - .1f)
                            break;
                    }
                    yield return null;
                }
                Debug.Log($"UI BOMB CAPTURE digit={digit} remaining={tracked.remaining:F2} simulation={battleView.Match.Elapsed:F2}");
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(directory, "Check-Bomb-" + digit + ".png"));
                yield return new WaitForSecondsRealtime(.25f);
            }
            yield return new WaitForSecondsRealtime(1);
            battleView.Duel.tanks[1].hp = 0;
            battleView.Duel.tanks[5].hp = 0;
            yield return Capture(directory, "Out", .25f, .25f);
        }

        private IEnumerator PrepareScreen(Page screen, string directory)
        {
            if (screen == Page.Room) yield return CheckRoomScreens(directory);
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
                matchHost.MatchOptions[2].Style = (int)Personality.Collector;
                matchHost.Begin();
            }
            menuHost.Open(screen);
            if (screen == Page.Hangar)
                Require(menuHost.Selected == (int)TankModel.Swift, "The hangar did not open on Swift.");
            if (MenuNavigation.IsSettings(screen))
                Require(menuHost.SettingFocus == 0, "Settings opened below the first row on " + screen);
            if (screen == Page.Audio)
            {
                foreach (var channel in new[] { Bus.Motors, Bus.Guns, Bus.Explosions })
                {
                    audioHost.Sound.Preview(channel);
                    yield return new WaitForSecondsRealtime(.2f);
                }
            }
        }

        private IEnumerator CheckScreen(Page screen, string directory)
        {
            yield return PrepareScreen(screen, directory);
            yield return Capture(directory, screen.ToString(), .35f, .25f);
            switch (screen)
            {
                case Page.Compare: yield return CheckHangar(); break;
                case Page.Host: yield return CheckLocalAddress(screen); break;
                case Page.Network:
                    yield return CheckLocalAddress(screen);
                    yield return CheckUpdates(directory);
                    break;
                case Page.Graphics: yield return CheckSettingsEditing(directory); break;
                case Page.Keys: yield return CheckBindingCancel(directory); break;
                case Page.Browse: yield return CheckRoomBrowser(directory); break;
                case Page.IP: yield return CheckTimeout(directory); break;
                case Page.Game: yield return CaptureIndicators(directory); break;
                case Page.Profiles: yield return CheckProfiles(directory); break;
                case Page.Battle:
                    yield return CheckPauseAndExit(directory);
                    yield return CheckBombCountdown(directory);
                    break;
            }
        }

        internal IEnumerator CheckUi()
        {
            string folder = "UI-" + System.Guid.NewGuid().ToString("N");
#if UNITY_EDITOR
            folder = System.IO.Path.Combine("Library", folder);
#endif
            var output = System.IO.Directory.CreateDirectory(folder);
            string directory = output.FullName;
            Debug.Log("UI check " + directory);
            PrepareProfiles();
            yield return CheckHome(directory);
            menuHost.Selected = (int)TankModel.Titan;
            menuHost.ShowRoomExamples();
            matchHost.MatchOptions.model = new[]{3,4,0,1,2,3,4,0};
            foreach (Page screen in new[] { Page.Local, Page.LAN, Page.Host, Page.Browse, Page.IP,
                                            Page.Hangar, Page.Compare, Page.Profiles, Page.Stats, Page.TankStats, Page.History,
                                            Page.Graphics, Page.Audio, Page.Keys, Page.Game, Page.Network, Page.Language, Page.Defaults,
                                            Page.Room, Page.Rules, Page.Map, Page.Battle })
                yield return CheckScreen(screen, directory);
            EndUiCheck(true);
        }
    }
}
#endif
