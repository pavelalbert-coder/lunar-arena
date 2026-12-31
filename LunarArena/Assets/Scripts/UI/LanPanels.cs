using Lunar.Interface;
using Lunar.Settings;
using static Lunar.Interface.ArenaUi;
using UnityEngine;

public partial class LunarArena
{
    private void GuestRules()
    {
        if (page == Page.Rules) { RulesPanel(true); return; }
        if (page == Page.Bots) { NpcTable(true); return; }
        Panel(56, 202, 1488, 594);
        if (page == Page.Map)
        {
            Left(90, 222, 840, matchOptions.PlanetName + "   /   " + matchOptions.H * 2 + " × " + matchOptions.H, 24, gold);
            mapView.Draw(92, 293, 846);
            Left(986, 304, 512, GameText.Cover.Get(matchOptions.en) + "    /    " + GameText.LowNormalHigh.Get(matchOptions.en)[matchOptions.density]);
            Left(986, 374, 512, GameText.Mud.Get(matchOptions.en) + "    /    " + Amount[matchOptions.mud]);
            Left(986, 444, 512, GameText.Mines.Get(matchOptions.en) + "    /    " + Amount[matchOptions.mines]);
            Left(986, 514, 512, GameText.Symmetry.Get(matchOptions.en) + "    /    " + (matchOptions.mirror ? GameText.Yes.Get(matchOptions.en) : GameText.No.Get(matchOptions.en)));
        }
    }
}
