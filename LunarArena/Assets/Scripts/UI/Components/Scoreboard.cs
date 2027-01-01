using Lunar.Matches;
using Lunar.Profiles;
using Lunar.Settings;
using Lunar.Simulation;
namespace Lunar.Interface
{
    using static Lunar.Interface.HudStyle;
    using static Lunar.Interface.ArenaUi;
    using UnityEngine;

    internal sealed class Scoreboard
    {
        private static string WinnerLabel(int winner, bool en) => winner == 2 ? GameText.Draw.Get(en) :
            GameText.WinnerTeam.Get(en) + (winner == 0 ? "A" : "B");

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
            Left(250,y,60,"#",16,dim);
            Left(322,y,280,en ? "PLAYER" : "HRÁČ",16,dim);
            Text(start,y,width,44,en ? "HITS" : "ZÁSAHY",16,dim);
            for (int group = 0; group < 2; group++)
            {
                int x = start + (1 + group*2)*width;
                Text(x,y,width,44,en ? "KILLS" : "ZNIČENO",16,dim);
                Text(x+width,y,width,44,en ? "SCORE" : "SKÓRE",16,dim);
            }
            var order = Standings.Rank(match.Points,duel.tanks.Length);
            for (int row=0; row<order.Length; row++)
            {
                int id = order[row].Player;
                int rank = order[row].Place;
                var t = duel.tanks[id];
                y += 48;
                RectFill(241,y-1,1118,1,slate);
                Left(250,y,60,rank.ToString("00"),19,rank == 1 ? gold : dim);
                hud.PanelName(322,y+8,280,21,TankIds[id]+"   "+hud.PlayerName(id),TeamLight(t.side));
                Text(start,y,width,44,t.hits.ToString(),21,paper);
                Text(start+width,y,width,44,t.kills.ToString(),21,paper);
                Text(start+2*width,y,width,44,t.points.ToString(),23,t.points < 0 ? HudLow : paper);
                Text(split,y,width,44,match.TotalKills(id).ToString(),24,gold);
                Text(split+width,y,width,44,match.Points[id].ToString(),24,gold);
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

        private static readonly int[] Columns = {87,158,490,700,844,990,1155,1328};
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
            if (order == null)
            {
                for (int j = 0; j < heads.Length; j++)
                    Left(86 + j * 205, 224, 198, heads[j], 17, dim);
                for (int i = 0; i < rows.Length; i++)
                    for (int j = 0; j < rows[i].Length; j++)
                        FitLeft(86 + j * 205, 284 + 58 * i, 198, rows[i][j], 19, j == 1 ? cyan : paper);
                return;
            }

            Left(520,166,232,winnerText,21,winner == 2 ? paper : TeamLight(winner));
            var xs = Columns;
            for (int j=0;j<heads.Length;j++) Left(xs[j],218,165,heads[j],16,dim);
            for (int row=0;row<order.Length;row++)
            {
                var cells = rows[row];
                int y = 262 + row*48;
                RectFill(85,y,1424,1,slate);
                Left(xs[0],y,62,cells[0],18,order[row].Place == 1 ? gold : dim);
                Left(xs[1],y,324,cells[1],19,TeamLight(sides[order[row].Player]));
                Left(xs[2],y,200,cells[2],19);
                Left(xs[3],y,134,cells[3]);
                Left(xs[4],y,134,cells[4]);
                Left(xs[5],y,150,cells[5]);
                Left(xs[6],y,150,cells[6]);
                Left(xs[7],y,150,cells[7],22,gold);
            }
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
