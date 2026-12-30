using Lunar.Graphics;
using Lunar.Simulation;
using UnityEngine;
using static Lunar.Graphics.Workshop;
using static UnityEngine.Mathf;

public partial class LunarArena
{
    private readonly Transform[] disks = new Transform[6], rings = new Transform[2];
    private readonly PulsePool.Wave[] halos = new PulsePool.Wave[6];
    private readonly Light[] flares = new Light[6];
    private readonly float[] burn = new float[6];
    private readonly Material[] neon = new Material[9];
    private readonly Color ruby = new Color(1, .018f, .007f), iris = new Color(.72f, .22f, 1);
    private float glitter;
    private Transform bombModel;
    private PulsePool.Wave bombMarker;

    private void PrepareBomb()
    {
        bombMarker = pulses.MakeWave();
        bombModel = new GameObject("Bomb").transform;
        bombModel.SetParent(transform, false);
        var red = graphics.Paint(Hex("FF1019"), true);
        var shell = graphics.Paint(Hex("14151F"));
        var bevel = graphics.Paint(Hex("303240"));
        // Eight-sided rings give the casing a chamfered square silhouette from above.
        Vector3[] Ring(float a, float h)
        {
            float b = a*.59f;
            return new[] {new Vector3(a,h,-b),new Vector3(a,h,b),new Vector3(b,h,a),new Vector3(-b,h,a),
                new Vector3(-a,h,b),new Vector3(-a,h,-b),new Vector3(-b,h,-a),new Vector3(b,h,-a)};
        }
        void Band(string name, Vector3[] outer, Vector3[] inner, Material material)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(bombModel,false);
            var mesh = graphics.CreateMesh();
            var vertices = new Vector3[32];
            var indices = new int[48];
            for (int i=0; i<8; i++)
            {
                int j = (i+1)%8, k = 4*i, t = 6*i;
                vertices[k] = outer[i];
                vertices[k+1] = inner[i];
                vertices[k+2] = outer[j];
                vertices[k+3] = inner[j];
                indices[t] = k; indices[t+1] = k+1; indices[t+2] = k+2;
                indices[t+3] = k+2; indices[t+4] = k+1; indices[t+5] = k+3;
            }
            mesh.vertices = vertices;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
        var edge = Ring(.82f,.24f);
        var lip = Ring(.78f,.31f);
        var inset = Ring(.715f,.31f);
        var top = Ring(.57f,.44f);
        Band("Base",Ring(.82f,0),edge,shell);
        Band("Lip",edge,lip,bevel);
        Band("Neon perimeter",lip,inset,red);
        Band("Chamfer",inset,top,bevel);
        Band("Face",top,Ring(.01f,.44f),shell);
        for (int i=0; i<4; i++)
        {
            var side = new GameObject("Light strip").transform;
            side.SetParent(bombModel,false);
            side.localRotation = Quaternion.Euler(0,90*i,0);
            var bar = shop.Box("Emitter",side,new Vector3(0,.438f,.59f),new Vector3(.43f,.04f,.084f),red);
            bar.localRotation = Quaternion.Euler(40,0,0);
        }
        bombModel.gameObject.SetActive(false);
    }

    private void DrawBomb()
    {
        var b = duel.bomb;
        bombMarker.tr.gameObject.SetActive(b != null && b.eta > 0);
        if (b == null) { bombModel.gameObject.SetActive(false); return; }
        var p = Surface(b.x,b.z,.06f);
        DropPose(bombModel, p, b.eta);
        bombModel.rotation = ground.Tilt(b.x,b.z,.65f);
        if (b.eta <= 0) return;
        bombMarker.tr.position = p + Vector3.up * .3f;
        bombMarker.tr.localScale = Vector3.one * (2.19f + .29f * Sin(phase * 15));
        pulses.SetPulse(bombMarker, ruby, false);
    }

