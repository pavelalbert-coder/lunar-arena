using Lunar.Matches;
using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Settings;
using Lunar.Sound;
using Lunar.Storage;
using static Lunar.Interface.ArenaUi;
using UnityEngine;
using static UnityEngine.Mathf;
using static Lunar.Graphics.Workshop;

public partial class LunarArena
{
    private ScreenFlow screens;
    private Page page => screens.Current;
    private void Open(Page target) => screens.Open(target);
    private void MainMenu() => screens.MainMenu();
    private void Lobby() => screens.Lobby();
    private void Pause() => screens.Pause();
    private void Play() => screens.Play();
    private void ContinueRound() => screens.ContinueRound();
    private void Back() => screens.Back();
    private Texture2D hero, localArt, lanArt, lanIslands, orbitalBay, atlas;
    private TankPortraits portraits;
    private MenuControls widgets;
    private int bind = -1, selected;
    private bool repeat, muted;
    private string status = "";
    private float statusUntil;
    private readonly SaveRepository saves = new SaveRepository();

    private void InitMenu()
    {
        widgets = new MenuControls(sound.Click);
        hero = Resources.Load<Texture2D>("CommandArt");
        localArt = Resources.Load<Texture2D>("LocalArt");
        lanIslands = Resources.Load<Texture2D>("LanIslands");
        lanArt = Resources.Load<Texture2D>("LanArt");
        orbitalBay = Resources.Load<Texture2D>("OrbitalBay");
        atlas = Resources.Load<Texture2D>("PanelArt");
        portraits = new TankPortraits();
        matchOptions = saves.LoadMatch();
        LoadSettings();
        data.NormalizeSeats(matchOptions.names);
        ApplyProfiles();
        if (data.users.Count == 0) Open(Page.Profiles);
        mode = State.Hangar;
    }

    [System.NonSerialized]
    private MatchOptions beforeSimulation;

    private void RestoreLocal()
    {
        if (beforeSimulation != null)
        {
            saves.SaveSimulation(matchOptions, beforeSimulation);
            matchOptions = beforeSimulation;
            beforeSimulation = null;
        }
    }

    private void EnterSimulation()
    {
        beforeSimulation = matchOptions;
        matchOptions = matchOptions.Copy();
        matchOptions.Format(0, 4);
        saves.LoadSimulation(matchOptions);
        Roll();
        Lobby();
    }


    private void Save()
    {
        if (!GameAudio.Automated && guard && !guard.Silent && !diagnostics.measuring && !diagnostics.audioTest && preferences != null && data != null)
            saves.Save(matchOptions, beforeSimulation, localCopy, preferences, data);
    }

    private void Toast(string s)
    {
        status = s;
        statusUntil = Time.unscaledTime + 2.6f;
    }

    private bool windowExit, exitConfirmed;
    private bool simulateSaveFailure;
    private string ExitWarning => simulateSaveFailure ? GameText.SaveFailed.Get(matchOptions.en) : saves.Warning(matchOptions.en);

    // Keep the underlying screen intact when Windows requests a close.
    private bool RequestWindowExit()
    {
        if (exitConfirmed) return true;
        if (windowExit || page == Page.Exit) return false;
        if (mode == State.Fight && Online && Server) NetPause(true);
        windowExit = true;
        widgets.ResetFocus();
        return false;
    }

    private void CancelWindowExit()
    {
        windowExit = false;
        widgets.ResetFocus();
    }

