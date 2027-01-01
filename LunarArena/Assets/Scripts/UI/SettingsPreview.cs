using Lunar.Interface;
using Lunar.Matches;
using Lunar.Settings;
using Lunar.Simulation;
using Lunar.Transport;
using UnityEngine;
using static UnityEngine.Mathf;
using static Lunar.Interface.ArenaUi;

public partial class LunarArena
{
    private readonly MatchController sampleMatch = new MatchController { MapSeed = 8102 };
    private readonly MatchOptions sampleOptions = new MatchOptions { bots = 2, size = 1 };
    private readonly float[] spectrum = new float[256];
    private static readonly Color PlayerTwo = new Color(.78f, .62f, 1);
    private int settingFocus;
    private string settingTitle, settingValue;
    private GUIStyle settingHelp;
    private int lastAdapter = -1;
    private float nextScan;
    private string interfaceName, localIp;
    private bool multipleAddresses;

    private void HighlightSetting(int index, float y, int count, float height = 44)
    {
        if (widgets.Highlights(new Rect(77, y - 2, 850, height + 4), count))
            settingFocus = index;
        if (settingFocus != index) return;
        RectFill(77, y - 2, 850, height + 4, new Color(.14f,.75f,.95f,.10f));
        RectFill(77, y - 2, 3, height + 4, cyan);
    }

    private void SetCaption(string title, string value)
    {
        settingTitle = title;
        settingValue = value;
    }

    private int SettingChoice(int index, float y, string title, int value, params string[] choices)
    {
        HighlightSetting(index, y, 3);
        value = widgets.Row(90, y, 825, title, value, choices);
        if (settingFocus == index) SetCaption(title, choices[value]);
        return value;
    }

    private bool SettingToggle(int index, float y, string title, bool value) =>
        SettingChoice(index, y, title, value ? 1 : 0, GameText.No.Get(matchOptions.en), GameText.Yes.Get(matchOptions.en)) == 1;

    private static void PreviewHeader(string heading, string tag)
    {
        FitLeft(998, 212, 335, heading, 20, paper);
        Text(1335, 212, 185, 44, tag, 14, dim, true, TextAnchor.MiddleRight);
        RectFill(998, 267, 522, 1, slate);
        RectFill(998, 269, 522, 294, new Color(.02f,.06f,.10f));
    }

    private string FpsLabel(int index) => index == 4 ? GameText.Unlimited.Get(matchOptions.en) :
        ApplicationLimit(index) + " FPS";

    private void SettingsPreview()
    {
        if (Event.current.type != EventType.Repaint && page != Page.Audio && page != Page.Network) return;
        var area = new Rect(998, 269, 522, 294);
        switch (page)
        {
            case Page.Graphics:
                GraphicsSample();
                break;
            case Page.Audio:
                AudioSample();
                break;
            case Page.Game:
                PreviewHeader(LocalText("UKAZATELE TANKU", "TANK INDICATORS"), "BASTION");
                GUI.DrawTexture(area, orbitalBay, ScaleMode.ScaleAndCrop);
                fleet ??= new FleetPreview();
                fleet.Draw(new Rect(1094,309,330,220), (int)TankModel.Bastion, paints[0], 0, shop.emblems.Texture(7), true);
                if (!matchOptions.hideTankNames)
                {
                    string player = matchOptions.names[0];
                    hud.PreviewTankName(1259,matchOptions.health ? 277 : 304,
                        string.IsNullOrEmpty(player) ? LocalText("Hráč 1","Player 1") : player);
                }
                if (matchOptions.health) SampleBar(304, 8, cyan);
                if (matchOptions.bars)
                {
                    var tank = specs[(int)TankModel.Bastion];
                    float phase = Time.unscaledTime % (tank.chargeTime + tank.reload + .45f);
                    bool charging = phase < tank.chargeTime;
                    if (charging || phase < tank.chargeTime + tank.reload)
                    {
                        float progress = charging ? phase / tank.chargeTime : (phase - tank.chargeTime) / tank.reload;
                        BattleHud.GunIndicator(new Rect(1197, 530, 124, 16), progress, charging, ui);
                    }
                }
                break;
            case Page.Network:
                NetworkSample();
                break;
            case Page.Language:
                PreviewHeader(LocalText("NÁHLED PŘEKLADU", "LANGUAGE PREVIEW"), LocalText("HLAVNÍ MENU", "MAIN MENU"));
                GUI.DrawTextureWithTexCoords(area, hero, new Rect(.30f,.13f,.70f,.70f));
                RectFill(998,269,522,294,new Color(0,0,0,.26f));
                var titles = GameText.HomeTitles.Get(matchOptions.en);
                for (int i = 0; i < 4; i++)
                {
                    RectFill(1020,309+i*51,260,44,i == 0 ? gold : new Color(.02f,.06f,.1f,.76f));
                    Left(1036,309+i*51,240,titles[i],16,i == 0 ? navy : paper);
                }
                break;
            case Page.Defaults:
                ResetPreview();
                break;
            default: return;
        }
        Frame(998,269,522,294,slate);
        if (page == Page.Network && settingFocus >= 4)
        {
            UpdateDetails();
            return;
        }
        RectFill(998,586,522,1,slate);
        Left(998,600,310,settingTitle,23);
        FitText(1280,600,240,44,settingValue,16,gold,true,TextAnchor.MiddleRight);
        HelpParagraph(new Rect(996,646,528,108), SettingsHint());
    }

