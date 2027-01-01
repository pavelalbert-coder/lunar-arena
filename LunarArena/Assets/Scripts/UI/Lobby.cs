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

    private int groupType = GameRules.RandomModel, groupStyle = GameRules.RandomStyle;
    private int opponentSkill = MatchOptions.DefaultOpponentSkill, simulationSkill = GameRules.RandomSkill;
    private static readonly string[] ChoicesCs = MakeChoices(false), ChoicesEn = MakeChoices(true);
    private static string[] MakeChoices(bool en) => System.Array.ConvertAll(ModelOrder,
        id => id == GameRules.RandomModel ? GameText.Random.Get(en) : Duel.Names[id]);
    private string[] TankChoices => matchOptions.en ? ChoicesEn : ChoicesCs;
    private int ChooseTank(float y, int id) =>
        ModelOrder[widgets.Choice(342, y, 353, ModelIndex(id), TankChoices)];
    private string[] Levels => GameText.BotDifficulties.Get(matchOptions.en);
    private int ChoosePersonality(float y, int style)
    {
        int index = GameRules.PersonalityIndex(style);
        return GameRules.PersonalityAt(widgets.Choice(1097, y, 421, index, GameText.BotPersonalities.Get(matchOptions.en)));
    }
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
            if (widgets.Button(56 + j * 292, 120, 284, 52, tabs[j], q == page))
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
            RoomMap(false);
        }
        else if (page == Page.Bots)
        {
            NpcTable(false);
        }
        else
        {
            RoomPanels();
            RosterHeading(sim ? LocalText("Rozdělení týmů","Team lineup") : matchOptions.bots == 0 ? "DUEL" :
                matchOptions.local == 1 ? GameText.VsComputer.Get(matchOptions.en) : GameText.CoOp.Get(matchOptions.en),8);
            var columns = sim ? SimColumns : LocalColumns;
            if (sim) NpcHeaders(columns,268);
            else TableHeader(columns,268,matchOptions.en ? LocalEn : LocalCs);
            for (int i = 0; i < matchOptions.Count; i++)
            {
                int y = 328 + i * 56;
                TableRow(76,y,840,i,PaintFor(i));
                TableCell(columns,0,y+4,NameOf(i),19,paper);
                TableCell(columns,1,y+4,i < matchOptions.A ? "A" : "B",20,i < matchOptions.A ? cyan : paints[3]);
                TableCell(columns,2,y+4,TankChoices[ModelIndex(matchOptions[i].Model)],19,paper);
                if (sim)
                {
                    var npc = matchOptions[i];
                    NpcLabel(new Rect(columns[3],y+4,columns[4]-columns[3],44),false,Levels[npc.Skill],932,npc.Skill,false);
                    NpcLabel(new Rect(columns[4],y+4,columns[5]-columns[4],44),true,
                        GameText.PersonalityName(npc.Style,matchOptions.en),932,npc.Style,false);
                    continue;
                }
                if (i < matchOptions.local)
                {
                    TableCell(columns,3,y+4,GameText.Local.Get(matchOptions.en),18,dim);
                    if (ProfileButton(y,i,false)) return;
                    continue;
                }
                NpcDetails(columns[3],columns[4],y+4,i);
                if (widgets.Button(764,y+4,144,44,GameText.Configure.Get(matchOptions.en),false,17))
                {
                    Open(Page.Bots);
                    return;
                }
            }

            MapHeading(972,552);
            mapView.Draw(980,268,536);
            int old = matchOptions.bots, split = matchOptions.split;
            if (old > 0)
            {
                int lo = sim ? 2 : 1;
                matchOptions.bots = lo + widgets.Row(972, 559, 552, GameText.NpcCount.Get(matchOptions.en), old - lo, RangeNames(lo, 8 - matchOptions.local));
                if (sim)
                    matchOptions.split = 1 + widgets.Row(972, 631, 552, GameText.TeamASize.Get(matchOptions.en), matchOptions.split - 1, RangeNames(1, matchOptions.bots - 1));
                if (old != matchOptions.bots || split != matchOptions.split)
                    mapView.Invalidate();
            }

            if (sim)
                repeat = Toggle(972, 703, 552, GameText.Repeat.Get(matchOptions.en), repeat);
        }

        if (Online)
        {
            if (roomChanges.Changed(previous, matchOptions, match.MapSeed))
                net.Sync();
        }
        else if (widgets.Button(1168, 828, 376, 48, sim ? GameText.StartSimulation.Get(matchOptions.en) : GameText.StartMatch.Get(matchOptions.en), true))
            Play();
    }

    private void NpcTable(bool readOnly)
    {
        Panel(56,200,1488,596);
        NpcHeaders(NpcColumns,220);
        if (!readOnly)
        {
            ref int groupSkill = ref (matchOptions.local == 0 ? ref simulationSkill : ref opponentSkill);
            RectFill(76,268,1448,52,Hex("302A22"));
            bool apply = widgets.CustomButton(new Rect(86,272,240,44),out bool hover);
            RectFill(86,272,240,44,hover ? Hex("674C27") : Hex("433523"));
            Frame(86,272,240,44,hover ? gold : Hex("96743C"));
            Text(86,272,240,44,GameText.ApplyToAll.Get(matchOptions.en),16,gold);
            if (apply)
            {
                for (int i = matchOptions.local; i < matchOptions.Count; i++)
                {
                    matchOptions[i].Model = groupType;
                    matchOptions[i].Skill = groupSkill;
                    matchOptions[i].Style = groupStyle;
                }
            }
            groupType = ChooseTank(272, groupType);
            groupSkill = widgets.Choice(707, 272, 378, groupSkill, Levels);
            groupStyle = ChoosePersonality(272, groupStyle);
        }

        int split = Online ? net.room.Split : matchOptions.A;
        for (int i = matchOptions.local; i < matchOptions.Count; i++)
        {
            int row = i - matchOptions.local;
            int y = (readOnly ? 268 : 328) + row * 56;
            bool first = i < split;
            TableRow(76,y,1448,row,first ? paints[0] : paints[3]);
            TableCell(NpcColumns,0,y+4,NameOf(i),19,paper);
            TableCell(NpcColumns,1,y+4,first ? "A" : "B",20,first ? cyan : paints[3]);
            var npc = matchOptions[i];
            if (readOnly)
            {
                TableCell(NpcColumns,2,y+4,TankChoices[ModelIndex(npc.Model)],19,paper);
                TableCell(NpcColumns,3,y+4,Levels[npc.Skill],18,paper);
                TableCell(NpcColumns,4,y+4,GameText.PersonalityName(npc.Style,matchOptions.en),18,paper);
            }
            else
            {
                npc.Model = ChooseTank(y + 4, npc.Model);
                npc.Skill = widgets.Choice(707, y + 4, 378, npc.Skill, Levels);
                npc.Style = ChoosePersonality(y + 4, npc.Style);
            }
        }
    }

    private void RulesPanel(bool readOnly)
    {
        bool en = matchOptions.en;
        Panel(56,200,720,596);
        Panel(792,200,752,596);
        Left(76,210,680,GameText.MatchRules.Get(en),22,paper,48);
        Left(812,210,712,GameText.Environment.Get(en),22,paper,48);
        var yesNo = en ? EnglishSwitch : CzechSwitch;
        var physics = GameText.PhysicsLevels.Get(en);
        const int switchX = 1095, rateX = 1280, rateWidth = 244;
        const int physicsWidth = rateX + rateWidth - switchX;
        Left(812,282,switchX-812,GameText.Physics.Get(en),18);
        if (readOnly)
        {
            Left(76,282,306, GameText.RoundCount.Get(en),18);
            Left(76,354,306, GameText.NewMapEveryRound.Get(en),18);
            Text(382,282,374,44,matchOptions.roundCount.ToString(),18,cyan);
            Text(382,354,374,44,yesNo[matchOptions.newMap ? 1 : 0],18,cyan);
            Text(switchX,282,physicsWidth,44,physics[(int)matchOptions.Physics],18,cyan);
        }
        else
        {
            matchOptions.roundCount = 1 + widgets.Row(76,282,680,GameText.RoundCount.Get(en),matchOptions.roundCount-1,RoundCounts);
            matchOptions.newMap = Toggle(76,354,680,GameText.NewMapEveryRound.Get(en),matchOptions.newMap);
            var level = (PhysicsLevel)widgets.Choice(switchX,282,physicsWidth,(int)matchOptions.Physics,physics);
            if (level != matchOptions.Physics) { matchOptions.Physics = level; mapView.Invalidate(); }
        }

        Left(812,340,712,LocalText("Výhody","Advantages"),18);
        Left(812,624,712,LocalText("Nevýhody","Disadvantages"),18);
        var rates = GameText.LowNormalHigh2.Get(en);
        var labels = en ? EnglishBonuses : CzechBonuses;
        var settings = matchOptions.Bonuses;
        for (int row = 0; row < environmentRows.Length; row++)
        {
            int i = environmentRows[row];
            float y = i == MatchOptions.Bombs ? 676 : 392 + 56 * row;
            ref var bonus = ref settings[i];
            if (!readOnly)
                bonus.enabled = widgets.Choice(switchX,y,172,bonus.enabled ? 1 : 0,yesNo) == 1;
            else
                Text(switchX,y,172,44,yesNo[bonus.enabled ? 1 : 0],18,bonus.enabled ? cyan : dim);
            BonusMark(830,y+22,i,bonus.enabled);
            Left(860,y,230,labels[i],18,bonus.enabled ? paper : dim);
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
