using Lunar.Simulation;
namespace Lunar.Graphics
{
    using UnityEngine;
    using static UnityEngine.Mathf;

    public class Moon
    {
        private const int N = 361, M = 181;
        private readonly float[] ground = new float[N * M], depth = new float[N * M];
        private readonly Vector3[] v = new Vector3[N * M];
        private readonly Color32[] colors = new Color32[N * M];
        private Vector3[] normals;
        private Mesh mesh;
        private readonly Material material;
        public int Surface { get; private set; } = -1;

        // Share Unity's imported textures between the preview and the battle.
        // Elevation, crater deformation and track colours are independent of albedo.
        public void SetSurface(int planet)
        {
            if (Surface == planet) return;
            var texture = Resources.Load<Texture2D>(PlanetDeck.TexturePath(planet));
            if (!texture) throw new System.InvalidOperationException("Missing surface " + PlanetDeck.Name(planet));
            material.mainTexture = texture;
            Surface = planet;
        }
        private float factor = 1;

        public void Resize(int h)
        {
            if (factor == h / 9f)
                return;
            factor = h / 9f;
            for (int k = 0; k < v.Length; k++)
            {
                v[k].x = (k % N * .1f - 18) * factor;
                v[k].z = (k / N * .1f - 9) * factor;
            }

            mesh.vertices = v;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            normals = mesh.normals;
        }

