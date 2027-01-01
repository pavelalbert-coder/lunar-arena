using Lunar.Interface;
using Lunar.Settings;
using static Lunar.Interface.ArenaUi;

public partial class LunarArena
{
    private void GuestRules()
    {
        if (page == Page.Rules) { RulesPanel(true); return; }
        if (page == Page.Bots) { NpcTable(true); return; }
        if (page == Page.Map) RoomMap(true);
    }

    private void RoomMap(bool readOnly)
    {
        bool en = matchOptions.en;
        RoomPanels();
        MapHeading(76,840);
        mapView.Draw(76,268,840);
        Left(76,720,840,GameText.ABlueTeamBRedTeam.Get(en),16,dim);
        var density = GameText.LowNormalHigh2.Get(en);
        if (readOnly)
        {
            void Value(int y, string title, string text)
            {
                Left(972,y,248,title,18);
                Text(1220,y,304,44,text,18,cyan);
            }
            Value(238,GameText.Size.Get(en),Sizes[matchOptions.size]);
            Value(310,GameText.Cover.Get(en),density[matchOptions.density]);
            Value(382,GameText.Mud.Get(en),Amount[matchOptions.mud]);
            Value(454,GameText.Mines.Get(en),Amount[matchOptions.mines]);
            Value(526,GameText.Symmetry.Get(en),(en ? EnglishSwitch : CzechSwitch)[matchOptions.mirror ? 1 : 0]);
            return;
        }

        var before = (matchOptions.H,matchOptions.density,matchOptions.mud,matchOptions.mines,matchOptions.mirror);
        matchOptions.size = widgets.Row(972,238,552,GameText.Size.Get(en),matchOptions.size,Sizes);
        matchOptions.density = widgets.Row(972,310,552,GameText.Cover.Get(en),matchOptions.density,density);
        matchOptions.mud = widgets.Row(972,382,552,GameText.Mud.Get(en),matchOptions.mud,Amount);
        matchOptions.mines = widgets.Row(972,454,552,GameText.Mines.Get(en),matchOptions.mines,Amount);
        matchOptions.mirror = Toggle(972,526,552,GameText.Symmetry.Get(en),matchOptions.mirror);
        if (before != (matchOptions.H,matchOptions.density,matchOptions.mud,matchOptions.mines,matchOptions.mirror))
            mapView.Invalidate();
        if (widgets.Button(972,642,552,48,GameText.GenerateNewMap.Get(en)))
            Roll();
    }
}
