using Lunar.Interface;
using Lunar.Settings;
using Lunar.Simulation;
using static Lunar.Interface.ArenaUi;
using UnityEngine;

public partial class LunarArena
{
    private static readonly int[] LanColumns = {76,252,336,465,629,916};
    private static readonly int[] LocalColumns = {78,252,336,466,756,906};
    private static readonly int[] SimColumns = {78,284,388,570,906};
    private static readonly int[] BrowseColumns = {76,258,465,562,658,862,1042};
    private static readonly int[] HistoryColumns = {414,633,771,946,1080,1218,1336,1516};
    private static readonly string[] LanCs = {"HRÁČ","TÝM","TANK","STAV","PODROBNOSTI"};
    private static readonly string[] LanEn = {"PLAYER","TEAM","TANK","STATUS","DETAILS"};
    private static readonly string[] LocalCs = {"HRÁČ","TÝM","TANK","PODROBNOSTI","AKCE"};
    private static readonly string[] LocalEn = {"PLAYER","TEAM","TANK","DETAILS","ACTION"};
    private static readonly string[] SimCs = {"NPC","TÝM","TANK","PODROBNOSTI"};
    private static readonly string[] SimEn = {"NPC","TEAM","TANK","DETAILS"};
    private static readonly string[] BrowseCs = {"MÍSTNOST","ADRESA","REŽIM","HRÁČI","STAV","AKCE"};
    private static readonly string[] BrowseEn = {"ROOM","ADDRESS","MODE","PLAYERS","STATUS","ACTION"};
    private static readonly string[] HistoryCs = {"DATUM A ČAS","PLANETA","REŽIM","TANK","VÝSLEDEK","KOLA","SKÓRE"};
    private static readonly string[] HistoryEn = {"DATE AND TIME","PLANET","MODE","TANK","RESULT","ROUNDS","SCORE"};

    private static void TableHeader(int[] x, int y, string[] titles)
    {
        float pixel = 1f / GUI.matrix.m00;
        Frame(x[0], y, x[x.Length-1]-x[0], 38, Color.black, pixel);
        for (int i=0; i<titles.Length; i++)
        {
            if (i>0) RectFill(x[i], y, pixel, 38, Color.black);
            Text(x[i], y, x[i+1]-x[i], 38, titles[i], 19, cyan, false);
        }
    }

    private static void TableCell(int[] x, int i, float y, string value, int size, Color ink)
        => Text(x[i], y, x[i+1]-x[i], 44, value, size, ink, false);

    private Texture2D aimIcon, brainIcon;
    private string npcTip;
    private bool tipPersonality, tipRandom;
    private Vector2 tipOrigin;

