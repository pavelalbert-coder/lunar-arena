using Lunar.Diagnostics;
using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Matches;
using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Simulation;
using Lunar.Sound;
using Lunar.Transport;
using System.IO;
using UnityEngine;
using static Lunar.Transport.LanWire;

public partial class LunarArena
{
    private sealed class DiagnosticHost : IBattleView, ISceneView, IAudioHost, IMenuHost, IMatchHost, INetworkHost
    {
        private readonly LunarArena game;
        internal DiagnosticHost(LunarArena game) => this.game = game;

        public bool Finished => game.Finished;
        public float Now => game.Now;
        public bool Online => game.Online;
        public string Address { get => game.address; set => game.address = value; }
        public PulsePool.Wave Beacon => game.beacon;
        public Colony Colony => game.colony;
        public Store Data { get => game.data; set => game.data = value; }
        public Profile Draft => game.draft;
        public Duel Duel => game.duel;
        public string Failure => game.failure;
        public Moon Ground => game.ground;
        public PeakGuard Guard => game.guard;
        public PulsePool.Wave[] Halos => game.halos;
        public BattleHud Hud => game.hud;
        public MatchOptions LocalCopy { get => game.localCopy; set => game.localCopy = value; }
        public MapPhoto MapView => game.mapView;
        public MatchController Match => game.match;
        public MatchOptions MatchOptions { get => game.matchOptions; set => game.matchOptions = value; }
        public State Mode { get => game.mode; set => game.mode = value; }
        public bool Muted { get => game.muted; set => game.muted = value; }
        public LanSession Net { get => game.net; set => game.net = value; }
        public bool OldRun { get => game.oldRun; set => game.oldRun = value; }
        public Page Page => game.page;
        public UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset Pipeline => game.pipeline;
        public TankPortraits Portraits => game.portraits;
        public Preferences Preferences { get => game.preferences; set => game.preferences = value; }
        public int ProfileID => game.profileID;
        public PulsePool Pulses => game.pulses;
        public int Seats { get => game.seats; set => game.seats = value; }
        public int Selected { get => game.selected; set => game.selected = value; }
        public int SettingFocus { get => game.settingFocus; set => game.settingFocus = value; }
        public Workshop Shop => game.shop;
        public GameAudio Sound => game.sound;
        public Spec[] Specs => game.specs;
        public float StatusUntil { get => game.statusUntil; set => game.statusUntil = value; }
        public Light Sun => game.sun;
        public MenuControls Widgets => game.widgets;
        public void ApplyAudio() => game.ApplyAudio();
        public void MuteShortcut() => game.MuteShortcut();
        public void Back() => game.Back();
        public void Begin() => game.Begin();
        public void BeginProfiles() => game.BeginProfiles();
        public Duel BuildDuel() => game.BuildDuel();
        public void Burst(string kind, float x, float z, int id) => game.Burst(kind, x, z, id);
        public bool CanStart(int humans) => game.CanStart(humans);
        public void EditSeat(int slot) => game.EditSeat(slot);
        public void Go() => game.Go();
        public LanRoom.Seat[] LanProfiles() => game.LanProfiles();
        public void LaunchRound(bool first) => game.LaunchRound(first);
        public void Lobby() => game.Lobby();
        public bool ModeAvailable(bool network, int i) => game.ModeAvailable(network, i);
        public int MyTank(int slotIndex) => game.MyTank(slotIndex);
        public bool RoundHeld => game.roundHeld;
        public void HoldNetworkRound() => game.HoldNetworkRound();
        public void NetworkContinue() => game.NetworkContinue();
        public void Open(Page target) => game.Open(target);
        public bool SimulateSaveFailure { set => game.simulateSaveFailure = value; }
        public bool SimulateBusy { set => game.SimulateStorage(value); }
        public bool Dirty => game.EditChanged;
        public bool ReadOnly => game.ReadOnly;
        public bool CanSave => game.CanSaveEdit;
        public bool UpdateAvailable => game.UpdateAvailable;
        public bool UpdateFailed => game.updateStatus == UpdateStatus.Offline;
        public string OpenedRelease => game.openedRelease;
        public void SetReleaseFixture(string tag)
        {
            ResetReleaseFixture();
            game.releaseFixture = true;
            game.fixtureTag = tag;
        }

