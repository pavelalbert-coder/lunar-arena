using Lunar.Interface;
using Lunar.Settings;
using Lunar.Simulation;
using UnityEngine;
using static Lunar.Interface.ArenaUi;
using static Lunar.Interface.HudStyle;

public partial class LunarArena
{
    private void HomeProfile()
    {
        var card = new Rect(1092,12,498,166);
        if (widgets.CustomButton(card, out bool hover))
        {
            Open(Page.Profiles);
            return;
        }
        if (Event.current.type != EventType.Repaint) return;

        // Sample the sky behind the active profile card.
        GUI.DrawTextureWithTexCoords(new Rect(1300,18,288,78),hero,
            new Rect(1300f/1600,1-175f/900,288f/1600,78f/900));
        var player = ActiveProfile(0);
        if (player == null) return;

        var glass = HudPanel;
        glass.a = .4f;
        NeonFrame(card,hover ? gold : HudBlue,15,glass);
        Line(new Vector2(1303,18),new Vector2(1282,172),1.5f,slate);
        RectFill(1312,96,257,1.5f,slate);
        RectFill(1396,110,1.5f,47,slate);
        RectFill(1488,110,1.5f,47,slate);

        var emblem = shop.emblems.Texture(player.icon);
        fleet ??= new FleetPreview();
        fleet.Draw(new Rect(1082,11,214,143),player.model,paints[player.color],player.pattern,emblem,true);
        Text(1092,144,191,24,Duel.Names[player.model].ToUpperInvariant(),15,HudBlue);
        GUI.DrawTexture(new Rect(1316,33,46,46),emblem);
        Left(1375,26,194,LocalText("HRÁČ 1","PLAYER 1"),14,HudBlue,22);
        Left(1375,47,194,player.name,Mathf.Clamp(193/Mathf.Max(1,player.name.Length),16,28),paper,36);

        var totals = player.stats.Totals(0);
        var labels = GameText.TankMatchesWinsKillsDamageAccuracy.Get(matchOptions.en);
        ProfileMetric(1349,totals.matches,labels[1],0);
        ProfileMetric(1442,totals.wins,labels[2],1);
        ProfileMetric(1534,totals.kills,labels[3],2);
    }

    private static void ProfileMetric(float x, int value, string caption, int kind)
    {
        string number = value.ToString();
        int size = Mathf.Min(22,92/number.Length);
        float start = x - (27 + number.Length*size*.57f)/2;
        Vector2 centre = new Vector2(start+10,120);
        void Stroke(float a,float b,float c,float d,Color tint) =>
            Line(centre+new Vector2(a,b),centre+new Vector2(c,d),2,tint);
        if (kind == 0)
        {
            Stroke(-8,-10,-8,10,HudBlue);
            for (int i=0;i<4;i++)
            for (int j=0;j<3;j++)
                if ((i+j)%2==0) RectFill(centre.x-7+4*i,centre.y-9+4*j,4,4,HudBlue);
            Frame(centre.x-7,centre.y-9,16,12,HudBlue);
        }
        else if (kind == 1)
        {
            Stroke(-6,-9,6,-9,HudAmber);
            for (int sign=-1;sign<=1;sign+=2)
            {
                Stroke(6*sign,-9,5*sign,0,HudAmber);
                Stroke(5*sign,0,0,4,HudAmber);
                Stroke(6*sign,-7,10*sign,-7,HudAmber);
                Stroke(10*sign,-7,9*sign,-2,HudAmber);
                Stroke(9*sign,-2,5*sign,0,HudAmber);
            }
            Stroke(0,4,0,9,HudAmber);
            Stroke(-5,9,5,9,HudAmber);
        }
        else
        {
            Arc(centre,7,1,dim);
            RectFill(centre.x-1.5f,centre.y-1.5f,3,3,dim);
            for (int sign=-1;sign<=1;sign+=2)
            {
                Stroke(4*sign,0,11*sign,0,dim);
                Stroke(0,4*sign,0,11*sign,dim);
            }
        }
        Text(start+27,105,x+43-start-27,30,number,size,paper,true,TextAnchor.MiddleLeft);
        Text(x-45,135,90,21,caption,14,dim);
    }
}
