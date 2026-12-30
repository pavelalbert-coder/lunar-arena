namespace Lunar.Interface
{
    using static Lunar.Interface.HudStyle;
    using static Lunar.Interface.ArenaUi;
    using UnityEngine;
    using static UnityEngine.Mathf;

    // Only the straight runs stretch. The bevel and the luminous core keep the
    // same cross-section around all four corners, independent of the map size.
    internal sealed class ArenaRim
    {
        internal const float RimWidth = 12f;
        private const int Corner = 48;
        private Texture2D rimTexture;

        private static Color Titanium(float distance)
        {
            if (distance > RimWidth)
            {
                float fade = Exp(-(distance-RimWidth)*.21f);
                return new Color(.015f,.22f+.34f*fade,.28f+.42f*fade,.55f*fade);
            }
            float d = Abs(distance-10);
            Color metal = Color.Lerp(HudPanel, slate, Clamp01(1-Abs(distance-5)*.24f));
            metal = Color.Lerp(metal, new Color(.11f,.58f,.72f), Clamp01(1-Abs(distance-3)*1.5f)*.7f);
            metal = Color.Lerp(metal, HudBlue, Exp(-d*.53f));
            return Color.Lerp(metal, new Color(.83f,1,1), Clamp01((1.45f-d)*1.45f));
        }

        private static Texture2D CreateRim()
        {
            const int half = Corner*2, size = 2*half+2;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,true)
            {
                name = "Arena | Titanium", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size*size];
            for (int j=0; j<size; j++)
            for (int i=0; i<size; i++)
            {
                float x = (Min(i,size-1-i)+.5f)*.5f;
                float y = (Min(j,size-1-j)+.5f)*.5f;
                float d = Min(Min(x,y),(x+y-19)*.70710678f);
                pixels[j*size+i] = Titanium(d);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        internal void Release()
        {
            if (rimTexture) Object.Destroy(rimTexture);
        }

        internal void Draw(float ui, Vector2 a, Vector2 b)
        {
            if (!rimTexture) rimTexture = CreateRim();
            float width = Screen.width/ui, height = Screen.height/ui;
            float left = 800-width/2, top = 450-height/2;
            float x0 = a.x-RimWidth, x1 = b.x+RimWidth;
            float y0 = a.y-RimWidth, y1 = b.y+RimWidth;
            RectFill(left,top,width,HeaderHeight,HudInk);
            // Extra space on non-16:9 windows stays outside the reflecting rail.
            RectFill(left,y0,x0-left+.5f,y1-y0,HudPanel);
            RectFill(x1-.5f,y0,left+width-x1+.5f,y1-y0,HudPanel);
            RectFill(left,y1-.5f,width,top+height-y1+.5f,HudPanel);
            float span = Corner*2f/rimTexture.width;
            for (int row=0; row<3; row++)
            for (int col=0; col<3; col++)
            {
                if (row==1 && col==1) continue;
                float x = col==0 ? x0 : col==1 ? x0+Corner : x1-Corner;
                float y = row==0 ? y0 : row==1 ? y0+Corner : y1-Corner;
                float w = col==1 ? x1-x0-2*Corner : Corner;
                float h = row==1 ? y1-y0-2*Corner : Corner;
                float u = col==0 ? 0 : col==1 ? span : 1-span;
                float v = row==0 ? 1-span : row==1 ? span : 0;
                GUI.DrawTextureWithTexCoords(new Rect(x,y,w,h),rimTexture,
                    new Rect(u,v,col==1 ? 1-2*span : span,row==1 ? 1-2*span : span));
            }
        }
    }
}
