using Lunar.Graphics;
using Lunar.Matches;
using Lunar.Settings;
using Lunar.Simulation;
namespace Lunar.Interface
{
    using static Lunar.Interface.HudStyle;
    using static Lunar.Interface.ArenaUi;
    using UnityEngine;
    using static UnityEngine.Mathf;
    using static Lunar.Graphics.Workshop;

    internal sealed class BattleHud
    {
        private readonly Camera eye;
        private readonly Workshop shop;
        private readonly MatchController match;
        private readonly EliminationFeed feed;
        private readonly System.Func<int, Color> paintFor;
        private readonly ArenaRim rim = new ArenaRim();
        private readonly PlasmaShots plasma = new PlasmaShots();
        private MatchOptions matchOptions;
        private Duel duel;
        private float ui;

        internal BattleHud(Camera eye, Workshop shop, MatchController match, EliminationFeed feed,
            System.Func<int, Color> paintFor)
        {
            this.eye = eye;
            this.shop = shop;
            this.match = match;
            this.feed = feed;
            this.paintFor = paintFor;
        }

        internal void Release()
        {
            rim.Release();
            plasma.Release();
            foreach (var circle in blastCircles) Object.Destroy(circle);
            Object.Destroy(clockFace);
            Object.Destroy(targetIcon);
            Object.Destroy(starIcon);
            Object.Destroy(grayStat);
            Object.Destroy(grayStar);
        }

        internal Vector2 Point(float x, float z)
        {
            float scale = Screen.height / (2 * eye.orthographicSize * ui);
            return new Vector2(800 + x * scale, 450 - (z - eye.transform.position.z) * scale);
        }

        internal void PanelName(float x, float y, float width, int size, string name, Color c)
        {
            if (nameStyle == null)
                nameStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(), fontStyle = FontStyle.Bold, richText = false,
                    clipping = TextClipping.Clip, wordWrap = false };
            nameStyle.fontSize = size;
            nameMeasure.text = name;
            float pixels = nameStyle.CalcSize(nameMeasure).x;
            if (pixels > width)
                nameStyle.fontSize = Max(10, FloorToInt(size * width / pixels));
            nameStyle.normal.textColor = c;
            GUI.Label(new Rect(x, y, width, 27), nameMeasure, nameStyle);
        }

        // Each slot has a stable place for the entire round, including eliminated tanks.
        private static readonly string[] Timers = {"","1 s","2 s","3 s","4 s","5 s","6 s","7 s","8 s"};
        private static readonly string[] ModelLabels = System.Array.ConvertAll(Duel.Names, n => n.ToUpperInvariant());
        private readonly string[] panelNames = new string[GameRules.MaxTanks];
        private readonly string[] tankNames = new string[GameRules.MaxTanks];
        private GUIStyle tankNameStyle;
        private readonly Rect[] markers = new Rect[GameRules.MaxTanks];
        private readonly Rect[] guns = new Rect[GameRules.MaxTanks];
        private readonly Vector2[] centres = new Vector2[GameRules.MaxTanks];
        private readonly GUIContent nameMeasure = new GUIContent();
        private GUIStyle nameStyle;
        private string scoreText;
        private int oldA = -1, oldB = -1;

        private readonly ScoreCounter[] counters = new ScoreCounter[GameRules.MaxTanks];
        internal string RoundLabel { get; private set; }
        internal string PlayerName(int id) => panelNames[id];

        private readonly Texture2D[] grayVehicles = new Texture2D[GameRules.MaxTanks];
        private readonly Texture2D[] vehicles = new Texture2D[GameRules.MaxTanks];
        private readonly string[] traits = new string[GameRules.MaxTanks];

