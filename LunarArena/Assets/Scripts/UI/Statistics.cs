using Lunar.Graphics;
using Lunar.Interface;
using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Simulation;
using static Lunar.Interface.ArenaUi;
using static UnityEngine.Mathf;
using UnityEngine;

public partial class LunarArena
{
    private int statsUser, statsFilter, historySelection;
    private const int RowsPerPage = 5;
    private readonly ProfileResult[] historyRows = new ProfileResult[ProfileStats.HistoryLimit];
    private static readonly Color Defeat = Workshop.Hex("FF837B");

    private void BeginStats()
    {
        statsUser = Max(0,data.Find(matchOptions.names[0]));
        statsFilter = historySelection = 0;
    }

    private void Stats()
    {
        bool en = matchOptions.en;
        Title(GameText.Statistics.Get(en));
        if (data.users.Count == 0) return;
        statsUser = Clamp(statsUser,0,data.users.Count-1);
        Panel(56,120,308,670);
        Left(78,137,264,LocalText("Profily hráčů","Player profiles"),23);
        RectFill(76,190,268,1,slate);
        for (int i=0; i<data.users.Count; i++)
        {
            var p = data.users[i];
            int y = 201+72*i;
            bool active = statsUser == i;
            RectFill(68,y,284,64,active ? Workshop.Hex("16364A") : navy);
            RectFill(68,y,4,64,paints[p.color]);
            if (active) Frame(68,y,284,64,cyan);
            GUI.DrawTexture(new Rect(83,y+12,40,40), shop.emblems.Texture(p.icon));
            Left(136,y+4,209,p.name,p.name.Length > 9 ? 16 : 20,active ? cyan : paper,30);
            Left(136,y+32,205,LocalText("Zápasy","Matches")+"   "+p.stats.Totals(0).matches,15,dim,25);
            if (widgets.Button(68,y,284,64,"",false,18,true))
            {
                statsUser = i;
                historySelection = 0;
            }
        }

        string[] tabs = GameText.PlayerTanksHistory.Get(en);
        for (int i=0; i<tabs.Length; i++)
        {
            var target = MenuNavigation.Stats[i];
            if (widgets.Button(386+i*390,120,378,54,tabs[i],page == target)) Open(target);
        }

        var owner = data.users[statsUser];
        var stats = owner.stats;
        Panel(386,189,1158,601);
        Left(414,207,410,owner.name,28,cyan,50);
        for (int i=0; i<3; i++)
        {
            string item = i == 0 ? LocalText("Vše","All") : i == 1 ? LocalText("Proti hráčům","Vs players") : LocalText("Proti NPC","Vs NPCs");
            if (widgets.Button(899+i*208,210,200,43,item,statsFilter == i,17))
            {
                statsFilter = i;
                historySelection = 0;
            }
        }
        RectFill(414,272,1102,1,slate);
        var total = stats.Totals(statsFilter);
        if (total.matches == 0)
        {
            Text(414,454,1102,64,statsFilter == 0 ? LocalText("Zatím žádné dokončené zápasy","No completed matches yet")
                : LocalText("Tento profil zatím v daném režimu nehrál.","No matches in this mode yet."),22,dim);
            return;
        }
        if (page == Page.Stats) Overview(total);
        else if (page == Page.TankStats) TankBreakdown(stats);
        else ProfileHistory(stats);
    }

    private static void Metric(float x,float y,float width,string label,string value,Color color)
    {
        RectFill(x,y,width,101,Workshop.Hex("102539"));
        RectFill(x,y,3,101,color);
        Left(x+18,y+8,width-22,label,17,dim,30);
        Left(x+18,y+37,width-22,value,value.Length > 10 ? 23 : 30,color,52);
    }

    private void Overview(ProfileTotals t)
    {
        Metric(414,298,265,LocalText("Zápasy","Matches"),t.matches.ToString(),paper);
        Metric(693,298,265,LocalText("Výhry","Wins"),t.wins.ToString(),green);
        Metric(972,298,265,LocalText("Remízy","Draws"),t.draws.ToString(),dim);
        Metric(1251,298,265,LocalText("Prohry","Losses"),t.Losses.ToString(),Defeat);
        float winWidth = 1102f*t.wins/t.matches, drawWidth = 1102f*t.draws/t.matches;
        RectFill(414,423,1102,8,Defeat);
        RectFill(414,423,winWidth,8,green);
        RectFill(414+winWidth,423,drawWidth,8,dim);
        Left(414,439,600,LocalText("Podíl výher","Win rate")+"    "+Ratio(t.wins,t.matches),19,green);
        Metric(414,502,265,LocalText("Skóre","Score"),t.scored > 0 ? t.points.ToString() : "—",gold);
        Metric(693,502,265,LocalText("Zničené tanky","Kills"),t.kills.ToString(),cyan);
        Metric(972,502,265,LocalText("Úmrtí","Deaths"),t.deaths.ToString(),paper);
        Metric(1251,502,265,LocalText("Poškození","Damage"),t.damage.ToString(),paper);
        Metric(414,620,265,LocalText("Přesnost","Accuracy"),Ratio(t.hits,t.shots),cyan);
        Metric(693,620,265,LocalText("Výstřely","Shots"),t.shots.ToString(),paper);
        Metric(972,620,265,LocalText("Zásahy","Hits"),t.hits.ToString(),paper);
        Metric(1251,620,265,LocalText("Zásahy odrazem","Bank hits"),t.scored > 0 ? t.rebounds.ToString() : "—",paper);
        Left(414,733,1102,t.scored < t.matches
            ? LocalText("U starších zápasů nemusí být dostupné skóre a zásahy odrazem.","Some older matches lack score and bank hits.")
            : LocalText("Součty ze všech uložených zápasů profilu.","Totals across all recorded matches for this profile."),16,dim);
    }

