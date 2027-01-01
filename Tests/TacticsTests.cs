using Lunar.Simulation;
using System;
using System.Linq;

namespace Lunar.Bots
{
    // Test-only access. No steering shortcuts in the runtime pilot.
    public sealed partial class BotPilot
    {
        private static BotPilot Pilot(TankModel model, Personality style = Personality.Balanced, Difficulty skill = Difficulty.Sergeant)
        {
            var specs = Enumerable.Range(0, GameRules.ModelCount).Select(Spec.Default).ToArray();
            var field = new Field { mines = false, gates = false, drops = false };
            var duel = new Duel((int)model, (int)TankModel.Orion, field, specs, 92);
            var squad = new BotPilot[2];
            for (int i=0; i<2; ++i)
                squad[i] = new BotPilot(duel,i,(int)skill,(int)style,92,squad);
            squad[0].Select();
            return squad[0];
        }

        private static void Check(bool success, string name)
        {
            if (!success) throw new Exception(name);
            Console.WriteLine("OK " + name);
        }

        private enum EscapeObstacle { Ally, Opponent, DepartingAlly, Mine }

        private static void VerifyBombEscape(TankModel model, EscapeObstacle obstacle)
        {
            const float dt = 1f/120;
            var specs = Enumerable.Range(0, GameRules.ModelCount).Select(Spec.Default).ToArray();
            var field = new Field { physics=PhysicsLevel.Standard, initialMines=0, drops=false, gates=false };
            bool mine = obstacle == EscapeObstacle.Mine;
            bool departing = obstacle == EscapeObstacle.DepartingAlly;
            int orion = (int)TankModel.Orion;
            var models = mine ? new[]{(int)model,orion} : new[]{(int)model,orion,orion};
            var d = new Duel(models, mine || obstacle==EscapeObstacle.Opponent ? 1 : 2, field, specs, 42);
            d.StartEvents(42);
            var tank = d.tanks[0];
            tank.x = mine ? 5.4f : 4.5f;
            tank.z = 0;
            if (mine)
                d.mines.Add(new Duel.Mine { x=7, z=0 });
            else
            {
                var blocker = d.tanks[1];
                // Keep the larger chassis just outside contact at the start.
                blocker.x = Math.Max(6.16f, tank.x + .86f*(tank.spec.size + blocker.spec.size) + .01f);
                blocker.z = 0;
                blocker.angle = departing ? 0 : tank.angle;
            }
            var bomb = d.bomb = new Duel.Bomb { x=1, z=0, tiles=3 };
            var squad = new BotPilot[models.Length];
            var bot = squad[0] = new BotPilot(d,0,(int)Difficulty.Sergeant,(int)Personality.Balanced,42,squad);
            int previous = 0, flips = 0, worst = 0;
            float distance = 0;
            for (int tick=0; tick<7*120 && d.bomb!=null; tick++)
            {
                float yaw = tank.angle;
                bot.Step(dt);
                // Allow course corrections, but not repeated left-right turns on successive ticks.
                int turn = bot.Action==Task.Evade ? Math.Sign(tank.angle-yaw) : 0;
                flips = turn*previous < 0 ? flips+1 : 0;
                worst = Math.Max(worst, flips);
                previous = turn;
                for (int i=1; i<models.Length; i++)
                    d.Drive(i, departing && i==1 && tick>=240 ? 1 : 0, 0, false, dt);
                distance = Dist(bomb.x,bomb.z,tank);
                d.Tick(dt);
            }
            Check(d.bomb==null && distance>bomb.Radius && tank.hp==tank.spec.hp && worst<3,
                $"bomb escape {model} past {obstacle}, distance {distance:F2}, HP {tank.hp}, consecutive reversals {worst}");
        }