        internal void BeginRound(Duel round, MatchOptions options, TankPortraits portraits)
        {
            duel = round;
            matchOptions = options;
            RoundLabel = GameText.Round.Get(matchOptions.en).ToUpperInvariant() + (match.Round+1) +
                         "/" + matchOptions.roundCount;
            foreach (var t in duel.tanks)
            {
                plasma.Prepare(t.id,paintFor(t.id));
                vehicles[t.id] = portraits.Mini(t.id, t.type, paintFor(t.id), options[t.id].Pattern);
                grayVehicles[t.id] = portraits.GrayMini(t.id);
                traits[t.id] = t.id < options.local ? (options.en ? "PLAYER" : "HRÁČ")
                    : GameText.BotPersonalities.Get(options.en)[match.Personalities[t.id]];
                counters[t.id] = new ScoreCounter(match.Points[t.id], match.TotalKills(t.id));
                tankNames[t.id] = matchOptions.NameOf(t.id) ?? "";
                panelNames[t.id] = tankNames[t.id].ToUpperInvariant();
            }
        }

        private static void BonusIcon(float x, float y, int kind, float remaining, float radius, bool seconds)
        {
            Color c = kind == 0 ? green : kind == 1 ? HudBlue : HudAmber;
            var centre = new Vector2(x,y);
            float fraction = Clamp01(remaining / (kind == 0 ? 1.7f : 8f));
            int segments = CeilToInt(fraction*24);
            for (int i = 0; i < segments; i++)
            {
                float a = PI*i/12, b = PI*Min(i+1, fraction*24)/12;
                Line(centre + radius*new Vector2(Sin(a), -Cos(a)),
                     centre + radius*new Vector2(Sin(b), -Cos(b)), 2, c);
            }
            float s = radius*.49f;
            if (kind == 0)
            {
                RectFill(x-s, y-2, s*2, 4, c);
                RectFill(x-2, y-s, 4, 2*s, c);
            }
            else if (kind == 1)
            {
                for (int i = -1; i <= 0; i++)
                {
                    float start = x+i*s;
                    var tip = new Vector2(start+s*.72f, y);
                    Line(new Vector2(start, y-s*.78f), tip, 2.8f, c);
                    Line(tip, new Vector2(start, y+s*.78f), 2.8f, c);
                }
            }
            else
            {
                for (int i = -1; i <= 1; i++)
                {
                    float bx = x + i*s*.78f;
                    RectFill(bx-.24f*s, y-.47f*s, .48f*s, 1.25f*s, c);
                    RectFill(bx-.14f*s, y-.91f*s, .28f*s, .44f*s, c);
                }
            }
            if (seconds && kind != 0)
                Text(x+radius+2, y-11, radius < 16 ? 27 : 36, 22,
                    Timers[Clamp(CeilToInt(remaining),1,8)], radius < 16 ? 13 : 17, paper);
        }

        private void PlayerCard(Duel.Tank t, float x, float w)
        {
            bool alive = t.hp > 0;
            Color c = alive ? TeamLight(t.side) : OutLine;
            bool narrow = w < 220;
            float split = x + (narrow ? 56 : Min(105, w*.31f));
            float left = split+8, right = x+w-9;
            NeonFrame(new Rect(x, 4, w, 81), c, 9, alive ? HudPanel : OutPanel);
            RectFill(x+3, 13, split-x-10, 63, new Color(c.r,c.g,c.b,.08f));
            Line(new Vector2(split+4,6), new Vector2(split-7,83), 1.4f, alive ? slate : OutDivider);
            Text(x+5, 6, 19, 18, TankIds[t.id], 15, c);
            GUI.DrawTexture(new Rect(x+3, 19, split-x-7, 45), alive ? vehicles[t.id] : grayVehicles[t.id], ScaleMode.ScaleToFit);
            GUI.color = Color.white;
            Text(x+1, 62, split-x-6, 19, ModelLabels[t.type], narrow ? 10 : 12, c);

            bool repair = duel.pickup == t.id && duel.received == Duel.Bonus.Repair && duel.notice > 0;
            int count = alive ? (repair ? 1 : 0) + (t.boost > 0 ? 1 : 0) + (t.loader > 0 ? 1 : 0) : 0;
            bool seconds = w >= 340;
            float block = seconds ? 54 : narrow ? 17 : 23;
            bool aboveTank = narrow && count > 0;
            float start = aboveTank ? x+22 : right-count*block;
            if (aboveTank && count == 3) { start = x+17; block = 13; }
            PanelName(left, 6, (aboveTank ? right : start)-left, narrow ? 15 : 18, panelNames[t.id], alive ? paper : OutText);
            for (int k = 0; k < 3 && count > 0; k++)
            {
                float f = k == 0 ? (repair ? duel.notice : 0) : k == 1 ? t.boost : t.loader;
                if (f <= 0) continue;
                float radius = seconds ? 11 : narrow ? 7 : 9;
                if (aboveTank && count == 3) radius = 5;
                BonusIcon(start+radius+2, aboveTank ? 14 : 19, k, f, radius, seconds);
                start += block;
            }

            bool bot = t.id >= matchOptions.local;
            float step = narrow ? 5 : 8;
            float bars = bot ? step*GameRules.RandomSkill+2 : 0;
            PanelName(left-3, 28, right-left-bars, narrow ? 11 : 14, traits[t.id], alive ? dim : OutDim);
            if (bot)
                for (int j = 0; j < GameRules.RandomSkill; j++)
                {
                    float bx = right-bars+step*j;
                    Line(new Vector2(bx,46), new Vector2(bx+2.6f,37), step-1.6f,
                        j <= match.Skills[t.id] ? (alive ? HudAmber : OutText) : alive ? slate : OutDivider);
                }
            CardPoints(t, left-3, right);
        }

