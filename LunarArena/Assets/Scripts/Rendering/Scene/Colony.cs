using Lunar.Simulation;
namespace Lunar.Graphics
{
    using UnityEngine;
    using System.Collections.Generic;
    using static UnityEngine.Mathf;

    public class Colony
    {
        private readonly Dictionary<string, GameObject> prototypes = new Dictionary<string, GameObject>();
        private readonly Dictionary<Field.Cell, GameObject> objects = new Dictionary<Field.Cell, GameObject>();
        private readonly Dictionary<Field.Cell, int> stages = new Dictionary<Field.Cell, int>();
        private readonly Transform parent;
        private readonly Moon ground;
        private readonly Material[] paint;
        private Field field;

        private readonly RuntimeGraphics graphics;

        internal Colony(Transform parent, Moon ground, RuntimeGraphics graphics)
        {
            this.graphics = graphics;
            this.parent = parent;
            this.ground = ground;
            string[] cols = "151B25 455366 9CA9B4 FFAC12 CD8214 FFC44B 703421 D55418 BCBAB3 BC4023 494748 13212D 23D9FF 274152".Split(' ');
            paint = new Material[cols.Length];
            for (int n = 0; n < cols.Length; n++)
            {
                var color = Workshop.Hex(cols[n]);
                paint[n] = n == 12 ? graphics.Paint(color, true) : graphics.FromShader("Salvage");
                paint[n].color = color;
                if (n == 11)
                    paint[n].SetFloat("_Oil", 1);
            }
        }

        private GameObject Load(string key)
        {
            if (prototypes.TryGetValue(key, out var proto))
                return proto;
            var model = JsonUtility.FromJson<Workshop.Model>(Resources.Load<TextAsset>(key).text);
            proto = new GameObject(key);
            proto.SetActive(false);
            proto.transform.SetParent(parent);
            foreach (var p in model.parts)
            {
                var o = new GameObject("Material " + p.mat);
                o.transform.SetParent(proto.transform, false);
                var mesh = graphics.CreateMesh();
                var v = new Vector3[p.v.Length / 3];
                for (int k = 0; k < v.Length; k++)
                    v[k] = new Vector3(p.v[3 * k], p.v[3 * k + 1], p.v[3 * k + 2]);
                mesh.vertices = v;
                mesh.triangles = p.t;
                mesh.RecalculateNormals();
                o.AddComponent<MeshFilter>().sharedMesh = mesh;
                o.AddComponent<MeshRenderer>().sharedMaterial = paint[p.mat];
            }

            prototypes.Add(key, proto);
            return proto;
        }

        public void Build(Field map)
        {
            ReleaseWater();
            foreach (var obj in objects.Values)
            {
                obj.SetActive(false);
                Object.Destroy(obj);
            }

            field = map;
            objects.Clear();
            stages.Clear();
            poses.Clear();
            Refresh();
        }

        // Mud geometry is unique to a cell and lives for just one map.
        private sealed class WaterSurface
        {
            public readonly Mesh mesh = new Mesh { name = "Wet" };
            public readonly Vector3[] points = new Vector3[17 * 17];
        }

        private readonly Dictionary<Field.Cell, WaterSurface> water = new Dictionary<Field.Cell, WaterSurface>();
        private static readonly int[] WaterIndices = BuildWaterIndices();

        private static int[] BuildWaterIndices()
        {
            var indices = new int[16 * 16 * 6];
            int i = 0;
            for (int z = 0; z < 16; z++)
                for (int x = 0; x < 16; x++)
                {
                    int k = z * 17 + x;
                    indices[i++] = k;
                    indices[i++] = k + 17;
                    indices[i++] = k + 1;
                    indices[i++] = k + 1;
                    indices[i++] = k + 17;
                    indices[i++] = k + 18;
                }
            return indices;
        }

        internal void ReleaseWater()
        {
            foreach (var surface in water.Values)
                Object.Destroy(surface.mesh);
            water.Clear();
        }

