namespace Lunar.Graphics
{
    using UnityEngine;
    using static UnityEngine.Mathf;

    // One shared cap mesh and eight mipmapped marks for the garage and all turret sizes.
    internal sealed class Emblems
    {
        private static readonly string[] Czech = {"Orbit","Vektor","Kometa","Fénix","Reaktor","Lebka","Blesk","Delta"};
        private static readonly string[] English = {"Orbit","Vector","Comet","Phoenix","Reactor","Skull","Bolt","Delta"};
        internal static string[] Names(bool en) => en ? English : Czech;
        private readonly Material[] materials = new Material[8];
        private readonly Mesh cap;
        internal Material MaterialFor(int id) => materials[id];
        internal Texture Texture(int id) => materials[id].mainTexture;

        private static bool Mark(int id, float x, float y)
        {
            float a = Abs(x), r = Sqrt(x*x+y*y);
            float u = (x+y)*.7071f, v = (y-x)*.7071f;
            switch (id)
            {
                case 0: return r < .42f || (r < .82f && Abs(y-.48f*x) < .105f);
                case 1: return a < .55f && Abs(Abs(y+.75f*a-.16f)-.24f) < .135f;
                case 2: return (u+.33f)*(u+.33f)+v*v < .16f ||
                    u > -.1f && u < .78f && (Abs(v)<.09f || u < .55f && Abs(Abs(v)-.29f)<.065f);
                case 3: return a < .74f && y < .85f*a+.14f && y > a-.67f &&
                    (a < .14f || Abs(y-.85f*a+.22f) > .073f);
                case 4: return r < .19f || r > .31f && r < .72f && Cos(3*Atan2(x,y)) > -.14f;
                case 5: return (x*x+(y-.15f)*(y-.15f)<.32f || a<.33f && y>-.62f && y<0) &&
                    (a-.23f)*(a-.23f)+y*y>.019f && (y>-.38f || Abs(a-.13f)>.05f);
                case 6: return y > -.78f && y < .78f && (y > -.1f && x > y*.53f-.51f && x < y*.53f-.02f ||
                    y < .1f && x > y*.74f+.01f && x < y*.74f+.49f);
                default: return y > -.43f && y < .79f-1.6f*a && (y < -.21f || y > .29f-1.6f*a);
            }
        }

        internal Emblems(RuntimeGraphics graphics)
        {
            const int size = 96, steps = 32;
            var pixels = new Color32[size*size];
            for (int id=0; id<8; id++)
            {
                var tex = graphics.CreateTexture(size);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Trilinear;
                for (int j=0; j<pixels.Length; j++)
                {
                    float x = ((j%size)+.5f)*2/size-1, y = ((j/size)+.5f)*2/size-1;
                    float r = x*x+y*y;
                    pixels[j] = r > 1 ? new Color32(0,0,0,0) :
                        Mark(id,x,y) ? new Color32(243,255,255,255) :
                        r > .78f && r < .91f ? new Color32(50,192,226,255) : new Color32(6,16,30,255);
                }
                tex.SetPixels32(pixels);
                tex.Apply(true,true);
                var mat = materials[id] = graphics.Paint(Color.white,true);
                mat.mainTexture = tex;
                mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", Color.white*.65f);
                mat.SetFloat("_Smoothness", .05f);
            }
            cap = graphics.CreateMesh();
            var vertices = new Vector3[steps+1];
            var uv = new Vector2[steps+1];
            var triangles = new int[steps*3];
            uv[0] = Vector2.one*.5f;
            for (int i=0; i<steps; i++)
            {
                float a = i*PI*2/steps;
                vertices[i+1] = new Vector3(Sin(a),0,Cos(a))*.275f;
                uv[i+1] = new Vector2(Sin(a)+1,Cos(a)+1)*.5f;
                triangles[i*3+1] = i+1;
                triangles[i*3+2] = (i+1)%steps+1;
            }
            cap.vertices = vertices;
            cap.uv = uv;
            cap.triangles = triangles;
            cap.RecalculateNormals();
        }

        internal MeshRenderer Attach(Transform turret)
        {
            var obj = new GameObject("Emblem");
            obj.transform.SetParent(turret,false);
            obj.transform.localPosition = new Vector3(0,1.005f,-.08f);
            obj.AddComponent<MeshFilter>().sharedMesh = cap;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterial = materials[0];
            renderer.enabled = false;
            return renderer;
        }
    }
}
