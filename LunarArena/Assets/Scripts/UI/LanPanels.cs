using Lunar.Interface;
using Lunar.Settings;
using static Lunar.Interface.ArenaUi;
using UnityEngine;

public partial class LunarArena
{
    private void GuestRules()
    {
        if (page == Page.Rules) { RulesPanel(true); return; }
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
        else if (page == Page.Bots)
        {
            Left(112, 208, 233, GameText.Crew.Get(matchOptions.en), 17, dim);
            Left(387, 208, 302, GameText.Model.Get(matchOptions.en), 17, dim);
            NpcHeading(748, 208, false);
            NpcHeading(1080, 208, true);
            for (int i = matchOptions.local; i < matchOptions.Count; i++)
            {
                int y = 256 + 68 * (i - matchOptions.local);
                Left(112, y, 233, NameOf(i), 19, cyan);
                Left(387, y, 302, TankChoices[ModelIndex(matchOptions[i].Model)]);
                Left(748, y, 322, Levels[matchOptions[i].Skill]);
                Left(1080, y, 390, Roles[matchOptions[i].Style]);
            }
        }
    }
}