        private static void VerifyClearance()
        {
            var p = Pilot(TankModel.Orion);
            p.me.x = -1;
            p.me.z = 0;
            var other = p.game.tanks[1];
            other.x = 1;
            other.z = 2.2f;
            Check(p.route.Safe(p.game, p.me, 1, 0), "parallel lane remains clear");
            other.vz = -4;
            Check(!p.route.Safe(p.game, p.me, 1, 0), "moving tank crosses the lane");
            other.vz = 0;
            other.z = 0;
            Check(!p.route.Safe(p.game, p.me, 1, 0) && p.route.Safe(p.game, p.me, -3, 0),
                "occupied lane blocks approach but allows retreat");
            other.vx = p.me.spec.forward;
            Check(p.route.Safe(p.game, p.me, .6f, 0), "tank traveling away opens the lane");
            other.vx = 0;
            other.hp = 0;
            Check(p.route.Safe(p.game, p.me, 1, 0), "wreck no longer blocks driving");

            p.me.x = .94f;
            p.me.z = 1.87f;
            p.game.mines.Add(new Duel.Mine { x = -.16f, z = .4f, fuse = .15f });
            Check(!p.route.Safe(p.game, p.me, .74f, 1.87f), "avoid approaching a primed mine");
            p.field.Add(9, 4, Field.Kind.Steel);
            Check(p.route.Safe(p.game, p.me, .74f, 1.87f), "steel shields a lane from a primed mine");
        }

        private static void VerifyEscapeRetry()
        {
            var p = Pilot(TankModel.Orion);
            p.me.x = 4.5f;
            p.me.z = 0;
            p.game.bomb = new Duel.Bomb { x = 1, tiles = 3 };
            const float dt = 1f / 120;
            int move = 0, turn = 0;
            // Hold position to simulate a blocked drive without overlapping two rigid bodies.
            for (int i = 0; i < 80; i++)
            {
                p.escaping = p.TryEscape(dt, false, ref move, ref turn);
                if (i == 0) Check(p.escaping && move == 1 && turn == 0, "clear escape starts forward");
                if (turn != 0) break;
            }
            Check(p.escaping && turn != 0, "reconsider escape after failed forward motion");
        }

        private static void VerifyFriendlyFire()
        {
            var specs = Enumerable.Range(0, GameRules.ModelCount).Select(Spec.Default).ToArray();
            int orion = (int)TankModel.Orion;
            var d = new Duel(new[]{orion,orion,orion}, 2, new Field { physics=PhysicsLevel.Standard }, specs, 42);
            var squad = new BotPilot[3];
            var p = squad[0] = new BotPilot(d,0,(int)Difficulty.General,(int)Personality.Balanced,42,squad);
            p.me.x = -14;
            p.me.z = 0;
            var ally = d.tanks[1];
            ally.angle = 0;
            ally.v = ally.vz = ally.spec.forward;

            // A 24-unit shot lands at (10,0) in one second. At 0.55 s the ally is still clear.
            ally.x = 8.3f;
            ally.z = -5.5f;
            Check(!p.CanRelease(24), "ally enters the blast after 0.55 s");
            ally.x = 6;
            Check(p.CanRelease(24), "ally passes four units clear of the blast");
            ally.x = 10;
            ally.z = 1.75f;
            Check(!p.CanRelease(24), "protect a nearby ally even when moving away");

            // The same charge now hits a crate at (0,0) after just 0.25 s.
            p.me.x = -6;
            d.field.Add(9,4,Field.Kind.Crate);
            ally.x = -1.2f;
            ally.z = -4.65f;
            Check(p.CanRelease(24), "ally approaches the crate after impact");
            ally.z = -2.5f;
            Check(!p.CanRelease(24), "ally near the early impact leaves before nominal expiry");

            ally.z = 6;
            p.me.x = -3.6f;
            p.me.v = p.me.vx = p.me.spec.forward;
            Check(!p.CanRelease(24), "an early collision preserves the moving shooter's safety buffer");
        }

