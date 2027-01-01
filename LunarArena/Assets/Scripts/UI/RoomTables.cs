using Lunar.Interface;
using Lunar.Settings;
using Lunar.Simulation;
using static Lunar.Interface.ArenaUi;
using UnityEngine;

public partial class LunarArena
{
    private static readonly int[] LanColumns = {76,252,336,466,629,916};
    private static readonly int[] LocalColumns = {76,252,336,466,756,916};
    private static readonly int[] SimColumns = {76,252,336,466,671,916};
    private static readonly int[] NpcColumns = {76,252,336,701,1091,1524};
    private static readonly int[] BrowseColumns = {76,324,546,626,706,862,1046};
    private static readonly int[] HistoryColumns = {412,633,771,946,1080,1218,1336,1524};
    private static readonly string[] LanCs = {"HRÁČ","TÝM","TANK","STAV","PODROBNOSTI"};
    private static readonly string[] LanEn = {"PLAYER","TEAM","TANK","STATUS","DETAILS"};
    private static readonly string[] LocalCs = {"HRÁČ","TÝM","TANK","PODROBNOSTI","AKCE"};
    private static readonly string[] LocalEn = {"PLAYER","TEAM","TANK","DETAILS","ACTION"};
    private static readonly string[] SimCs = {"NPC","TÝM","TANK",null,null};
    private static readonly string[] SimEn = {"NPC","TEAM","TANK",null,null};
    private static readonly string[] BrowseCs = {"MÍSTNOST","ADRESA","REŽIM","HRÁČI","STAV","AKCE"};
    private static readonly string[] BrowseEn = {"ROOM","ADDRESS","MODE","PLAYERS","STATUS","ACTION"};
    private static readonly string[] HistoryCs = {"DATUM A ČAS","PLANETA","REŽIM","TANK","VÝSLEDEK","KOLA","SKÓRE"};
    private static readonly string[] HistoryEn = {"DATE AND TIME","PLANET","MODE","TANK","RESULT","ROUNDS","SCORE"};

    private void RoomPanels()
    {
        Panel(56,200,880,596);
        Panel(952,200,592,596);
    }

    private void RosterHeading(string title, int capacity)
    {
        FitLeft(76,210,660,title,22,paper,48);
        Text(752,210,164,48,matchOptions.Count+" / "+capacity,21,cyan,true,TextAnchor.MiddleRight);
    }

    private void MapHeading(float x, float width)
    {
        FitLeft(x,210,width-150,matchOptions.PlanetName,22,paper,48);
        Text(x+width-150,210,150,48,matchOptions.H*2+" × "+matchOptions.H,19,cyan,true,TextAnchor.MiddleRight);
    }

    private Texture2D aimIcon, brainIcon;
    private string npcTip;
    private bool tipPersonality;
    private int tipChoice;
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
        NpcLabel(new Rect(left,y,width*.44f,44), false, Levels[skill], right+16, skill);
        NpcLabel(new Rect(left+width*.44f,y,width*.56f,44), true, GameText.PersonalityName(style, matchOptions.en), right+16, style);
    }

    private void NpcHeaders(int[] columns, int y)
    {
        TableHeader(columns,y,matchOptions.en ? SimEn : SimCs);
        for (int i=3; i<=4; i++)
        {
            bool personality = i == 4;
            string title = personality ? GameText.Personality.Get(matchOptions.en) : GameText.Difficulty.Get(matchOptions.en);
            float x = (columns[i]+columns[i+1]-170)*.5f;
            NpcLabel(new Rect(x,y,170,40),personality,title,Mathf.Min(x,1110));
        }
    }

    private void NpcLabel(Rect box, bool personality, string value, float tipX, int choice = -1, bool showIcon = true)
    {
        if (Event.current.type != EventType.Repaint) return;
        bool heading = choice < 0;
        Color ink = personality ? gold : cyan;
        if (showIcon)
        {
            if (!aimIcon) aimIcon = MakeNpcIcon(false);
            if (!brainIcon) brainIcon = MakeNpcIcon(true);
            GUI.color = ink;
            GUI.DrawTexture(new Rect(box.x+8,box.center.y-12,24,24),personality ? brainIcon : aimIcon);
            GUI.color = Color.white;
        }
        float pad = showIcon ? 38 : 4;
        FitText(box.x+pad,box.y,box.width-pad-4,box.height,value,heading ? 17 : showIcon ? 16 : 18,
            heading ? cyan : paper,heading,showIcon ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
        if (!box.Contains(Event.current.mousePosition)) return;
        Frame(box.x+1,box.y,box.width-2,box.height,ink,1f/GUI.matrix.m00);
        tipOrigin = new Vector2(tipX,heading ? box.yMax+8 : box.center.y-46);
        tipPersonality=personality;
        tipChoice=choice;
        npcTip=heading ? "" : value;
    }

    private string PersonalityHint(Personality personality) => personality switch
    {
        Personality.Aggressor => LocalText("Snaží se bojovat zblízka.", "Tries to fight at close range."),
        Personality.Sniper => LocalText("Drží si odstup a hledá volný výhled.", "Keeps its distance and seeks a clear shot."),
        Personality.Tactician => LocalText("Při nabíjení vyhledává kryt.", "Seeks cover while reloading."),
        Personality.Hunter => LocalText("Přednostně cílí na zraněné protivníky.", "Favors wounded enemies."),
        Personality.Predator => LocalText("Snaží se vpadnout soupeři do zad.", "Tries to attack from behind."),
        Personality.Balanced => LocalText("Dává přednost boji na střední vzdálenost.", "Favors mid-range combat."),
        Personality.Collector => LocalText("Přednostně sbírá užitečné bonusy.", "Prioritizes useful pickups."),
        _ => LocalText("Určuje, jakou taktiku NPC používá.", "Determines the NPC’s tactics.")
    };

    private void DrawNpcTip()
    {
        if (npcTip==null) return;
        bool tipRandom = tipChoice == (tipPersonality ? GameRules.RandomStyle : GameRules.RandomSkill);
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
            ? PersonalityHint((Personality)tipChoice)
            : LocalText("Určuje přesnost střelby a rychlost reakcí NPC.","Determines the NPC’s aim and reaction time."),
            17,paper,false,TextAnchor.MiddleLeft);
        if (tipRandom)
            Text(x+19,y+73,390,30,tipPersonality
                ? GameText.RandomPersonalityHint.Get(matchOptions.en)
                : GameText.RandomDifficultyHint.Get(matchOptions.en),
                17,dim,false,TextAnchor.MiddleLeft);
    }

    private bool ProfileButton(float y, int slot, bool lan)
    {
        if (!widgets.Button(lan ? 780 : 764, y+4, lan ? 128 : 144, 44,
                LocalText("PROFIL","PROFILE"),false,17)) return false;
        EditSeat(slot);
        return true;
    }
}
