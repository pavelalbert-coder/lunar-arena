using Lunar.Graphics;
namespace Lunar.Interface
{
    using UnityEngine;
    using static UnityEngine.Mathf;
    using static Lunar.Interface.ArenaUi;
    using static Lunar.Graphics.Workshop;

    // Per-instance IMGUI state. Each pass registers controls in their visual order.
    internal sealed class MenuControls
    {
        private readonly System.Action click;
        private GUIStyle input;
        // A capture queues a click in logical coordinates, without moving the desktop pointer.
        internal Event TestPointer { private get; set; }
        internal bool TestFocusNextInput { private get; set; }
        internal Event TestKey { private get; set; }
        private int focus, buttons, prevButtons;
        private bool activate, clearInput;
        internal bool Keyboard { get; private set; }
        internal bool HasPaintedButtons => prevButtons > 0;
        internal bool Editing { get; private set; }

        internal MenuControls(System.Action click) => this.click = click;

        internal void ResetFocus()
        {
            activate = false;
            focus = 0;
            clearInput = true;
            Editing = false;
            Keyboard = false;
        }

        internal void Move(int direction)
        {
            if (direction == 0) return;
            Keyboard = true;
            int count = Max(1, prevButtons);
            focus = (focus + direction + count) % count;
        }

        internal void Activate()
        {
            Keyboard = true;
            activate = true;
        }

        // A stationary pointer from the previous page must not select a row in the new tab.
        private Vector2 settingsPointer;
        private bool settingsHover;

        internal void StartSettingsTab()
        {
            settingsPointer = Input.mousePosition;
            settingsHover = false;
        }

        internal bool Highlights(Rect area, int count)
        {
            var e = Event.current;
            Vector2 pointer = Input.mousePosition;
            if (pointer != settingsPointer || e.type == EventType.MouseDown)
            {
                settingsPointer = pointer;
                settingsHover = true;
                Keyboard = false;
            }
            return Keyboard ? focus >= buttons && focus < buttons + count :
                settingsHover && area.Contains(e.mousePosition);
        }

        internal bool IsFocused(int index) => focus == index;

        // Keep the selected binding focused even if capture started with a mouse click.
        internal void FocusLastButton()
        {
            focus = buttons - 1;
            Keyboard = true;
        }

        internal void CancelActivation() => activate = false;

        internal void BeginPass()
        {
            buttons = 0;
            if (!clearInput) return;
            GUIUtility.keyboardControl = 0;
            clearInput = false;
        }

        internal void EndPass()
        {
            // An unconsumed click on the panel leaves the text field just like a button click.
            var pointer = Event.current.type == EventType.Layout && TestPointer != null ? TestPointer : Event.current;
            if (Editing && pointer.type == EventType.MouseDown && pointer.button == 0)
                GUIUtility.keyboardControl = 0;
            if (Event.current.type == EventType.Layout) TestPointer = null;
            if (Event.current.type != EventType.Repaint) return;
            Editing = GUIUtility.keyboardControl != 0;
            prevButtons = buttons;
            focus = Clamp(focus, 0, Max(0, buttons - 1));
            activate = false;
        }

        internal int CardSelection(int previous)
        {
            if (Keyboard) return focus < 3 ? focus : previous;
            var mouse = Event.current.mousePosition;
            for (int i = 0; i < 3; i++)
                if (new Rect(56+504*i, 142, 478, 602).Contains(mouse)) return i;
            return previous;
        }

        // Retain physical card indices for mouse and keyboard navigation.
        internal void SkipCard()
        {
            if (buttons++ == focus) activate = false;
        }

        internal void ActivateCard(int index)
        {
            if (!Keyboard) focus = index;
            Activate();
        }

        internal bool Button(float x, float y, float w, float h, string text, bool hot = false, int font = 19, bool art = false)
        {
            bool pressed = CustomButton(new Rect(x, y, w, h), out bool hover);
            if (!art)
            {
                RectFill(x, y, w, h, hot ? gold : hover ? Hex("20415A") : Hex("112336"));
                Frame(x, y, w, h, hover ? cyan : hot ? gold : Hex("425C71"), hover ? 3 : 1);
                Text(x + 4, y, w - 8, h, text, font, hot ? navy : paper);
            }
            else if (hover)
            {
                RectFill(x, y, w, h, new Color(1, .7f, .18f, .12f));
                Frame(x, y, w, h, gold, 3);
            }

            return pressed;
        }

        internal bool CustomButton(Rect area, out bool hover)
        {
            var e = TestPointer != null && Event.current.type == EventType.Layout ? TestPointer : Event.current;
            if (e.type == EventType.MouseMove) Keyboard = false;
            int id = buttons++;
            bool over = area.Contains(e.mousePosition);
            hover = Keyboard ? id == focus : over;
            return Pressed(e, over, id);
        }

        private bool Pressed(Event e, bool over, int id)
        {
            if ((e.type == EventType.MouseDown && over && e.button == 0) || (e.type == EventType.Layout && activate && focus == id))
            {
                if (e.type == EventType.MouseDown)
                    e.Use();
                activate = false;
                GUIUtility.keyboardControl = 0;
                click();
                return true;
            }

            return false;
        }

        internal int Choice(float x, float y, float w, int n, string[] items, int font = 18)
        {
            n = Clamp(n, 0, items.Length - 1);
            if (Button(x, y, 40, 44, "‹", false, 26))
                n = (n + items.Length - 1) % items.Length;
            if (Button(x + 43, y, w - 86, 44, items[n], false, font) || Button(x + w - 40, y, 40, 44, "›", false, 26))
                n = (n + 1) % items.Length;
            return n;
        }

        internal int Row(float x, float y, float w, string caption, int index, params string[] items)
        {
            Left(x, y, w * .45f, caption, 18);
            return Choice(x + w * .45f, y, w * .55f, index, items);
        }

        internal string InputBox(float x, float y, float w, string caption, string value, int max = 16, bool secret = false)
        {
            Left(x, y, w * .45f, caption, 18);
            if (input == null)
                input = new GUIStyle(GUI.skin.textField)
                {fontSize = 20, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 8, 0, 0)};
            var rect = new Rect(x + w * .45f, y, w * .55f, 44);
            Frame(rect.x - 1, y - 1, rect.width + 2, 46, cyan);
            if (secret) return GUI.PasswordField(rect, value, '*', max, input);
            // UI checks use the real text field and its keyboard focus without sending OS input.
            if (TestFocusNextInput && Event.current.type == EventType.Repaint)
            {
                TestFocusNextInput = false;
                GUI.SetNextControlName("CaptureInput");
                string result = GUI.TextField(rect, value, max, input);
                GUI.FocusControl("CaptureInput");
                return result;
            }
            if (TestKey == null || Event.current.type != EventType.Layout)
                return GUI.TextField(rect, value, max, input);
            var previous = Event.current;
            Event.current = TestKey;
            TestKey = null;
            try { return GUI.TextField(rect, value, max, input); }
            finally { Event.current = previous; }
        }
    }
}
