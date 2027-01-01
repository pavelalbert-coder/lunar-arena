using Lunar.Bots;
using Lunar.Interface;
using Lunar.Settings;
using Lunar.Simulation;
using static Lunar.Interface.ArenaUi;

public partial class LunarArena
{
    private BotPilot[] pilots;
    private int[] series = new int[2];

    private void SetPilots()
    {
        pilots = new BotPilot[duel.tanks.Length];
        for (int i = matchOptions.local; i < pilots.Length; i++)
            pilots[i] = new BotPilot(duel, i, match.Skills[i], match.Personalities[i], match.MapSeed + match.Round * GameRules.RoundSeedStride, pilots);
    }

    private string Order(BotPilot b)
    {
        return GameText.MovingCoverFlankingSuppliesPortalEvadingAiming.Get(matchOptions.en)[(int)b.Action];
    }

    private string[][] ObserverRows(bool live)
    {
        var rows = new string[matchOptions.Count][];
        for (int i = 0; i < rows.Length; i++)
        {
            var t = duel.tanks[i];
            var b = pilots[i];
            rows[i] = new[]
            {
                NameOf(i), t.side == 0 ? "A" : "B", Duel.Names[t.type],
                b == null ? "—" : Levels[match.Skills[i]],
                b == null ? GameText.Human.Get(matchOptions.en) : GameText.PersonalityName(match.Personalities[i], matchOptions.en),
                t.hp == 0 ? GameText.Out.Get(matchOptions.en) : b == null || !live ? "—" : Order(b),
                b == null ? "—" : (match.BankShots[i] + (live ? b.Banks : 0)).ToString(),
                b == null ? "—" : (match.CoverShots[i] + (live ? b.Breaches : 0)).ToString()
            };
        }
        return rows;
    }

    private static readonly int[] ObserverColumns = {76,252,336,466,750,987,1230,1370,1524};

    private void ObserverTable(string[][] rows)
    {
        string[] cols = GameText.TankTeamModelLevelPersonalityOrderBanksBreache.Get(matchOptions.en);
        TableHeader(ObserverColumns,218,cols,6);
        for (int i = 0; i < rows.Length; i++)
        {
            int y = 262 + i * 48;
            TableRow(76,y,1448,i,PaintFor(i),height:44);
            for (int j = 0; j < rows[i].Length; j++)
            {
                var ink = j == 1 ? (rows[i][j] == "A" ? cyan : paints[3]) : paper;
                TableCell(ObserverColumns,j,y,rows[i][j],18,ink,6);
            }
        }
    }
}
