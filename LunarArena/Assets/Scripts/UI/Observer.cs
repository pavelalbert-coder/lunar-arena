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

    private void ObserverTable(bool live)
    {
        string[] cols = GameText.TankTeamModelLevelPersonalityOrderBanksBreache.Get(matchOptions.en);
        int[] xs = {88, 246, 346, 538, 750, 987, 1230, 1370, 1525};
        for (int j = 0; j < 8; j++)
            Left(xs[j], 224, xs[j + 1] - 5 - xs[j], cols[j], 17, dim);
        for (int i = 0; i < matchOptions.Count; i++)
        {
            var t = duel.tanks[i];
            var b = pilots[i];
            var cells = new[]{NameOf(i), t.side == 0 ? "A" : "B", Duel.Names[t.type], b == null ? "—" : Levels[match.Skills[i]], b == null ? GameText.Human.Get(matchOptions.en) : Roles[match.Personalities[i]], t.hp == 0 ? GameText.Out.Get(matchOptions.en) : b == null || !live ? "—" : Order(b), b == null ? "—" : (match.BankShots[i] + (live ? b.Banks : 0)).ToString(), b == null ? "—" : (match.CoverShots[i] + (live ? b.Breaches : 0)).ToString()};
            for (int j = 0; j < 8; j++)
                Left(xs[j], 284 + 58 * i, xs[j + 1] - 6 - xs[j], cells[j], 17, j == 0 ? PaintFor(i) : paper);
        }

        Left(88, 736, 1380, GameText.BankAndBreachCountsIncludeAttemptedShotsThatMi.Get(matchOptions.en), 15, dim);
    }
}
