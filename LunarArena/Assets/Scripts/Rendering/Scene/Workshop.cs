using Lunar.Simulation;
namespace Lunar.Graphics
{
    using UnityEngine;
    using System.Collections.Generic;

    public class Workshop
    {
        [System.Serializable]
        public class Part
        {
            public int group, mat;
            public float[] v;
            public int[] t;
        }

        [System.Serializable]
        public class Model
        {
            public Part[] parts;
            public float[] keys;
        }

        public static Color Hex(string v)
        {
            return ColorUtility.TryParseHtmlString("#" + v, out Color c) ? c : Color.clear;
        }

        public static readonly Color[] team = {Hex("147DFF"), Hex("FF422E")};

        public static Material Paint(Color c, bool glow = false)
        {
            var m = new Material(Resources.Load<Material>(glow ? "StandardGlow" : "StandardHull"));
            m.color = c;
            if (glow)
                m.SetColor("_EmissionColor", c * 1.35f);

            return m;
        }

        public class Rig
        {
            public Transform root;
            public Material paint;
            public MeshRenderer badge;
            public Transform[] groups = new Transform[3];
            public float[] keys;
            private Transform fork, wheel;
            private float roll, steer, lastAngle;
            private bool hasAngle;
            private static readonly Vector3 Axle = new Vector3(0, .285f, .67f);

            // Blender exports mesh coordinates in the chassis frame, including the front wheel.
            internal void Mount(Transform part, int group)
            {
                if (group < 3)
                {
                    part.SetParent(groups[group], false);
                    return;
                }
                if (!fork)
                {
                    fork = new GameObject("Steering").transform;
                    fork.SetParent(groups[0], false);
                    fork.localPosition = Axle;
                    wheel = new GameObject("Axle").transform;
                    wheel.SetParent(fork, false);
                }
                part.SetParent(group == 3 ? wheel : fork, false);
                part.localPosition = -Axle;
            }

            internal void ResetSteering()
            {
                hasAngle = false;
                roll = steer = 0;
                groups[0].localRotation = Quaternion.identity;
                if (fork) fork.localRotation = wheel.localRotation = Quaternion.identity;
            }

            internal void Steer(Duel.Tank t, float heading, float dt)
            {
                if (dt <= 0) return;
                float angle = heading * Mathf.Rad2Deg;
                float turn = hasAngle ? Mathf.Clamp(Mathf.DeltaAngle(lastAngle, angle) / (dt*t.spec.turn), -1, 1) : 0;
                lastAngle = angle;
                hasAngle = true;
                steer = Mathf.Lerp(steer, turn, 1-Mathf.Exp(-14*dt));
                float lean = fork ? 9f : t.type == (int)TankModel.Titan ? .45f :
                             t.type == (int)TankModel.Bastion ? 1f : 2f;
                groups[0].localRotation = Quaternion.Euler(0, 0, -lean*steer*t.v/t.spec.forward);
                if (!fork) return;
                fork.localRotation = Quaternion.Euler(0, 26*steer*(t.v < 0 ? -1 : 1), 0);
                roll = Mathf.Repeat(roll + dt*t.v*Mathf.Rad2Deg/(.28f*t.spec.size), 360);
                wheel.localRotation = Quaternion.Euler(roll, 0, 0);
            }

            public void Recoil(float timer, float amplitude)
            {
                float sample = Mathf.Clamp((.33f - timer) * 33.33f, 0, 11);
                int f = Mathf.Min(10, (int)sample);
                for (int g = 0; g < 3; g++)
                    groups[g].localPosition = Vector3.forward * amplitude * Mathf.Lerp(keys[3 * f + g], keys[3 * f + g + 3], sample - f);
            }
        }

        internal readonly Emblems emblems;
        public Rig[,] rigs = new Rig[GameRules.MaxTanks, GameRules.ModelCount];

        public Transform Box(string name, Transform parent, Vector3 position, Vector3 size, Material mat)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(o.GetComponent<Collider>());
            o.name = name;
            o.transform.SetParent(parent, false);
            o.transform.localScale = size;
            o.transform.localPosition = position;
            o.GetComponent<Renderer>().sharedMaterial = mat;
            return o.transform;
        }

