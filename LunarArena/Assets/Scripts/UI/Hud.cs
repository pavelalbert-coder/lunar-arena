using Lunar.Matches;
using Lunar.Interface;
using Lunar.Settings;
using UnityEngine;
using static UnityEngine.Mathf;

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
            if (mode != State.Fight || windowExit)
                MenuGUI();
        }
        finally
        {
            GUI.matrix = old;
        }
    }
}
