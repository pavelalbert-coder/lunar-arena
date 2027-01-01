using Lunar.Matches;
using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Settings;
using Lunar.Storage;
using static Lunar.Interface.ArenaUi;
using UnityEngine;
using static UnityEngine.Mathf;
using static Lunar.Graphics.Workshop;

public partial class LunarArena
{
    private ScreenFlow screens;
    private Page page => screens.Current;
    private void Open(Page target)
    {
        if (target != page && !(settingsEdit != null && MenuNavigation.IsSettings(target)) && EditChanged && target != Page.Lost)
        {
            if (target == Page.Exit) AskChanges(CloseApplication, true);
            else AskChanges(() => screens.Open(target));
            return;
        }
        screens.Open(target);
    }
    private void MainMenu() => screens.MainMenu();
    private void Lobby() => screens.Lobby();
    private void Pause() => screens.Pause();
    private void Play() => screens.Play();
    private void ContinueRound() => screens.ContinueRound();
    private void Back()
    {
        if (prompt != Prompt.None) CancelPrompt();
        else if (windowExit) CancelWindowExit();
        else screens.Back();
    }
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
        if (ReadOnly) SetPrompt(Prompt.Storage);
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


    private void Toast(string s)
    {
        status = s;
        statusUntil = Time.unscaledTime + 2.6f;
    }

    private bool windowExit, exitConfirmed;
    // Keep the underlying screen intact when Windows requests a close.
    private bool RequestWindowExit()
    {
        if (exitConfirmed) return true;
        if (HasPrompt)
        {
            if (prompt == Prompt.Storage && !SavedProfile) SetPrompt(Prompt.FirstExit);
            return false;
        }
        if (EditChanged)
        {
            AskChanges(CloseApplication, true);
            return false;
        }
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

    private void CloseApplication()
    {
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
        Panel(425, 295, 750, 310);
        Text(460, 340, 680, 80, GameText.QuitGame.Get(en), 36, paper);
        if (widgets.Button(500, 475, 265, 60, GameText.Cancel.Get(en))) Back();
        else if (widgets.Button(835, 475, 265, 60, GameText.Quit.Get(en), true))
        {
            if (ReadOnly || data.users.Count == 0) CloseApplication();
            else SaveOperation(WriteKind.Exit);
        }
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
            if (HasPrompt)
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
        if (bind >= 0)
        {
            if (widgets.Button(56, 828, 300, 48, LocalText("ESC   ZRUŠIT ZMĚNU", "ESC   CANCEL CHANGE")))
            {
                Back();
                GUIUtility.ExitGUI();
            }
            return;
        }
        string back = page == Page.Results && Online && Server
            ? LocalText("ESC   MÍSTNOST", "ESC   LOBBY") : GameText.EscBack.Get(matchOptions.en);
        if (widgets.Button(56, 828, 188, 48, back))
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
            if (widgets.Button(56 + i * w, 120, w - 6, 52, items[i], page == q))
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
        if (prompt != Prompt.None)
        {
            // Paint the editor behind the card without registering controls or accepting input.
            if (Event.current.type == EventType.Repaint)
            {
                if (page == Page.Profiles) Profiles();
                else if (MenuNavigation.IsSettings(page)) Settings();
                else if (page == Page.Home) Home();
                widgets.BeginPass();
            }
            if (prompt == Prompt.Changes) ChangesDialog();
            else StorageDialog();
        }
        else if (windowExit || page == Page.Exit)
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

        if (!HasPrompt && Time.unscaledTime < statusUntil)
        {
            RectFill(280, 829, 775, 48, navy);
            Text(280, 829, 775, 48, status, 16, gold);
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
        if (UpdateAvailable)
        {
            FitText(50, 854, 209, 32, "LUNAR ARENA   /   " + Application.version, 15, dim);
            ReleaseBadge(267, 849);
        }
        else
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