        private void CardPoints(Duel.Tank t, float left, float right)
        {
            var counter = counters[t.id];
            counter.Update(t, Time.unscaledTime);
            float width = right-left, mid = left+width*.43f;
            bool alive = t.hp > 0;
            bool pulse = alive && Time.unscaledTime - counter.Changed < .95f;
            Color scoreColor = !alive ? OutText : !pulse ? paper : counter.Delta[0] == '-' ? HudLow : green;
            RectFill(left, 54, width, 1, alive ? slate : OutDivider);
            GUI.DrawTexture(new Rect(left, 60, 18, 18), alive ? targetIcon : grayStat);
            GUI.DrawTexture(new Rect(mid, 59, 19, 19), alive ? starIcon : grayStar);
            int size = width < 120 ? 16 : 19;
            Text(left+21, 55, mid-left-21, 27, counter.Destroyed, size, alive ? paper : OutText, true, TextAnchor.MiddleLeft);
            int scoreSize = Min(size, FloorToInt((right-mid-21)*1.6f/counter.Score.Length));
            Text(mid+22, 55, right-mid-21, 27, counter.Score, scoreSize, scoreColor, true, TextAnchor.MiddleLeft);
            if (pulse && width > 208)
                Text(right-50, 55, 50, 27, counter.Delta, 14, scoreColor, true, TextAnchor.MiddleRight);
        }

        private readonly Texture2D targetIcon = StatIcon(false), starIcon = StatIcon(true);

        private readonly Texture2D grayStat = StatIcon(false,true), grayStar = StatIcon(true,true);

