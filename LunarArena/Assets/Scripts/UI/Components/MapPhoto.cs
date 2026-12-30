using Lunar.Graphics;
using Lunar.Matches;
using Lunar.Settings;
using Lunar.Simulation;
namespace Lunar.Interface
{
    using static Lunar.Interface.ArenaUi;
    using UnityEngine;
    using static UnityEngine.Mathf;
    using static Lunar.Graphics.Workshop;

    internal sealed class MapPhoto
    {
        private readonly Transform parent;
        private readonly Workshop shop;
        private readonly Transform mine;
        private readonly RuntimeGraphics graphics;

        internal int Surface => mapMoon == null ? -1 : mapMoon.Surface;

        internal MapPhoto(Transform parent, Workshop shop, Transform mine, RuntimeGraphics graphics)
        {
            this.parent = parent;
            this.shop = shop;
            this.mine = mine;
            this.graphics = graphics;
        }

        // A separate layer keeps the last battle, particles and damage out of the picture.
        private const int PhotoLayer = 30;
        private RenderTexture mapPhoto;
        private Camera mapLens;
        private Transform mapStage;
        private Colony mapCover;
        private Moon mapMoon;
        private readonly Transform[] mapMines = new Transform[6];
        private readonly Transform[,] mapTanks = new Transform[GameRules.MaxTanks, GameRules.ModelCount];
        private Material[] mapPaint;
        private int photoSeed, photoH, photoDensity, photoMud, photoMines, photoSplit;
        private bool photoMirror;
        private readonly int[] photoModels = new int[GameRules.MaxTanks];

        private bool SamePhoto(int split, MatchOptions matchOptions, int seed)
        {
            if (photoDuel == null || photoDuel.field.physics != matchOptions.Physics || mapPhoto == null || !mapPhoto.IsCreated() || mapMoon.Surface != matchOptions.planet || photoSeed != seed || photoH != matchOptions.H || photoDensity != matchOptions.density || photoMud != matchOptions.mud || photoMines != matchOptions.mines || photoMirror != matchOptions.mirror || photoSplit != split || photoDuel.tanks.Length != matchOptions.Count)
                return false;
            for (int i = 0; i < matchOptions.Count; i++)
                if (photoModels[i] != matchOptions[i].Model)
                    return false;
            return true;
        }

        private Duel photoDuel;
        private bool visible;
        internal int VisibleTankCount => visible ? photoDuel.tanks.Length : 0;
        internal void Invalidate() => visible = false;

        private void CreateMapStage()
        {
            mapStage = new GameObject("Static map").transform;
            mapStage.SetParent(parent, false);
            mapLens = new GameObject("Survey camera").AddComponent<Camera>();
            mapLens.enabled = false;
            mapLens.transform.SetParent(parent, false);
            mapLens.transform.SetPositionAndRotation(new Vector3(0, 30, 0), Quaternion.Euler(90, 0, 0));
            mapLens.orthographic = true;
            mapLens.aspect = 2;
            mapLens.cullingMask = 1 << PhotoLayer;
            mapLens.clearFlags = CameraClearFlags.SolidColor;
            mapLens.backgroundColor = navy;
            mapLens.allowHDR = false;
            mapLens.farClipPlane = 50;
            mapPhoto = new RenderTexture(1600, 800, 24, RenderTextureFormat.ARGB32)
            {name = "Planet overview", antiAliasing = 4, filterMode = FilterMode.Bilinear};
            mapLens.targetTexture = mapPhoto;
            mapMoon = new Moon(mapStage, graphics);
            mapCover = new Colony(mapStage, mapMoon, graphics);
            mapPaint = new[]{new Material(shop.rigs[0, 0].paint), new Material(shop.rigs[0, 0].paint)};
            for (int i = 0; i < 2; i++)
            {
                mapPaint[i].color = team[i];
                mapPaint[i].SetFloat("_Camo", 0);
            }

            for (int i = 0; i < mapMines.Length; i++)
                mapMines[i] = Object.Instantiate(mine, mapStage);
            mapStage.gameObject.SetActive(false);
        }

        internal void Release()
        {
            mapCover?.ReleaseWater();
            if (mapLens)
                mapLens.targetTexture = null;
            if (mapPhoto)
            {
                mapPhoto.Release();
                Object.Destroy(mapPhoto);
            }

            if (mapPaint != null)
                foreach (var m in mapPaint)
                    Object.Destroy(m);
        }

        private int requestedSamples;
        private LightShadows renderedShadows;

        internal void DrawSample(Rect area)
        {
            if (visible && mapPhoto)
                GUI.DrawTextureWithTexCoords(area, mapPhoto, new Rect(0, .17f, .68f, .66f));
        }