        public void ResetReleaseFixture()
        {
            game.releaseFixture = false;
            game.fixtureTag = game.openedRelease = null;
            game.latestRelease = null;
            game.updateStatus = UpdateStatus.Unknown;
        }
        public bool PromptOpen => game.HasPrompt;
        public void SaveChanges() => game.SaveChanges();
        public void RequestExit() => game.RequestWindowExit();
        public void Click(float x, float y) => game.widgets.TestPointer =
            new Event { type = EventType.MouseDown, button = 0, mousePosition = new Vector2(x, y) };
        public string TakeCopiedIp()
        {
            string value = game.copiedLocalIp;
            game.copiedLocalIp = null;
            return value;
        }

        public void ShowRoomExamples()
        {
            // Only synthetic endpoints in captures. Do not query or advertise on the local network.
            game.lastAdapter = game.preferences.adapter;
            game.nextScan = float.PositiveInfinity;
            game.localIp = "192.0.2.10";
            game.interfaceName = "Ethernet";
            game.multipleAddresses = true;
            game.sampleRooms = new System.Collections.Generic.List<Listing>
            {
                new Listing { name = "Tycho", ip = "192.0.2.1", port = 8888, count = 2, cap = 4, coop = true },
                new Listing { name = "Europa", ip = "192.0.2.2", port = 7777, count = 1, cap = 2, coop = true },
                new Listing { name = "Lunar Command 01", ip = "198.51.100.253", port = 65535, count = 4, cap = 8, playing = true, joinClosed = true },
                new Listing { name = "Lunar Command 02", ip = "198.51.100.254", port = 58077, count = 2, cap = 6, playing = true, locked = true }
            };
        }

        public void SelectRoomExample()
        {
            game.SelectRoom(game.sampleRooms[1]);
            game.SelectRoom(game.sampleRooms[2]);
            if (game.page != Page.Browse) throw new System.InvalidOperationException("Unavailable room selected");
            game.seats = 2;
            game.SelectRoom(game.sampleRooms[0]);
        }

        public void CheckRoomExample()
        {
            if (game.page != Page.Join || game.joinPort != "8888" || game.seats != 1)
                throw new System.InvalidOperationException("Incorrect room endpoint or seat count");
            string listedIp = game.sampleRooms[0].ip;
            game.address = "  " + listedIp + " ";
            if (game.JoinAddress != listedIp || game.JoinSeatLimit != 1)
                throw new System.InvalidOperationException("Whitespace bypassed the selected room's seat limit");
            game.address = game.sampleRooms[1].ip;
            if (game.JoinSeatLimit != 2)
                throw new System.InvalidOperationException("Another address inherited the selected room's seat limit");
            game.address = listedIp;
            foreach (string invalid in new[] { "+8888", " 8888" })
            {
                game.joinPort = invalid;
                if (game.JoinSeatLimit != 2 || Lunar.Settings.Preferences.TryPort(invalid, out _))
                    throw new System.InvalidOperationException("The selected endpoint accepted a non-numeric port");
            }
            game.joinPort = "8889";
            if (game.JoinSeatLimit != 2)
                throw new System.InvalidOperationException("Another port inherited the selected room's seat limit");
            game.Back();
            if (game.page != Page.Browse || game.preferences.port != GameRules.DefaultPort)
                throw new System.InvalidOperationException("Joining changed host preferences");
            game.sampleRooms = null;
            game.selectedRoom = null;
            game.address = "";
            game.joinPort = null;

            var saved = game.preferences.Copy();
            game.Open(Page.Host);
            game.hostRoom = "";
            game.hostPort = "0";
            game.listRoom = !saved.visible;
            game.Back();
            game.Open(Page.Host);
            if (!game.preferences.Matches(saved) || game.hostRoom != saved.room ||
                game.hostPort != saved.port || game.listRoom != saved.visible)
                throw new System.InvalidOperationException("Cancelled hosting changed network settings");
            game.Back();
        }