    private Transform ModelRoot(string name, Material[] palette = null)
    {
        var root = new GameObject(name).transform;
        root.SetParent(transform, false);
        var model = JsonUtility.FromJson<Model>(Resources.Load<TextAsset>(name).text);
        foreach (var p in model.parts)
        {
            // Only the vortex surface is used. Skip the segmented housing.
            if (name == "Portal" && p.mat != 8) continue;
            var o = new GameObject("Panel " + p.mat);
            o.transform.SetParent(root, false);
            var mesh = graphics.CreateMesh();
            var v = new Vector3[p.v.Length / 3];
            for (int k = 0; k < v.Length; k++)
                v[k] = new Vector3(p.v[3 * k], p.v[3 * k + 1], p.v[3 * k + 2]);
            if (name == "Portal")
                for (int k = 0; k < v.Length; k++)
                    v[k] = Vector3.Scale(v[k], new Vector3(.944f, 1, .944f));
            mesh.vertices = v;
            mesh.triangles = p.t;
            mesh.RecalculateNormals();
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            o.AddComponent<MeshRenderer>().sharedMaterial = (palette ?? neon)[p.mat];
        }

        return root;
    }

    private void PrepareHazards()
    {
        string[] cols = "14151E 434959 98A0AF BA100D FF1309 FFE1BC B34AFF EED3FF 421685".Split(' ');
        for (int n = 0; n < 8; n++)
            neon[n] = graphics.Paint(Hex(cols[n]), n >= 4);
        neon[8] = graphics.FromShader("Vortex");
        for (int i = 0; i < 6; i++)
        {
            disks[i] = i == 0 ? ModelRoot("Mine") : Instantiate(disks[0], transform);
            halos[i] = pulses.MakeWave();
            var l = flares[i] = new GameObject("Red flash").AddComponent<Light>();
            l.transform.SetParent(transform);
            l.type = LightType.Point;
            l.color = ruby;
            l.range = 4;
            l.enabled = false;
        }

        PrepareBomb();
        rings[0] = ModelRoot("Portal");
        AddPortalRim(rings[0]);
        rings[1] = Instantiate(rings[0], transform);
    }

    private void AddPortalRim(Transform root)
    {
        // Share the mesh and material between both ends of the portal.
        const int steps = 128;
        var rim = new GameObject("Portal rim");
        rim.transform.SetParent(root, false);
        var mesh = graphics.CreateMesh();
        var vertices = new Vector3[2 * steps];
        var triangles = new int[6 * steps];
        for (int i = 0; i < steps; i++)
        {
            float angle = 2 * PI * i / steps;
            var radial = new Vector3(Cos(angle), 0, Sin(angle));
            int a = i * 2, b = (a + 2) % vertices.Length, k = i * 6;
            vertices[a] = radial * .902f + Vector3.up * .067f;
            vertices[a + 1] = radial * .945f + Vector3.up * .067f;
            triangles[k] = a;
            triangles[k + 1] = b;
            triangles[k + 2] = a + 1;
            triangles[k + 3] = a + 1;
            triangles[k + 4] = b;
            triangles[k + 5] = b + 1;
        }
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        rim.AddComponent<MeshFilter>().sharedMesh = mesh;
        rim.AddComponent<MeshRenderer>().sharedMaterial = graphics.Paint(Hex("DB89FF"), true);
    }

    private Vector3 Surface(float x, float z, float h) => new Vector3(x, ground.Y(x, z) + h, z);

    private void Flash(float dt)
    {
        for (int i = 0; i < 6; i++)
        {
            burn[i] = Max(0, burn[i] - dt);
            flares[i].enabled = burn[i] > 0;
            flares[i].intensity = burn[i] * 14;
        }
    }

    // Shared screen-vertical drop. The beacon marks the ground throughout the warning.

    private void DropPose(Transform item, Vector3 target, float eta)
    {
        const float descent = .72f;
        item.gameObject.SetActive(eta < descent);
        float t = Clamp01(eta / descent);
        item.position = target + new Vector3(0, 7 * eta, Min(7, duel.field.h - 1 - target.z) * t * t);
    }

