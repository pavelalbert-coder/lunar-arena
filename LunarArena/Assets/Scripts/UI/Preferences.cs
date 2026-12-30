using Lunar.Matches;
using Lunar.Interface;
using Lunar.Settings;
using static Lunar.Interface.ArenaUi;
using UnityEngine;
using static UnityEngine.Mathf;

public partial class LunarArena
{
    private Preferences preferences;

    private void LoadSettings()
    {
        preferences = saves.LoadPreferences();
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lanWindow") >= 0)
        {
            preferences.res = 0;
            preferences.display = 1;
            address = "127.0.0.1";
        }

#endif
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
        int w = new[]{1280, 1920, 2560, 3840}[preferences.res];
        Screen.SetResolution(w, w * 9 / 16, preferences.display == 0 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
#endif
    }

    private void ReadBinding()
    {
        foreach (KeyCode k in System.Enum.GetValues(typeof(KeyCode)))
        {
            if (k == KeyCode.None || (int)k >= 323 || !Down(k))
                continue;
            if (k == KeyCode.M || k == KeyCode.P || k == KeyCode.Return || k == KeyCode.KeypadEnter)
            {
                Toast(GameText.ReservedKey.Get(matchOptions.en));
                return;
            }

            TankInput.Bind(matchOptions.keys, bind, k);
            bind = -1;
            return;
        }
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

    private void Settings()
    {
        Title(GameText.Settings.Get(matchOptions.en));
        Tabs(MenuNavigation.Settings, GameText.GraphicsAudioControlsGameNetworkLanguageReset.Get(matchOptions.en));
        Panel(56, 206, 892, 570);
        Panel(974, 206, 570, 570);
        float x = 90, w = 825;
        switch (page)
        {
            case Page.Graphics:
                preferences.res = SettingChoice(0, 244, GameText.Resolution.Get(matchOptions.en), preferences.res, "1280 × 720", "1920 × 1080", "2560 × 1440", "3840 × 2160");
                preferences.display = SettingChoice(1, 324, GameText.Display.Get(matchOptions.en), preferences.display, GameText.FullscreenWindowed.Get(matchOptions.en));
                preferences.quality = SettingChoice(2, 404, GameText.Quality.Get(matchOptions.en), preferences.quality, GameText.LowMediumHighUltra.Get(matchOptions.en));
                preferences.shadows = SettingToggle(3, 484, GameText.Shadows.Get(matchOptions.en), preferences.shadows);
                preferences.effects = SettingToggle(4, 564, GameText.ParticleEffects.Get(matchOptions.en), preferences.effects);
                preferences.fps = SettingChoice(5, 644, GameText.FpsCap.Get(matchOptions.en), preferences.fps, "30", "60", "120", "144", GameText.Unlimited.Get(matchOptions.en));

                break;
            case Page.Audio:
                AudioSettingsPanel(x, w);

                break;
            case Page.Keys:
                string[] actions = GameText.ForwardReverseLeftRightFire.Get(matchOptions.en);
                for (int j = 0; j < 2; j++)
                    Text(349 + j * 272, 230, 207, 40, GameText.Player.Get(matchOptions.en) + (j + 1), 17, j == 0 ? cyan : PlayerTwo);
                for (int i = 0; i < 5; i++)
                {
                    int y = 285 + i * 69;
                    HighlightSetting(i, y, 2, 48);
                    Left(x, y, 174, actions[i]);
                    for (int j = 0; j < 2; j++)
                    {
                        int index = j * 5 + i;
                        if (widgets.Button(349 + j * 272, y, 206, 48, bind == index ? "..." : KeyLabel(matchOptions.keys[index]), bind == index || Input.GetKey(matchOptions.keys[index]), 17))
                            bind = index;
                    }
                }
                if (bind >= 0) settingFocus = bind % 5;
                SetCaption(actions[settingFocus], KeyLabel(matchOptions.keys[settingFocus]) + " / " + KeyLabel(matchOptions.keys[settingFocus + 5]));

                Left(x, 651, w, GameText.HoldSeveralControlsTogetherDetectedKeysLightUp.Get(matchOptions.en), 17, dim);
                if (widgets.Button(x, 708, w, 45, GameText.DefaultKeys.Get(matchOptions.en)))
                    matchOptions.keys = new MatchOptions().keys;

                break;
            case Page.Game:
                matchOptions.hideTankNames = !SettingToggle(0, 244, GameText.TankPlayerName.Get(matchOptions.en), !matchOptions.hideTankNames);
                matchOptions.health = SettingToggle(1, 324, GameText.TankHealth.Get(matchOptions.en), matchOptions.health);
                matchOptions.bars = SettingToggle(2, 404, GameText.GunStatus.Get(matchOptions.en), matchOptions.bars);
                matchOptions.hints = SettingToggle(3, 484, GameText.ControlHints.Get(matchOptions.en), matchOptions.hints);
                preferences.confirm = SettingToggle(4, 564, GameText.ConfirmExit.Get(matchOptions.en), preferences.confirm);

                break;
            case Page.Network:
                HighlightSetting(0, 255, 0);
                preferences.room = widgets.InputBox(x, 255, w, GameText.RoomName.Get(matchOptions.en), preferences.room);
                if (settingFocus == 0) SetCaption(GameText.RoomName.Get(matchOptions.en), preferences.room);
                HighlightSetting(1, 339, 0);
                preferences.port = widgets.InputBox(x, 339, w, "Port", preferences.port, 5);
                if (settingFocus == 1) SetCaption("Port", preferences.port);
                preferences.adapter = SettingChoice(2, 423, GameText.Adapter.Get(matchOptions.en), preferences.adapter, GameText.Automatic.Get(matchOptions.en), "Ethernet", "Wi-Fi");
                preferences.visible = SettingToggle(3, 507, GameText.VisibleOnLan.Get(matchOptions.en), preferences.visible);

                break;
            case Page.Language:
                matchOptions.en = SettingChoice(0, 253, GameText.Language.Get(matchOptions.en), matchOptions.en ? 1 : 0, GameText.CzechName, GameText.EnglishName) == 1;
                break;
            case Page.Defaults:
                Left(x, 267, w, GameText.RestorePreferencesProfilesWillBeKept.Get(matchOptions.en), 22);
                if (widgets.Button(x, 355, w, 58, GameText.RestoreDefaults.Get(matchOptions.en), true))
                {
                    preferences = new Preferences();
                    matchOptions.health = matchOptions.bars = matchOptions.hints = true;
                    matchOptions.hideTankNames = false;
                    matchOptions.en = MatchOptions.DefaultEnglish;
                    matchOptions.keys = new MatchOptions().keys;
                    ApplySettings();
                    Open(Page.Graphics);
                }

                break;
        }

        SettingsPreview();
        if (widgets.Button(1210, 827, 334, 57, GameText.ApplyBack.Get(matchOptions.en), true))
        {
            if (localCopy != null) localCopy.hideTankNames = matchOptions.hideTankNames;
            ApplySettings();
            Save();
            if (mode == State.Paused)
                Open(Page.Pause);
            else
                MainMenu();
        }
    }
}