        private static void VerifyAllySpeed(bool boost)
        {
            var specs = Enumerable.Range(0, GameRules.ModelCount).Select(Spec.Default).ToArray();
            int orion = (int)TankModel.Orion;
            var field = new Field(13) { physics = PhysicsLevel.Standard, drops = false };
            var d = new Duel(new[]{orion,(int)TankModel.Swift,orion}, 2, field, specs, 42);
            var p = new BotPilot(d, 0, (int)Difficulty.General, (int)Personality.Balanced, 42, new BotPilot[3]);
            p.me.x = -14;
            p.me.z = 0;
            p.me.loading = p.me.held = true;
            p.me.charge = (24 - p.me.spec.minimum) * p.me.spec.chargeTime / (p.me.range - p.me.spec.minimum);
            var ally = d.tanks[1];
            ally.angle = 0;
            ally.v = ally.vz = ally.spec.forward;
            ally.x = 10;
            ally.z = -11.6f;
            ally.boost = boost ? 8 : 0;
            Check(p.CanRelease(24) == !boost, "project Swift's ground speed with boost=" + boost);
            p.aim = new Aim { x = 10, range = 24 };
            p.AimAwayFromAlly();
            Check((p.aim.z > 0) == boost, "only shift aim for the ally approaching the blast");

            // Force the shot with normal spread to check the hazard independently of the decision.
            const float dt = 1f / 120;
            d.Drive(0, 0, 0, false, dt);
            for (int i = 0; i < 180 && d.shots.Count > 0; i++)
                MatchEngine.Advance(d, dt, (id, h) => { if (id == 1) d.Drive(1, 1, 0, false, h); });
            Check(p.me.fired == 1 && d.shots.Count == 0 && (ally.hp < ally.spec.hp) == boost,
                "only boosted Swift enters the actual blast");

            ally.z = -4.1f;
            ally.x = 10;
            ally.boost = ally.limp = 0;
            ally.vx = 0;
            ally.vz = ally.spec.forward;
            Check(p.CanRelease(24), "unhindered Swift passes the blast before impact");
            ally.limp = 2;
            Check(!p.CanRelease(24), "damaged tracks slow Swift inside the blast");
            ally.limp = 0;
            field.Add(18, 4, Field.Kind.Mud);
            Check(!p.CanRelease(24), "mud slows Swift inside the blast");
        }

        private static void VerifySpreadClearance()
        {
            var specs = Enumerable.Range(0, GameRules.ModelCount).Select(Spec.Default).ToArray();
            int orion = (int)TankModel.Orion;
            var d = new Duel(new[]{orion,orion,orion}, 2, new Field(13), specs, 42);
            var p = new BotPilot(d, 0, (int)Difficulty.General, (int)Personality.Balanced, 42, new BotPilot[3]);
            p.me.x = -14;
            p.me.z = 0;
            p.me.loading = true;
            p.enemy = d.tanks[2];
            p.enemy.x = 10;
            p.enemy.z = 0;
            var ally = d.tanks[1];
            ally.x = 10;
            ally.z = 2.4f;
            Check(!p.CanRelease(24), "a charged shot accounts for spread near a stationary ally");
            p.Adjust();
            p.me.angle = p.aim.angle;
            Check(p.aim.z < 0 && p.aim.z >= -p.me.spec.spread && p.CanRelease(p.aim.range),
                "a bounded aim correction clears the ally without losing the shot");
            ally.z = 5;
            p.Adjust();
            Check(p.aim.z == 0 && p.aim.range == 24, "no correction when the ally is clear");

            // The center line clears the crate, but one edge of the spread hits its corner.
            p.me.angle = (float)Math.PI / 2;
            p.me.z = 1.2f;
            d.field.Add(13, 6, Field.Kind.Crate);
            ally.x = -1.6f;
            ally.z = 0;
            Check(!p.CanRelease(24), "a clipped corner would put the ally inside the blast");
            ally.z = 4;
            Check(p.CanRelease(24), "the same corner is safe when the ally moves clear");
        }

        private static void VerifyGroundSpeedLead()
        {
            var p = Pilot(TankModel.Orion, skill: Difficulty.General);
            p.me.x = -11;
            p.me.z = 0;
            p.me.loading = true;
            p.me.charge = p.me.spec.chargeTime;
            var target = p.enemy;
            target.x = 9;
            target.z = -2;
            target.angle = 0;
            target.v = target.vz = target.spec.forward;
            float Lead() => p.Estimate(0, 0, 0, 0).z - target.z;
            float normal = Lead();
            target.boost = .1f;
            float boosted = Lead();
            target.boost = 8;
            Check(boosted > normal && Math.Abs(boosted - Lead()) < .00001f,
                "lead uses current boost without predicting expiration");
            target.boost = 0;
            target.limp = .5f;
            float damaged = Lead();
            Check(damaged > 0 && damaged < normal, "track damage shortens lead");
            target.boost = 1;
            p.field.Add(13, 3, Field.Kind.Mud);
            float combined = Lead();
            float z = target.z;
            p.game.Drive(target.id, 1, 0, false, 1f/120);
            float speed = (target.z - z) * 120;
            Check(combined > 0 && combined < damaged && Math.Abs(combined / normal - speed / target.v) < .01f,
                "combined mud, boost and track damage match actual ground speed");
        }