        public readonly Material dark, steel, signal, ice, ash;
        public List<Transform> scraps = new List<Transform>();

        internal Workshop(Transform parent, Spec[] specs, RuntimeGraphics graphics)
        {
            emblems = new Emblems(graphics);
            dark = graphics.Paint(Hex("242C3B"));
            steel = graphics.Paint(Hex("536276"));
            signal = graphics.Paint(Hex("FFA03C"), true);
            ice = graphics.Paint(Hex("DBE1DF"));
            ash = graphics.Paint(Hex("626A78"));
            Material[] palette = {null, dark, steel, null, null, signal};
            for (int i = 0; i < GameRules.ModelCount; i++)
            {
                Model model = JsonUtility.FromJson<Model>(Resources.Load<TextAsset>(Duel.Names[i]).text);
                var cfg = specs[i];
                var turret = cfg.turret == i ? model : JsonUtility.FromJson<Model>(Resources.Load<TextAsset>(Duel.Names[cfg.turret]).text);
                var pieces = new List<Part>();
                foreach (var part in model.parts)
                    if (part.group == 0 || part.group >= 3)
                        pieces.Add(part);
                foreach (var part in turret.parts)
                    if (part.group == 1 || part.group == 2)
                        pieces.Add(part);
                palette[3] = graphics.Paint(Hex(cfg.stripe));
                palette[4] = graphics.Paint(Hex(cfg.lights), true);
                // All eight instances share geometry. Armour, pose and recoil stay per tank.
                var meshes = new Mesh[pieces.Count];
                for (int partIndex = 0; partIndex < pieces.Count; partIndex++)
                {
                    Part p = pieces[partIndex];
                    Vector3[] v = new Vector3[p.v.Length / 3];
                    for (int k = 0; k < v.Length; k++)
                        v[k] = new Vector3(p.v[k * 3], p.v[k * 3 + 1], p.v[k * 3 + 2]);
                    if (p.group == 2)
                        for (int k = 0; k < v.Length; k++)
                            v[k].z *= cfg.barrelLength;
                    if (p.group == 0)
                        for (int k = 0; k < v.Length; k++)
                            if (Mathf.Abs(v[k].x) > .40f)
                                v[k].x *= cfg.trackWidth;
                    Mesh mesh = meshes[partIndex] = graphics.CreateMesh();
                    mesh.vertices = v;
                    mesh.triangles = p.t;
                    mesh.RecalculateNormals();
                }

                for (int id = 0; id < GameRules.MaxTanks; id++)
                {
                    var armor = graphics.FromShader("Salvage");
                    armor.color = Hex(id == 0 ? cfg.blue : cfg.red);
                    armor.SetFloat("_Camo", cfg.pattern);
                    Rig rig = rigs[id, i] = new Rig{paint = armor, keys = model.keys, root = new GameObject(Duel.Names[i]).transform};
                    rig.root.SetParent(parent);
                    for (int g = 0; g < 3; g++)
                    {
                        var tr = rig.groups[g] = new GameObject(new[]{"Chassis", "Turret", "Cannon"}[g]).transform;
                        tr.SetParent(g == 0 ? rig.root : rig.groups[g - 1], false);
                    }

                    for (int partIndex = 0; partIndex < pieces.Count; partIndex++)
                    {
                        Part p = pieces[partIndex];
                        var o = new GameObject("Panel");
                        rig.Mount(o.transform, p.group);
                        o.AddComponent<MeshFilter>().sharedMesh = meshes[partIndex];
                        o.AddComponent<MeshRenderer>().sharedMaterial = p.mat == 0 ? armor : palette[p.mat];
                    }

                    rig.badge = emblems.Attach(rig.groups[1]);
                    if (cfg.turret == (int)TankModel.Swift)
                    {
                        rig.badge.transform.localPosition = new Vector3(0, .6f, -.401f);
                        rig.badge.transform.localScale = Vector3.one * .63f;
                    }
                    rig.root.gameObject.SetActive(false);
                }
            }

            rails = new GameObject("Perimeter").transform;
            rails.SetParent(parent);
            // Keep the outside of the rail strictly decorative, below the playable mesh.
            var dust = graphics.Paint(Hex("484F5E"));
            dust.mainTexture = Resources.Load<Texture2D>("Regolith");
            dust.mainTextureScale = new Vector2(4, 4);
            var apron = Box("Outer regolith", rails, new Vector3(0, -1.2f, 0), new Vector3(144, .1f, 72), dust);
            apron.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var cold = graphics.Paint(Hex("12CEF4"), true);
            for (int axis = 0; axis < 2; axis++)
                foreach (int s in new[]{-1, 1})
                {
                    var edge = new GameObject("Rail").transform;
                    edge.SetParent(rails);
                    edge.rotation = Quaternion.Euler(0, 90 * axis, 0);
                    int len = axis == 0 ? 18 : 9;
                    float z = s * (27 - len + .21f);
                    Box("Base", edge, new Vector3(0, 0, z), new Vector3(len * 2 + .82f, .7f, .42f), dark);
                    for (int n = -len; n < len; n += 3)
                    {
                        Box("Plate", edge, new Vector3(n + 1.5f, .38f, z), new Vector3(2.94f, .13f, .34f), steel);
                        Box("Inset", edge, new Vector3(n + 1.5f, .46f, z), new Vector3(.66f, .035f, .17f), dark);
                        Box("Light", edge, new Vector3(n + 1.5f, .49f, z), new Vector3(.49f, .02f, .08f), (n+len)%6 == 0 ? cold : signal);
                    }
                }

            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var joint = Box("Corner", rails, new Vector3(18.14f*x, .43f, 9.14f*z),
                        new Vector3(.51f, .12f, .51f), dark);
                    for (int stripe = -1; stripe <= 1; stripe++)
                        Box("Stripe", joint, new Vector3(.24f*stripe, .56f, 0), new Vector3(.11f,.15f,.64f), signal)
                            .localRotation = Quaternion.Euler(0, 30*x*z, 0);
                }