    private void Quit(bool discard = false)
    {
        if (!discard)
        {
            Save();
            if (ExitWarning != null)
            {
                widgets.ResetFocus();
                return;
            }
        }
        exitConfirmed = true;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void ExitDialog()
    {
        bool en = matchOptions.en;
        string warning = ExitWarning;
        bool failed = warning != null;
        if (failed)
        {
            Panel(315, 295, 970, 310);
            Text(345, 320, 910, 70, GameText.QuitGame.Get(en), 36, paper);
            Text(345, 390, 910, 60, warning, 20, gold);
        }
        else
        {
            Panel(425, 295, 750, 310);
            Text(460, 340, 680, 80, GameText.QuitGame.Get(en), 36, paper);
        }

        if (widgets.Button(failed ? 355 : 500, 475, 265, 60, GameText.Cancel.Get(en)))
        {
            if (windowExit) CancelWindowExit();
            else Back();
            return;
        }
        if (!failed)
        {
            if (widgets.Button(835, 475, 265, 60, GameText.Quit.Get(en), true)) Quit();
            return;
        }
        if (!saves.ReadOnly && widgets.Button(640, 475, 250, 60, GameText.RetrySave.Get(en), true, 18))
            Quit();
        else if (widgets.Button(910, 475, 335, 60, GameText.QuitWithoutSaving.Get(en), false, 18))
            Quit(discard: true);
    }

    private bool RoundButton(float y)
    {
        if (Finished)
            return widgets.Button(508, y, 584, 58, GameText.Results.Get(matchOptions.en), true);
        if (roundHeld)
        {
            if (Online && !Server)
            {
                DisabledButton(508, y, 584, 58, GameText.WaitingForTheHostToStart.Get(matchOptions.en));
                return false;
            }
            return widgets.Button(508, y, 584, 58, LocalText("DALŠÍ KOLO", "NEXT ROUND"), true, 23);
        }
        float seconds = RoundLeft;
        string label = GameText.NextRoundIn.Get(matchOptions.en) + Max(1, CeilToInt(seconds)) + " s";
        bool clicked = widgets.Button(508, y, 584, 58, label, true, 23);
        RectFill(508, y + 58, 584, 4, navy);
        RectFill(508, y + 58, 584 * seconds / RoundDelay, 4, cyan);
        return clicked;
    }

    private bool ModeInput()
    {
        if (mode == State.Fight)
        {
            if (Down(KeyCode.Escape) || Down(KeyCode.P))
            {
                Pause();
                return true;
            }

            if (matchOptions.local == 0)
            {
                if (Down(KeyCode.Plus) || Down(KeyCode.Equals) || Down(KeyCode.KeypadPlus))
                    simSpeed = Min(4, simSpeed * 2);
                if (Down(KeyCode.Minus) || Down(KeyCode.KeypadMinus))
                    simSpeed = Max(.5f, simSpeed / 2);
            }

            return false;
        }

        if (mode == State.End)
        {
            Animate(Time.deltaTime);
            if (matchOptions.local == 0 && Finished && (Down(KeyCode.Escape) || EnterPressed))
                repeat = false;
            if (page == Page.Round)
            {
                if (!Finished)
                {
                    if (Down(KeyCode.Escape)) roundHeld = true;
                    else if (EnterPressed || !roundHeld && RoundLeft <= 0) ContinueRound();
                    return true;
                }

                // A series is an explicit simulation-only opt-in, independent of the round timer.
                if (matchOptions.local == 0 && repeat && Time.unscaledTime - overAt > 2)
                {
                    Roll();
                    Play();
                    return true;
                }
            }
        }

        if (Down(KeyCode.Escape))
        {
            Back();
            return true;
        }

        if (bind >= 0)
        {
            ReadBinding();
            return true;
        }

        if (mode == State.Paused && page == Page.Pause && Down(KeyCode.P))
        {
            Back();
            return true;
        }

        if (widgets.Editing)
            return true;
        MenuInput();
        return true;
    }

    private void MenuInput()
    {
        int move = (Down(KeyCode.DownArrow) || Down(KeyCode.RightArrow) || Down(KeyCode.Tab) ? 1 : 0) - (Down(KeyCode.UpArrow) || Down(KeyCode.LeftArrow) ? 1 : 0);
        widgets.Move(move);

        if (EnterPressed)
        {
            if (windowExit)
                widgets.Activate();
            else if (mode == State.End && page == Page.Round)
                ContinueRound();
            else if (!widgets.Keyboard && (page == Page.Room || page == Page.Simulation) && !Online)
                Play();
            else if (page == Page.Local || page == Page.LAN)
                widgets.ActivateCard(selectedMode);
            else
                widgets.Activate();
        }

    }

    private void Title(string text)
    {
        GUI.DrawTextureWithTexCoords(new Rect(56, 30, 192, 62), hero, new Rect(.032f, .796f, .32f, .166f));
        RectFill(278, 32, 3, 56, cyan);
        FitLeft(310, 27, 960, text.ToUpperInvariant(), 39, paper, 70);
        RectFill(56, 812, 1488, 1, slate);
        if (page != Page.Local && page != Page.LAN && !(page == Page.Profiles && data.users.Count == 0)) BackButton();
    }

    private void BackButton()
    {
        if (MenuNavigation.IsSettings(page) && page != Page.Defaults)
        {
            // Key capture has its own cancel button in place of Apply.
            if (bind < 0)
                Left(57, 830, 860, page == Page.Network && widgets.Editing
                    ? LocalText("Esc použije zadané hodnoty a vrátí tě zpět.", "Esc applies the entered values and takes you back.")
                    : LocalText("Esc použije změny a vrátí tě zpět.", "Esc applies changes and takes you back."), 18, dim);
            return;
        }
        if (widgets.Button(56, 828, 188, 48, GameText.EscBack.Get(matchOptions.en)))
        {
            Back();
            GUIUtility.ExitGUI();
        }
    }

    private bool Toggle(float x, float y, float w, string s, bool b) => widgets.Row(x, y, w, s, b ? 1 : 0, GameText.No.Get(matchOptions.en), GameText.Yes.Get(matchOptions.en)) == 1;

    private void Tabs(Page[] pages, string[] items)
    {
        float w = 1488f / items.Length;
        for (int i = 0; i < items.Length; i++)
        {
            Page q = pages[i];
            if (widgets.Button(56 + i * w, 120, w - 6, 54, items[i], page == q))
                Open(q);
        }
    }

    private void MenuGUI()
    {
        widgets.BeginPass();
        if (mode == State.Hangar)
        {
            RectFill(-3000, -3000, 7600, 6900, Color.black);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, 1600, 900), atlas, new Rect(0, .5f, .5f, .5f));
            RectFill(0, 0, 1600, 900, new Color(.01f, .04f, .09f, .76f));
        }
        else
        {
            RectFill(-3000, -3000, 7600, 6900, new Color(.01f, .035f, .07f, .77f));
            if (page == Page.Results || page == Page.Report)
                RectFill(0,0,1600,112,navy);
        }
        if (windowExit || page == Page.Exit)
            ExitDialog();
        else if (Online && (mode == State.Paused || mode == State.End && page == Page.Round))
            NetworkOverlay();
        else
            switch (page)
            {
                case Page.Home:
                    Home();
                    break;
                case Page.Local:
                    Local();
                    break;
                case Page.Room:
                case Page.Simulation:
                case Page.Map:
                case Page.Rules:
                case Page.Bots:
                    Room();
                    DrawNpcTip();
                    break;
                case Page.Hangar:
                case Page.Compare:
                    Garage();
                    break;
                case Page.LAN:
                case Page.Browse:
                case Page.Join:
                case Page.Host:
                case Page.IP:
                case Page.Waiting:
                case Page.Lost:
                    Lan();
                    break;
                case Page.Profiles:
                    Profiles();
                    break;
                default:
                    if (MenuNavigation.IsSettings(page))
                        Settings();
                    else
                        Results();
                    break;
            }

