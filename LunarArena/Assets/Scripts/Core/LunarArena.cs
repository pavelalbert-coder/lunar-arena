using Lunar.Diagnostics;
using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Matches;
using Lunar.Simulation;
using Lunar.Sound;
using Lunar.Transport;
using static Lunar.Interface.HudStyle;
using UnityEngine;
using static UnityEngine.Mathf;
using static Lunar.Graphics.Workshop;
using System.Collections.Generic;

public partial class LunarArena : MonoBehaviour
{

    private State mode;
    private readonly MatchController match = new MatchController();
    private Duel duel;
    private readonly RuntimeGraphics graphics = new RuntimeGraphics();
    private Camera eye;
    private Light sun;
    private UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline;
    private int originalSamples;
    private Moon ground;
    private Workshop shop;
    private float tick, surfaceAge;
    private Spec[] specs = new Spec[GameRules.ModelCount];
    private Colony colony;
    private GameAudio sound;
    private PeakGuard guard;
    private Transform[,] scars = new Transform[GameRules.MaxTanks, 4];
    private Vector3[] last = new Vector3[GameRules.MaxTanks];

    // Unity can enter play mode without reloading the application domain.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLanDiagnostics() => LanWire.ResetDiagnostics();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Launch()
    {
        if (FindAnyObjectByType<LunarArena>() == null)
            new GameObject("Lunar Arena").AddComponent<LunarArena>();
    }

    private System.Action<int, float> controlTank;

    private ArenaDiagnostics diagnostics;

    private void Awake()
    {
        if (GameAudio.Automated) AudioListener.volume = 0;
        var host = new DiagnosticHost(this);
        diagnostics = new ArenaDiagnostics(
            battleView: host, sceneView: host, audioHost: host,
            menuHost: host, matchHost: host, networkHost: host);
        screens = new ScreenFlow(this);
        controlTank = Control;
        LanWire.Diagnostic -= Debug.LogWarning;
        LanWire.Diagnostic += Debug.LogWarning;
        foreach (var c in Camera.allCameras)
            c.gameObject.SetActive(false);
        foreach (var l in FindObjectsByType<Light>())
            l.enabled = false;
        eye = new GameObject("Orbital camera").AddComponent<Camera>();
        eye.transform.SetParent(transform, true);
        eye.transform.SetPositionAndRotation(new Vector3(0, 30, 0), Quaternion.Euler(90, 0, 0));
        eye.orthographic = true;
        eye.clearFlags = CameraClearFlags.SolidColor;
        eye.backgroundColor = Hex("080F19");
        eye.gameObject.AddComponent<AudioListener>();
        guard = eye.gameObject.AddComponent<PeakGuard>();
        guard.Silent = GameAudio.Automated;
        if (guard.Silent) Debug.Log("SILENT TEST ACTIVE");
        sound = new GameAudio(gameObject);
        sun = new GameObject("Sun").AddComponent<Light>();
        sun.transform.SetParent(transform, true);
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.LookRotation(new Vector3(.65f, -1, -.62f));
        sun.color = Hex("FFF3DD");
        sun.intensity = 1.13f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .74f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Hex("79869E");
        pipeline = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
        originalSamples = pipeline.msaaSampleCount;
        for (int i = 0; i < GameRules.ModelCount; i++)
        {
            var profile = Resources.Load<TankProfile>(Duel.Names[i] + "Config");
            specs[i] = profile ? profile.settings : Spec.Default(i);
        }

        ground = new Moon(transform, graphics);
        shop = new Workshop(transform, specs, graphics);
        colony = new Colony(transform, ground, graphics);
        SetupFX();
        SetupSupply();
        PrepareHazards();
        mapView = new MapPhoto(transform, shop, disks[0], graphics);
        hud = new BattleHud(eye, shop, match, feed, PaintFor);
        shop.Settle(ground);
        InitMenu();
        CheckAtStartup();
        if (!Application.isEditor && !GameAudio.Automated)
            Application.wantsToQuit += RequestWindowExit;
    }

    private void OnDestroy()
    {
        Application.wantsToQuit -= RequestWindowExit;
        updateRequest?.Cancel();
        saves.Dispose();
        if (aimIcon) Destroy(aimIcon);
        if (brainIcon) Destroy(brainIcon);
        foreach (var icon in bonusIcons) if (icon) Destroy(icon);
        if (!GameAudio.Automated && (!guard || !guard.Silent)) AudioListener.volume = 1;
        LanWire.Diagnostic -= Debug.LogWarning;
        StopLan();
        mapView?.Release();
        hud?.Release();
        portraits?.Release();
        fleet?.Release();
        if (grayLocalArt) Destroy(grayLocalArt);
        colony?.ReleaseWater();
        graphics.Release();
        if (pipeline)
            pipeline.msaaSampleCount = originalSamples;
    }

    private void LateUpdate()
    {
        UpdateMapPhoto();
        bool playing = mode == State.Fight;
        sound.Update(duel, playing, mode == State.Paused, page == Page.Home, mode == State.Hangar,
            playing && Here > 0 ? MyTank(0) : -1, playing && Here > 1 ? MyTank(1) : -1);
    }

