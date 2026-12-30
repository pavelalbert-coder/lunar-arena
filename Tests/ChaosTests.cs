using Lunar.Bots;
using Lunar.Simulation;
using System;

// Release-only stress scenario. Keep the seeds stable for future comparisons.
internal static class ChaosTests
{
    private static void Main()
    {
        const int rounds = 24, count = GameRules.MaxTanks;
        const float dt = 1f / 90;
        var specs = new Spec[GameRules.ModelCount];
        for (int i = 0; i < specs.Length; i++) specs[i] = Spec.Default(i);
        int landings = 0, shots = 0, draws = 0;
        for (int round = 0; round < rounds; round++)
        {
            int seed = 1920 + round * 137;
            var field = Field.Generate(seed, 13, 2, 3, round % 2 == 0);
            field.physics = PhysicsLevel.Chaos;
            field.mines = field.bombs = field.gates = field.drops = true;
            field.initialMines = 5;
            field.bombInterval = field.gateInterval = .6f;
            field.frequency = .65f;
            for (int i = 0; i < field.supplyRates.Length; i++) field.supplyRates[i] = 1f / .6f;
            var models = new int[count];
            for (int i = 0; i < count; i++) models[i] = (round + i) % specs.Length;
            var duel = new Duel(models, count / 2, field, specs, seed);
            duel.StartEvents(seed);
            duel.effect = (kind, x, z, value) => { if (kind == "touchdown") landings++; };
            var bots = new BotPilot[count];
            for (int i = 0; i < count; i++)
                bots[i] = new BotPilot(duel, i, (round + i) % GameRules.RandomSkill,
                    (round * count + i) % GameRules.RandomStyle, seed, bots);
            for (int tick = 0; tick < 180 * 90 && duel.winner < 0; tick++)
            {
                foreach (var bot in bots) bot.Step(dt);
                duel.Tick(dt);
                foreach (var tank in duel.tanks)
                    if (float.IsNaN(tank.x + tank.z) || float.IsInfinity(tank.x + tank.z))
                        throw new Exception("Invalid position at seed " + seed);
            }
            if (duel.winner < 0) throw new Exception("Round timeout at seed " + seed);
            if (duel.winner == 2) draws++;
            foreach (var tank in duel.tanks) shots += tank.fired;
        }
        if (shots == 0 || landings == 0) throw new Exception("Stress scenario inactive");
        Console.WriteLine($"rounds={rounds} tanks={count} shots={shots} bombs={landings} draws={draws}");
    }
}
