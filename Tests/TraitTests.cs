using Lunar.Simulation;
using System;

namespace Lunar.Bots
{
    // Inspect the chosen role and timing without exposing bot internals to the game.
    public sealed partial class BotPilot
    {
        private static BotPilot Create(Personality type, Difficulty difficulty = Difficulty.Corporal)
        {
            var specs = new[]{Spec.Default(0), Spec.Default(1), Spec.Default(2)};
            specs[1].spread = 0;
            var d = new Duel(new[]{1,1,1}, 2, new Field{drops=false, gates=false, mines=false}, specs, 42);
            d.StartEvents(42);
            var all = new BotPilot[3];
            return all[0] = new BotPilot(d, 0, (int)difficulty, (int)type, 42, all);
        }

        private static void Check(bool success, string name)
        {
            if (!success) throw new Exception(name);
            Console.WriteLine("OK " + name);
        }

        private static BotPilot Collector(Duel.Bonus kind = Duel.Bonus.Repair)
        {
            var bot = Create(Personality.Collector, Difficulty.Sergeant);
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
            return bot.squad[1] = new BotPilot(bot.game, 1, (int)Difficulty.Sergeant,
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

        private static void CheckPickupDecisions()
        {
            var bot = Collector(Duel.Bonus.Engine);
            bot.game.supply.life = .01f;
            bot.Decide();
            Check(bot.Action != Task.Collect, "Collector skips a boost that expires before arrival");
            bot.me.boost = 5;
            bot.Decide();
            Check(bot.Action != Task.Collect, "boost cannot rescue a pickup expiring in 10 ms");
            bot.game.supply.life = 1;
            bot.Decide();
            Check(bot.Action == Task.Collect, "a full second of boost makes the pickup reachable");
            bot.me.boost = .1f;
            bot.Decide();
            Check(bot.Action != Task.Collect, "only the remaining boost duration counts");
            bot.me.boost = 0;
            bot.game.supply.life = 10;
            bot.Decide();
            Check(bot.Action == Task.Collect && bot.think <= .24f, "Collector rechecks a reachable pickup promptly");
            bot.travel = 1.3f;
            bot.wait = 0;
            bot.game.supply.x = bot.me.x + 3;
            bot.Decide();
            Check(bot.Action == Task.Collect && !bot.aiming, "Collector commits to a nearby pickup");
            bot.game.supply.x = bot.me.x + 12;
            bot.Decide();
            Check(bot.aiming, "Collector can return fire on a long detour");

            var pilot = Create(Personality.Balanced, Difficulty.Sergeant);
            pilot.me.hp = 30;
            pilot.wait = 0;
            var ally = AddAlly(pilot, 20, pilot.me.x + 4, 4);
            pilot.game.supply = new Duel.Drop { kind = Duel.Bonus.Repair, eta = 0, x = ally.me.x, z = 5 };
            ally.Action = Task.Collect;
            pilot.Decide();
            Check(pilot.aiming, "a repair claimed by a closer ally does not suppress a clear shot");
        }

        private static void CheckTargetPriorities()
        {
            foreach (var role in new[] { Personality.Balanced, Personality.Hunter, Personality.Predator })
            {
                var specs = new[] { Spec.Default(0), Spec.Default(1) };
                var game = new Duel(new[] { 1, 1, 1, 1 }, 2, new Field(), specs, 42);
                var bots = new BotPilot[4];
                var pilot = bots[0] = new BotPilot(game, 0, (int)Difficulty.Sergeant, (int)role, 42, bots);
                var near = game.tanks[2];
                var far = game.tanks[3];
                near.x = pilot.me.x + 8;
                far.x = pilot.me.x + 18;
                near.z = far.z = pilot.me.z;
                far.hp = far.spec.hp / 2;
                pilot.Select();
                Check(pilot.enemy == (role == Personality.Hunter ? far : near), "wounded target priority " + role);

                far.hp = far.spec.hp;
                far.x = near.x + 3;
                pilot.enemy = null;
                bots[1] = new BotPilot(game, 1, (int)Difficulty.Sergeant, (int)Personality.Balanced, 42, bots);
                bots[1].enemy = near;
                pilot.Select();
                Check(pilot.enemy == (role == Personality.Predator ? far : near), "isolated target priority " + role);
            }
        }

        private static void CheckPersonalityMapping()
        {
            // The final menu entry is Random. Only the preceding entries can be drawn.
            var menu = new[]
            {
                Personality.Aggressor, Personality.Sniper, Personality.Tactician, Personality.Hunter,
                Personality.Predator, Personality.Balanced, Personality.Collector, Personality.Random
            };
            int[] savedIds = { 0, 1, 2, 3, 4, 5, 11, 13 };
            Check(GameRules.PersonalityCount == menu.Length - 1 && GameRules.RandomStyle == 13 &&
                Enum.GetValues(typeof(Personality)).Length == menu.Length, "seven roles and one random menu entry");
            for (int index = 0; index < menu.Length; index++)
            {
                int id = savedIds[index];
                Check((int)menu[index] == id && GameRules.NormalizePersonality(id) == id &&
                    GameRules.PersonalityAt(index) == id && GameRules.PersonalityIndex(id) == index,
                    "saved personality and menu index for " + menu[index]);
                if (index < GameRules.PersonalityCount)
                    Check(Create(menu[index]).role == menu[index], "selected role " + menu[index]);
            }
            foreach (int retired in new[] { 6, 7, 8, 9, 10, 12 })
            {
                int id = GameRules.NormalizePersonality(retired);
                Check(id == (int)Personality.Balanced && GameRules.PersonalityIndex(id) == 5,
                    "retired personality maps to Balanced " + retired);
            }
        }

        private static void Main()
        {
            CheckPersonalityMapping();
            var skills = new[]
            {
                Difficulty.Recruit, Difficulty.Private, Difficulty.Corporal,
                Difficulty.Sergeant, Difficulty.Captain, Difficulty.General
            };
            float[] times = { 1.5f, .95f, .59f, .39f, .26f, .17f };
            Check(GameRules.RandomSkill == skills.Length, "unchanged random difficulty ID");
            for (int i = 0; i < skills.Length; i++)
                Check((int)skills[i] == i && Create(Personality.Balanced, skills[i]).interval == times[i],
                    "saved difficulty and reaction time for " + skills[i]);
            var normal = Create(Personality.Balanced, Difficulty.General);
            normal.Select();
            Check(normal.PlanShot(), "Balanced plans a clear shot");
            CheckCollector();
            CheckPickupDecisions();
            CheckTargetPriorities();
        }
    }
}