    private void OnApplicationQuit()
    {
        // A confirmed exit already saved, or the player explicitly chose to discard changes.
        if (!exitConfirmed) Save();
        StopLan();
    }

    private void ResetRound()
    {
        motion.Reset();
        controls.Reset(2, match.Round, matchOptions.keys);
        foreach (var f in pool)
            f.tr.gameObject.SetActive(false);
        tick = .05f;
        surfaceAge = 0;
        ClearSupply();
        ground.ClearMarks();
        mode = State.Fight;
        duel = BuildDuel();
        hud.BeginRound(duel, matchOptions, portraits);
        sound.BeginRound(duel);
        duel.effect = Burst;
        if (Server)
            duel.effect = Capture;
        SetPilots();
        ground.SetSurface(matchOptions.planet);
        ground.Resize(duel.field.h);
        shop.Resize(duel.field.h);
        DrawHazards(0);
        ground.Sculpt(duel);
        shop.Settle(ground);
        colony.Build(duel.field);
        for (int i = 0; i < GameRules.MaxTanks; i++)
        {
            for (int j = 0; j < GameRules.ModelCount; j++)
            {
                var rig = shop.rigs[i, j];
                rig.ResetSteering();
                rig.root.gameObject.SetActive(i < duel.tanks.Length && j == match.Models[i]);
                rig.badge.enabled = i < matchOptions.local;
                rig.badge.sharedMaterial = shop.emblems.MaterialFor(matchOptions.icons[i]);
                rig.paint.color = PaintFor(i);
                rig.paint.SetFloat("_Camo", matchOptions[i].Pattern);
            }

            lean[i] = leanVelocity[i] = Vector3.zero;
            slideTimer[i] = 0;
            nextPuff[i] = 0;
            last[i] = Vector3.zero;
        }

        ResizeEye();
        Pose();
        feed.Clear();
        match.Elapsed = 0;
    }

    private void Pose()
    {
        for (int i = 0; i < duel.tanks.Length; i++)
        {
            var t = duel.tanks[i];
            if (t.hp == 0)
                continue;
            var r = shop.rigs[i, t.type];
            r.root.localScale = Vector3.one * t.spec.size * (mode == State.Hangar ? 2.36f : 1f);
            if (duel.gate != null && duel.gate.user == i)
                r.root.localScale *= Clamp01(duel.gate.remaining / .3f);
            var display = Online && !Server && duel.winner < 0 ? motion.Sample(t) : new Vector3(t.x, t.z, t.angle);
            float x = display.x, z = display.y;
            var pos = new Vector3(x, ground.Y(x, z) + .036f, z);
            r.root.SetPositionAndRotation(pos, Quaternion.SlerpUnclamped(Quaternion.identity, ground.Tilt(x, z, .55f * Clamp(t.spec.suspension, .25f, 2)), t.spec.tilt) * Quaternion.Euler(0, display.z * Rad2Deg, 0));
            if (duel.field.dynamicPhysics && mode == State.Fight) ImpactPose(t, r.root);
            Brake(i, t, r, Time.deltaTime);
            r.Recoil(t.kick, t.spec.recoil);
            if (mode == State.Fight) r.Steer(t, display.z, Time.deltaTime);
            DamageFX(i, t, r);
            if (mode == State.Fight && (last[i] - pos).sqrMagnitude > .04f && Abs(t.v) > .4f && t.spec.tracks > 0)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var p = pos + r.root.right * (s * (t.type == (int)TankModel.Swift ? .34f : t.type == (int)TankModel.Titan ? .68f : .59f));
                    p.y = ground.Y(p.x, p.z) + .018f;
                    ground.Tread(p, display.z, t.spec.tracks);
                    if (Random.value < .42f)
                        Spawn(p, Vector3.up * .62f - r.root.forward * t.v * .15f, shop.ice, .32f, .11f);
                }

                last[i] = pos;
            }