    private (string label, string value)[] resetRows;
    private bool resetEnglish;
    private DisplaySelection firstDisplay, resetDisplay;

    private void PrepareResetPreview()
    {
        // Only rebuild the localized summary when its language changes.
        bool en = matchOptions.en;
        if (resetRows != null && resetEnglish == en) return;
        resetEnglish = en;
        var defaults = new Preferences();
        var options = new MatchOptions();
        firstDisplay = new DisplaySelection(Preferences.FirstWindowsLaunch());
        resetDisplay = new DisplaySelection(defaults);

        string Controls(int player)
        {
            var keys = options.keys;
            int i = TankInput.Offset(player);
            string directions = keys[i] == KeyCode.UpArrow && keys[i+1] == KeyCode.DownArrow &&
                keys[i+2] == KeyCode.LeftArrow && keys[i+3] == KeyCode.RightArrow
                ? LocalText("šipky", "arrows")
                : KeyLabel(keys[i]) + KeyLabel(keys[i+2]) + KeyLabel(keys[i+1]) + KeyLabel(keys[i+3]);
            return directions + " + " + KeyLabel(keys[i+4]);
        }

        int fps = ApplicationLimit(defaults.fps);
        var indicators = new System.Collections.Generic.List<string>(3);
        if (!options.hideTankNames) indicators.Add(GameText.TankPlayerName.Get(en));
        if (options.health) indicators.Add(GameText.TankHealth.Get(en));
        if (options.bars) indicators.Add(GameText.GunStatus.Get(en));
        resetRows = new[]
        {
            (LocalText("Grafika", "Graphics"), GameText.LowMediumHighUltra.Get(en)[defaults.quality] +
                LocalText(" kvalita  /  ", " quality  /  ") + (fps > 0 ? fps + " FPS" : GameText.Unlimited.Get(en))),
            (LocalText("Zvuk", "Audio"), (en ? AudioProfiles.NamesEn : AudioProfiles.NamesCs)[defaults.audioProfile] +
                (defaults.stereo ? "  /  stereo" : "  /  mono")),
            (LocalText("Ovládání", "Controls"), Controls(0) + "  /  " + Controls(1)),
            (LocalText("Ukazatele", "Indicators"), string.Join(", ", indicators)),
            (LocalText("Síť", "Network"), defaults.room + "  /  TCP " + defaults.port + "  /  " +
                (defaults.visible ? LocalText("viditelná", "visible") : LocalText("skrytá", "hidden"))),
            (GameText.Language.Get(en), options.en ? LocalText("Angličtina", "English") : LocalText("Čeština", "Czech"))
        };
    }