    private static void Column(int x,int y,int width,string label, string value,Color c)
    {
        Text(x,y,width,40,value ?? label,value == null ? 16 : 19,value == null ? dim : c);
    }

    private void TankBreakdown(ProfileStats stats)
    {
        for (int row=-1; row<GameRules.ModelCount; row++)
        {
            bool head = row < 0;
            int y = head ? 290 : 353+86*row;
            int model = head ? 0 : ModelOrder[row];
            var t = stats.Totals(statsFilter,model);
            bool played = t.matches > 0;
            Color ink = played ? paper : dim;
            if (head) Left(430,y,220,LocalText("Tank","Tank"),16,dim,40);
            else
            {
                GUI.DrawTexture(new Rect(416,y-10,90,62), portraits[model],ScaleMode.ScaleToFit);
                Left(515,y,134,Duel.Names[model],20,played ? cyan : dim,40);
                RectFill(414,y+60,1102,1,slate);
            }
            Column(650,y,104,LocalText("Zápasy","Matches"),head ? null : t.matches.ToString(),ink);
            Column(754,y,102,LocalText("Výhry","Wins"),head ? null : t.wins.ToString(),ink);
            Column(856,y,102,LocalText("Remízy","Draws"),head ? null : t.draws.ToString(),ink);
            Column(958,y,105,LocalText("Zničeno","Kills"),head ? null : t.kills.ToString(),ink);
            Column(1063,y,96,LocalText("Úmrtí","Deaths"),head ? null : t.deaths.ToString(),ink);
            Column(1159,y,114,LocalText("Přesnost","Accuracy"),head ? null : Ratio(t.hits,t.shots),ink);
            Column(1273,y,123,LocalText("Škody","Damage"),head ? null : t.damage.ToString(),ink);
            Column(1396,y,124,LocalText("Skóre","Score"),head ? null : t.scored == 0 ? "—" : t.points.ToString(),gold);
        }
    }

    private void ProfileHistory(ProfileStats stats)
    {
        int count = 0;
        foreach (var r in stats.recent)
            if (r.Included(statsFilter)) historyRows[count++] = r;
        if (count == 0)
        {
            Text(414,452,1102,58,LocalText("V posledních 30 zápasech tento režim není.","No matches of this type in the last 30."),21,dim);
            return;
        }
        historySelection = Clamp(historySelection,0,count-1);
        int start = historySelection/RowsPerPage*RowsPerPage;
        int pages = (count+RowsPerPage-1)/RowsPerPage;
        Left(414,277,690,LocalText("Posledních 30 zápasů","Last 30 matches"),19,dim);
        if (pages > 1)
        {
            if (widgets.Button(1230,277,58,40,"‹",false,24)) historySelection = (start/RowsPerPage+pages-1)%pages*RowsPerPage;
            if (widgets.Button(1458,277,58,40,"›",false,24)) historySelection = (start/RowsPerPage+1)%pages*RowsPerPage;
            start = historySelection/RowsPerPage*RowsPerPage;
            Text(1288,277,170,40,(start/RowsPerPage+1)+" / "+pages,18,cyan);
        }
        TableHeader(HistoryColumns,330,matchOptions.en ? HistoryEn : HistoryCs);
        for (int j=start; j<Min(count,start+RowsPerPage); j++)
        {
            var r = historyRows[j];
            int y = 374+(j-start)*48;
            bool selected = j == historySelection;
            Color color = r.won == r.lost ? dim : r.won > r.lost ? green : Defeat;
            RectFill(414,y,1102,45,selected ? Workshop.Hex("153349") : navy);
            if (selected) Frame(414,y,1102,45,cyan);
            RectFill(414,y,4,45,color);
            TableCell(HistoryColumns,0,y,r.date,17,dim);
            TableCell(HistoryColumns,1,y,r.planet,16,paper);
            TableCell(HistoryColumns,2,y,(r.online ? "LAN" : LocalText("Místní","Local")) + (r.pve ? "  /  PvE" : "  /  PvP"),16,dim);
            TableCell(HistoryColumns,3,y,Duel.Names[r.model],18,paper);
            TableCell(HistoryColumns,4,y,r.won == r.lost ? LocalText("Remíza","Draw") : r.won > r.lost ? LocalText("Výhra","Win") : LocalText("Prohra","Loss"),18,color);
            TableCell(HistoryColumns,5,y,r.won+" : "+r.lost,19,color);
            TableCell(HistoryColumns,6,y,r.scored ? r.points.ToString() : "-",17,gold);
            if (widgets.Button(414,y,1102,45,"",false,18,true)) historySelection = j;
        }
        var game = historyRows[historySelection];
        Left(414,614,1102,game.date+"    /    "+Duel.Names[game.model]+"    /    "+LocalText("Tým ","Team ")+(game.side == 0 ? "A" : "B")+
            "    /    "+LocalText("Počet kol  ","Rounds  ")+(game.rounds > 0 ? game.rounds.ToString() : "—"),17,cyan);
        Metric(414,666,209,LocalText("Zničeno","Kills"),game.kills.ToString(),paper);
        Metric(637,666,209,LocalText("Úmrtí","Deaths"),game.deaths.ToString(),paper);
        Metric(860,666,209,LocalText("Poškození","Damage"),game.damage.ToString(),paper);
        Metric(1083,666,209,LocalText("Zásahy / výstřely","Hits / shots"),game.hits+" / "+game.shots,paper);
        Metric(1306,666,210,LocalText("Přesnost","Accuracy"),Ratio(game.hits,game.shots),cyan);
    }
}
