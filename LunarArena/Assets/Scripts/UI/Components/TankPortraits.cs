using Lunar.Simulation;
namespace Lunar.Interface
{
    using UnityEngine;

    internal sealed class TankPortraits
    {
        private readonly Texture2D[] stills = new Texture2D[GameRules.ModelCount];
        private const int Width = 112, Height = 78;
        private readonly Texture2D[] mini = new Texture2D[GameRules.MaxTanks];
        private readonly Texture2D[] gray = new Texture2D[GameRules.MaxTanks];
        private readonly bool[] grayValid = new bool[GameRules.MaxTanks];
        private readonly Color32[] pixels = new Color32[Width*Height];
        private readonly (int, Color, int)[] keys = new (int, Color, int)[GameRules.MaxTanks];

        // Small independent textures so a repaint never recolours the full size portrait.
        internal Texture2D Mini(int slot, int model, Color tint, int pattern)
        {
            var key = (model, tint, pattern);
            if (mini[slot] && keys[slot].Equals(key)) return mini[slot];
            var src = stills[model];
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                float u = (x+.5f)/Width, v = (y+.5f)/Height;
                pixels[y*Width+x] = Paint(src.GetPixelBilinear(u,v), tint, pattern, (int)(u*src.width), (int)(v*src.height));
            }
            if (!mini[slot]) mini[slot] = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            mini[slot].SetPixels32(pixels);
            mini[slot].Apply();
            keys[slot] = key;
            grayValid[slot] = false;
            return mini[slot];
        }

        // Mini invalidates this copy when a player changes vehicle, tint or camouflage.
        internal Texture2D GrayMini(int slot)
        {
            if (!grayValid[slot] || !gray[slot])
            {
                // Mini textures are RGBA32 without mipmaps. Reuse the paint buffer.
                mini[slot].GetRawTextureData<Color32>().CopyTo(pixels);
                gray[slot] = Grayscale(mini[slot], gray[slot], pixels);
                grayValid[slot] = true;
            }

            return gray[slot];
        }

        internal static Texture2D Grayscale(Texture2D src) =>
            Grayscale(src, null, src.GetPixels32());

        private static Texture2D Grayscale(Texture2D src, Texture2D output, Color32[] pixels)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                byte y = (byte)((54*p.r + 183*p.g + 19*p.b) >> 8);
                pixels[i] = new Color32(y,y,y,p.a);
            }
            if (!output) output = new Texture2D(src.width,src.height,TextureFormat.RGBA32,false);
            output.SetPixels32(pixels);
            output.Apply(false);
            return output;
        }

        private static Color32 Paint(Color32 v, Color tint, int pattern, int x, int y)
        {
            if (v.a == 0 || v.b < v.g * 1.35f || v.b < v.r * 1.65f || v.b < 48) return v;
            float f = v.b / 255f;
            if (pattern == 1 && (x+y/2)%136 < 35 || pattern == 2 && ((x/25*31) ^ (y/15*17))%7 < 3)
                f *= .54f;
            Color mixed = tint*f;
            mixed.a = v.a/255f;
            return mixed;
        }

        internal TankPortraits()
        {
            for (int i = 0; i < stills.Length; i++)
                stills[i] = Resources.Load<Texture2D>("Still" + Duel.Names[i]);
        }

        internal Texture2D this[int model] => stills[model];

        internal void Release()
        {
            foreach (var icon in mini)
                if (icon) Object.Destroy(icon);
            foreach (var icon in gray)
                if (icon) Object.Destroy(icon);
        }
    }
}