    private void ResetPreview()
    {
        PrepareResetPreview();
        RectFill(90, 478, 825, 170, new Color(.02f,.06f,.10f));
        Frame(90, 478, 825, 170, slate);
        RectFill(502, 499, 1, 128, slate);
        void Display(int x, string title, DisplaySelection selection, Color color)
        {
            Text(x, 494, 412, 32, title, 16, color);
            Text(x, 530, 412, 54, selection.Width + " × " + selection.Height, 34, paper);
            Text(x, 587, 412, 37, GameText.FullscreenWindowed.Get(matchOptions.en)[selection.Mode], 20, color);
        }
        Display(90, LocalText("PRVNÍ SPUŠTĚNÍ", "FIRST LAUNCH"), firstDisplay, dim);
        Display(503, LocalText("PO OBNOVENÍ", "AFTER RESET"), resetDisplay, cyan);

        PreviewHeader(LocalText("PŘEHLED OBNOVY", "RESET SUMMARY"), LocalText("VÝCHOZÍ HODNOTY", "DEFAULT VALUES"));
        for (int i = 0; i < resetRows.Length; i++)
        {
            int y = 275 + i * 47;
            Left(1016, y, 122, resetRows[i].label, 17, dim, 47);
            FitText(1138, y, 364, 47, resetRows[i].value, 17, paper, true, TextAnchor.MiddleRight);
            if (i < resetRows.Length - 1) RectFill(1016, y + 46, 486, 1, slate);
        }
        SetCaption(LocalText("Co zůstane zachované", "What you keep"), "");
    }

    private void HelpParagraph(Rect area, string value, bool accent = false)
    {
        if (settingHelp == null)
        {
            settingHelp = new GUIStyle(GUI.skin.label)
            { wordWrap = true, alignment = TextAnchor.UpperLeft, fontSize = 18, richText = false };
        }
        settingHelp.normal.textColor = accent ? cyan : dim;
        GUI.Label(area, value, settingHelp);
    }

    private static void SampleBar(int y, int filled, Color color)
    {
        RectFill(1170,y,178,15,navy);
        for (int i = 0; i < 10; i++) RectFill(1173+i*17,y+2,15,11,i < filled ? color : slate);
        Frame(1170,y,178,15,dim);
    }

    private void GraphicsSample()
    {
        PreviewHeader(LocalText("NÁHLED ARENY","ARENA PREVIEW"), LocalText("ILUSTRAČNÍ ZÁBĚR","SAMPLE SCENE"));
        mapView.DrawSample(new Rect(998,269,522,248));
        if (preferences.effects)
        {
            float t = Time.unscaledTime % 2;
            if (t < 1)
                for (int i = 0; i < 26; i++)
                {
                    float r = (12 + i % 6 * 9) * Sqrt(t);
                    RectFill(1340 + r * Cos(i*2.4f),398 + r * Sin(i*2.4f),4,3,new Color(1,.68f,.18f,1-t));
                }
        }
        int width = displaySelection.Width;
        Left(1016,517,172,width + " × " + width*9/16,18);
        Text(1170,517,178,44,preferences.quality == 0 ? LocalText("Bez MSAA","MSAA off") : (1 << preferences.quality) + "× MSAA",18,cyan);
        Text(1340,517,162,44,FpsLabel(preferences.fps),18,paper,true,TextAnchor.MiddleRight);
    }

    private void AudioSample()
    {
        PreviewHeader(LocalText("ZVUKOVÁ ZKOUŠKA","SOUND CHECK"), muted ? LocalText("ZTIŠENO · M","MUTED · M") : LocalText("ZVUKY ZE HRY","GAME AUDIO"));
        if (Event.current.type == EventType.Repaint)
        {
            AudioListener.GetSpectrumData(spectrum, 0, FFTWindow.BlackmanHarris);
            for (int i = 0; i < 38; i++)
            {
                int bin = i + i*i/8;
                int level = muted ? 0 : Clamp(RoundToInt(65 * Pow(spectrum[bin],.29f)),0,15);
                for (int j = 0; j < 15; j++)
                    RectFill(1008+i*13,423-j*10,10,6,j >= level ? slate : j == level-1 ? gold : cyan);
            }
        }
        if (widgets.Button(1010,451,160,45,LocalText("▶  Motor","▶  Engine"),false,16)) sound.Preview(Bus.Motors);
        if (widgets.Button(1179,451,160,45,LocalText("▶  Výstřel","▶  Gunfire"),false,16)) sound.Preview(Bus.Guns);
        if (widgets.Button(1348,451,160,45,LocalText("▶  Výbuch","▶  Blast"),false,16)) sound.Preview(Bus.Explosions);
        RectFill(998,515,522,1,slate);
        Left(1015,516,300,LocalText("Celková hlasitost","Master volume"),17);
        Text(1370,516,131,44,preferences.volumes[0]+" %",17,cyan,true,TextAnchor.MiddleRight);
    }