        if (Time.unscaledTime < statusUntil)
        {
            RectFill(280, 829, 775, 48, navy);
            Text(280, 829, 775, 48, status, 16, gold);
        }

        // One persistent status, independent of temporary notifications.
        string warning = saves.Warning(matchOptions.en);
        if (warning != null && !windowExit && page != Page.Exit)
        {
            RectFill(380, 0, 840, 30, navy);
            Text(380, 0, 840, 30, warning, 18, gold);
        }
        widgets.EndPass();
    }

    // Icon centres in the original 1600 x 900 artwork. All labels are drawn live.
    private static readonly int[] HomeIconY = {330, 391, 451, 537, 596, 655, 742, 803};

    private void Home()
    {
        GUI.DrawTexture(new Rect(0, 0, 1600, 900), hero);
        // Replace the baked menu with a dark strip sampled from the left edge.
        GUI.DrawTextureWithTexCoords(new Rect(0, 218, 464, 682), hero, new Rect(.004f, .004f, .017f, 674f/900));
        for (int j = 0; j < 24; j++)
            RectFill(464+j*4, 218, 4, 682, new Color(.01f,.035f,.07f,1-j/24f));

        var titles = GameText.HomeTitles.Get(matchOptions.en);
        float y = 235;
        for (int i = 0; i < MenuNavigation.Home.Length; i++)
        {
            Page target = MenuNavigation.Home[i];
            if (target == Page.Hangar || target == Page.Graphics)
            {
                RectFill(53, y+10, 410, 2, slate);
                RectFill(53, y+10, 112, 2, cyan);
                y += 24;
            }
            bool selected = widgets.IsFocused(i);
            GUI.DrawTextureWithTexCoords(new Rect(64, y+6, 54, 48), hero,
                new Rect(64f/1600, 1-(HomeIconY[i]+24)/900f, 54f/1600, 48f/900));
            if (selected)
            {
                RectFill(52, y+5, 4, 50, gold);
                RectFill(130, y+2, 334, 56, gold);
            }
            Text(151, y, 309, 60, titles[i], 26, selected ? navy : paper, true, TextAnchor.MiddleLeft);
            if (widgets.Button(50, y, 416, 60, "", false, 18, true))
            {
                if (target == Page.Simulation)
                    EnterSimulation();
                else
                {
                    if (target == Page.Local && matchOptions.local == 0)
                        matchOptions.Format(2, 0);
                    Open(target);
                }
                return;
            }
            y += 69;
        }
        Text(50, 854, 416, 32, "LUNAR ARENA   /   " + Application.version + "   •   " + GameText.LocalPlayLan.Get(matchOptions.en), 15, dim);
        HomeProfile();
    }

    private void Local()
    {
        Title(matchOptions.en ? "Local play" : "Lokální hra");
        int i = ChooseMode(false);
        if (i < 0) return;
        int humans = i == 1 ? 1 : 2;
        if (!CanStart(humans)) return;
        matchOptions.ResetBotNames();
        matchOptions.Format(humans, i == 0 ? 0 : matchOptions.local == humans && matchOptions.bots > 0 ? matchOptions.bots : i == 1 ? 1 : 4);
        ApplyProfiles();
        Roll();
        Lobby();
    }
}