            if (mode == State.Hangar)
                last[i] = pos;
        }
    }

    private static bool Down(KeyCode key) => Input.GetKeyDown(key);

    private void OnApplicationFocus(bool focus)
    {
        if (!focus) AudioListener.volume = 0;
        if (!Online && !focus && mode == State.Fight)
            Pause();
    }

    private void ResizeEye()
    {
        float scale = Min(Screen.width / 1600f, Screen.height / 900f);
        if (scale <= 0) return;
        float pixels = Min((Screen.height - (HeaderHeight+2*ArenaRim.RimWidth)*scale) / (2*duel.field.h),
                           (Screen.width - 2*ArenaRim.RimWidth*scale) / (2*duel.field.w));
        eye.orthographicSize = Screen.height / (2*pixels);
        // Keep the playable top edge attached to the header at every aspect ratio.
        float top = (HeaderHeight+ArenaRim.RimWidth)*scale/pixels;
        eye.transform.position = new Vector3(0, 30, duel.field.h + top - eye.orthographicSize);
    }

    private void MuteShortcut()
    {
        if (bind >= 0 || widgets.Editing) return;
        if (mode != State.Fight && mode != State.Paused && page != Page.Home && page != Page.Audio && page != Page.Round)
            return;
        muted = !muted;
        ApplyAudio();
    }

    private void Update()
    {
        if (windowExit || prompt != Prompt.None)
        {
            if (net != null) LanUpdate();
            if (Down(KeyCode.Escape)) Back();
            else MenuInput();
            return;
        }
        if (Down(KeyCode.M)) MuteShortcut();
        if (LanUpdate() || ModeInput())
            return;
        ResizeEye();
        float dt = Min(Time.deltaTime, .06f) * (matchOptions.local == 0 ? simSpeed : 1);
        match.Elapsed += dt;
        MatchEngine.Advance(duel, dt, controlTank);
        BroadcastFrame();
        Present(dt);
        if (duel.winner >= 0)
        {
            beacon.tr.gameObject.SetActive(false);
            pod.gameObject.SetActive(false);
            RoundOver();
        }
    }

    private void Present(float dt)
    {
        long start = diagnostics.measuring ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        DrawHazards(dt);
        ShowSupply(dt);
        tick -= dt;
        surfaceAge += dt;
        if (tick <= 0)
        {
            bool change = ground.Sculpt(duel, surfaceAge);
            if (change)
                shop.Settle(ground);
            colony.Refresh(change, pulses);
            surfaceAge = 0;
            tick = .05f;
        }

        else if (duel.field.dynamicPhysics)
            colony.Refresh(false, pulses);
        Pose();
        Animate(dt);
        if (diagnostics.measuring)
            diagnostics.MeasureFrame(start);
    }

    private class Fleck
    {
        public Transform tr;
        public bool chunk;
        public Vector3 speed, shape;
        public float left, duration, size;
    }

    private List<Fleck> pool = new List<Fleck>();

    private Fleck Spawn(Vector3 p, Vector3 v, Material m, float seconds, float size)
    {
        Fleck f = null;
        foreach (var q in pool)
            if (!q.tr.gameObject.activeSelf)
            {
                f = q;
                break;
            }

        if (f == null)
        {
            f = new Fleck{tr = shop.Box("FX", transform, p, Vector3.one, m)};
            pool.Add(f);
        }

        f.tr.gameObject.SetActive(preferences.effects);
        f.tr.GetComponent<Renderer>().sharedMaterial = m;
        f.tr.SetPositionAndRotation(p, Random.rotation);
        f.chunk = false;
        f.speed = v;
        f.size = size;
        f.shape = Vector3.one;
        f.tr.localScale = Vector3.one * size;
        f.duration = f.left = seconds;
        return f;
    }

    private void Animate(float dt)
    {
        Flash(dt);
        pulses.Advance(dt);
        foreach (var f in pool)
            if (f.tr.gameObject.activeSelf)
            {
                f.left -= dt;
                if (f.left <= 0)
                {
                    f.tr.gameObject.SetActive(false);
                    continue;
                }

                if (f.chunk)
                {
                    var p = f.tr.position;
                    f.speed.y -= 13 * dt;
                    f.tr.Rotate(280 * dt, 140 * dt, 90 * dt);
                    if (p.y < ground.Y(p.x, p.z) + .04f && f.speed.y < 0)
                        f.speed = new Vector3(f.speed.x * .4f, -f.speed.y * .28f, f.speed.z * .4f);
                }

                f.tr.position += f.speed * dt;
                f.tr.localScale = f.shape * (f.size * Min(1, 2 * f.left / f.duration));
            }
    }

    private void Burst(string kind, float x, float z, int id)
    {
        sound.Event(kind, duel, x, z, id);
        if (duel.field.dynamicPhysics && (kind == ExplosionRules.Cue || kind == "blast"))
        {
            float reach = kind == ExplosionRules.Cue ? ExplosionRules.ShockRadius(id) : duel.tanks[id].spec.blast + 1;
            pulses.Emit(new Vector3(x, ground.Y(x, z) + .29f, z),
                new Color(1, .87f, .72f, .63f), reach * 2.3f, .32f);
        }
        if (kind == "wreck")
        {
            Elimination(id);
            Wreck(id, duel.tanks[id]);
            kind = "blast";
        }

        if (HazardEffect(kind, x, z, id))
            return;
        if (BattleFX(kind, x, z, id))
            return;
        if (kind == "blast")
            tick = 0;
        bool blast = kind == "blast";
        Vector3 p = new Vector3(x, ground.Y(x, z) + .72f, z);
        Spawn(p, Vector3.zero, shop.signal, .12f, blast ? 1.12f : .52f);
        for (int k = 0; k < (blast ? 32 : 10); k++)
        {
            var dir = Random.insideUnitSphere;
            dir.y = Abs(dir.y);
            Spawn(p, dir * (blast ? 4.6f : 2.6f), k % 3 == 0 ? shop.signal : blast ? shop.dark : shop.ice, Random.Range(.15f, .58f), Random.Range(.06f, blast ? .32f : .16f));
        }
    }
}