        private static Texture2D StatIcon(bool star, bool gray = false)
        {
            const int size = 64;
            var icon = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color32[size*size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i%size-31.5f)/32, y = (i/size-31.5f)/32;
                float r = Sqrt(x*x+y*y);
                float a = Abs(Repeat(Atan2(x,y)+PI/5, 2*PI/5)-PI/5);
                bool inside = star ? r*Sin(.46f+a) <= .44f
                    : Abs(r-.66f)<.075f || (r>.39f || r<.13f) && Min(Abs(x),Abs(y))<.075f;
                if (inside) pixels[i] = gray ? OutText : star ? HudAmber : dim;
            }
            icon.SetPixels32(pixels);
            icon.Apply(true,true);
            return icon;
        }

        private void StatusStrip()
        {
            rim.Draw(ui, Point(-duel.field.w, duel.field.h), Point(duel.field.w, -duel.field.h));
            float top = (900-Screen.height/ui)*.5f;
            var saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.Translate(new Vector3(0,top,0));
            int count = duel.tanks.Length, teamA = 0;
            foreach (var t in duel.tanks)
                if (t.side == 0) teamA++;
            // Keep the score centred even for an asymmetric seven-versus-one lobby.
            int left = Clamp(teamA, Max(1, count-4), Min(4, count-1));
            for (int i = 0; i < count; i++)
            {
                bool before = i < left;
                int n = before ? left : count-left;
                float step = Min(480, 740f/n);
                float x = before ? 746-step*(left-i) : 854+step*(i-left);
                PlayerCard(duel.tanks[i], x+4, step-8);
            }
            if (oldA != match.Score[0] || oldB != match.Score[1])
            {
                oldA = match.Score[0];
                oldB = match.Score[1];
                scoreText = oldA + " : " + oldB;
            }
            Text(748, 4, 104, 22, RoundLabel, 14, dim);
            Text(748, 20, 104, 43, scoreText, oldA > 9 || oldB > 9 ? 25 : 32, paper);
            int played = match.Winners.Count;
            int slots = matchOptions.roundCount;
            float stepSize = Min(18, 96f/slots);
            for (int i=0; i<slots; i++)
            {
                int side = i < played ? match.Winners[i] : -1;
                var centre = new Vector3(800+(i-(slots-1)*.5f)*stepSize,71,0);
                GUI.matrix = saved * Matrix4x4.TRS(centre+Vector3.up*top,Quaternion.Euler(0,0,45),Vector3.one);
                float r = stepSize*.25f;
                RectFill(-r,-r,2*r,2*r,side < 0 ? dim : side == 2 ? paper : TeamLight(side));
                if (side < 0) RectFill(1-r,1-r,2*r-2,2*r-2,HudInk);
            }
            GUI.matrix = saved;
        }
        // Reserve room on screen before drawing. Try the opposite edge when tanks meet.
        private Rect PlaceMark(int id, Vector2 p, float w, float h, float radius)
        {
            float best = float.MaxValue;
            Rect chosen = default;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                // In a tight column, try a smaller gap above the tank before swapping sides.
                float offset = ((attempt-1)/2)*19;
                float y = attempt == 0 ? p.y-radius-h :
                    attempt == 1 ? p.y-radius-h+5 :
                    attempt%2 == 0 ? p.y+radius+11+offset : p.y-radius-h-offset;
                if (y < (900-Screen.height/ui)*.5f+HeaderHeight+2 || y+h > 448+Screen.height/ui*.5f) continue;
                var rect = new Rect(Clamp(p.x-w/2, 803-Screen.width/ui*.5f, 797+Screen.width/ui*.5f-w), y, w, h);
                float cost = attempt;
                for (int j = 0; j < duel.tanks.Length; j++)
                {
                    if (duel.tanks[j].hp <= 0) continue;
                    if (j != id && rect.Overlaps(new Rect(centres[j].x-radius*.74f, centres[j].y-radius*.74f, radius*1.48f, radius*1.48f)))
                        cost += 12;
                    if (j < id && rect.Overlaps(markers[j])) cost += 25;
                    if (guns[j].width > 0 && rect.Overlaps(guns[j])) cost += 20;
                }
                if (cost < best) { best = cost; chosen = rect; }
                if (cost == attempt) break;
            }
            return chosen;
        }

        internal static void GunIndicator(Rect gun, float progress, bool charging, float scale)
        {
            FineFrame(gun, HudInk, scale);
            float inset = gun.height * .25f;
            RectFill(gun.x + inset, gun.y + inset, (gun.width - 2*inset) * Clamp01(progress),
                gun.height * .5f, charging ? HudAmber : paper);
        }

        private void FineFrame(Rect r, Color tint) => FineFrame(r, tint, ui);

        private static void FineFrame(Rect r, Color tint, float scale)
        {
            float px = 1/scale;
            RectFill(r.x, r.y, r.width, r.height, new Color(.01f,.04f,.07f,.56f));
            RectFill(r.x,r.y,r.width,px,tint);
            RectFill(r.x,r.yMax-px,r.width,px,tint);
            RectFill(r.x,r.y+px,px,r.height-2*px,tint);
            RectFill(r.xMax-px,r.y+px,px,r.height-2*px,tint);
        }

        private float LabelWidth(string name, int size)
        {
            tankNameStyle ??= new GUIStyle(GUI.skin.label) {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Normal,
                richText = false, wordWrap = false, padding = new RectOffset()
            };
            tankNameStyle.fontSize = size;
            nameMeasure.text = name;
            return Ceil(tankNameStyle.CalcSize(nameMeasure).x)+8;
        }

        private static void DrawTankName(float center, float y, float width, int size, string name)
        {
            var box = new Rect(center-width/2, y, width, size+3);
            RectFill(box.x,box.y,box.width,box.height,new Color(.012f,.04f,.078f,.83f));
            Text(box.x,box.y,box.width,box.height,name,size,paper,false);
        }

        internal void PreviewTankName(float x, float y, string name)
            => DrawTankName(x,y,LabelWidth(name,18),18,name);

        private void TankIndicators()
        {
            float scale = Screen.height / (2*eye.orthographicSize*ui);
            float radius = Max(21, scale*.94f);
            foreach (var t in duel.tanks)
            {
                if (t.hp <= 0) continue;
                var position = shop.rigs[t.id, t.type].root.position;
                var center = centres[t.id] = Point(position.x, position.z);
                // Reserve the gun below each hull before placing any name or health label.
                guns[t.id] = matchOptions.bars && (t.loading || t.cool > 0)
                    ? new Rect(Clamp(center.x-31,803-Screen.width/ui*.5f,735+Screen.width/ui*.5f),
                        Min(center.y+radius,440+Screen.height/ui*.5f),62,8)
                    : default;
            }
            foreach (var t in duel.tanks)
            {
                if (t.hp <= 0) continue;
                int id = t.id;
                var p = centres[id];
                bool health = matchOptions.health;
                string name = tankNames[id];
                bool showName = !matchOptions.hideTankNames && name.Length != 0;
                int font = Clamp(CeilToInt(11 / ui), 14, 18);
                float nameWidth = showName ? LabelWidth(name,font) : 0;
                float nameHeight = showName ? font+3 : 0;
                float stack = health && showName ? nameHeight+1 : 0;
                float width = Max(health ? 110 : 23, showName ? nameWidth+24 : 0);
                float height = health ? stack+19 : Max(19,nameHeight);
                var group = markers[id] = PlaceMark(id,p,width,height,radius);
                if (showName)
                    DrawTankName(group.x+12+width/2,group.y,nameWidth,font,name);
                var r = new Rect(health ? group.center.x-55 : group.x,group.y+height-19,23,19);
                var teamColor = TeamLight(t.side);
                FineFrame(new Rect(r.x,r.y,23,19),teamColor);
                Text(r.x, r.y-1, 23, 20, TankIds[id], 15, teamColor);
                if (health)
                {
                    FineFrame(new Rect(r.x+24,r.y+3,86,13),HudInk);
                    float life = Clamp01((float)t.hp / t.spec.hp);
                    Color color = life > .6f ? HudBlue : life > .3f ? HudAmber : HudLow;
                    for (int cell = 0; cell < 10; cell++)
                    {
                        float x = r.x+27+cell*8;
                        RectFill(x, r.y+5, 6.5f, 9, slate);
                        float amount = Clamp01(10*life-cell);
                        if (amount > 0)
                            RectFill(x, r.y+5, Max(1.7f, amount*6.5f), 9, color);
                    }
                }

                if (guns[id].width > 0)
                {
                    float f = t.loading ? t.charge/t.spec.chargeTime : 1-t.cool/t.spec.reload;
                    GunIndicator(guns[id], f, t.loading, ui);
                }
            }
        }

        private readonly Texture2D[] blastCircles = new Texture2D[ExplosionRules.MaxTiles];
        private Texture2D clockFace;
        private static Texture2D BombDial(int tiles)
        {
            const int size = 256;
            var pixels = new Color32[size*size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = i%size - 127.5f, y = i/size - 127.5f;
                float radius = Sqrt(x*x + y*y);
                if (radius > 127) continue;
                if (tiles == 0)
                {
                    float distance = Abs(radius - 100);
                    float glow = Exp(-distance * .10f);
                    var color = Color.Lerp(new Color(.025f,.028f,.05f), new Color(1,.025f,.07f),glow);
                    if (distance < 7) color = new Color(1,.16f,.2f);
                    pixels[i] = color;
                }
                else
                {
                    float line = Clamp01((radius-127)*tiles + 5.5f);
                    pixels[i] = new Color32(255,18,32,(byte)(24 + 226*line));
                }
            }
            var tex = new Texture2D(size,size,TextureFormat.RGBA32,true) {wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }

        private void BombCountdown()
        {
            var b = duel.bomb;
            if (b == null || b.eta > 0 || Event.current.type != EventType.Repaint) return;
            int index = b.tiles - ExplosionRules.MinTiles;
            if (!blastCircles[index]) blastCircles[index] = BombDial(b.tiles);
            if (!clockFace) clockFace = BombDial(0);
            var p = Point(b.x,b.z);
            float unit = Point(b.x+1,b.z).x - p.x;
            float radius = unit * b.Radius;
            var min = Point(-duel.field.w,duel.field.h);
            var max = Point(duel.field.w,-duel.field.h);
            GUI.BeginGroup(Rect.MinMaxRect(min.x,min.y,max.x,max.y));
            GUI.DrawTexture(new Rect(p.x-min.x-radius,p.y-min.y-radius,2*radius,2*radius),blastCircles[index]);
            GUI.EndGroup();
            float face = Max(23, unit*1.12f);
            var box = new Rect(p.x-face/2,p.y-face/2,face,face);
            GUI.DrawTexture(box,clockFace);
            string digit = b.remaining > 2 ? "3" : b.remaining > 1 ? "2" : "1";
            Text(box.x,box.y,face,face,digit,RoundToInt(face*.56f),Color.white);
        }

        internal void Draw(float scale)
        {
            ui = scale;
            float projection = Screen.height / (2*eye.orthographicSize*ui);
            foreach (var shot in duel.shots)
                plasma.Draw(duel.field,shot,Point(shot.x,shot.z),projection);
            StatusStrip();
            BombCountdown();
            TankIndicators();

            DrawEliminations();
        }

        private void DrawEliminations()
        {
            feed.Expire(match.Elapsed);
            for (int age = 0; age < feed.Count; age++)
            {
                int y = 774 + 32 * age;
                var entry = feed[age];
                Color background = navy;
                background.a = age == 0 ? .60f : age == 1 ? .40f : .25f;
                Color ink = age == 0 ? gold : paper;
                ink.a = age == 0 ? 1f : age == 1 ? .8f : .65f;
                RectFill(576, y, 448, 29, background);
                Frame(576, y, 448, 29, new Color(ink.r, ink.g, ink.b, ink.a * .55f), 1f / GUI.matrix.m00);
                Text(607, y, 172, 29, entry.Source, 16, ink);
                Text(821, y, 172, 29, entry.Victim, 16, ink);
                if (entry.Award) Trophy(new Vector2(594, y + 14), ink);
                Impact(800, y + 14, ink);
                Skull(1006, y + 14, ink, background);
            }
        }

        private static void Impact(float x, float y, Color ink)
        {
            RectFill(x-14,y-1,15,2,ink);
            RectFill(x-9,y-5,6,2,ink);
            RectFill(x-9,y+3,6,2,ink);
            for (int i = 0; i < 8; i++)
            {
                var ray = new Vector2(Cos(i * PI / 4), Sin(i * PI / 4));
                var center = new Vector2(x+5,y);
                Line(center + ray * 3, center + ray * (i % 2 == 0 ? 10 : 7), 2, ink);
            }
        }

        private static void Skull(float x, float y, Color ink, Color shadow)
        {
            RectFill(x-6,y-9,12,3,ink);
            RectFill(x-9,y-6,18,10,ink);
            RectFill(x-6,y+4,12,5,ink);
            shadow.a = ink.a;
            RectFill(x-6,y-3,5,5,shadow);
            RectFill(x+1,y-3,5,5,shadow);
            RectFill(x-1,y+2,2,3,shadow);
            for (int i = -3; i <= 3; i += 3) RectFill(x+i,y+6,1,3,shadow);
        }
    }
}
