using Lunar.Simulation;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Lunar.Interface
{
    // HUD units follow the same 1600 x 900 projection as the tank markers.
    internal sealed class PlasmaShots
    {
        private readonly Dictionary<Color, Texture2D> bodies = new Dictionary<Color, Texture2D>();
        private readonly Texture2D[] sprites = new Texture2D[GameRules.MaxTanks];
        private readonly Color[] colors = new Color[GameRules.MaxTanks];
        private readonly Texture2D shadow = MakeTexture(64, 40, Shadow);
        private readonly Texture2D smoke = MakeTexture(96, 48, Smoke);
        private readonly Duel.Shell probe = new Duel.Shell();
        private readonly System.Action<string, float, float, int> onBounce;
        private Vector2 origin;
        private float clearance;

        internal PlasmaShots() => onBounce = Hit;

        internal void Prepare(int owner, Color paint)
        {
            if (!bodies.TryGetValue(paint, out var sprite))
            {
                sprite = MakeTexture(144, 96, (x,y) => Plasma(x,y,paint));
                bodies.Add(paint,sprite);
            }
            sprites[owner] = sprite;
            colors[owner] = paint;
        }

        internal void Release()
        {
            foreach (var texture in bodies.Values) Object.Destroy(texture);
            bodies.Clear();
            Object.Destroy(shadow);
            Object.Destroy(smoke);
        }

        private static Texture2D MakeTexture(int w, int h, System.Func<float,float,Color> sample)
        {
            var texture = new Texture2D(w,h,TextureFormat.RGBA32,true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var pixels = new Color32[w*h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y*w+x] = sample((x+.5f)/w, (y+.5f)/h);
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        private static Color Plasma(float u, float v, Color paint)
        {
            // Two smooth half ellipses meet at the widest point, one third behind the nose.
            float x = (u-.5f)*6 - .6f, y = (v-.5f)*4;
            x /= x > 0 ? 1.1f : 2.3f;
            float r = Sqrt(x*x + y*y);
            Color rim = Color.Lerp(paint, new Color(.035f,.07f,.16f), .57f);
            Color c = Color.Lerp(Color.white, paint, SmoothStep(0,1,(r-.59f)/.22f));
            c = Color.Lerp(c, rim, SmoothStep(0,1,(r-.85f)/.14f));
            float glow = .25f * SmoothStep(1,0,(r-1)/.52f);
            float edge = SmoothStep(0,1,(r-.97f)/.07f);
            c = Color.Lerp(c, paint, edge);
            c.a = Lerp(1,glow,edge);
            return c;
        }

        private static Color Shadow(float u, float v)
        {
            float x = 2*u-1, y = 2*v-1;
            float a = Max(0,1-x*x-y*y);
            return new Color(.025f,.045f,.08f,.62f*a*a);
        }

        private static Color Smoke(float u, float v)
        {
            float y = (v-.5f)*2;
            float a = Max(0,1-y*y*(1+1.5f*u));
            return new Color(1,1,1,a*a*SmoothStep(0,1,u/.86f)*SmoothStep(1,0,(u-.82f)/.18f));
        }

        private void Hit(string kind, float x, float z, int owner)
        {
            clearance = Min(clearance, Vector2.Distance(origin, new Vector2(x,z)));
        }

        // Trace a reusable, independent probe backwards to the most recent reflecting face.
        // Snapshot clients need no projectile identity or trail history.
        private float ClearRun(Field field, Duel.Shell shot, float limit)
        {
            origin = new Vector2(shot.x,shot.z);
            probe.x = shot.x;
            probe.z = shot.z;
            probe.dx = -shot.dx;
            probe.dz = -shot.dz;
            clearance = limit;
            if (field.Travel(probe,limit,onBounce))
                clearance = Min(clearance, Vector2.Distance(origin, new Vector2(probe.x,probe.z)));
            return clearance;
        }

        internal void Draw(Field field, Duel.Shell shot, Vector2 ground, float scale)
        {
            float arc = PI * Clamp01(shot.left / shot.total);
            float height = Sin(arc);
            // The camera fits a 2:1 field. Preserve the original size at half-height 9.
            float mapScale = 9f / field.h;
            float lift = 24 * mapScale;
            float width = (12 + 7.5f*height) * mapScale;
            float length = width*1.7f;
            // Differentiate screen position with respect to distance travelled.
            var tangent = new Vector2(shot.dx*scale, -shot.dz*scale + lift*PI*Cos(arc)/shot.total);
            float speed = tangent.magnitude;
            if (speed < .001f) tangent = new Vector2(shot.dx,-shot.dz);
            var turn = Quaternion.Euler(0,0,Atan2(tangent.y,tangent.x)*Rad2Deg);
            var saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(ground,turn,Vector3.one);
            GUI.DrawTexture(new Rect(-.55f*length,-.55f*width,1.1f*length,1.1f*width),shadow);
            ground.y -= lift*height;
            GUI.matrix = saved * Matrix4x4.TRS(ground,turn,Vector3.one);
            float run = ClearRun(field,shot,Min(shot.total-shot.left,1.5f*length/Max(.001f,speed)));
            float trail = Clamp(run*speed-.5f*length,0,length);
            if (trail > 0)
            {
                float fade = Clamp01(trail/(.4f*length));
                GUI.color = new Color(.93f,.95f,.99f,.4f*fade);
                GUI.DrawTexture(new Rect(-.5f*length-trail,-.48f*width,trail+.18f*length,.96f*width),smoke);
                var paint = colors[shot.owner];
                paint.a = .48f*fade;
                GUI.color = paint;
                GUI.DrawTexture(new Rect(-.5f*length-.55f*trail,-.34f*width,.55f*trail+.18f*length,.68f*width),smoke);
                GUI.color = Color.white;
            }
            GUI.DrawTexture(new Rect(-1.5f*width,-width,3*width,2*width),sprites[shot.owner]);
            GUI.matrix = saved;
        }
    }
}
