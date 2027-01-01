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
        // Printable Unity key codes map to ASCII. Keep the number row distinct from the keypad.
        if ((int)k >= '!' && (int)k <= '~') return char.ToUpperInvariant((char)k).ToString();
        if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9)
            return "Num " + ((int)k - (int)KeyCode.Keypad0);
        return k switch
        {
            KeyCode.Space => GameText.Space.Get(matchOptions.en),
            KeyCode.LeftArrow => "←",
            KeyCode.RightArrow => "→",
            KeyCode.UpArrow => "↑",
            KeyCode.DownArrow => "↓",
            KeyCode.LeftControl => LocalText("Levý Ctrl", "Left Ctrl"),
            KeyCode.RightControl => GameText.RightCtrl.Get(matchOptions.en),
            KeyCode.LeftShift => LocalText("Levý Shift", "Left Shift"),
            KeyCode.RightShift => LocalText("Pravý Shift", "Right Shift"),
            KeyCode.LeftAlt => LocalText("Levý Alt", "Left Alt"),
            KeyCode.RightAlt => LocalText("Pravý Alt", "Right Alt"),
            KeyCode.LeftWindows => LocalText("Levý Win", "Left Win"),
            KeyCode.RightWindows => LocalText("Pravý Win", "Right Win"),
            KeyCode.LeftCommand => LocalText("Levý Cmd", "Left Cmd"),
            KeyCode.RightCommand => LocalText("Pravý Cmd", "Right Cmd"),
            KeyCode.KeypadPlus => "Num +",
            KeyCode.KeypadMinus => "Num -",
            KeyCode.KeypadMultiply => "Num *",
            KeyCode.KeypadDivide => "Num /",
            KeyCode.KeypadPeriod => "Num .",
            KeyCode.KeypadEquals => "Num =",
            KeyCode.KeypadEnter => "Num Enter",
            KeyCode.Return => "Enter",
            KeyCode.PageUp => "Page Up",
            KeyCode.PageDown => "Page Down",
            KeyCode.CapsLock => "Caps Lock",
            KeyCode.Numlock => "Num Lock",
            KeyCode.ScrollLock => "Scroll Lock",
            KeyCode.Print => "Print Scr",
            _ => k.ToString()
        };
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
