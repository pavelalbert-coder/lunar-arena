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
        Panel(56,120,320,676);
        Left(76,132,280,LocalText("Profily hráčů","Player profiles"),22);
        RectFill(76,188,280,1,slate);
        for (int i=0; i<data.users.Count; i++)
        {
            var p = data.users[i];
            int y = 200+72*i;
            bool active = statsUser == i;
            TableRow(68,y,296,i,paints[p.color],active,66);
            GUI.DrawTexture(new Rect(83,y+13,40,40), shop.emblems.Texture(p.icon));
            FitLeft(136,y+4,216,p.name,20,active ? cyan : paper,30);
            Left(136,y+33,216,GameText.Matches.Get(matchOptions.en)+"   "+p.stats.Totals(0).matches,15,dim,25);
            if (widgets.Button(68,y,296,66,"",false,18,true))
            {
                statsUser = i;
                historySelection = 0;
            }
        }

        string[] tabs = GameText.PlayerTanksHistory.Get(en);
        for (int i=0; i<tabs.Length; i++)
        {
            var target = MenuNavigation.Stats[i];
            if (widgets.Button(392+i*386,120,380,52,tabs[i],page == target)) Open(target);
        }

        var owner = data.users[statsUser];
        var stats = owner.stats;
        Panel(392,200,1152,596);
        FitLeft(412,210,454,owner.name,22,cyan,48);
        for (int i=0; i<3; i++)
        {
            string item = i == 0 ? LocalText("Vše","All") : i == 1 ? LocalText("Proti hráčům","Vs players") : LocalText("Proti NPC","Vs NPCs");
            if (widgets.Button(894+i*212,214,206,44,item,statsFilter == i,17))
            {
                statsFilter = i;
                historySelection = 0;
            }
        }
        RectFill(412,268,1112,1,slate);
        var total = stats.Totals(statsFilter);
        if (total.matches == 0)
        {
            Text(412,454,1112,64,statsFilter == 0 ? LocalText("Zatím žádné dokončené zápasy","No completed matches yet")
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
        Metric(412,298,266,GameText.Matches.Get(matchOptions.en),t.matches.ToString(),paper);
        Metric(694,298,266,LocalText("Výhry","Wins"),t.wins.ToString(),green);
        Metric(976,298,266,LocalText("Remízy","Draws"),t.draws.ToString(),dim);
        Metric(1258,298,266,LocalText("Prohry","Losses"),t.Losses.ToString(),Defeat);
        float winWidth = 1112f*t.wins/t.matches, drawWidth = 1112f*t.draws/t.matches;
        RectFill(412,423,1112,8,Defeat);
        RectFill(412,423,winWidth,8,green);
        RectFill(412+winWidth,423,drawWidth,8,dim);
        Left(412,439,600,LocalText("Podíl výher","Win rate")+"    "+Ratio(t.wins,t.matches),19,green);
        Metric(412,502,266,LocalText("Skóre","Score"),t.scored > 0 ? t.points.ToString() : "—",gold);
        Metric(694,502,266,LocalText("Zničené tanky","Kills"),t.kills.ToString(),cyan);
        Metric(976,502,266,GameText.Deaths.Get(matchOptions.en),t.deaths.ToString(),paper);
        Metric(1258,502,266,GameText.Damage.Get(matchOptions.en),t.damage.ToString(),paper);
        Metric(412,620,266,GameText.Accuracy.Get(matchOptions.en),Ratio(t.hits,t.shots),cyan);
        Metric(694,620,266,LocalText("Výstřely","Shots"),t.shots.ToString(),paper);
        Metric(976,620,266,LocalText("Zásahy","Hits"),t.hits.ToString(),paper);
        Metric(1258,620,266,LocalText("Zásahy odrazem","Bank hits"),t.scored > 0 ? t.rebounds.ToString() : "—",paper);
        if (t.scored < t.matches)
            FitLeft(412,733,1112,LocalText("U starších zápasů nemusí být dostupné skóre a zásahy odrazem.",
                "Some older matches lack score and bank hits."),16,dim);
    }

    private static readonly int[] TankColumns = {412,628,738,838,944,1056,1156,1284,1400,1524};
    private static readonly string[] TankCs = {"TANK","ZÁPASY","VÝHRY","REMÍZY","ZNIČENO","ÚMRTÍ","PŘESNOST","ŠKODY","SKÓRE"};
    private static readonly string[] TankEn = {"TANK","MATCHES","WINS","DRAWS","KILLS","DEATHS","ACCURACY","DAMAGE","SCORE"};

    private void TankBreakdown(ProfileStats stats)
    {
        TableHeader(TankColumns,290,matchOptions.en ? TankEn : TankCs,1);
        for (int row=0; row<GameRules.ModelCount; row++)
        {
            int y = 338+86*row;
            int model = ModelOrder[row];
            var t = stats.Totals(statsFilter,model);
            bool played = t.matches > 0;
            Color ink = played ? paper : dim;
            TableRow(412,y,1112,row,height:80);
            GUI.DrawTexture(new Rect(422,y+9,90,62),portraits[model],ScaleMode.ScaleToFit);
            FitLeft(518,y,108,Duel.Names[model],19,played ? cyan : dim,80);
            TableCell(TankColumns,1,y,t.matches.ToString(),19,ink,1,80);
            TableCell(TankColumns,2,y,t.wins.ToString(),19,ink,1,80);
            TableCell(TankColumns,3,y,t.draws.ToString(),19,ink,1,80);
            TableCell(TankColumns,4,y,t.kills.ToString(),19,ink,1,80);
            TableCell(TankColumns,5,y,t.deaths.ToString(),19,ink,1,80);
            TableCell(TankColumns,6,y,Ratio(t.hits,t.shots),19,ink,1,80);
            TableCell(TankColumns,7,y,t.damage.ToString(),19,ink,1,80);
            TableCell(TankColumns,8,y,t.scored == 0 ? "—" : t.points.ToString(),19,played ? gold : dim,1,80);
        }
    }

    private void ProfileHistory(ProfileStats stats)
    {
        int count = 0;
        foreach (var r in stats.recent)
            if (r.Included(statsFilter)) historyRows[count++] = r;
        if (count == 0)
        {
            Text(412,452,1112,58,LocalText("V posledních 30 zápasech tento režim není.","No matches of this type in the last 30."),21,dim);
            return;
        }
        historySelection = Clamp(historySelection,0,count-1);
        int start = historySelection/RowsPerPage*RowsPerPage;
        int pages = (count+RowsPerPage-1)/RowsPerPage;
        Left(412,276,690,LocalText("Posledních 30 zápasů","Last 30 matches"),19,dim);
        if (pages > 1)
        {
            if (widgets.Button(1288,276,44,44,"‹",false,24)) historySelection = (start/RowsPerPage+pages-1)%pages*RowsPerPage;
            if (widgets.Button(1480,276,44,44,"›",false,24)) historySelection = (start/RowsPerPage+1)%pages*RowsPerPage;
            start = historySelection/RowsPerPage*RowsPerPage;
            Text(1332,276,148,44,(start/RowsPerPage+1)+" / "+pages,18,cyan);
        }
        TableHeader(HistoryColumns,330,matchOptions.en ? HistoryEn : HistoryCs,5);
        for (int j=start; j<Min(count,start+RowsPerPage); j++)
        {
            var r = historyRows[j];
            int y = 376+(j-start)*48;
            bool selected = j == historySelection;
            Color color = r.won == r.lost ? dim : r.won > r.lost ? green : Defeat;
            TableRow(412,y,1112,j-start,color,selected,44);
            TableCell(HistoryColumns,0,y,r.date,17,dim);
            TableCell(HistoryColumns,1,y,r.planet,16,paper);
            TableCell(HistoryColumns,2,y,(r.online ? "LAN" : LocalText("Místní","Local")) + (r.pve ? "  /  PvE" : "  /  PvP"),16,dim);
            TableCell(HistoryColumns,3,y,Duel.Names[r.model],18,paper);
            TableCell(HistoryColumns,4,y,r.won == r.lost ? LocalText("Remíza","Draw") : r.won > r.lost ? LocalText("Výhra","Win") : LocalText("Prohra","Loss"),18,color);
            TableCell(HistoryColumns,5,y,r.won+" : "+r.lost,19,color,5);
            TableCell(HistoryColumns,6,y,r.scored ? r.points.ToString() : "—",17,gold,5);
            if (widgets.Button(412,y,1112,44,"",false,18,true)) historySelection = j;
        }
        var game = historyRows[historySelection];
        FitLeft(412,616,1112,game.date+"    /    "+Duel.Names[game.model]+"    /    "+LocalText("Tým ","Team ")+(game.side == 0 ? "A" : "B")+
            "    /    "+LocalText("Počet kol  ","Rounds  ")+(game.rounds > 0 ? game.rounds.ToString() : "—"),17,cyan);
        Metric(412,666,212,LocalText("Zničeno","Kills"),game.kills.ToString(),paper);
        Metric(637,666,212,GameText.Deaths.Get(matchOptions.en),game.deaths.ToString(),paper);
        Metric(862,666,212,GameText.Damage.Get(matchOptions.en),game.damage.ToString(),paper);
        Metric(1087,666,212,LocalText("Zásahy / výstřely","Hits / shots"),game.hits+" / "+game.shots,paper);
        Metric(1312,666,212,GameText.Accuracy.Get(matchOptions.en),Ratio(game.hits,game.shots),cyan);
    }
}