        public void CheckResultViews()
        {
            if (game.page != Page.Pause) throw new System.InvalidOperationException("Expected pause menu");
            game.Open(Page.Detail);
            var first = game.screens.Result;
            game.Back();
            if (first?.Scores == null || game.page != Page.Pause || game.screens.Result != null)
                throw new System.InvalidOperationException("Paused score table lifetime");
            game.Open(Page.Roster);
            var roster = game.screens.Result;
            if (roster?.Observers?.Length != game.duel.tanks.Length || roster.Scores != null)
                throw new System.InvalidOperationException("Unexpected roster data");
            game.Back();
            game.Open(Page.Detail);
            if (game.screens.Result?.Scores == null || game.screens.Result.Scores == first.Scores)
                throw new System.InvalidOperationException("Reused scores after reopening");
            game.Back();
            UnityEngine.Debug.Log("RESULT VIEWS CHECK OK");
        }

        public void ShowConnectionTimeout()
        {
            // Documentation address only. The screenshot must never contact a host.
            game.Fail("timeout");
            game.failedEndpoint = "192.0.2.1:7777";
        }
        public void ReadSettings(BinaryReader r) => game.ReadSettings(r);
        public void ReceiveGame(Msg type, BinaryReader r) => game.ReceiveGame(type, r);
        public void Roll() => game.Roll();
        public void RosterChanged() => game.RosterChanged();
        public void SaveDraft() => game.SaveDraft();
        public void SelectProfile(int id) => game.SelectProfile(id);
        public void StopLan() => game.StopLan();
        public void ToRoom() => game.ToRoom();
        public void UpdateMapPhoto() => game.UpdateMapPhoto();
        public void WriteSettings(BinaryWriter w) => game.WriteSettings(w);
    }
#if UNITY_EDITOR
    [UnityEditor.MenuItem("Lunar Arena/Test audio (Play Mode)")]
    private static void TestAudio()
    {
        var arena = FindAnyObjectByType<LunarArena>();
        if (!arena || arena.page != Page.Home || arena.net != null || arena.diagnostics.audioTest)
        {
            Debug.LogWarning("Run from the main menu in Play Mode.");
            return;
        }
        arena.StartCoroutine(arena.diagnostics.MeterAudio());
    }

#endif
#if UNITY_EDITOR
    [UnityEditor.MenuItem("Lunar Arena/Test LAN (Play Mode)")]

    private static void TestLan()
    {
        var arena = FindAnyObjectByType<LunarArena>();
        if (!arena || arena.page != Page.Home || arena.net != null)
        {
            Debug.LogWarning("LAN test requires Play Mode and the main menu.");
            return;
        }

        arena.sound.SilenceTests(true);
        arena.guard.Silent = true;
        arena.StartCoroutine(arena.diagnostics.CheckLan());
    }

#endif
#if UNITY_EDITOR
    [UnityEditor.MenuItem("Lunar Arena/Test UI and stop (Play Mode)")]
    private static void TestUiAndStop()
    {
        var arena = FindAnyObjectByType<LunarArena>();
        if (!Application.isPlaying || !arena || arena.mode != State.Hangar ||
            arena.net != null || arena.diagnostics.measuring || arena.diagnostics.audioTest)
        {
            Debug.LogWarning("Run from the local main menu in Play Mode.");
            return;
        }

        // Save() skips synthetic profiles for the remainder of this Play session.
        arena.sound.SilenceTests(true);
        arena.guard.Silent = true;
        arena.diagnostics.measuring = true;
        arena.diagnostics.ConfigureFixture();
        arena.StartCoroutine(arena.diagnostics.CheckUi());
    }

#endif
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private System.Collections.IEnumerator Start() => diagnostics.Run();
#endif
}
