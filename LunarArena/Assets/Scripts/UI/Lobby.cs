using Lunar.Matches;
using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Network;
using Lunar.Settings;
using Lunar.Simulation;
using static Lunar.Interface.ArenaUi;
using UnityEngine;
using static UnityEngine.Mathf;
using static Lunar.Graphics.Workshop;

public partial class LunarArena
{
    private static readonly string[] RoundCounts = RangeNames(1, GameRules.MaxRounds);

    private readonly RoomChangeTracker roomChanges = new RoomChangeTracker();
    private MapPhoto mapView;

    private void UpdateMapPhoto()
    {
        if (page == Page.Graphics)
        {
            mapView.Refresh(sampleMatch, sampleOptions, specs, 2, 1 << preferences.quality, sun, preferences.shadows);
            return;
        }
        if (mode != State.Hangar || matchOptions.Count == 0 ||
            !(page == Page.Room || page == Page.Simulation || page == Page.Map))
            return;
        int split = Online ? net.room.Split : matchOptions.A;
        mapView.Refresh(match, matchOptions, specs, split);
    }

    private int groupType = GameRules.RandomModel, groupSkill = GameRules.RandomSkill, groupStyle = GameRules.RandomStyle;
    private static readonly string[] ChoicesCs = MakeChoices(false), ChoicesEn = MakeChoices(true);
    private static string[] MakeChoices(bool en) => System.Array.ConvertAll(ModelOrder,
        id => id == GameRules.RandomModel ? GameText.Random.Get(en) : Duel.Names[id]);
    private string[] TankChoices => matchOptions.en ? ChoicesEn : ChoicesCs;
    private int ChooseTank(float y, int id) =>
        ModelOrder[widgets.Choice(373, y, 350, ModelIndex(id), TankChoices)];
    private string[] Levels => GameText.BotDifficulties.Get(matchOptions.en);
    private string[] Roles => GameText.BotPersonalities.Get(matchOptions.en);
    private string[] Sizes => GameText.AutomaticSmallMediumLarge.Get(matchOptions.en);
    private string[] Amount => GameText.NoneLowMediumHigh.Get(matchOptions.en);

    private static string[] RangeNames(int first, int last)
    {
        var a = new string[last - first + 1];
        for (int i = 0; i < a.Length; i++)
            a[i] = (first + i).ToString();
        return a;
    }