    private void DrawHazards(float dt)
    {
        if (dt == 0)
        {
            System.Array.Clear(burn, 0, 6);
            Flash(0);
        }

        neon[4].SetColor("_EmissionColor", ruby * (1.55f + Sin(phase * 6)));
        neon[8].SetFloat("_Phase", phase);
        for (int i = 0; i < disks.Length; i++)
        {
            var disk = disks[i];
            var h = halos[i];
            bool visible = i < duel.mines.Count;
            h.tr.gameObject.SetActive(visible);
            if (!visible)
            {
                disk.gameObject.SetActive(false);
                continue;
            }

            var m = duel.mines[i];
            float pulse = .5f + .5f * Sin(phase * 6);
            disk.gameObject.SetActive(true);
            disk.position = Surface(m.x, m.z, .047f);
            disk.rotation = ground.Tilt(m.x, m.z, .46f);
            h.tr.position = disk.position + Vector3.up * .10f;
            pulses.SetPulse(h, m.fuse >= 0 ? Color.white : new Color(1,.02f,0,.32f + .4f*pulse), true);
            h.tr.localScale = Vector3.one * (1.92f + .23f * pulse);
        }

        DrawBomb();
        var g = duel.gate;
        glitter -= dt;
        for (int i = 0; i < 2; i++)
        {
            var ring = rings[i];
            ring.gameObject.SetActive(g != null);
            if (g == null)
                continue;
            float x = i == 0 ? g.x : g.u, z = i == 0 ? g.z : g.v;
            ring.position = Surface(x, z, .098f);
            ring.rotation = ground.Tilt(x, z, .95f);
            ring.localScale = Vector3.one * (g.user < 0 ? 1 : Clamp01(g.remaining / .3f));
            if (glitter <= 0)
            {
                var d = Random.insideUnitCircle;
                Spawn(ring.position + new Vector3(d.x, .24f, d.y), new Vector3(-d.y * .32f, 1.3f, d.x * .32f), neon[7], .65f, .053f);
            }
        }

        if (glitter <= 0)
            glitter = .065f;
    }

    private bool HazardEffect(string kind, float x, float z, int id)
    {
        if (kind == "warning" || kind == "touchdown")
        {
            pulses.Emit(Surface(x, z, .42f), ruby, 2.1f, .42f);
            return true;
        }

        if (kind == ExplosionRules.Cue)
        {
            tick = 0;
            var p = Surface(x, z, .64f);
            ground.Scorch(x, z, 2.52f);
            for (int j = 0; j < 6; j++)
                if (burn[j] <= 0)
                {
                    burn[j] = .5f;
                    flares[j].transform.position = p + Vector3.up * .68f;
                    break;
                }

            pulses.Emit(p, ruby, 4.6f * ExplosionRules.Tiles(id), .51f);
            pulses.Emit(p + Vector3.up * .24f, Color.white, 1.93f, .17f, true);
            for (int j = 0; j < 9; j++)
            {
                var dir = Random.insideUnitCircle;
                var q = new Vector3(dir.x, .25f, dir.y);
                pulses.Emit(p + q * .5f, new Color(.075f, .048f, .052f, .88f), 1.85f, 1.18f, true, q * 1.07f + Vector3.up);
                pulses.Emit(p + q * .34f, ruby, 1.78f, .62f, true, q * 1.9f + Vector3.up * 1.45f);
                pulses.Emit(p + q * .25f, new Color(1, .27f, .016f), 1.12f, .29f, true, q);
            }

            for (int j = 0; j < 34; j++)
            {
                var dir = Random.insideUnitSphere * 4.8f;
                dir.y = Random.Range(1.3f, 4.8f);
                var bit = Spawn(p, dir, j % 5 == 0 ? shop.dark : j % 4 == 0 ? shop.signal : neon[4], Random.Range(.32f, .92f), j % 5 == 0 ? .17f : .059f);
                bit.chunk = true;
                bit.shape = new Vector3(1, .7f, 2.2f);
            }

            return true;
        }

        if (kind == "warp" || kind == "arrival" || kind == "collapse")
        {

            var p = Surface(x, z, .46f);
            pulses.Emit(p, iris, 3.15f, .46f);
            pulses.Emit(p + Vector3.up * .6f, iris, 2.23f, .31f, true);
            for (int j = 0; j < 26; j++)
            {
                Vector3 dir = Random.insideUnitSphere;
                dir.y = Abs(dir.y);
                Spawn(p + dir * .6f, dir * 2.15f, neon[6 + j % 2], Random.Range(.27f, .68f), Random.Range(.05f, .145f));
            }

            if (kind == "arrival")
                last[id] = p - Vector3.up * .424f;
            return true;
        }

        return false;
    }
}
