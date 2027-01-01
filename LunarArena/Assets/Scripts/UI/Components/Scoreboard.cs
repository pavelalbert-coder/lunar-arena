using Lunar.Matches;
using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Simulation;
namespace Lunar.Interface
{
    using static Lunar.Interface.HudStyle;
    using static Lunar.Interface.ArenaUi;
    using UnityEngine;

    internal static partial class ArenaUi
    {
        private static readonly Color TableHead = new Color32(13,32,50,255);
        private static readonly Color TableRule = new Color32(41,67,88,255);
        private static readonly Color EvenRow = new Color32(24,44,64,255);
        private static readonly Color OddRow = new Color32(17,34,54,255);
        private static readonly Color SelectedRow = new Color32(21,51,73,255);

        internal static void TableRow(float x, float y, float width, int index, Color? stripe = null,
            bool selected = false, int height = 52)
        {
            RectFill(x,y,width,height,selected ? SelectedRow : index % 2 == 0 ? EvenRow : OddRow);
            if (stripe.HasValue) RectFill(x,y,6,height,stripe.Value);
            if (selected) Frame(x,y,width,height,cyan,1f/GUI.matrix.m00);
        }

        private static void TableText(int[] edges, int column, float y, int height, string value,
            int size, Color ink, int numericFrom, bool heading)
        {
            var anchor = column >= numericFrom ? TextAnchor.MiddleRight :
                column == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
            int pad = anchor == TextAnchor.MiddleCenter ? 4 : 16;
            FitText(edges[column]+pad,y,edges[column+1]-edges[column]-2*pad,height,
                value,size,ink,heading,anchor);
        }

        internal static void TableHeader(int[] edges, float y, string[] titles, int numericFrom = int.MaxValue)
        {
            RectFill(edges[0],y,edges[edges.Length-1]-edges[0],40,TableHead);
            for (int i=0; i<titles.Length; i++)
            {
                if (i > 0) RectFill(edges[i],y,1f/GUI.matrix.m00,40,TableRule);
                if (!string.IsNullOrEmpty(titles[i]))
                    TableText(edges,i,y,40,titles[i],17,cyan,numericFrom,true);
            }
        }

        internal static void TableCell(int[] edges, int column, float y, string value, int size, Color ink,
            int numericFrom = int.MaxValue, int height = 44)
            => TableText(edges,column,y,height,value,size,ink,numericFrom,false);
    }

    internal sealed class Scoreboard
    {
        private static string WinnerLabel(int winner, bool en) => winner == 2 ? GameText.Draw.Get(en) :
            GameText.WinnerTeam.Get(en) + (winner == 0 ? "A" : "B");

        private static readonly int[] RoundColumns = {240,316,608,758,908,1058,1208,1358};
        private static readonly string[] RoundCs = {"#","HRÁČ","ZÁSAHY","ZNIČENO","SKÓRE","ZNIČENO","SKÓRE"};
        private static readonly string[] RoundEn = {"#","PLAYER","HITS","KILLS","SCORE","KILLS","SCORE"};

        internal static float DrawRound(MatchController match, Duel duel, BattleHud hud, bool online, bool en)
        {
            float height = 260 + 48*duel.tanks.Length + (online ? 62 : 0);
            float top = 458 - height/2;
            NeonFrame(new Rect(208,top,1184,height),slate,16);
            Left(250,top+22,310,hud.RoundLabel,22,dim);
            Text(531,top+14,538,58,WinnerLabel(duel.winner, en),30,duel.winner == 2 ? paper : TeamLight(duel.winner));
            Text(1120,top+13,220,58,match.Score[0]+" : "+match.Score[1],34,paper);
            const int start = 608, width = 150, split = start + 3*width;
            Text(start, top+76, 3*width, 30, en ? "ROUND" : "KOLO", 18, paper);
            Text(split, top+76, 2*width, 30, en ? "TOTAL" : "CELKEM", 18, gold);
            RectFill(start+8, top+108, 3*width-16, 1, slate);
            RectFill(split+8, top+108, 2*width-16, 1, slate);
            RectFill(split, top+81, 1, 74+48*duel.tanks.Length, slate);
            float y = top+110;
            TableHeader(RoundColumns,y,en ? RoundEn : RoundCs,2);
            var order = Standings.Rank(match.Points,duel.tanks.Length);
            for (int row=0; row<order.Length; row++)
            {
                int id = order[row].Player;
                int rank = order[row].Place;
                var t = duel.tanks[id];
                y += 48;
                TableRow(240,y,1118,row,height:44);
                TableCell(RoundColumns,0,y,rank.ToString("00"),19,rank == 1 ? gold : dim);
                hud.PanelName(322,y+8,280,21,TankIds[id]+"   "+hud.PlayerName(id),TeamLight(t.side));
                TableCell(RoundColumns,2,y,t.hits.ToString(),21,paper,2);
                TableCell(RoundColumns,3,y,t.kills.ToString(),21,paper,2);
                TableCell(RoundColumns,4,y,t.points.ToString(),23,t.points < 0 ? HudLow : paper,2);
                TableCell(RoundColumns,5,y,match.TotalKills(id).ToString(),24,gold,2);
                TableCell(RoundColumns,6,y,match.Points[id].ToString(),24,gold,2);
            }
            return y + 56;
        }