    private void BindingPreview(string[] actions, int held, int count)
    {
        string players = GameText.Player.Get(matchOptions.en);
        string tag = count == 0 ? LocalText("2 HRÁČI", "2 PLAYERS") : LocalText("STISKNUTO  ", "PRESSED  ") + count;
        PreviewHeader(LocalText("ZKOUŠKA OVLÁDÁNÍ", "CONTROL TEST"), tag);
        Left(1018, 276, 160, LocalText("AKCE", "ACTION"), 16, dim);
        for (int j = 0; j < GameRules.LocalSeats; j++)
            Text(1190 + j * 159, 276, 149, 44, players + (j + 1), 16, BindingColor(j));
        for (int i = 0; i < actions.Length; i++)
        {
            float y = 320 + i * 47;
            RectFill(1014, y, 490, 1, slate);
            Left(1018, y, 172, actions[i], 18, paper, 47);
            for (int j = 0; j < GameRules.LocalSeats; j++)
            {
                int index = TankInput.Offset(j) + i;
                bool selected = bind == index;
                bool pressed = (held & (1 << index)) != 0;
                float x = 1190 + j * 159;
                if (pressed) RectFill(x, y + 5, 149, 37, BindingColor(j));
                if (selected) Frame(x, y + 5, 149, 37, gold, 2);
                string key = KeyLabel(matchOptions.keys[index]);
                Text(x, y, 149, 47, key, key.Length == 1 ? 23 : 17, pressed ? navy : selected ? gold : dim);
            }
        }
        Frame(998, 269, 522, 294, slate);
        RectFill(998, 586, 522, 1, slate);
        BindingHints(actions, held, count);
    }

    private void PreviewLine(int i, string title, string value, Color? color = null, bool localAddress = false)
    {
        int y = 279 + i * 52;
        Left(1018,y,192,title,17,dim,52);
        if (localAddress) LocalIpLink(new Rect(1218, y, 281, 52), value, 17, color ?? cyan);
        else FitText(1218,y,281,52,value,17,color ?? paper,true,TextAnchor.MiddleRight);
        if (i < 4) RectFill(1018,y+51,482,1,slate);
    }

    private void RefreshLocalAddress()
    {
        if (lastAdapter != preferences.adapter || Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 2;
            lastAdapter = preferences.adapter;
            var addresses = LanWire.Addresses(lastAdapter, out interfaceName);
            localIp = addresses.Count > 0 ? addresses[0].ToString() : null;
            multipleAddresses = addresses.Count > 1;
        }
    }

    private string LocalAddressLabel() => multipleAddresses
        ? GameText.FirstIpv4.Get(matchOptions.en) : LocalText("Místní IPv4", "Local IPv4");

    private void HostNetworkSample()
    {
        RectFill(576, 452, 470, 1, slate);
        Left(576, 476, 152, LocalAddressLabel(), 18, dim);
        LocalIpLink(new Rect(728, 476, 318, 44), localIp, 18, multipleAddresses ? gold : cyan);
        Left(576, 526, 152, GameText.NetworkInterface.Get(matchOptions.en), 18, dim);
        FitText(728, 526, 318, 44, interfaceName ?? "—", 17, paper, true, TextAnchor.MiddleRight);
    }

    private void NetworkSample()
    {
        if (Event.current.type == EventType.Repaint) RefreshLocalAddress();
        PreviewHeader(LocalText("MÍSTNÍ SÍŤ","LOCAL NETWORK"),"LAN   /   IPv4");
        PreviewLine(0, LocalText("Spojení s hráči","Peer connection"), LocalText("Neověřeno","Not tested"), dim);
        PreviewLine(1, GameText.NetworkInterface.Get(matchOptions.en),interfaceName ?? "—");
        PreviewLine(2, LocalAddressLabel(), localIp, multipleAddresses ? gold : cyan, localAddress: true);
        bool valid = Preferences.TryPort(preferences.port, out var port);
        PreviewLine(3, LocalText("Port hostitele","Hosting port"),valid ? port + " / TCP" : LocalText("Neplatný port","Invalid port"),valid ? paper : gold);
        PreviewLine(4, GameText.Discovery.Get(matchOptions.en),preferences.visible ? LocalText("Viditelné","Visible") : LocalText("Skryté","Hidden"));
    }
}
