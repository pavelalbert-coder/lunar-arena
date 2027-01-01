using Lunar.Simulation;
using Lunar.Bots;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Linq;

// Headless run of the production simulation. Two legs per map, swapping the seats.
internal static class Balance
{
    static readonly Spec[] Specs = Enumerable.Range(0, GameRules.ModelCount).Select(Spec.Default).ToArray();
    const int Games = 1000, Hz = 60, Limit = 180;

    static string Play(int a, int b, int n, bool legacyMines)
    {
        bool swap = n%2 != 0;
        int seed = 17000 + (a == b ? n : n/2)*137;
        var field = Field.Generate(seed, 9, 1, 2, true);
        if (legacyMines) field.mineLimit = 5; // Preserve the original randomized count outside mine belts.
        else field.ConfigureMines(GameRules.DefaultMineSetting);
        field.physics = PhysicsLevel.Standard;
        var duel = new Duel(swap ? new[]{b,a} : new[]{a,b}, 1, field, Specs, seed);
        duel.StartEvents(seed);
        var bots = new BotPilot[2];
        for (int i = 0; i < 2; i++)
            bots[i] = new BotPilot(duel, i, (int)Difficulty.Sergeant, (int)Personality.Balanced, seed, bots);
        Action<int,float> step = (i, dt) => bots[i].Step(dt);
        int ticks = 0;
        while (duel.winner < 0 && ticks < Limit*Hz)
        {
            MatchEngine.Advance(duel, 1f/Hz, step);
            ticks++;
        }
        var x = duel.tanks[swap ? 1 : 0];
        var y = duel.tanks[swap ? 0 : 1];
        string outcome = duel.winner < 0 ? "timeout" : duel.winner == 2 ? "draw" : duel.winner == x.id ? "A" : "B";
        return string.Join(",", Duel.Names[a], Duel.Names[b], seed, swap ? "B" : "A", outcome,
            ticks, x.hp, y.hp, x.fired, y.fired, x.hits, y.hits);
    }

    static void Main(string[] args)
    {
        bool legacyMines = args.Length == 2 && args[1] == "--legacy-mines";
        if (args.Length != 1 && !legacyMines)
            throw new ArgumentException("Expected a CSV path and an optional --legacy-mines switch.");
        var order = new[]{3,0,1,2,4};
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Min(8, Environment.ProcessorCount) };
        using (var csv = new StreamWriter(args[0]))
        {
            csv.WriteLine("modelA,modelB,seed,left,winner,ticks60,hpA,hpB,shotsA,shotsB,hitsA,hitsB");
            for (int gap=1; gap<=order.Length; gap++)
            for (int i=0; i<order.Length; i++)
            {
                int j = gap == order.Length ? i : i+gap;
                if (j>=order.Length) continue;
                var rows = new string[Games];
                Parallel.For(0, Games, options, n => rows[n] = Play(order[i],order[j],n,legacyMines));
                foreach (var row in rows) csv.WriteLine(row);
                csv.Flush();
                Console.WriteLine(Duel.Names[order[i]]+" / "+Duel.Names[order[j]]+" completed");
            }
        }
    }
}