        internal Moon(Transform parent, RuntimeGraphics graphics)
        {
            System.Buffer.BlockCopy(Resources.Load<TextAsset>("Elevation").bytes, 0, ground, 0, ground.Length * 4);
            var uv = new Vector2[v.Length];
            var tri = new int[(N - 1) * (M - 1) * 6];
            int t = 0;
            for (int j = 0; j < M; j++)
                for (int i = 0; i < N; i++)
                {
                    int k = j * N + i;
                    v[k] = new Vector3(i * .1f - 18, ground[k], j * .1f - 9);
                    uv[k] = new Vector2(i / 360f, j / 180f);
                    colors[k] = Color.white;
                    if (i == 360 || j == 180)
                        continue;
                    tri[t++] = k;
                    tri[t++] = k + N;
                    tri[t++] = k + 1;
                    tri[t++] = k + 1;
                    tri[t++] = k + N;
                    tri[t++] = k + N + 1;
                }

            mesh = graphics.CreateMesh();
            mesh.name = "Planet surface";
            mesh.MarkDynamic();
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.triangles = tri;
            mesh.colors32 = colors;
            mesh.RecalculateNormals();
            normals = mesh.normals;
            var go = new GameObject("Mare Frigoris");
            go.transform.SetParent(parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = graphics.FromShader("Lunar");
            SetSurface(0);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private readonly float[] ash = new float[N * M], tracks = new float[N * M], expires = new float[N * M];
        // Track fading and impact marks only alter vertex colours. Only a changing
        // crater needs updated elevations, normals, or neighbouring prop placement.
        private readonly int[] activeTracks = new int[N * M];
        private int activeCount;
        private bool repaint;
        private readonly System.Collections.Generic.List<Vector4> pits = new System.Collections.Generic.List<Vector4>();
        private int left, right, bottom, top;

        public void ClearMarks()
        {
            System.Array.Clear(ash, 0, ash.Length);
            System.Array.Clear(tracks, 0, tracks.Length);
            activeCount = 0;
            repaint = true;
            for (int k = 0; k < colors.Length; k++)
                colors[k] = new Color32(255, 255, 255, 255);
            // Retain previous pit bounds until Sculpt restores their elevations.
            for (int i = 0; i < pits.Count; i++)
            {
                var pit = pits[i];
                pit.w = -1;
                pits[i] = pit;
            }
        }

        private void Tint(int k)
        {
            float trail = tracks[k] > 0 ? .34f * Min(1, 2 * tracks[k] / expires[k]) : 0;
            float t = Max(Sqrt(depth[k]), Max(ash[k], trail));
            Color32 c = Color.Lerp(Color.white, new Color(.22f, .19f, .18f), t);
            var old = colors[k];
            if (c.r == old.r && c.g == old.g && c.b == old.b)
                return;
            colors[k] = c;
            repaint = true;
        }

        public void Tread(Vector3 pos, float yaw, float duration)
        {
            int cx = RoundToInt(pos.x * 10 / factor) + 180, cz = RoundToInt(pos.z * 10 / factor) + 90;
            float co = Cos(yaw), si = Sin(yaw);
            for (int z = Max(0, cz - 2); z <= Min(180, cz + 2); z++)
                for (int x = Max(0, cx - 2); x <= Min(360, cx + 2); x++)
                {
                    int k = z * N + x;
                    float dx = v[k].x - pos.x, dz = v[k].z - pos.z;
                    if (Abs(dx * co - dz * si) < .157f && Abs(dx * si + dz * co) < .068f)
                    {
                        if (tracks[k] <= 0)
                            activeTracks[activeCount++] = k;
                        expires[k] = tracks[k] = duration * 4;
                        Tint(k);
                    }
                }
        }

        public void Scorch(float x, float z, float r)
        {
            int a = RoundToInt(x * 10 / factor) + 180, b = RoundToInt(z * 10 / factor) + 90, e = CeilToInt(r * 10 / factor);
            for (int j = Max(0, b - e); j <= Min(180, b + e); j++)
                for (int i = Max(0, a - e); i <= Min(360, a + e); i++)
                {
                    int k = j * N + i;
                    float dx = v[k].x - x, dz = v[k].z - z;
                    float f = 1 - Sqrt(dx * dx + dz * dz) / r;
                    if (f <= 0)
                        continue;
                    ash[k] = Max(ash[k], f * (.36f + .6f * PerlinNoise(.35f * k, k % N * .42f)));
                    Tint(k);
                }
        }

        private void Include(Vector4 p)
        {
            int a = RoundToInt(p.x * 10 / factor) + 180, b = RoundToInt(p.y * 10 / factor) + 90, e = CeilToInt(p.z * 10 / factor) + 1;
            left = Max(0, Min(left, a - e));
            right = Min(360, Max(right, a + e));
            bottom = Max(0, Min(bottom, b - e));
            top = Min(180, Max(top, b + e));
        }

        public bool ChangedNear(float x, float z)
        {
            float a = x * 10 / factor + 180, b = z * 10 / factor + 90;
            return a >= left - 12 && a <= right + 12 && b >= bottom - 12 && b <= top + 12;
        }

        public bool Sculpt(Duel d, float dt = 0)
        {
            for (int i = activeCount - 1; i >= 0; i--)
            {
                int k = activeTracks[i];
                tracks[k] = Max(0, tracks[k] - dt);
                if (tracks[k] <= 0)
                    activeTracks[i] = activeTracks[--activeCount];
                if (tracks[k] * 2 < expires[k])
                    Tint(k);
            }

            left = N;
            right = -1;
            bottom = M;
            top = -1;
            for (int i = 0; i < d.holes.Count; i++)
            {
                var h = d.holes[i];
                var p = new Vector4(h.x, h.z, h.radius, h.depth);
                if (i < pits.Count)
                {
                    if (pits[i].Equals(p))
                        continue;
                    Include(pits[i]);
                    pits[i] = p;
                }
                else
                    pits.Add(p);
                Include(p);
            }

            while (pits.Count > d.holes.Count)
            {
                int i = pits.Count - 1;
                Include(pits[i]);
                pits.RemoveAt(i);
            }

            bool changed = left <= right && bottom <= top;
            if (changed)
            {
                // Reapply all intersecting pits to the affected region, keeping the deepest
                // contribution at overlaps. Removing a pit restores the original terrain.
                for (int j = bottom; j <= top; j++)
                    System.Array.Clear(depth, j * N + left, right - left + 1);
                foreach (var p in pits)
                {
                    int a = RoundToInt(p.x * 10 / factor) + 180, b = RoundToInt(p.y * 10 / factor) + 90, e = CeilToInt(p.z * 10 / factor);
                    for (int j = Max(bottom, b - e); j <= Min(top, b + e); j++)
                        for (int i = Max(left, a - e); i <= Min(right, a + e); i++)
                        {
                            int k = j * N + i;
                            float x = v[k].x - p.x, z = v[k].z - p.y;
                            float f = Max(0, 1 - (x * x + z * z) / (p.z * p.z));
                            depth[k] = Max(depth[k], p.w * f * f);
                        }
                }

                for (int j = bottom; j <= top; j++)
                    for (int i = left; i <= right; i++)
                    {
                        int k = j * N + i;
                        v[k].y = ground[k] - .27f * depth[k];
                        Tint(k);
                    }

                for (int j = bottom; j <= top; j++)
                    for (int i = left; i <= right; i++)
                    {
                        int k = j * N + i;
                        float dx = v[i > 0 ? k - 1 : k].y - v[i < 360 ? k + 1 : k].y;
                        float dz = v[j > 0 ? k - N : k].y - v[j < 180 ? k + N : k].y;
                        normals[k] = new Vector3(dx, .2f * factor, dz).normalized;
                    }

                mesh.vertices = v;
                mesh.normals = normals;
            }

            if (repaint)
            {
                mesh.colors32 = colors;
                repaint = false;
            }

            return changed;
        }

        public float Y(float x, float z)
        {
            float a = Clamp(x * 10 / factor + 180, 0, 360), b = Clamp(z * 10 / factor + 90, 0, 180);
            int i = Min(359, (int)a), j = Min(179, (int)b), k = j * N + i;
            return Lerp(Lerp(v[k].y, v[k + 1].y, a - i), Lerp(v[k + N].y, v[k + N + 1].y, a - i), b - j);
        }

        public Quaternion Tilt(float x, float z, float r = .55f)
        {
            Vector3 n = new Vector3(Y(x - r, z) - Y(x + r, z), 2 * r, Y(x, z - r) - Y(x, z + r));
            return Quaternion.FromToRotation(Vector3.up, n.normalized);
        }
    }
}
