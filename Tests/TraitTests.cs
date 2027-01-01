using Lunar.Simulation;
using System;

namespace Lunar.Bots
{
    // Test-only partial lets us trigger scheduled mistakes without editing game timers.
    public sealed partial class BotPilot
    {
        private static BotPilot Create(Personality type, int difficulty = 2)
        {
            var specs = new[]{Spec.Default(0), Spec.Default(1), Spec.Default(2)};
            specs[1].spread = 0;
            var d = new Duel(new[]{1,1,1}, 2, new Field{drops=false, gates=false, mines=false}, specs, 42);
            d.StartEvents(42);
            var all = new BotPilot[3];
            return all[0] = new BotPilot(d,0,difficulty,(int)type,42,all);
        }

        private static void Check(bool success, string name)
        {
            if (!success) throw new Exception(name);
            Console.WriteLine("OK " + name);
        }

        private static BotPilot Collector(Duel.Bonus kind = Duel.Bonus.Repair)
        {
            var bot = Create(Personality.Collector, (int)Difficulty.Veteran);
            var d = bot.game;
            d.field.physics = PhysicsLevel.Standard;
            d.field.drops = true;
            d.tanks[2].hp--;
            d.StartSupplies();
            bot.me.z = 0;
            d.tanks[1].z = 6;
            d.supply = new Duel.Drop {kind = kind, eta = 0, x = -7};
            return bot;
        }

        private static void Advance(BotPilot bot, int steps)
        {
            Action<int, float> steer = (id, dt) => bot.squad[id]?.Step(dt);
            for (int i = 0; i < steps; i++) MatchEngine.Advance(bot.game, 1f / 120, steer);
        }

        private static BotPilot AddAlly(BotPilot bot, int hp, float x, float z)
        {
            var tank = bot.game.tanks[1];
            tank.hp = hp;
            tank.x = x;
            tank.z = z;
            return bot.squad[1] = new BotPilot(bot.game, 1, (int)Difficulty.Veteran,
                (int)Personality.Balanced, 42, bot.squad);
        }

        private static void CheckPriority(Duel.Bonus kind, int hp, int allyHp)
        {
            var bot = Collector(kind);
            var ally = AddAlly(bot, allyHp, -10, 2);
            bot.me.hp = hp;
            // Give the closer ally first claim, even when the Collector already has a boost.
            if (kind == Duel.Bonus.Engine) bot.me.boost = 5;
            if (kind == Duel.Bonus.Loader) bot.me.loader = 5;
            ally.Step(1f / 120);
            bot.Step(1f / 120);
            Check(ally.Action == Task.Collect && bot.Action == Task.Collect,
                $"Collector pursues {kind} despite a closer ally, HP {hp}/{allyHp}");
        }

        private static void CheckCollector()
        {
            var bot = Collector();
            Advance(bot, 1);
            Check(bot.Action != Task.Collect, "healthy Collector ignores a landed repair");
            Advance(bot, 360);
            Check(bot.me.fired > 0 && bot.game.supply != null, "healthy Collector shoots before repair expiry");

            bot = Collector();
            bot.game.supply.eta = .35f;
            Advance(bot, 24);
            Check(bot.Action != Task.Collect, "healthy Collector ignores a falling repair");
            bot.game.Hurt(bot.me, 1, 2);
            Advance(bot, 60);
            Check(bot.Action == Task.Collect, "Collector reconsiders repair after losing one HP");
            Advance(bot, 300);
            Check(bot.game.pickup == 0 && bot.me.hp == bot.me.spec.hp, "Collector restores the missing HP");

            bot = Collector();
            var ally = AddAlly(bot, 30, -11, 0);
            bot.me.x = -9;
            bot.game.supply = new Duel.Drop {kind = Duel.Bonus.Repair, x = -5};
            Advance(bot, 480);
            Check(bot.game.pickup == 1 && ally.me.hp == 50, "healthy Collector leaves the repair to its injured ally");

            CheckPriority(Duel.Bonus.Repair, 99, 20);
            CheckPriority(Duel.Bonus.Repair, 95, 20);
            CheckPriority(Duel.Bonus.Repair, 20, 95);
            CheckPriority(Duel.Bonus.Engine, 100, 20);
            CheckPriority(Duel.Bonus.Loader, 100, 20);
        }

        private static void Main()
        {
            float[] times = {1.5f,.95f,.59f,.39f,.26f,.17f};
            for (int i=0; i<times.Length; i++)
                Check(Create(Personality.Balanced,i).interval == times[i], "reaction " + i);
            const float dt = 1f/120;
            foreach (var type in new[]{Personality.Traitor, Personality.Reckless})
            {
                var b = Create(type);
                bool betrayal = type == Personality.Traitor;
                Check(b.traitClock >= (betrayal ? 12 : 15) && b.traitClock <= (betrayal ? 25 : 30), "schedule " + type);
                b.traitClock = 0;
                var target = b.game.tanks[betrayal ? 1 : 0];
                for (int tick=0; tick<600 && target.hp == target.spec.hp; tick++)
                {
                    b.Step(dt);
                    b.game.Tick(dt);
                }
                Check(b.me.fired > 0 && target.hp < target.spec.hp, "physical hit " + type);
            }
            var sleeper = Create(Personality.Sleeper);
            sleeper.traitClock = 0;
            sleeper.Step(dt);
            Check(sleeper.interruption > 1.98f && sleeper.interruption <= 5 && sleeper.me.v == 0, "sleep");
            var coward = Create(Personality.Coward);
            coward.Select();
            coward.me.hp--;
            coward.Step(dt);
            Check(coward.Action == Task.Evade && !coward.me.loading, "panic");
            CheckCollector();
            var confused = Create(Personality.Confused);
            confused.traitClock = 0;
            confused.Step(dt);
            Check(confused.interruption > 0 && confused.Target == -1, "confusion");
            var drunk = Create(Personality.Drunk,5);
            var normal = Create(Personality.Balanced,5);
            drunk.Select();
            normal.Select();
            Check(drunk.PlanShot() && normal.PlanShot() &&
                Math.Abs(drunk.noiseX) > Math.Abs(normal.noiseX)*3, "drunk inaccuracy");
        }
    }
}
