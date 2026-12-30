using Lunar.Simulation;
using System;
using System.Linq;

namespace Lunar.Bots
{
    // Test-only access. No steering shortcuts in the runtime pilot.
    public sealed partial class BotPilot
    {
        private static BotPilot Pilot(TankModel model, Personality style = Personality.Balanced)
        {
            var specs = Enumerable.Range(0, GameRules.ModelCount).Select(Spec.Default).ToArray();
            var field = new Field { mines = false, gates = false, drops = false };
            var duel = new Duel((int)model, (int)TankModel.Orion, field, specs, 92);
            var squad = new BotPilot[2];
            for (int i=0; i<2; ++i)
                squad[i] = new BotPilot(duel,i,(int)Difficulty.Veteran,(int)style,92,squad);
            squad[0].Select();
            return squad[0];
        }

        private static void Check(bool success, string name)
        {
            if (!success) throw new Exception(name);
            Console.WriteLine("OK " + name);
        }

        private static void Main()
        {
            var models = new[]{TankModel.Swift,TankModel.Kestrel,TankModel.Orion,TankModel.Bastion,TankModel.Titan};
            float last = 0;
            foreach (var model in models)
            {
                var pilot = Pilot(model);
                Check(pilot.ideal > last && pilot.interval == .39f, "preferred distance and reaction " + model);
                last = pilot.ideal;
                Check(Pilot(model,Personality.Sniper).ideal > pilot.ideal, "sniper preference " + model);
                pilot.me.cool = 1;
                pilot.Navigate();
                var expected = pilot.mobile ? Task.Flank : pilot.bastion ? Task.Cover : Task.Move;
                Check(pilot.Action == expected, "reloading " + model);
                if (pilot.mobile)
                {
                    pilot.me.loading = true;
                    pilot.game.shots.Add(new Duel.Shell { x=pilot.me.x+5, z=pilot.me.z, dx=-1, left=5, owner=1 });
                    pilot.ChargingDodge();
                    Check(pilot.evasiveTime>0 && pilot.Dodges==1, "dodge while charging " + model);
                }
            }
            var tank = Pilot(TankModel.Titan);
            tank.enemy.vz = 1;
            tank.me.angle = (float)Math.PI/2;
            tank.enemy.x = tank.me.x + 8;
            var straight = tank.Estimate(0,0,0,0);
            tank.me.angle = 0;
            var turning = tank.Estimate(0,0,0,0);
            Check(turning.z > straight.z, "Titan anticipates hull rotation");
        }
    }
}
