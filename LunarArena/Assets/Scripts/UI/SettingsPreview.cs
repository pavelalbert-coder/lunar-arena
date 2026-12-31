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
        RectFill(998, 237, 8, 8, cyan);
        Left(1015, 219, 315, heading, 16, cyan);
        Text(1329, 219, 191, 44, tag, 14, dim, true, TextAnchor.MiddleRight);
        RectFill(998, 269, 522, 294, new Color(.02f,.06f,.10f));
    }

    private void SettingsPreview()
    {
        if (Event.current.type != EventType.Repaint && page != Page.Audio) return;
        var area = new Rect(998, 269, 522, 294);
        switch (page)
        {
            case Page.Graphics:
                GraphicsSample();
                break;
            case Page.Audio:
                AudioSample();
                break;
            case Page.Keys:
                KeyboardSample();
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
                PreviewHeader(LocalText("PŘEHLED OBNOVY","RESET SUMMARY"), LocalText("VÝCHOZÍ HODNOTY","DEFAULT VALUES"));
                PreviewLine(0, LocalText("Grafika","Graphics"), "1920 × 1080   /   60 FPS");
                PreviewLine(1, LocalText("Zvuk","Audio"), LocalText(AudioProfiles.NamesCs[0],AudioProfiles.NamesEn[0]));
                PreviewLine(2, LocalText("Ovládání","Controls"), LocalText("WASD   /   Šipky","WASD   /   Arrows"));
                PreviewLine(3, LocalText("Síť","Network"), GameText.Automatic.Get(matchOptions.en));
                PreviewLine(4, GameText.Language.Get(matchOptions.en), GameText.DefaultLanguageName);
                SetCaption(LocalText("Co zůstane zachované","What you keep"), "");
                break;
            default: return;
        }
        Frame(998,269,522,294,slate);
        RectFill(998,586,522,1,slate);
        Left(998,600,310,settingTitle,23);
        Text(1280,600,240,44,settingValue,16,gold,true,TextAnchor.MiddleRight);
        HelpParagraph(new Rect(996,646,528,108), SettingsHint());
        if (page == Page.Keys)
            HelpParagraph(new Rect(996,710,528,54), GameText.HoldSeveralControlsTogetherDetectedKeysLightUp.Get(matchOptions.en), true);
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
        int width = new[]{1280,1920,2560,3840}[preferences.res];
        Left(1016,517,172,width + " × " + width*9/16,18);
        Text(1170,517,178,44,preferences.quality == 0 ? LocalText("Bez MSAA","MSAA off") : (1 << preferences.quality) + "× MSAA",18,cyan);
        Text(1340,517,162,44,preferences.fps == 4 ? GameText.Unlimited.Get(matchOptions.en) :
            ApplicationLimit(preferences.fps) + " FPS",18,paper,true,TextAnchor.MiddleRight);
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

    private void KeyboardSample()
    {
        PreviewHeader(LocalText("ROZLOŽENÍ KLÁVES","KEY LAYOUT"), LocalText("2 HRÁČI","2 PLAYERS"));
        string[] rows = { "1234567890-=", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
        for (int j = 0; j < rows.Length; j++)
            for (int i = 0; i < rows[j].Length; i++)
            {
                char c = rows[j][i];
                DrawKey(1016+i*31+j*6,304+j*38,28,(KeyCode)char.ToLowerInvariant(c),c.ToString());
            }
        DrawKey(1016,456,54,KeyCode.LeftControl,"CTRL");
        DrawKey(1074,456,44,KeyCode.LeftAlt,"ALT");
        DrawKey(1122,456,146,KeyCode.Space,KeyLabel(KeyCode.Space));
        DrawKey(1272,456,40,KeyCode.RightAlt,"ALT");
        DrawKey(1316,456,76,KeyCode.RightControl,"R CTRL");
        DrawKey(1400,456,32,KeyCode.LeftArrow,"←");
        DrawKey(1436,456,32,KeyCode.DownArrow,"↓");
        DrawKey(1472,456,32,KeyCode.RightArrow,"→");
        DrawKey(1436,418,32,KeyCode.UpArrow,"↑");
        RectFill(998,510,522,1,slate);
        for (int j = 0; j < 2; j++)
        {
            var color = j == 0 ? cyan : PlayerTwo;
            RectFill(1090+j*206,532,8,8,color);
            Left(1110+j*206,514,150,GameText.Player.Get(matchOptions.en)+(j+1),16,color);
        }
    }

    private void DrawKey(int x, int y, int w, KeyCode key, string label)
    {
        int id = System.Array.IndexOf(matchOptions.keys,key);
        Color color = id < 0 ? dim : id < 5 ? cyan : PlayerTwo;
        bool pressed = Input.GetKey(key);
        RectFill(x,y,w,34,pressed ? color : id < 0 ? navy : Color.Lerp(navy,color,.2f));
        Frame(x,y,w,34,id < 0 ? slate : color);
        Text(x,y,w,34,label,12,pressed ? navy : color);
    }

    private static void PreviewLine(int i, string title, string value, Color? color = null)
    {
        int y = 279 + i * 52;
        Left(1018,y,192,title,17,dim,52);
        Text(1208,y,291,52,value,17,color ?? paper,true,TextAnchor.MiddleRight);
        if (i < 4) RectFill(1018,y+51,482,1,slate);
    }

    private void NetworkSample()
    {
        if (lastAdapter != preferences.adapter || Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 2;
            lastAdapter = preferences.adapter;
            var addresses = LanWire.Addresses(lastAdapter, out interfaceName);
            localIp = addresses.Count > 0 ? addresses[0].ToString() : null;
        }
        PreviewHeader(LocalText("STAV SÍTĚ","NETWORK STATUS"),"LAN   /   IPv4");
        PreviewLine(0, LocalText("Stav","Status"), localIp == null ? LocalText("Bez adresy","No address") :
            LocalText("Síť dostupná","Network available"), localIp == null ? gold : green);
        PreviewLine(1, LocalText("Rozhraní","Interface"),interfaceName ?? "—");
        PreviewLine(2, LocalText("Místní IP adresa","Local IP address"),localIp ?? "—");
        bool valid = ushort.TryParse(preferences.port, out var port) && port > 0;
        PreviewLine(3, LocalText("Herní port","Game port"),valid ? port + " / TCP" : LocalText("Neplatný port","Invalid port"),valid ? paper : gold);
        PreviewLine(4, LocalText("Vyhledávání","Discovery"),preferences.visible ? LocalText("Viditelné","Visible") : LocalText("Skryté","Hidden"));
    }
}