            var solar = graphics.Paint(Hex("34466A"));
            var random = new System.Random(48);
            for (int j = 0; j < 20; j++)
            {
                var piece = new GameObject("Salvage").transform;
                piece.SetParent(parent);
                float x = (float)random.NextDouble() * 32 - 16, z = (float)random.NextDouble() * 3 + 5.25f;
                piece.position = new Vector3(x, 0, j % 2 == 0 ? z : -z);
                scraps.Add(piece);
                if (j % 5 == 0)
                {
                    Box("Cell", piece, Vector3.zero, new Vector3(.81f, .04f, .5f), solar);
                    for (int k = -2; k <= 2; k++)
                        Box("Strip", piece, new Vector3(k * .19f, .025f, 0), new Vector3(.018f, .01f, .5f), ash);
                }
                else if (j % 5 == 1)
                {
                    Box("Shell", piece, Vector3.zero, new Vector3(.65f, .04f, .36f), ash);
                    for (int k = 0; k < 2; k++)
                        Box("Stripe", piece, new Vector3(k * .115f, .025f, 0), new Vector3(.06f, .01f, .3f), signal).localRotation = Quaternion.Euler(0, 25, 0);
                }
                else
                {
                    Box("Fragment", piece, Vector3.zero, new Vector3(.36f, .04f, .08f), steel);
                    Box("Bolt", piece, new Vector3(.12f, .025f, 0), new Vector3(.11f, .05f, .12f), dark);
                }
            }
        }

        private Transform rails;

        public void Resize(int h)
        {
            float scale = h / 9f;
            rails.localScale = new Vector3(scale, 1, scale);
        }

        public void Settle(Moon ground)
        {
            for (int i = 0; i < scraps.Count; i++)
            {
                Transform t = scraps[i];
                Vector3 p = t.position;
                p.y = ground.Y(p.x, p.z) + .018f;
                t.position = p;
                t.rotation = ground.Tilt(p.x, p.z, .25f) * Quaternion.Euler(0, i * 133, 0);
            }
        }
    }
}