    // Rasterize once at 4x. Mipmaps keep the thin strokes readable at small UI scales.
    private static Texture2D MakeNpcIcon(bool brain)
    {
        const int size = 96;
        var image = new Texture2D(size, size, TextureFormat.RGBA32, true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        var pixels = new Color32[size*size];
        for (int i=0; i<pixels.Length; i++) pixels[i] = new Color32(255,255,255,0);
        void Stroke(float x, float y, float radius = .94f)
        {
            int cx = Mathf.RoundToInt(x*4), cy = Mathf.RoundToInt(y*4);
            for (int j=Mathf.Max(0,cy-6); j<=Mathf.Min(size-1,cy+6); j++)
                for (int i=Mathf.Max(0,cx-6); i<=Mathf.Min(size-1,cx+6); i++)
                {
                    float dx = i+.5f-x*4, dy = j+.5f-y*4;
                    if (dx*dx+dy*dy <= 16*radius*radius) pixels[(size-1-j)*size+i].a = 255;
                }
        }
        if (brain)
        {
            // Mirror one hemisphere and its inner folds about the centre line.
            void Curve(float ax,float ay,float bx,float by,float cx,float cy)
            {
                for (int i=0; i<=48; i++)
                {
                    float t=i/48f, u=1-t;
                    float x=u*u*ax+2*t*u*bx+t*t*cx, y=u*u*ay+2*t*u*by+t*t*cy;
                    Stroke(x,y);
                    Stroke(24-x,y);
                }
            }
            Curve(12,5,9,-1,6,4.5f);
            Curve(6,4.5f,1,6,3.5f,10);
            Curve(3.5f,10,0,14,4,18);
            Curve(4,18,8,25,12,18);
            Curve(12,5,12,11,12,18);
            Curve(6,4.5f,6,7,8,8);
            Curve(4,18,4,14,7,14);
            Curve(12,10,9,10,9,12);
        }
        else
        {
            Stroke(12,12,1.45f);
            for (int i=0; i<256; i++)
            {
                float a=i*Mathf.PI/128;
                Stroke(12+8*Mathf.Cos(a),12+8*Mathf.Sin(a));
            }
            for (float d=5; d<=11; d+=.2f)
            {
                Stroke(12+d,12); Stroke(12-d,12);
                Stroke(12,12+d); Stroke(12,12-d);
            }
        }
        image.SetPixels32(pixels);
        image.Apply(true,true);
        return image;
    }

    private void NpcDetails(float left, float right, float y, int i)
    {
        float width=right-left;
        int skill=matchOptions[i].Skill, style=matchOptions[i].Style;
        NpcLabel(new Rect(left,y,width*.44f,44), false, Levels[skill], skill==GameRules.RandomSkill, right+16);
        NpcLabel(new Rect(left+width*.44f,y,width*.56f,44), true, Roles[style], style==GameRules.RandomStyle, right+16);
    }

    private void NpcHeading(float x, float y, bool personality)
    {
        string title = personality ? GameText.Personality.Get(matchOptions.en) : GameText.Difficulty.Get(matchOptions.en);
        NpcLabel(new Rect(x,y,190,44),personality,title,false,x,true);
    }

    private void NpcLabel(Rect box, bool personality, string value, bool random, float tipX, bool heading=false)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!aimIcon) aimIcon = MakeNpcIcon(false);
        if (!brainIcon) brainIcon = MakeNpcIcon(true);
        Color ink = personality ? gold : cyan;
        GUI.color = ink;
        GUI.DrawTexture(new Rect(box.x+8,box.y+10,24,24),personality ? brainIcon : aimIcon);
        GUI.color = Color.white;
        Text(box.x+38,box.y,box.width-39,44,value,heading ? 17 : 16,heading ? dim : paper,false,TextAnchor.MiddleLeft);
        if (!box.Contains(Event.current.mousePosition)) return;
        Frame(box.x+1,box.y,box.width-2,44,ink,1f/GUI.matrix.m00);
        tipOrigin = new Vector2(tipX,heading ? box.yMax+8 : box.center.y-46);
        tipPersonality=personality;
        tipRandom=random;
        npcTip=heading ? "" : value;
    }

    private void DrawNpcTip()
    {
        if (npcTip==null) return;
        float x=tipOrigin.x, y=tipOrigin.y, h=tipRandom ? 116 : 88;
        Color ink=tipPersonality ? gold : cyan;
        string title=tipPersonality ? LocalText("Osobnost","Personality") : LocalText("Obtížnost","Difficulty");
        if (npcTip.Length>0) title += " · " + npcTip;
        npcTip=null;
        RectFill(x,y,420,h,navy);
        Frame(x,y,420,h,slate);
        RectFill(x,y,4,h,ink);
        Left(x+19,y+6,390,title,20,ink,36);
        Text(x+19,y+42,390,32,tipPersonality
            ? LocalText("Určuje, jakou taktiku NPC používá.","Determines the NPC’s tactics.")
            : LocalText("Určuje přesnost střelby a rychlost reakcí NPC.","Determines the NPC’s aim and reaction time."),
            17,paper,false,TextAnchor.MiddleLeft);
        if (tipRandom)
            Text(x+19,y+73,390,30,LocalText("Losuje se na začátku zápasu.","Chosen at random when the match starts."),
                17,dim,false,TextAnchor.MiddleLeft);
    }

    private bool ProfileButton(float y, int slot, bool lan)
    {
        if (!widgets.Button(lan ? 780 : 762, y+(lan ? 6 : 4), lan ? 124 : 138, 42,
                LocalText("PROFIL","PROFILE"),false,17) &&
            !widgets.Button(90,y+4,164,45,"",false,17,true)) return false;
        EditSeat(slot);
        return true;
    }
}