    private void Room()
    {
        bool sim = matchOptions.local == 0;
        Title(Online ? "LAN   /   " + net.room.name : sim ? GameText.Simulation.Get(matchOptions.en) : GameText.Lobby.Get(matchOptions.en));
        var tabs = GameText.PlayersRulesMapNpc.Get(matchOptions.en);
        for (int j = 0; j < (matchOptions.bots == 0 ? 3 : 4); j++)
        {
            Page q = j == 0 && sim ? Page.Simulation : MenuNavigation.Lobby[j];
            if (widgets.Button(56 + j * 292, 119, 284, 54, tabs[j], q == page))
            {
                Open(q);
                mapView.Invalidate();
                return;
            }
        }

        if (Online && page == Page.Room)
        {
            NetworkRoom();
            return;
        }

        if (Online && !Server)
        {
            GuestRules();
            return;
        }

        var previous = Server ? roomChanges.Before(matchOptions, match.MapSeed) : default;
        if (page == Page.Rules)
        {
            RulesPanel(false);
        }
        else if (page == Page.Map)
        {
            Panel(56, 202, 875, 586);
            Panel(950, 202, 594, 586);
            Left(84, 224, 778, matchOptions.PlanetName + "     /     " + matchOptions.H * 2 + " × " + matchOptions.H, 25, gold);
            mapView.Draw(84, 291, 820);
            Left(84, 720, 800, GameText.ABlueTeamBRedTeam.Get(matchOptions.en), 16, dim);
            int code = matchOptions.H + 100 * matchOptions.density + 1000 * matchOptions.mud + 10000 * matchOptions.mines + (matchOptions.mirror ? 100000 : 0);
            matchOptions.size = widgets.Row(980, 236, 534, GameText.Size.Get(matchOptions.en), matchOptions.size, Sizes);
            matchOptions.density = widgets.Row(980, 305, 534, GameText.Cover.Get(matchOptions.en), matchOptions.density, GameText.LowNormalHigh2.Get(matchOptions.en));
            matchOptions.mud = widgets.Row(980, 374, 534, GameText.Mud.Get(matchOptions.en), matchOptions.mud, Amount);
            matchOptions.mines = widgets.Row(980, 443, 534, GameText.Mines.Get(matchOptions.en), matchOptions.mines, Amount);
            matchOptions.mirror = Toggle(980, 512, 534, GameText.Symmetry.Get(matchOptions.en), matchOptions.mirror);
            if (code != matchOptions.H + 100 * matchOptions.density + 1000 * matchOptions.mud + 10000 * matchOptions.mines + (matchOptions.mirror ? 100000 : 0))
                mapView.Invalidate();
            if (widgets.Button(980, 638, 534, 57, GameText.GenerateNewMap.Get(matchOptions.en)))
                Roll();
        }
        else if (page == Page.Bots)
        {
            NpcTable(false);
        }
        else
        {
            Panel(56, 202, 880, 595);
            Panel(952, 202, 592, 595);
            Left(80, 211, 660, sim ? GameText.Simulation2.Get(matchOptions.en) : matchOptions.bots == 0 ? "DUEL" : matchOptions.local == 1 ? GameText.VsComputer.Get(matchOptions.en) : GameText.CoOp.Get(matchOptions.en), 26, gold);
            Left(790, 211, 115, matchOptions.Count + " / 8", 22, cyan);
            var columns = sim ? SimColumns : LocalColumns;
            TableHeader(columns,267,sim ? (matchOptions.en ? SimEn : SimCs) : (matchOptions.en ? LocalEn : LocalCs));
            for (int i = 0; i < matchOptions.Count; i++)
            {
                int y = 313 + i * 59;
                RectFill(78, y, 828, 51, i % 2 == 0 ? Hex("182C40") : Hex("112236"));
                RectFill(78, y, 7, 51, PaintFor(i));
                TableCell(columns,0,y+3,NameOf(i),19,paper);
                TableCell(columns,1,y+3,i < matchOptions.A ? "A" : "B",20,i < matchOptions.A ? cyan : paints[3]);
                TableCell(columns,2,y+3,TankChoices[ModelIndex(matchOptions[i].Model)],19,paper);
                bool human = i < matchOptions.local;
                if (human) TableCell(columns,3,y+3,GameText.Local.Get(matchOptions.en),18,dim);
                else NpcDetails(columns[3], columns[4], y+3, i);
                if (human && ProfileButton(y,i,false)) return;
                if (!sim && !human && widgets.Button(762, y + 4, 138, 43, GameText.Configure.Get(matchOptions.en), false, 17))
                {
                    Open(Page.Bots);
                    return;
                }
            }

            Left(978, 217, 380, matchOptions.PlanetName + "    /    " + matchOptions.H * 2 + " × " + matchOptions.H, 19, cyan);
            mapView.Draw(978, 279, 536);
            int old = matchOptions.bots, split = matchOptions.split;
            if (old > 0)
            {
                int lo = sim ? 2 : 1;
                matchOptions.bots = lo + widgets.Row(977, 568, 539, GameText.NpcCount.Get(matchOptions.en), old - lo, RangeNames(lo, 8 - matchOptions.local));
                if (sim)
                    matchOptions.split = 1 + widgets.Row(977, 626, 539, GameText.TeamASize.Get(matchOptions.en), matchOptions.split - 1, RangeNames(1, matchOptions.bots - 1));
                if (old != matchOptions.bots || split != matchOptions.split)
                    mapView.Invalidate();
            }

            if (sim)
                repeat = Toggle(977, 689, 539, GameText.Repeat.Get(matchOptions.en), repeat);
        }

        if (Online)
        {
            if (roomChanges.Changed(previous, matchOptions, match.MapSeed))
                net.Sync();
        }
        else if (widgets.Button(1120, 825, 424, 56, sim ? GameText.StartSimulation.Get(matchOptions.en) : GameText.StartMatch.Get(matchOptions.en), true))
            Play();
    }