        internal void Refresh(MatchController match, MatchOptions matchOptions, Spec[] specs, int split,
            int samples = 4, Light light = null, bool shadows = true)
        {
            var original = light ? light.shadows : LightShadows.None;
            var target = !light || !shadows ? LightShadows.None : LightShadows.Soft;
            if (samples != requestedSamples || renderedShadows != target) photoDuel = null;
            if (SamePhoto(split, matchOptions, match.MapSeed))
            {
                visible = true;
                return;
            }

            if (!mapStage)
                CreateMapStage();
            mapStage.gameObject.SetActive(true);
            var active = RenderTexture.active;
            try
            {
                if (light) light.shadows = target;
                if (requestedSamples != samples)
                {
                    mapLens.targetTexture = null;
                    mapPhoto.Release();
                    mapPhoto.antiAliasing = samples;
                    mapLens.targetTexture = mapPhoto;
                    requestedSamples = samples;
                }
                renderedShadows = target;
                var d = match.CreateDuel(matchOptions, specs, split, true);
                mapMoon.SetSurface(matchOptions.planet);
                mapMoon.Resize(matchOptions.H);
                mapCover.Build(d.field);
                foreach (var tr in mapTanks)
                    if (tr)
                        tr.gameObject.SetActive(false);
                foreach (var t in d.tanks)
                {
                    var tr = mapTanks[t.id, t.type];
                    if (!tr)
                    {
                        // Copy only the original mesh panels, excluding battle effects on live rigs.
                        tr = mapTanks[t.id, t.type] = new GameObject("Map tank").transform;
                        tr.SetParent(mapStage, false);
                        var rig = shop.rigs[t.id, t.type];
                        foreach (var part in rig.root.GetComponentsInChildren<MeshFilter>(true))
                        {
                            if (part.name != "Panel")
                                continue;
                            var panel = new GameObject("Panel");
                            panel.transform.SetParent(tr, false);
                            panel.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                            var mat = part.GetComponent<Renderer>().sharedMaterial;
                            panel.AddComponent<MeshRenderer>().sharedMaterial = mat == rig.paint ? mapPaint[t.side] : mat;
                        }
                    }

                    tr.gameObject.SetActive(true);
                    foreach (var panel in tr.GetComponentsInChildren<MeshRenderer>())
                        if (panel.sharedMaterial == mapPaint[0] || panel.sharedMaterial == mapPaint[1])
                            panel.sharedMaterial = mapPaint[t.side];
                    tr.localScale = Vector3.one * t.spec.size;
                    tr.SetPositionAndRotation(new Vector3(t.x, mapMoon.Y(t.x, t.z) + .036f, t.z), mapMoon.Tilt(t.x, t.z) * Quaternion.Euler(0, t.angle * Rad2Deg, 0));
                }

                for (int i = 0; i < mapMines.Length; i++)
                {
                    var disk = mapMines[i];
                    disk.gameObject.SetActive(i < d.mines.Count);
                    if (i >= d.mines.Count)
                        continue;
                    var m = d.mines[i];
                    disk.SetPositionAndRotation(new Vector3(m.x, mapMoon.Y(m.x, m.z) + .047f, m.z), mapMoon.Tilt(m.x, m.z, .46f));
                }

                foreach (var tr in mapStage.GetComponentsInChildren<Transform>())
                    tr.gameObject.layer = PhotoLayer;
                mapLens.orthographicSize = matchOptions.H;
                var request = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest
                {
                    destination = mapPhoto
                };
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(mapLens, request);
                photoDuel = d;
                photoSeed = match.MapSeed;
                photoH = matchOptions.H;
                photoDensity = matchOptions.density;
                photoMud = matchOptions.mud;
                photoMines = matchOptions.mines;
                photoMirror = matchOptions.mirror;
                photoSplit = split;
                System.Array.Copy(matchOptions.model, photoModels, matchOptions.Count);
                visible = true;
            }
            finally
            {
                if (light) light.shadows = original;
                mapStage.gameObject.SetActive(false);
                RenderTexture.active = active;
            }
        }

        internal void Draw(float x, float y, float w)
        {
            if (Event.current.type != EventType.Repaint || !visible || !mapPhoto)
                return;
            GUI.DrawTexture(new Rect(x, y, w, w * .5f), mapPhoto, ScaleMode.StretchToFill, false);
            Frame(x, y, w, w * .5f, Hex("637789"), 1.5f);
            float unit = w / (2 * photoDuel.field.w);
            foreach (var t in photoDuel.tanks)
            {
                float px = x + (t.x + photoDuel.field.w) * unit, py = y + (photoDuel.field.h - t.z) * unit;
                float size = Clamp(unit * .91f, 13, 20);
                float bx = px + (t.side == 0 ? -1 : 1) * unit * 2.15f - size / 2;
                RectFill(bx, py - size / 2, size, size, t.side == 0 ? cyan : team[1]);
                Text(bx, py - size / 2, size, size, photoModels[t.id] == 3 ? "?" : t.side == 0 ? "A" : "B", (int)size - 2, navy);
            }
        }
    }
}
