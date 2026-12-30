using Lunar.Bots;
using Lunar.Simulation;
using System;
using static System.Math;

class BotTests
{
    private static Spec[] specs = {Spec.Default(0), Spec.Default(1), Spec.Default(2)};
    private static int Main(string[] args)
    {
        int done = 0, shots = 0, hits = 0, banks = 0, breach = 0, dodge = 0, pickups = 0, portals = 0, stalls = 0;
        int[] wins = new int[6];
        int runs = args.Length == 0 ? 36 : int.Parse(args[0]);
        bool solo = args.Length > 1;
        for (int n = 0; n < runs; n++)
        {
            int seed = n * 137 + 34, count = solo ? 2 : 2 + 2 * (n % 4);
            var ids = new int[count];
            for (int i = 0; i < count; i++)
                ids[i] = (i + n) % 3;
            var f = Field.Generate(seed, 9 + 2 * (n % 3), n / 3 % 3);
            f.physics = (PhysicsLevel)(1 + (n / 4) % 4);
            var d = new Duel(ids, count / 2, f, specs, seed);
            d.StartEvents(seed);
            d.effect = (kind, x, z, id) =>
            {
                if (kind == "pickup")
                    pickups++;
                if (kind == "warp")
                    portals++;
            }

            ;
            var b = new BotPilot[count];
            int a = n % 6, c = 5 - a;
            for (int i = 0; i < count; i++)
                b[i] = new BotPilot(d, i, i < count / 2 ? a : c, (i + n) % GameRules.RandomStyle, seed, b);
            int ticks = 0;
            for (; ticks < 90 * 90 && d.winner < 0; ticks++)
            {
                if (d.Alive(0) * d.Alive(1) > 0)
                    for (int i = solo ? 1 : 0; i < count; i++)
                        b[i].Step(1f / 90);
                d.Tick(1f / 90);
            }

            if (d.winner < 0)
            {
                stalls++;
                Console.Write("stall " + seed + " ");
                foreach (var u in d.tanks)
                    if (u.hp > 0)
                        Console.Write($"{u.id} {u.x:F1}/{u.z:F1} {b[u.id].Action} {u.fired}shots ");
                Console.WriteLine();
            }
            else
            {
                done++;
                if (d.winner < 2)
                    wins[d.winner == 0 ? a : c]++;
            }

            foreach (var u in d.tanks)
            {
                shots += u.fired;
                hits += u.hits;
                banks += b[u.id].Banks;
                breach += b[u.id].Breaches;
                dodge += b[u.id].Dodges;
            }
        }

        Console.WriteLine($"rounds {done}/{runs} wins by skill {string.Join(",", wins)} shots {shots} hits {hits} bank {banks} breaches {breach} dodges {dodge} pickups {pickups} gates {portals}");
        return stalls > 0 || hits == 0 || banks == 0 ? 1 : 0;
    }
}