    private void NpcTable(bool readOnly)
    {
        Panel(56, 202, 1488, 596);
        RectFill(72, 218, 1456, 39, navy);
        Text(86, 218, 174, 39, "NPC", 18, cyan, false);
        Text(272, 218, 88, 39, matchOptions.en ? "TEAM" : "TÝM", 18, cyan, false);
        Text(373, 218, 350, 39, GameText.Model.Get(matchOptions.en), 18, cyan, false);
        NpcHeading(832, 215, false);
        NpcHeading(1210, 215, true);
        if (!readOnly)
        {
            RectFill(72, 263, 1456, 60, Hex("413327"));
            if (widgets.Button(86, 271, 274, 44, GameText.ApplyToAll.Get(matchOptions.en), true, 16))
            {
                for (int i = matchOptions.local; i < matchOptions.Count; i++)
                {
                    matchOptions[i].Model = groupType;
                    matchOptions[i].Skill = groupSkill;
                    matchOptions[i].Style = groupStyle;
                }
            }
            groupType = ChooseTank(271, groupType);
            groupSkill = widgets.Choice(735, 271, 361, groupSkill, Levels);
            groupStyle = widgets.Choice(1109, 271, 402, groupStyle, Roles);
        }

        int split = Online ? net.room.Split : matchOptions.A;
        for (int i = matchOptions.local; i < matchOptions.Count; i++)
        {
            int row = i - matchOptions.local;
            int y = (readOnly ? 268 : 334) + row * 56;
            bool first = i < split;
            RectFill(72, y, 1456, 51, row % 2 == 0 ? Hex("182C40") : Hex("112236"));
            RectFill(72, y, 7, 51, first ? paints[0] : paints[3]);
            FitText(86, y, 174, 51, NameOf(i), 19, paper, false);
            Text(272, y, 88, 51, first ? "A" : "B", 19, first ? cyan : paints[3]);
            var npc = matchOptions[i];
            if (readOnly)
            {
                Text(373, y, 350, 51, TankChoices[ModelIndex(npc.Model)], 18, paper);
                Text(735, y, 361, 51, Levels[npc.Skill], 18, paper);
                Text(1109, y, 402, 51, Roles[npc.Style], 18, paper);
            }
            else
            {
                npc.Model = ChooseTank(y + 4, npc.Model);
                npc.Skill = widgets.Choice(735, y + 4, 361, npc.Skill, Levels);
                npc.Style = widgets.Choice(1109, y + 4, 402, npc.Style, Roles);
            }
        }
    }

    private void RulesPanel(bool readOnly)
    {
        bool en = matchOptions.en;
        Panel(56, 202, 720, 580);
        Panel(798, 202, 746, 580);
        Left(90, 230, 610, GameText.MatchRules.Get(en), 27, gold);
        Left(830, 230, 630, GameText.Environment.Get(en), 27, gold);
        var yesNo = en ? EnglishSwitch : CzechSwitch;
        var physics = GameText.PhysicsLevels.Get(en);
        const int switchX = 1095, rateX = 1280, rateWidth = 230;
        const int physicsWidth = rateX + rateWidth - switchX;
        Left(830,303,switchX-830,GameText.Physics.Get(en),18);
        if (readOnly)
        {
            Left(90,310,345, GameText.RoundCount.Get(en),18);
            Left(90,389,345, GameText.NewMapEveryRound.Get(en),18);
            Text(435,310,290,44,matchOptions.roundCount.ToString(),18,cyan);
            Text(435,389,290,44,yesNo[matchOptions.newMap ? 1 : 0],18,cyan);
            Text(switchX,303,physicsWidth,44,physics[(int)matchOptions.Physics],18,cyan);
        }
        else
        {
            matchOptions.roundCount = 1 + widgets.Row(90,310,650,GameText.RoundCount.Get(en),matchOptions.roundCount-1,RoundCounts);
            matchOptions.newMap = Toggle(90,389,650,GameText.NewMapEveryRound.Get(en),matchOptions.newMap);
            var level = (PhysicsLevel)widgets.Choice(switchX,303,physicsWidth,(int)matchOptions.Physics,physics);
            if (level != matchOptions.Physics) { matchOptions.Physics = level; mapView.Invalidate(); }
        }

        Left(830,354,680,LocalText("Výhody","Advantages"),18);
        Left(830,632,680,LocalText("Nevýhody","Disadvantages"),18);
        var rates = GameText.LowNormalHigh2.Get(en);
        var labels = en ? EnglishBonuses : CzechBonuses;
        var settings = matchOptions.Bonuses;
        for (int row = 0; row < environmentRows.Length; row++)
        {
            int i = environmentRows[row];
            float y = i == MatchOptions.Bombs ? 687 : 407 + 54 * row;
            ref var bonus = ref settings[i];
            if (!readOnly)
                bonus.enabled = widgets.Choice(switchX,y,172,bonus.enabled ? 1 : 0,yesNo) == 1;
            else
                Text(switchX,y,172,44,yesNo[bonus.enabled ? 1 : 0],18,bonus.enabled ? cyan : dim);
            BonusMark(848,y+22,i,bonus.enabled);
            Left(878,y,212,labels[i],18,bonus.enabled ? paper : dim);
            if (!bonus.enabled) continue;
            if (readOnly) Text(rateX,y,rateWidth,44,rates[bonus.rate],18,paper);
            else bonus.rate = widgets.Choice(rateX,y,rateWidth,bonus.rate,rates);
        }
    }

