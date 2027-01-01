using Lunar.Graphics;
namespace Lunar.Interface
{
    using System.Collections.Generic;
    using UnityEngine;
    using static UnityEngine.Mathf;
    using static Lunar.Graphics.Workshop;

    internal static partial class ArenaUi
    {
        internal static readonly Color navy = Hex("081320"), slate = Hex("23394D"), paper = Hex("F4F7FF"), dim = Hex("ACBDD0"), gold = Hex("FFB22A"), cyan = Hex("4ADFFF"), green = Hex("65EB99");
        // Measurements are valid only for the GUI style of the current Play session.
        private sealed class TextCache
        {
            internal readonly GUIStyle Label = new GUIStyle(GUI.skin.label)
                {padding = new RectOffset(), clipping = TextClipping.Clip, wordWrap = false, richText = false};
            internal readonly GUIContent Measure = new GUIContent();
            internal readonly Dictionary<(string text, float width, int size, bool bold), (string text, int size)> Fitted =
                new Dictionary<(string, float, int, bool), (string, int)>();
        }

#if UNITY_6000_7_OR_NEWER
        [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
        private static TextCache textCache;

        internal static void RectFill(float x, float y, float w, float h, Color c)
        {
            if (w <= 0 || h <= 0)
                return;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static GUIStyle PrepareLabel(int size, Color c, bool bold, TextAnchor anchor)
        {
            textCache ??= new TextCache();
            var label = textCache.Label;
            label.alignment = anchor;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = c;
            return label;
        }

        internal static void Text(float x, float y, float w, float h, string s, int size, Color c, bool bold = true, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            GUI.Label(new Rect(x, y, w, h), s, PrepareLabel(size, c, bold, anchor));
        }

        internal static void FitText(float x, float y, float w, float h, string s, int size, Color c, bool bold = true, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s) || w <= 0) return;
            var label = PrepareLabel(size, c, bold, anchor);
            var fitted = textCache.Fitted;
            var measure = textCache.Measure;
            // Both the label and CalcSize use logical UI units, before GUI.matrix scaling.
            var key = (s, w, size, bold);
            if (!fitted.TryGetValue(key, out var fit))
            {
                measure.text = s;
                int minimum = Min(13, size);
                while (label.CalcSize(measure).x > w)
                {
                    if (label.fontSize <= minimum)
                    {
                        s = ShortenMiddle(s, w);
                        break;
                    }
                    label.fontSize--;
                }
                // Reuse recurring HUD names without retaining an unlimited history of LAN listings.
                if (fitted.Count >= 128) fitted.Clear();
                fitted[key] = fit = (s, label.fontSize);
            }
            label.fontSize = fit.size;
            measure.text = fit.text;
            GUI.Label(new Rect(x, y, w, h), measure, label);
        }

        private static string ShortenMiddle(string text, float width)
        {
            var label = textCache.Label;
            var measure = textCache.Measure;
            // Keep both ends, including distinguishing suffixes, without splitting text elements.
            var starts = System.Globalization.StringInfo.ParseCombiningCharacters(text);
            int low = 2, high = starts.Length - 1;
            string best = "…";
            while (low <= high)
            {
                int keep = (low + high) / 2;
                measure.text = text[..starts[keep / 2]] + "…" + text[starts[starts.Length - (keep + 1) / 2]..];
                if (label.CalcSize(measure).x <= width)
                {
                    best = measure.text;
                    low = keep + 1;
                }
                else high = keep - 1;
            }
            return best;
        }

        internal static void Trophy(Vector2 centre, Color ink)
        {
            void Stroke(float a, float b, float c, float d) =>
                Line(centre + new Vector2(a,b), centre + new Vector2(c,d), 2, ink);
            Stroke(-6,-9,6,-9);
            for (int sign=-1;sign<=1;sign+=2)
            {
                Stroke(6*sign,-9,5*sign,0);
                Stroke(5*sign,0,0,4);
                Stroke(6*sign,-7,10*sign,-7);
                Stroke(10*sign,-7,9*sign,-2);
                Stroke(9*sign,-2,5*sign,0);
            }
            Stroke(0,4,0,9);
            Stroke(-5,9,5,9);
        }

        internal static void Line(Vector2 a, Vector2 b, float width, Color c)
        {
            var old = GUI.matrix;
            var d = b - a;
            GUI.matrix = old * Matrix4x4.TRS(a, Quaternion.Euler(0, 0, Atan2(d.y, d.x) * Rad2Deg), Vector3.one);
            RectFill(0, -width / 2, d.magnitude + .5f, width, c);
            GUI.matrix = old;
        }

        internal static void Arc(Vector2 p, float r, float fraction, Color c, bool dash = false)
        {
            for (int n = 0; n < 40 * fraction; n++)
            {
                if (dash && n % 4 == 3)
                    continue;
                float a = PI * n / 20, b = PI * (n + 1) / 20;
                Line(p + new Vector2(Sin(a), -Cos(a)) * r, p + new Vector2(Sin(b), -Cos(b)) * r, 2.4f, c);
            }
        }

        internal static void Bar(float x, float y, float w, float h, float f, Color c)
        {
            RectFill(x - 2, y - 2, w + 4, h + 4, navy);
            RectFill(x, y, w, h, slate);
            RectFill(x, y, w * Clamp01(f), h, c);
        }

        internal static void Frame(float x, float y, float w, float h, Color c, float s = 1)
        {
            RectFill(x, y, w, s, c);
            RectFill(x, y + h - s, w, s, c);
            RectFill(x, y, s, h, c);
            RectFill(x + w - s, y, s, h, c);
        }

        internal static void Panel(float x, float y, float w, float h)
        {
            RectFill(x, y, w, h, new Color(.036f, .077f, .129f, .957f));
            Frame(x, y, w, h, Hex("485E74"));
            RectFill(x, y, 74, 3, cyan);
        }

        internal static string Ratio(int a, int b) => b == 0 ? "—" : RoundToInt(100f * a / b) + " %";

        internal static void Left(float x, float y, float w, string s, int size = 20, Color? c = null, float h = 44)
        {
            Text(x, y, w, h, s, size, c ?? paper, true, TextAnchor.MiddleLeft);
        }

        internal static void FitLeft(float x, float y, float w, string s, int size = 20, Color? c = null, float h = 44)
        {
            FitText(x, y, w, h, s, size, c ?? paper, true, TextAnchor.MiddleLeft);
        }
    }
}