        private static void VerifyBankCorner()
        {
            var p = Pilot(TankModel.Orion, skill: Difficulty.General);
            p.me.x = -.9f;
            p.me.z = -.5f;
            p.enemy.x = p.enemy.z = 6;
            var bank = p.Estimate(2, p.field.h, 0, 0);
            p.me.angle = bank.angle;
            Check(p.CanRelease(bank.range), "solo bank is safe without cover");
            p.field.Add(9, 4, Field.Kind.Crate);
            p.Trace(p.me.x, p.me.z, p.me.DX, p.me.DZ, bank.range, out _);
            Check(Dist(p.probe.x, p.probe.z, p.enemy) < .01f && !p.CanRelease(bank.range),
                "solo bank rejects spread hitting a nearby corner even when the center hits the target");
            p.aim = bank;
            p.ClearBankCorner();
            p.me.angle = p.aim.angle;
            Check(p.CanRelease(p.aim.range) && Dist(p.aim.x, p.aim.z, p.enemy) <= p.me.spec.spread,
                "a bounded correction preserves a safe bank around the corner");
        }

        private static void VerifyThreats()
        {
            foreach (bool bank in new[]{false,true})
            foreach (float range in new[]{24f,36f})
            {
                var p = Pilot(TankModel.Orion);
                p.field.physics = PhysicsLevel.Standard;
                p.field.Add(9,4,Field.Kind.Crate);
                if (bank) p.field.Add(5,4,Field.Kind.Steel);
                p.me.x = -1.6f;
                p.me.angle = -(float)Math.PI/2;
                // Both paths strike the crate at (0,0) after 8.2 units.
                p.game.shots.Add(new Duel.Shell { x=bank ? -3.8f : -8.2f, dx=bank ? -1 : 1, left=range, owner=1 });
                bool danger = p.Threat(out float x, out float z);
                p.Step(1f/120);
                Check(danger && Math.Abs(x)<.001f && Math.Abs(z)<.001f && p.Dodges==1,
                    $"early crate impact, bank={bank}, range={range}");
            }

            var clear = Pilot(TankModel.Orion);
            clear.me.x = 15;
            clear.me.z = 3.5f;
            // The shell passes close at the reaction horizon but does not explode there.
            clear.game.shots.Add(new Duel.Shell { x=-17, z=-6, dx=.96f, dz=.28f, left=36, owner=1 });
            Check(!clear.Threat(out _,out _), "no blast at a truncated clear trajectory");

            var pair = Pilot(TankModel.Orion);
            pair.field.Add(9,4,Field.Kind.Crate);
            pair.me.x = -1.6f;
            pair.game.shots.Add(new Duel.Shell { x=-8.2f, z=.75f, dx=1, left=24, owner=1 });
            pair.game.shots.Add(new Duel.Shell { x=-13.6f, z=-1, dx=1, left=12, owner=1 });
            for (int i=0; i<2; ++i)
            {
                Check(pair.Threat(out float x,out float z) && Math.Abs(x)<.001f && Math.Abs(z-.75f)<.001f,
                    $"crate impact at 0.342 s precedes open detonation at 0.500 s (order {i+1})");
                pair.game.shots.Reverse();
            }

            foreach (var skill in new[]{Difficulty.Corporal,Difficulty.Sergeant})
            {
                var p = Pilot(TankModel.Orion, skill:skill);
                p.me.x = .94f;
                p.me.z = 1.87f;
                p.game.shots.Add(new Duel.Shell { x=-8.2f, z=.4f, dx=1, left=8.04f, owner=1 });
                Check(p.Threat(out _,out _) == (skill==Difficulty.Sergeant), "unshielded threat " + skill);
                p.field.Add(9,4,Field.Kind.Steel);
                Check(!p.Threat(out _,out _), "steel shields a nearby blast " + skill);
            }
        }

