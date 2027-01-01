using Lunar.Bots;
using Lunar.Simulation;
using Lunar.Transport;
using System;
using System.IO;
using System.Collections.Generic;
using System.Security.Cryptography;

// The first four scenarios are player-only. The frame includes remaining mine fuses,
// measured from each detonation. NPC scenarios also track ally ground-speed predictions.
internal static class ReplayTests
{
    private const int ThreeModelScenarios = 12;

    private static Spec[] Fleet(bool threeModels)
    {
        if (!threeModels)
        {
            var current = new Spec[GameRules.ModelCount];
            for (int i = 0; i < current.Length; i++)
                current[i] = Spec.Default(i);
            return current;
        }

        // Keep these three chassis specifications fixed for the reference replays.
        var fleet = new[] { Spec.Default(0), Spec.Default(1), Spec.Default(2) };
        fleet[0].forward = 6.6f;
        fleet[0].reverse = 4.95f;
        fleet[0].power = 25;
        fleet[2].forward = 4.4f;
        fleet[2].reverse = 3.3f;
        fleet[2].power = 42;
        return fleet;
    }

    private static void Main()
    {
        for (int scenario = 0; scenario < ThreeModelScenarios + 5; scenario++)
        {
            bool threeModels = scenario < ThreeModelScenarios;
            var fleet = Fleet(threeModels);
            int seed = 121 + scenario * 137;
            int count = threeModels ? 2 + 2 * (scenario % 4) : GameRules.MaxTanks;
            var field = Field.Generate(seed, 9 + 2 * (scenario % 3), scenario % 3, 3, scenario % 2 == 0);
            if (!threeModels)
                field.physics = (PhysicsLevel)(scenario - ThreeModelScenarios);
            var models = new int[count];
            for (int i = 0; i < count; i++)
                models[i] = (i + scenario) % fleet.Length;
            var game = new Duel(models, count / 2, field, fleet, seed);
            game.StartEvents(seed);
            var bots = new BotPilot[count];
            for (int i = 0; i < count; i++)
                bots[i] = new BotPilot(game, i, 2 + (i + scenario) % 4, (i + scenario) % 6, seed, bots);
            var cues = new List<LanFrame.Cue>();
            game.effect = (code, x, z, id) => cues.Add(new LanFrame.Cue{code = code, x = x, z = z, id = id});
            using (var buffer = new MemoryStream())
                using (var writer = new BinaryWriter(buffer))
                    using (var digest = SHA256.Create())
                    {
                        foreach (var cell in field.tiles)
                        {
                            writer.Write(cell.i);
                            writer.Write(cell.j);
                            writer.Write((int)cell.kind);
                        }

                        int step = 0;
                        for (; step < 4800 && game.winner < 0; step++)
                        {
                            const float dt = 1f / 120;
                            MatchEngine.Advance(game, dt, (i, delta) =>
                            {
                                if (scenario < 4 || i == 0)
                                    game.Drive(i, (step / 110 + i) % 3 - 1, (step / 69 + scenario) % 3 - 1, step % 390 < 220 - 15 * i, delta);
                                else
                                    bots[i].Step(delta);
                            });
                            LanFrame.Write(writer, game, cues);
                            cues.Clear();
                        }

                        writer.Flush();
                        buffer.Position = 0;
                        Console.WriteLine($"{seed} {step} {BitConverter.ToString(digest.ComputeHash(buffer)).Replace("-", "")}");
                    }
        }
    }
}
