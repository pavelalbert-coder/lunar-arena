using Lunar.Graphics;
namespace Lunar.Interface
{
    using static Lunar.Interface.ArenaUi;
    using UnityEngine;
    using static UnityEngine.Mathf;
    using static Lunar.Graphics.Workshop;

    internal static class HudStyle
    {
        internal const float HeaderHeight = 88f;
        internal static readonly Color HudInk = Hex("040C14"), HudPanel = Hex("07131E");
        internal static readonly Color HudBlue = Hex("0AE4FF"), HudOrange = Hex("FF6237");
        internal static readonly Color HudAmber = Hex("FFC13C"), HudLow = Hex("FF4B48");
        internal static readonly string[] TankIds = {"1","2","3","4","5","6","7","8"};
        internal static Color TeamLight(int side) => side == 0 ? HudBlue : HudOrange;

        internal static readonly Color OutPanel = Hex("17191D"), OutLine = Hex("858B94"),
            OutText = Hex("B8BDC5"), OutDim = Hex("777E88"), OutDivider = Hex("414448");

        internal static void NeonFrame(Rect r, Color c, float cut, Color? background = null)
        {
            Color fill = background ?? HudPanel;
            float l = r.x, y = r.y, h = r.height, w = r.width;
            // Avoid overlapping translucent fills on the home profile.
            if (fill.a < 1)
            {
                RectFill(l + cut, y, w - cut*2, cut, fill);
                RectFill(l + cut, y+h-cut, w - cut*2, cut, fill);
            }
            else RectFill(l + cut, y, w - cut*2, h, fill);
            RectFill(l, y + cut, w, h - 2*cut, fill);
            RectFill(l + cut, y, w - 2*cut, 1.5f, c);
            RectFill(l + cut, y+h-1.5f, w - 2*cut, 1.5f, c);
            RectFill(l, y+cut, 1.4f, h-2*cut, c);
            RectFill(l+w-1.4f, y+cut, 1.4f, h-2*cut, c);
            for (int j = 0; j < 4; j++)
            {
                float x0 = j%2 == 0 ? l+.6f : l+w-.6f;
                float y0 = j<2 ? y+.6f : y+h-.6f;
                Line(new Vector2(x0, y0+(j<2 ? cut : -cut)),
                     new Vector2(x0+(j%2 == 0 ? cut : -cut), y0), 1.5f, c);
            }
        }
    }
}