        private static void VerifyChargeTiming(Difficulty skill, float openingSeconds, TankModel model = TankModel.Kestrel)
        {
            const float dt = 1f / GameRules.SubstepsPerSecond;
            // A mobile hull recalculates its range while charging. Keep the shot stationary
            // and remove weapon spread so the release time can be checked independently.
            var p = Pilot(model, Personality.Sniper, skill);
            p.me.spec.spread = 0;
            p.me.x = -7;
            p.enemy.x = 7;
            p.me.z = p.enemy.z = 0;
            Check(p.PlanShot(), "clear training shot " + skill);
            float range = p.aim.range;
            float intended = Len(p.aim.x - p.me.x, p.aim.z - p.me.z);
            float rate = (p.me.range - p.me.spec.minimum) / p.me.spec.chargeTime;
            p.Adjust();
            Check(p.aim.range == range && (openingSeconds == 0 ? range == intended :
                range != intended && Math.Abs(range - intended) <= rate * .05f), "stable release timing " + skill);

            p.aiming = true;
            p.me.angle = p.aim.angle;
            int ticks = 0;
            while (!p.me.loading && ticks < GameRules.SubstepsPerSecond * 2)
            {
                p.Step(dt);
                ticks++;
            }
            Check(p.me.loading && Math.Abs((ticks - 1) * dt - openingSeconds) < 1.1f * dt,
                "opening delay after alignment " + skill);
            while (p.me.loading && ticks++ < GameRules.SubstepsPerSecond * 4) p.Step(dt);
            Check(p.game.shots.Count == 1 && Math.Abs(p.game.shots[0].total - range) <= rate * dt,
                "release within one simulation step " + skill);
            float followUp = openingSeconds > 0 && model != TankModel.Swift ? .15f : 0;
            Check(p.PlanShot() && p.chargeDelaySeconds == followUp, $"follow-up delay {model} {skill}");
        }

        private static void VerifyCombatStyles()
        {
            var balanced = Pilot(TankModel.Orion);
            var sniper = Pilot(TankModel.Orion, Personality.Sniper);
            var tactician = Pilot(TankModel.Orion, Personality.Tactician);
            var aggressor = Pilot(TankModel.Orion, Personality.Aggressor);
            Check(aggressor.ideal < balanced.ideal && balanced.ideal < tactician.ideal &&
                tactician.ideal < sniper.ideal, "close, mid-range, cover and long-range spacing");
            Check(sniper.PlanShot() && balanced.PlanShot() &&
                Math.Abs(sniper.noiseX) < Math.Abs(balanced.noiseX) && sniper.noiseX != 0,
                "Sniper reduces direct aiming error without eliminating it");
            sniper.enemy.vz = balanced.enemy.vz = 1;
            Check(sniper.Estimate(0, 0, 0, 0).z > balanced.Estimate(0, 0, 0, 0).z,
                "Sergeant Sniper leads a moving target further");
            tactician.me.cool = 1;
            tactician.Navigate();
            Check(tactician.Action == Task.Cover, "Tactician seeks cover early in the reload");
            tactician.me.cool = .6f;
            tactician.Navigate();
            Check(tactician.Action == Task.Flank, "Tactician leaves cover before the next shot");

            var rookie = Pilot(TankModel.Orion, Personality.Balanced, Difficulty.Recruit);
            rookie.me.hp = 30;
            rookie.wait = 0;
            rookie.game.supply = new Duel.Drop { kind = Duel.Bonus.Repair, eta = 0, x = rookie.me.x + 5 };
            rookie.Decide();
            Check(rookie.aiming, "a Recruit who ignores pickups does not wait for a repair");
        }

        private static void Main()
        {
            VerifyChargeTiming(Difficulty.Recruit, .8f);
            VerifyChargeTiming(Difficulty.Private, .5f);
            VerifyChargeTiming(Difficulty.Corporal, 0);
            VerifyChargeTiming(Difficulty.Recruit, .8f, TankModel.Swift);
            VerifyChargeTiming(Difficulty.Private, .5f, TankModel.Swift);
            VerifyCombatStyles();
            VerifyGroundSpeedLead();
            VerifyBankCorner();
            VerifyThreats();
            VerifySpreadClearance();
            VerifyFriendlyFire();
            VerifyAllySpeed(false);
            VerifyAllySpeed(true);
            VerifyClearance();
            VerifyEscapeRetry();
            var models = new[]{TankModel.Swift,TankModel.Kestrel,TankModel.Orion,TankModel.Bastion,TankModel.Titan};
            foreach (var model in models)
                VerifyBombEscape(model, EscapeObstacle.Ally);
            VerifyBombEscape(TankModel.Orion, EscapeObstacle.Opponent);
            VerifyBombEscape(TankModel.Orion, EscapeObstacle.DepartingAlly);
            VerifyBombEscape(TankModel.Orion, EscapeObstacle.Mine);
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
