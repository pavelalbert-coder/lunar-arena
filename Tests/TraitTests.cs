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
            var collector = Create(Personality.Collector);
            collector.game.supply = new Duel.Drop{kind=Duel.Bonus.Repair,eta=0,x=0,z=0};
            collector.Step(dt);
            Check(collector.Action == Task.Collect, "full health repair priority");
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