        private void Water(Field.Cell c, GameObject obj, bool first)
        {
            if (first)
            {
                if (water.TryGetValue(c, out var previous))
                    Object.Destroy(previous.mesh);
                var surface = water[c] = new WaterSurface();
                foreach (var filter in obj.GetComponentsInChildren<MeshFilter>())
                {
                    if (filter.name == "Material 11")
                        filter.sharedMesh = surface.mesh;
                    else
                        filter.gameObject.SetActive(false);
                }
                for (int z = 0; z <= 16; z++)
                    for (int x = 0; x <= 16; x++)
                    {
                        float u = x / 8f - 1, v = z / 8f - 1;
                        float a = field.At(c.i + (int)Sign(u), c.j)?.kind == Field.Kind.Mud ? 0 : 1;
                        float b = field.At(c.i, c.j + (int)Sign(v))?.kind == Field.Kind.Mud ? 0 : 1;
                        float edge = .07f + .21f * PerlinNoise(c.X + u + 23, c.Z + v + 19);
                        edge += .22f * a * b * Pow(Abs(u * v), 2);
                        edge += .075f * Sin(7 * (u + c.X) + 6 * (v + c.Z));
                        surface.points[z*17+x] = new Vector3(u * (1 - a * edge * (.65f + .45f * v * v)), 0, v * (1 - b * edge * (.65f + .45f * u * u)));
                    }
            }

            var current = water[c];
            var verts = current.points;
            for (int i = 0; i < verts.Length; i++)
            {
                var p = verts[i];
                verts[i].y = ground.Y(c.X + p.x, c.Z + p.z) + .021f;
            }
            current.mesh.vertices = verts;
            if (first) current.mesh.triangles = WaterIndices;
            current.mesh.RecalculateNormals();
        }

        private readonly Dictionary<Field.Cell, Vector3> poses = new Dictionary<Field.Cell, Vector3>();

        internal void Refresh(bool terrainChanged = false, PulsePool pulses = null)
        {
            foreach (var c in field.tiles)
            {
                bool first = !stages.TryGetValue(c, out int old) || old != c.hp;
                bool mobile = field.dynamicPhysics && c.initial > 0;
                var pose = new Vector3(c.X, c.Z, c.angle);
                bool moved = mobile && (!poses.TryGetValue(c, out var previous) || pose != previous);
                if (!first && !moved && (!terrainChanged || !ground.ChangedNear(c.X, c.Z)))
                    continue;
                if (mobile) poses[c] = pose;
                if (first)
                {
                    if (objects.TryGetValue(c, out var prev))
                        Object.Destroy(prev);
                    var obj = Object.Instantiate(Load("Module" + (int)c.kind + "_" + c.hp), parent);
                    objects[c] = obj;
                    stages[c] = c.hp;
                    obj.SetActive(true);
                }

                var tr = objects[c].transform;
                bool mud = c.kind == Field.Kind.Mud;
                if (moved && !first && pulses != null && c.hp > 0)
                {
                    var oldPos = tr.position;
                    var travel = new Vector3(c.X - oldPos.x, 0, c.Z - oldPos.z);
                    if (travel.sqrMagnitude > .00001f)
                    {
                        var tail = oldPos - travel.normalized * .77f;
                        ground.Tread(tail, Atan2(travel.x, travel.z), 1.4f);
                        if (travel.sqrMagnitude > .0036f)
                            pulses.Emit(tail + Vector3.up * .2f, new Color(.76f, .72f, .67f, .31f), 1.35f, .37f, true);
                    }
                }
                tr.position = new Vector3(c.X, mud ? 0 : ground.Y(c.X, c.Z) + .025f, c.Z);
                if (mud)
                    Water(c, objects[c], first);
                else if (c.kind != Field.Kind.Steel)
                    tr.rotation = ground.Tilt(c.X, c.Z) * Quaternion.Euler(0, mobile ? c.angle * Rad2Deg : ((c.i + c.j) % 3 - 1) * 3, 0);
            }
        }
    }
}
