using Lunar.Matches;
using Lunar.Graphics;
using Lunar.Simulation;
using UnityEngine;
using static UnityEngine.Mathf;
using static Lunar.Graphics.Workshop;

public partial class LunarArena
{
    // The exported disks have unit radius. Match the bomb casing's half-width.
    private const float SupplyScale = .82f;
    private Transform pod;
    private Transform[] pods = new Transform[3];
    private Material[] signs = new Material[3];
    private Material[] salvage;
    private readonly Color[] hues = {Hex("52FF9A"), Hex("43BDFF"), Hex("FFA036")};
    private readonly float[] previous = new float[GameRules.MaxTanks];
    private readonly float[] brakeTimer = new float[GameRules.MaxTanks];
    private float phase;
    private PulsePool pulses;
    private PulsePool.Wave beacon;

    private void SetupSupply()
    {
        pulses = new PulsePool(transform, graphics);
        beacon = pulses.MakeWave();
        salvage = new[]{shop.dark, shop.ash, shop.steel, graphics.Paint(Hex("F5B435")), graphics.Paint(Hex("DC5114")), graphics.Paint(Hex("B0A99E"))};
        pod = new GameObject("Orbital supply").transform;
        pod.SetParent(transform);
        pod.localScale = Vector3.one * SupplyScale;
        var colors = "090F18 495769 889BB3 008444 1CE52B 0069AD 095BFF BB4303 FF4207".Split(' ');
        var materials = new Material[colors.Length];
        for (int j = 0; j < colors.Length; j++)
            materials[j] = graphics.Paint(Hex(colors[j]), j == 4 || j == 6 || j == 8);
        string[] models = {"MedPod", "JetPod", "AmmoPod"};
        for (int n = 0; n < 3; n++)
        {
            signs[n] = materials[4 + n * 2];
            pods[n] = ModelRoot(models[n], materials);
            pods[n].SetParent(pod, false);
        }
    }

    private void ClearSupply()
    {
        pod.gameObject.SetActive(false);
        beacon.tr.gameObject.SetActive(false);
        pulses.Clear();
        for (int i = 0; i < GameRules.MaxTanks; i++)
            previous[i] = brakeTimer[i] = 0;
    }

    private readonly Vector3[] lean = new Vector3[GameRules.MaxTanks];
    private readonly Vector3[] leanVelocity = new Vector3[GameRules.MaxTanks];
    private readonly float[] slideTimer = new float[GameRules.MaxTanks];

    private void ImpactPose(Duel.Tank t, Transform root)
    {
        int i = t.id;
        float dt = Min(Time.deltaTime, .06f);
        var velocity = new Vector3(t.pushX, 0, t.pushZ);
        var target = Vector3.ClampMagnitude(Vector3.Cross(Vector3.up, velocity) * 1.15f, 13);
        // Slightly underdamped suspension returns to level after a slide.
        int steps = Max(1, CeilToInt(dt * 120));
        float step = dt / steps;
        for (int j = 0; j < steps; j++)
        {
            leanVelocity[i] += ((target - lean[i]) * 560 - 21 * leanVelocity[i]) * step;
            lean[i] += leanVelocity[i] * step;
        }
        root.rotation = Quaternion.Euler(lean[i]) * root.rotation;
        slideTimer[i] -= dt;
        if (velocity.sqrMagnitude < 1 || slideTimer[i] > 0) return;
        slideTimer[i] = .055f;
        pulses.Emit(root.position + Vector3.up * .19f - velocity.normalized * .68f,
            new Color(.73f, .71f, .68f, .48f), 1.45f, .46f, true, Vector3.up * .4f);
    }

    private void Brake(int i, Duel.Tank t, Rig r, float dt)
    {
        float v = t.v;
        brakeTimer[i] = Max(0, brakeTimer[i] - dt);
        if (mode == State.Fight && brakeTimer[i] <= 0 && Abs(previous[i]) > 2.25f && Abs(previous[i]) - Abs(v) > dt * 5)
        {
            brakeTimer[i] = .44f;
            for (int j = 0; j < 8; j++)
            {
                var side = r.root.right * (j % 2 == 0 ? 1 : -1);
                var p = r.root.position + Vector3.up * .39f + side * .65f;
                pulses.Emit(p, new Color(.84f, .81f, .75f, .49f), Random.Range(.9f, 1.8f), Random.Range(.5f, .9f), true, side * Random.Range(.3f, 1.2f) + r.root.forward * (v * .3f) + Vector3.up * .6f);
            }
        }

        previous[i] = v;
    }