        private static double AwardValue(MatchLog m, int i, int category)
        {
            switch (category)
            {
                case 0: return m.points[i];
                case 1: return m.shots[i] > 0 ? (double)m.hits[i]/m.shots[i] : 0;
                case 2: return m.kills[i];
                case 3: return m.rounds-m.deaths[i];
                default: return m.rebounds[i];
            }
        }

        private static string AwardWinners(MatchLog m, int category)
        {
            double best = double.NegativeInfinity;
            string ids = "";
            int single = -1;
            for (int i=0;i<m.names.Length;i++)
            {
                double value = AwardValue(m,i,category);
                if (value > best)
                {
                    best = value;
                    ids = TankIds[i];
                    single = i;
                }
                else if (value == best)
                {
                    single = -1;
                    ids += " · " + TankIds[i];
                }
            }
            if (category != 0 && best <= 0) return "—";
            return single >= 0 ? ids+"   "+m.names[single] : ids;
        }

        private static readonly int[] Columns = {76,158,490,700,844,990,1155,1328,1524};
        private static readonly int[] LegacyColumns = {76,410,554,750,916,1100,1328,1524};
        private static readonly string[] FinalEn = {"#","PLAYER","TANK","KILLS","DAMAGE","ACCURACY","DEATHS","TOTAL"};
        private static readonly string[] FinalCs = {"#","HRÁČ","TANK","ZNIČENO","ŠKODY","PŘESNOST","ÚMRTÍ","CELKEM"};
        private static readonly string[] AwardsEn = {"MVP","SHARPSHOOTER","DEMOLISHER","SURVIVOR","BANK SHOT MASTER"};
        private static readonly string[] AwardsCs = {"MVP","OSTROSTŘELEC","DEMOLÁTOR","NEZNIČITELNÝ","MISTR ODRAZŮ"};

        private readonly string[] heads, awards, recipients;
        private readonly string[][] rows;
        private readonly int winner;
        private readonly string winnerText;
        private readonly int[] sides;
        private readonly Standings.Standing[] order;

        internal Scoreboard(MatchLog m, bool en)
        {
            rows = new string[m.names.Length][];
            if (m.points == null || m.rebounds == null)
            {
                heads = GameText.PlayerTeamTankKillsDamageAccuracyDeaths.Get(en);
                for (int i = 0; i < rows.Length; i++)
                    rows[i] = new[] {m.names[i], m.sides[i] == 0 ? "A" : "B", Duel.Names[m.models[i]],
                        m.kills[i].ToString(), m.damage[i].ToString(), Ratio(m.hits[i],m.shots[i]), m.deaths[i].ToString()};
                return;
            }

            winner = m.a == m.b ? 2 : m.a > m.b ? 0 : 1;
            winnerText = WinnerLabel(winner, en);
            heads = en ? FinalEn : FinalCs;
            awards = en ? AwardsEn : AwardsCs;
            recipients = new string[awards.Length];
            for (int i = 0; i < awards.Length; i++)
                recipients[i] = AwardWinners(m,i);
            sides = m.sides;
            order = Standings.Rank(m.points, rows.Length);
            for (int row = 0; row < rows.Length; row++)
            {
                int i = order[row].Player;
                rows[row] = new[] {order[row].Place.ToString("00"), TankIds[i]+"   "+m.names[i], Duel.Names[m.models[i]],
                    m.kills[i].ToString(), m.damage[i].ToString(), Ratio(m.hits[i],m.shots[i]), m.deaths[i].ToString(), m.points[i].ToString()};
            }
        }

        internal void Draw()
        {
            var edges = order == null ? LegacyColumns : Columns;
            TableHeader(edges,218,heads,3);
            for (int row=0; row<rows.Length; row++)
            {
                int y = 262 + row*48;
                TableRow(76,y,1448,row,height:44);
                for (int col=0; col<rows[row].Length; col++)
                {
                    Color ink = paper;
                    if (order == null && col == 1) ink = cyan;
                    if (order != null)
                    {
                        if (col == 0) ink = order[row].Place == 1 ? gold : dim;
                        if (col == 1) ink = TeamLight(sides[order[row].Player]);
                        if (col == 7) ink = gold;
                    }
                    TableCell(edges,col,y,rows[row][col],col == 7 ? 22 : 19,ink,3);
                }
            }
            if (order == null) return;
            FitLeft(520,158,232,winnerText,21,winner == 2 ? paper : TeamLight(winner));
            for (int k=0;k<awards.Length;k++)
            {
                int x = 81 + k*289;
                NeonFrame(new Rect(x,667,279,90),k == 0 ? gold : slate,8);
                Text(x,676,279,26,awards[k],16,k == 0 ? gold : dim);
                Text(x+4,707,271,34,recipients[k],18,paper);
            }
        }
    }
}