    // Display order is independent of the saved settings and LAN slot order.
    private static readonly int[] environmentRows = {0, 1, 2, MatchOptions.Portals, MatchOptions.Bombs};
    private static readonly string[] CzechSwitch = {"Ne","Ano"}, EnglishSwitch = {"No","Yes"};
    private static readonly string[] CzechBonuses = {"Oprava","Zrychlení","Rychlé přebíjení","Bomby","Teleporty"};
    private static readonly string[] EnglishBonuses = {"Repair","Speed boost","Fast reload","Bombs","Portals"};
    private static readonly Color[] BonusColors = {green, Hex("5EBCFF"), gold, Hex("FF7165"), Hex("C182FF")};

    private readonly Texture2D[] bonusIcons = new Texture2D[MatchOptions.BonusCount];

    private void BonusMark(float x, float y, int index, bool enabled)
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!bonusIcons[index]) bonusIcons[index] = MakeBonusIcon(index);
        var c = BonusColors[index];
        if (!enabled) c.a = .62f;
        GUI.color = c;
        GUI.DrawTexture(new Rect(x-18,y-18,36,36),bonusIcons[index]);
        GUI.color = Color.white;
    }

    // Bake the fine outlines once at 4x and use mipmaps for small screens.
    private static Texture2D MakeBonusIcon(int kind)
    {
        const int size = 144;
        var pixels = new Color32[size*size];
        for (int i=0; i<pixels.Length; i++)
        {
            float x=(i%size+.5f)/4-18, y=(i/size+.5f)/4-18;
            float ax=Abs(x), ay=Abs(y), r=Sqrt(x*x+y*y);
            bool on = Abs(r-16)<1;
            switch (kind)
            {
                case 0:
                    on |= Min(ax,ay)<2 && Max(ax,ay)<8;
                    break;
                case 1:
                    on |= ay<8 && (Abs(x+1+ay)<2 || Abs(x-8+ay)<2);
                    break;
                case 2:
                    float dx = Min(ax,Abs(ax-6));
                    on |= y>=-7 && y<8 && dx<Min(2,(8-y)*.5f);
                    break;
                case MatchOptions.Bombs:
                    on = Abs(Max(Max(ax,ay), (ax+ay)/1.59f)-15)<1.1f || Abs(r-7)<1.2f ||
                         (Min(ax,ay)<4 && Abs(Max(ax,ay)-11)<1);
                    break;
                case MatchOptions.Portals:
                    float u=(x*.866f-y*.5f)/6, v=(x*.5f+y*.866f)/11;
                    on |= Abs(Sqrt(u*u+v*v)-1)<.12f || (ax<11 && ay<1) || (ay<5 && Abs(x+ay-10)<1.3f);
                    break;
            }
            pixels[i]=new Color32(255,255,255,(byte)(on ? 255 : 0));
        }
        var image = new Texture2D(size,size,TextureFormat.RGBA32,true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        image.SetPixels32(pixels);
        image.Apply(true,true);
        return image;
    }
}