    private bool BattleFX(string kind, float x, float z, int id)
    {
        var p = new Vector3(x, ground.Y(x, z) + .44f, z);
        if (kind == "blast")
        {
            float radius = duel.tanks[id].spec.blast;
            ground.Scorch(x, z, radius * 1.35f);
            pulses.Emit(p, new Color(1, .84f, .59f, .95f), radius * 2.7f, .44f);
            pulses.Emit(p + Vector3.up * .39f, new Color(1, .56f, .2f, .95f), radius * 1.8f, .31f, true);
        }

        if (kind == "bounce")
        {
            pulses.Emit(p + Vector3.up * 1.05f, Hex("68EEFF"), 2.7f, .29f, true);
            pulses.Emit(p + Vector3.up * 1.08f, Color.white, 1.72f, .24f);
        }

        if (kind == "debris")
        {
            var material = Field.Kind.Concrete;
            foreach (var cell in duel.field.tiles)
                if (cell.initial > 0 && cell.hp == 0 && Abs(cell.X - x) < .001f && Abs(cell.Z - z) < .001f)
                {
                    material = cell.kind;
                    break;
                }
            for (int n = 0; n < 17; n++)
            {
                Vector3 dir = Random.insideUnitSphere * 3.9f;
                dir.y = Random.Range(2f, 5f);
                var bit = Spawn(p, dir, salvage[n % 3 == 0 ? 0 : (int)material], Random.Range(.76f, 1.6f), Random.Range(.11f, .26f));
                bit.chunk = true;
                bit.shape = new Vector3(1.6f, .46f, .84f);
            }

            return true;
        }

        if (kind == "land" || kind == "pickup" || kind == "signal")
        {
            if (kind == "signal")
            {
                pulses.Emit(p, hues[id], 4, .72f);
            }
            else if (kind == "land")
            {
                pulses.Emit(p, hues[id], 3.7f, .55f);
                for (int j = 0; j < 12; j++)
                {
                    float a = j * PI / 6;
                    var dir = new Vector3(Cos(a), .12f, Sin(a));
                    pulses.Emit(p + .61f * dir, new Color(.83f, .77f, .68f, .55f), 1.18f, .63f, true, dir * Random.Range(1.1f, 2.4f));
                }
            }
            else
            {
                var t = duel.tanks[duel.pickup];
                var origin = Surface(t.x, t.z, 1.35f);
                pulses.Emit(origin, hues[id], 3.5f, .5f);
                pulses.Emit(origin, Color.white, 1.65f, .21f, true);
                for (int j = 0; j < 16; j++)
                {
                    float a = j * PI / 8;
                    var dir = new Vector3(Cos(a), 0, Sin(a));
                    Spawn(origin + dir * 1.52f, Vector3.up * 2 - dir * 3.8f, signs[id], .4f, .12f);
                }
            }

            return true;
        }

        return false;
    }

    private void ShowSupply(float dt)
    {
        phase += dt;
        var d = duel.supply;
        beacon.tr.gameObject.SetActive(d != null);
        if (d == null)
        {
            pod.gameObject.SetActive(false);
            return;
        }

        int k = (int)d.kind;
        for (int j = 0; j < 3; j++)
            pods[j].gameObject.SetActive(j == k);
        var p = Surface(d.x, d.z, .09f);
        DropPose(pod, p, d.eta);
        float f = Clamp01(d.eta / Duel.Drop.FallTime);
        beacon.tr.position = p + Vector3.up * .21f;
        beacon.tr.localScale = Vector3.one * SupplyScale * (2.68f + f * 1.55f + .13f * Sin(phase * (d.life < 3 ? 15 : 6)));
        pulses.SetPulse(beacon, hues[k], false);
    }
}
