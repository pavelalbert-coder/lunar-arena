using Lunar.Matches;
using Lunar.Interface;
using Lunar.Settings;
using Lunar.Simulation;
using static Lunar.Interface.ArenaUi;
using UnityEngine;
using static UnityEngine.Mathf;

public partial class LunarArena
{
    private Preferences preferences;
    private DisplaySelection displaySelection;

    private void LoadSettings()
    {
        preferences = saves.LoadPreferences();
        bool lanWindow = false;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        lanWindow = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lanWindow") >= 0;
        if (lanWindow) address = "127.0.0.1";
#endif
        displaySelection = new DisplaySelection(preferences, lanWindow);
        data = saves.LoadProfiles();
        ApplySettings();
    }

    private void ApplyAudio()
    {
        guard.Night = preferences.audioProfile == 3;
        sound.Apply(preferences, muted);
    }

    private static int ApplicationLimit(int index) => index switch { 0 => 30, 1 => 60, 2 => 120, 3 => 144, _ => -1 };

    private void ApplySettings()
    {
        pipeline.msaaSampleCount = 1 << preferences.quality;
        sun.shadows = preferences.shadows ? LightShadows.Soft : LightShadows.None;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = ApplicationLimit(preferences.fps);
        ApplyAudio();
#if !UNITY_EDITOR
        if (!RunMode.Automated)
            Screen.SetResolution(displaySelection.Width, displaySelection.Height,
                displaySelection.Mode == 0 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
#endif
    }

    private bool reservedBinding;

    private void ReadBinding()
    {
        foreach (KeyCode k in System.Enum.GetValues(typeof(KeyCode)))
        {
            if (k == KeyCode.None || (int)k >= 323 || !Down(k))
                continue;
            if (k == KeyCode.M || k == KeyCode.P || k == KeyCode.Return || k == KeyCode.KeypadEnter)
            {
                reservedBinding = true;
                return;
            }

            TankInput.Bind(matchOptions.keys, bind, k);
            bind = -1;
            return;
        }
    }

    private static Color BindingColor(int player) => player == 0 ? cyan : PlayerTwo;

    private void ActionBindings()
    {
        string[] actions = GameText.ForwardReverseLeftRightFire.Get(matchOptions.en);
        int held = 0, count = 0;
        fleet ??= new FleetPreview();
        RectFill(501, 232, 1, 440, slate);
        for (int player = 0; player < GameRules.LocalSeats; player++)
        {
            float center = 286 + 432 * player;
            Color color = BindingColor(player);
            Text(center - 112, 228, 224, 40, GameText.Player.Get(matchOptions.en) + (player + 1), 21, color);
            RectFill(center - 190, 248, 115, 1, slate);
            RectFill(center + 75, 248, 115, 1, slate);
            fleet.Draw(new Rect(center - 83, 368, 166, 111), (int)(player == 0 ? TankModel.Orion : TankModel.Swift),
                paints[player == 0 ? 0 : 4], 0, shop.emblems.Texture(player == 0 ? 0 : 6), true);
            for (int i = 0; i < actions.Length; i++)
            {
                int index = TankInput.Offset(player) + i;
                bool pressed = Input.GetKey(matchOptions.keys[index]);
                if (pressed)
                {
                    held |= 1 << index;
                    count++;
                }
                float x = center + (i == 2 ? -139 : i == 3 ? 139 : 0);
                float y = i == 0 ? 280 : i == 1 ? 489 : i == 4 ? 602 : 384;
                float width = i < 2 ? 124 : i == 4 ? 380 : 102;
                var area = new Rect(x - width / 2, y, width, i == 4 ? 63 : 83);
                if (widgets.CustomButton(area, out bool hover))
                {
                    bind = index;
                    reservedBinding = false;
                }
                if (bind == index) widgets.FocusLastButton();
                if (Event.current.type == EventType.Repaint)
                    BindingButton(area, index, actions[i], color, i == 4, pressed, hover && bind < 0);
            }
        }

        string reset = GameText.DefaultKeys.Get(matchOptions.en);
        if (bind >= 0) DisabledButton(90, 708, 825, 45, reset);
        else if (widgets.Button(90, 708, 825, 45, reset)) matchOptions.keys = TankInput.Defaults();
        if (Event.current.type == EventType.Repaint) BindingPreview(actions, held, count);
    }

    private void BindingButton(Rect area, int index, string action, Color color, bool fire, bool pressed, bool hover)
    {
        bool selected = bind == index;
        Color ink = selected ? gold : color;
        if (fire)
        {
            RectFill(area.x, area.y - 15, area.width, 1, slate);
            RectFill(area.x, area.y, area.width, area.height, Color.Lerp(navy, ink, .075f));
            Frame(area.x, area.y, area.width, area.height, selected || hover ? ink : slate, selected || hover ? 2 : 1);
            Text(area.x, area.y, 144, area.height, action.ToUpperInvariant(), 18, selected || pressed ? ink : paper);
        }
        else
            Text(area.x, area.y, area.width, 29, action, 18, selected || pressed ? ink : paper);

        var key = fire ? new Rect(area.x + 151, area.y + 9, 218, 45) : new Rect(area.x, area.y + 34, area.width, 49);
        string label = !selected ? KeyLabel(matchOptions.keys[index]) : fire
            ? LocalText("STISKNI KLÁVESU", "PRESS A KEY") : LocalText("STISKNI", "PRESS KEY");
        int size = fire ? 18 : selected ? 15 : label.Length == 1 ? 26 : label.Length > 8 ? 15 : 18;
        RectFill(key.x, key.y, key.width, key.height, pressed || selected ? ink : Color.Lerp(navy, ink, hover ? .22f : .10f));
        Frame(key.x, key.y, key.width, key.height, hover ? paper : ink, hover ? 3 : 1);
        FitText(key.x + 3, key.y, key.width - 6, key.height, label, size, selected || pressed ? navy : ink);
    }

    private void AudioSettingsPanel(float x, float width)
    {
        bool en = matchOptions.en;
        var labels = en ? AudioProfiles.English : AudioProfiles.Czech;
        var presets = en ? AudioProfiles.NamesEn : AudioProfiles.NamesCs;
        int selected = SettingChoice(0, 227, en ? "Audio profile" : "Zvukový profil", preferences.audioProfile, presets);
        if (selected != preferences.audioProfile)
        {
            preferences.audioProfile = selected;
            if (selected < AudioProfiles.Presets.Length)
                preferences.volumes = (int[])AudioProfiles.Presets[selected].Clone();
        }
        for (int j = 0; j < AudioProfiles.Order.Length; j++)
        {
            int i = AudioProfiles.Order[j], y = 282 + j * 41;
            HighlightSetting(j + 1, y, 0, 40);
            Left(x, y, 305, labels[i], 18);
            int value = RoundToInt(GUI.HorizontalSlider(new Rect(388, y + 13, 416, 24), preferences.volumes[i], 0, 100));
            float handle = 394 + 4.04f * value;
            RectFill(388, y + 13, 416, 12, navy);
            RectFill(394, y + 17, 404, 5, slate);
            RectFill(394, y + 17, handle - 394, 5, cyan);
            RectFill(handle - 5, y + 14, 10, 11, cyan);
            if (value != preferences.volumes[i])
            {
                preferences.volumes[i] = value;
                preferences.audioProfile = 4;
            }
            if (settingFocus == j + 1) SetCaption(labels[i], value + " %");
            Left(828, y, 90, value + " %", 18, gold);
        }
        preferences.adaptiveMusic = SettingToggle(10, 654, en ? "Adaptive music" : "Adaptivní hudba", preferences.adaptiveMusic);
        preferences.stereo = SettingToggle(11, 710, en ? "Spatial stereo" : "Prostorové stereo", preferences.stereo);
        ApplyAudio();
    }

    private static float SettingY(int row) => 288 + 72 * row;

    private void SettingsHeader()
    {
        string heading = page switch
        {
            Page.Graphics => LocalText("Zobrazení", "Display"),
            Page.Network => LocalText("Připojení k síti", "Network connection"),
            Page.Game => LocalText("Ukazatele v boji", "Battle indicators"),
            Page.Language => LocalText("Jazyk rozhraní", "Interface language"),
            Page.Defaults => LocalText("Výchozí nastavení", "Default settings"),
            _ => null
        };
        if (heading == null) return;
        Left(78, 212, 840, heading, 23);
        RectFill(78, 267, 848, 1, slate);
    }

    private void Settings()
    {
        Title(GameText.Settings.Get(matchOptions.en));
        Tabs(MenuNavigation.Settings, GameText.GraphicsAudioControlsGameNetworkLanguageReset.Get(matchOptions.en));
        Panel(56, 200, 892, 594);
        Panel(974, 200, 570, 594);
        SettingsHeader();
        float x = 90, w = 825;
        switch (page)
        {
            case Page.Graphics:
                int resolution = SettingChoice(0, SettingY(0), GameText.Resolution.Get(matchOptions.en), displaySelection.Resolution, "1280 × 720", "1920 × 1080", "2560 × 1440", "3840 × 2160");
                int displayMode = SettingChoice(1, SettingY(1), GameText.Display.Get(matchOptions.en), displaySelection.Mode, GameText.FullscreenWindowed.Get(matchOptions.en));
                displaySelection.Select(resolution, displayMode);
                preferences.quality = SettingChoice(2, SettingY(2), GameText.Quality.Get(matchOptions.en), preferences.quality, GameText.LowMediumHighUltra.Get(matchOptions.en));
                preferences.shadows = SettingToggle(3, SettingY(3), GameText.Shadows.Get(matchOptions.en), preferences.shadows);
                preferences.effects = SettingToggle(4, SettingY(4), GameText.ParticleEffects.Get(matchOptions.en), preferences.effects);
                preferences.fps = SettingChoice(5, SettingY(5), GameText.FpsCap.Get(matchOptions.en), preferences.fps, "30", "60", "120", "144", GameText.Unlimited.Get(matchOptions.en));

                break;
            case Page.Audio:
                AudioSettingsPanel(x, w);

                break;
            case Page.Keys:
                ActionBindings();
                break;
            case Page.Game:
                matchOptions.hideTankNames = !SettingToggle(0, SettingY(0), GameText.TankPlayerName.Get(matchOptions.en), !matchOptions.hideTankNames);
                matchOptions.health = SettingToggle(1, SettingY(1), GameText.TankHealth.Get(matchOptions.en), matchOptions.health);
                matchOptions.bars = SettingToggle(2, SettingY(2), GameText.GunStatus.Get(matchOptions.en), matchOptions.bars);

                break;
            case Page.Network:
                HighlightSetting(0, SettingY(0), 0);
                preferences.room = widgets.InputBox(x, SettingY(0), w, GameText.RoomName.Get(matchOptions.en), preferences.room);
                if (settingFocus == 0) SetCaption(GameText.RoomName.Get(matchOptions.en), preferences.room);
                HighlightSetting(1, SettingY(1), 0);
                preferences.port = widgets.InputBox(x, SettingY(1), w, "Port", preferences.port, 5);
                if (settingFocus == 1) SetCaption("Port", preferences.port);
                preferences.adapter = SettingChoice(2, SettingY(2), GameText.Adapter.Get(matchOptions.en), preferences.adapter, GameText.Automatic.Get(matchOptions.en), "Ethernet", "Wi-Fi");
                preferences.visible = SettingToggle(3, SettingY(3), GameText.VisibleOnLan.Get(matchOptions.en), preferences.visible);
                InternetSettings();
                if (!ValidNetwork)
                    Left(280, 828, 650, string.IsNullOrWhiteSpace(preferences.room)
                        ? LocalText("Zadej název místnosti.", "Enter a room name.")
                        : GameText.UsePort1To65535.Get(matchOptions.en), 18, gold);

                break;
            case Page.Language:
                matchOptions.en = SettingChoice(0, SettingY(0), GameText.Language.Get(matchOptions.en), matchOptions.en ? 1 : 0, GameText.CzechName, GameText.EnglishName) == 1;
                break;
            case Page.Defaults:
                Left(x, SettingY(0), w, GameText.RestorePreferencesProfilesWillBeKept.Get(matchOptions.en), 22);
                if (widgets.Button(x, SettingY(1), w, 58, GameText.RestoreDefaults.Get(matchOptions.en), true))
                {
                    preferences = new Preferences();
                    displaySelection = new DisplaySelection(preferences);
                    CopyControls(new MatchOptions(), matchOptions);
                    ApplyAudio();
                    Open(Page.Graphics);
                    return;
                }

                break;
        }

        if (page != Page.Keys) SettingsPreview();
        if (bind >= 0) return;
        if (page != Page.Network && !ValidNetwork)
            Left(280, 828, 650, LocalText("Zkontroluj nastavení sítě.", "Check the network settings."), 18, gold);
        SaveButton();
    }
}
