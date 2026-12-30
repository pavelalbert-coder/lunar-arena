using Lunar.Matches;
using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Settings;
using static Lunar.Interface.HudStyle;
using static Lunar.Interface.ArenaUi;
using UnityEngine;
using static UnityEngine.Mathf;
using static Lunar.Graphics.Workshop;

public partial class LunarArena
{
    private BattleHud hud;
    private float ui;

    private string KeyLabel(KeyCode k)
    {
        switch (k)
        {
            case KeyCode.Space:
                return GameText.Space.Get(matchOptions.en);
            case KeyCode.RightControl:
                return GameText.RightCtrl.Get(matchOptions.en);
            case KeyCode.LeftArrow:
                return "←";
            case KeyCode.RightArrow:
                return "→";
            case KeyCode.UpArrow:
                return "↑";
            case KeyCode.DownArrow:
                return "↓";
            default:
                return k.ToString().ToUpperInvariant();
        }
    }

    private string Hint(int i)
    {
        int j = TankInput.Offset(data.Keyboard(i));
        var k = matchOptions.keys;
        return KeyLabel(k[j]) + KeyLabel(k[j + 1]) + KeyLabel(k[j + 2]) + KeyLabel(k[j + 3]) + "     /     " + KeyLabel(k[j + 4]);
    }

    private void PauseHints()
    {
        if (matchOptions.local == 0)
        {
            Text(60, 810, 1480, 40, GameText.Series.Get(matchOptions.en) + "   " + series[0] + " : " + series[1] +
                "     /     " + simSpeed + "×     /     " + GameText.RRepeat.Get(matchOptions.en) + "   " +
                (repeat ? GameText.On.Get(matchOptions.en) : GameText.Off.Get(matchOptions.en)), 18, cyan);
            if (matchOptions.hints)
                Text(60, 852, 1480, 35, GameText.SimulationControls.Get(matchOptions.en), 17, paper);
        }
        else if (matchOptions.hints)
        {
            for (int i = 0; i < Here; i++)
            {
                int id = MyTank(i);
                if (id >= 0 && id < duel.tanks.Length)
                    Text(40 + i*970, 830, 550, 44, TankIds[id] + "    " + Hint(i), 18, TeamLight(duel.tanks[id].side));
            }
            Text(570, 830, 460, 44, GameText.PPauseEscMenuMSound.Get(matchOptions.en), 15, paper);
        }
    }

    private void OnGUI()
    {
        ui = Min(Screen.width / 1600f, Screen.height / 900f);
        if (ui <= 0)
            return;
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1600 * ui) / 2, (Screen.height - 900 * ui) / 2, 0), Quaternion.identity, Vector3.one * ui);
        try
        {
            if (mode != State.Hangar && Event.current.type == EventType.Repaint)
            {
                hud.Draw(ui);
            }
            if (mode != State.Fight)
                MenuGUI();
            if (mode == State.Paused && page == Page.Pause)
                PauseHints();
        }
        finally
        {
            GUI.matrix = old;
        }
    }
}
