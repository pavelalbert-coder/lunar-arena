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

namespace Lunar.Diagnostics
{
    // Views expose live references. Only the host interfaces allow replacing state.
    internal interface IBattleView
    {
        bool Finished { get; }
        float Now { get; }
        Duel Duel { get; }
        MatchController Match { get; }
        Spec[] Specs { get; }
    }

    internal interface ISceneView
    {
        PulsePool.Wave Beacon { get; }
        Colony Colony { get; }
        Moon Ground { get; }
        PulsePool.Wave[] Halos { get; }
        BattleHud Hud { get; }
        MapPhoto MapView { get; }
        UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset Pipeline { get; }
        TankPortraits Portraits { get; }
        PulsePool Pulses { get; }
        Workshop Shop { get; }
        Light Sun { get; }
    }

    internal interface IAudioHost
    {
        PeakGuard Guard { get; }
        bool Muted { get; set; }
        Preferences Preferences { get; set; }
        GameAudio Sound { get; }
        void ApplyAudio();
        void MuteShortcut();
    }

    internal interface IMenuHost
    {
        Store Data { get; set; }
        Profile Draft { get; }
        Page Page { get; }
        int ProfileID { get; }
        int Selected { get; set; }
        int SettingFocus { get; set; }
        float StatusUntil { get; set; }
        MenuControls Widgets { get; }
        void Back();
        void BeginProfiles();
        bool CanStart(int humans);
        void EditSeat(int slot);
        bool ModeAvailable(bool network, int i);
        void Open(Page target);
        void ShowConnectionTimeout();
        bool SimulateSaveFailure { set; }
        bool SimulateBusy { set; }
        bool Dirty { get; }
        bool ReadOnly { get; }
        bool CanSave { get; }
        bool UpdateAvailable { get; }
        bool UpdateFailed { get; }
        string OpenedRelease { get; }
        void SetReleaseFixture(string tag);
        void ResetReleaseFixture();
        bool PromptOpen { get; }
        void SaveChanges();
        void RequestExit();
        void Click(float x, float y);
        string TakeCopiedIp();
        void ShowRoomExamples();
        void SelectRoomExample();
        void CheckRoomExample();
        void CheckResultViews();
        void SaveDraft();
        void SelectProfile(int id);
        void UpdateMapPhoto();
    }

    internal interface IMatchHost
    {
        MatchOptions LocalCopy { get; set; }
        MatchOptions MatchOptions { get; set; }
        State Mode { get; set; }
        bool OldRun { get; set; }
        int Seats { get; set; }
        void Begin();
        Duel BuildDuel();
        void Go();
        void LaunchRound(bool first);
        void Lobby();
        void Roll();
        void ToRoom();
        void Burst(string kind, float x, float z, int id);
    }

    internal interface INetworkHost
    {
        string Address { get; set; }
        string Failure { get; }
        LanSession Net { get; set; }
        bool Online { get; }
        LanRoom.Seat[] LanProfiles();
        int MyTank(int slotIndex);
        bool RoundHeld { get; }
        void HoldNetworkRound();
        void NetworkContinue();
        void ReadSettings(BinaryReader r);
        void ReceiveGame(Msg type, BinaryReader r);
        void RosterChanged();
        void StopLan();
        void WriteSettings(BinaryWriter w);
    }

    internal sealed partial class ArenaDiagnostics
    {
        private readonly IBattleView battleView;
        private readonly ISceneView sceneView;
        private readonly IAudioHost audioHost;
        private readonly IMenuHost menuHost;
        private readonly IMatchHost matchHost;
        private readonly INetworkHost networkHost;

        internal ArenaDiagnostics(
            IBattleView battleView,
            ISceneView sceneView,
            IAudioHost audioHost,
            IMenuHost menuHost,
            IMatchHost matchHost,
            INetworkHost networkHost)
        {
            this.battleView = battleView;
            this.sceneView = sceneView;
            this.audioHost = audioHost;
            this.menuHost = menuHost;
            this.matchHost = matchHost;
            this.networkHost = networkHost;
        }

#if UNITY_EDITOR || UNITY_STANDALONE_WIN
        internal System.Collections.IEnumerator CheckUi() =>
            new UiCapture(battleView, menuHost, matchHost, audioHost).CheckUi();
#endif

        // Keep Play Mode and Windows captures on the same initial map.
        internal void ConfigureFixture()
        {
            matchHost.MatchOptions = new MatchOptions
            {
                size = 3, density = 2, mud = 3, mines = 0, gates = false, drops = false
            };
            battleView.Match.MapSeed = 8102;
        }
    }
}
