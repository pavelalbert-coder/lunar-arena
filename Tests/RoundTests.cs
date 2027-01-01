using Lunar.Bots;
using Lunar.Simulation;
using System;

internal static class RoundTests
{
    private static void Main()
    {
        var specs = new Spec[GameRules.ModelCount];
        for (int i = 0; i < specs.Length; i++) specs[i] = Spec.Default(i);
        CheckEscape(specs, .1f, 2);
        CheckEscape(specs, 1.5f, 0);
        CheckPortal(specs, false);
        CheckPortal(specs, true);
        CheckExitInBlast(specs);
        CheckPilotPortal(specs, PortalCase.Clear);
        CheckPilotPortal(specs, PortalCase.Blocked);
        CheckPilotPortal(specs, PortalCase.Bomb);
        CheckPilotPortal(specs, PortalCase.Landing);
        CheckPortalCrossing(specs);
        CheckBombVisibility(specs);
        CheckSupply(specs);
        CheckLanding(specs);
        CheckBlockedArena(specs);
        CheckHoldPosition(specs, cover: false);
        CheckHoldPosition(specs, cover: true);
        CheckLastShell(specs, Difficulty.Corporal);
        CheckLastShell(specs, Difficulty.Sergeant);
        CheckLastShell(specs, Difficulty.General);
        CheckLastShell(specs, Difficulty.General, close: true);
        CheckLastShell(specs, Difficulty.General, close: true, repair: true);
        CheckFinalMine(specs, armed: false);
        CheckFinalMine(specs, armed: true);
        CheckFirstBlast(specs, shellFirst: false);
        CheckFirstBlast(specs, shellFirst: true);
        CheckMineOnEscape(specs, armed: false);
        CheckMineOnEscape(specs, armed: true);
        CheckRepairDetour(specs, offCenter: false);
        CheckRepairDetour(specs, offCenter: true);
        Console.WriteLine("OK round resolution, portal transfer, supplies, hazard escape and repair detours");
    }

    // At full speed Orion needs more than 0.1 s of boost to clear a six-unit blast in 0.9 s.
    private static void CheckEscape(Spec[] specs, float boost, int expectedWinner)
    {
        var field = new Field { physics = PhysicsLevel.Standard, initialMines = 0, gates = false };
        var duel = new Duel((int)TankModel.Orion, (int)TankModel.Orion, field, specs, 42);
        duel.StartEvents(42);
        duel.StartSupplies();
        var tank = duel.tanks[0];
        tank.x = 1;
        tank.hp = 20;
        tank.v = tank.vx = tank.spec.forward;
        tank.boost = boost;
        tank.loader = duel.notice = .1f;
        duel.tanks[1].hp = 0;
        duel.bomb = new Duel.Bomb { x = 1, tiles = 3, eta = 0, remaining = .9f };
        duel.wait = 0;
        Action<int, float> escape = (id, dt) => duel.Drive(id, 1, 0, false, dt);
        for (int frame = 1; frame <= 180 && duel.winner < 0; frame++)
        {
            MatchEngine.Advance(duel, 1f / 60, escape);
            if (frame == 3 && (Math.Abs(tank.boost - (boost - .05f)) > .0001f ||
                Math.Abs(tank.loader - .05f) > .0001f || Math.Abs(duel.notice - .05f) > .0001f))
                throw new Exception("Active effects must count down once per simulation step");
            if (frame == 7 && (tank.loader != 0 || duel.notice != 0 || (boost == .1f && tank.boost != 0)))
                throw new Exception("Expired effect survived round resolution");
            if (duel.supply != null || duel.pickup != -1)
                throw new Exception("New supply during round resolution");
        }
        if (duel.bomb != null || duel.winner != expectedWinner || tank.hp != (expectedWinner == 2 ? 0 : 20))
            throw new Exception("Wrong bomb escape result with boost " + boost);
    }

    private static Duel Game(Spec[] specs, Field field, int seed = 42)
    {
        var duel = new Duel((int)TankModel.Orion, (int)TankModel.Orion, field, specs, seed);
        duel.StartEvents(seed);
        duel.StartSupplies();
        return duel;
    }

    private static void ResolveLastShot(Duel d, Difficulty skill, Duel.Shell shell)
    {
        var t = d.tanks[0];
        var pilot = new BotPilot(d, 0, (int)skill, (int)Personality.Balanced, 42, new BotPilot[2]);
        d.Drive(0, 0, 0, true, 1f / 120);
        if (!t.loading) throw new Exception("Expected a held charge before the final kill");
        d.shots.Add(shell);
        d.Hurt(d.tanks[1], d.tanks[1].hp, 0);
        Action<int, float> steer = (id, dt) => pilot.Step(dt);
        for (int i = 0; i < 300 && d.winner < 0; i++)
        {
            MatchEngine.Advance(d, 1f / 60, steer);
            if (t.fired != 0 || t.loading || t.held || t.charge != 0)
                throw new Exception("The survivor fired or retained a charge after the final kill");
        }
        if (d.winner < 0 || d.shots.Count != 0) throw new Exception("The last shot did not resolve");
    }

    // At 0.75 s Orion can dodge. At 0.4 s it must reverse for a repair to survive.
    private static void CheckLastShell(Spec[] specs, Difficulty skill, bool close = false, bool repair = false)
    {
        var d = Game(specs, new Field {physics = PhysicsLevel.Standard, initialMines = 0});
        var t = d.tanks[0];
        t.hp = 20;
        t.x = close ? -1.6f : -3;
        float distance = close ? 9.6f : 18;
        if (repair) d.supply = new Duel.Drop {x = -3, eta = 0, kind = Duel.Bonus.Repair};
        ResolveLastShot(d, skill, new Duel.Shell
        {
            owner = 1, x = t.x + distance, dx = -1, total = distance, left = distance
        });
        bool survives = close ? repair : skill >= Difficulty.Sergeant;
        if (d.winner != (survives ? 0 : 2) || d.pickup != (repair ? 0 : -1) ||
            (survives && !close && t.hp != 20) || (repair && (t.hp != 10 || t.x >= -1.6f)))
            throw new Exception($"Last shell survival failed for {skill}, close={close}, repair={repair}");
    }

    private static void CheckFinalMine(Spec[] specs, bool armed)
    {
        var d = Game(specs, new Field {physics = PhysicsLevel.Standard, initialMines = 0});
        var t = d.tanks[0];
        t.x = 0;
        t.hp = 20;
        d.tanks[1].hp = 0;
        d.mines.Add(new Duel.Mine {x = -1.98f, fuse = armed ? .15f : -1});
        var pilot = new BotPilot(d, 0, (int)Difficulty.Corporal, (int)Personality.Balanced, 42, new BotPilot[2]);
        Action<int, float> steer = (id, dt) => pilot.Step(dt);
        for (int i = 0; i < 60 && d.winner < 0; i++)
            MatchEngine.Advance(d, 1f / 60, steer);
        if (d.winner != 0 || t.hp != 20 || (armed ? t.x <= .02f : t.x != 0))
            throw new Exception($"Survivor must only dodge an active mine, armed={armed}");
    }

    // The straight escape misses the pressure trigger but enters a primed mine's blast.
    private static void CheckMineOnEscape(Spec[] specs, bool armed)
    {
        var d = Game(specs, new Field {physics = PhysicsLevel.Standard, initialMines = 0});
        var t = d.tanks[0];
        t.x = 4.5f;
        d.bomb = new Duel.Bomb {x = 1, tiles = 3};
        d.mines.Add(new Duel.Mine {x = 6.1f, z = 1.25f, fuse = armed ? ExplosionRules.ChainDelay : -1});
        var pilot = new BotPilot(d, 0, (int)Difficulty.Sergeant, (int)Personality.Balanced, 42, new BotPilot[2]);
        Action<int, float> steer = (id, dt) => { if (id == 0) pilot.Step(dt); };
        for (int i = 0; i < 10; i++) MatchEngine.Advance(d, 1f / 60, steer);
        if (t.hp != t.spec.hp || d.mines.Count != (armed ? 0 : 1) || (!armed && t.x <= 4.5f))
            throw new Exception($"Wrong escape past a mine, armed={armed}, HP={t.hp}, X={t.x}");
    }

    private static void CheckRepairDetour(Spec[] specs, bool offCenter)
    {
        var d = Game(specs, new Field {physics = PhysicsLevel.Standard, initialMines = 0});
        var t = d.tanks[0];
        t.x = -1;
        t.z = offCenter ? .2f : 0;
        t.hp = 35;
        d.supply = new Duel.Drop {x = 3, eta = 0, kind = Duel.Bonus.Repair};
        // Both centers are clear. In the second case only the tank's actual approach clips the corner.
        d.field.Add(9, 5, Field.Kind.Concrete);
        var block = d.field.tiles[0];
        block.x = 0;
        block.z = offCenter ? 2.3f : 2.1f;
        block.RotateTo((float)Math.PI / 4);
        var pilot = new BotPilot(d, 0, (int)Difficulty.Sergeant, (int)Personality.Balanced, 42, new BotPilot[2]);
        Action<int, float> steer = (id, dt) => { if (id == 0) pilot.Step(dt); };
        for (int i = 0; i < 240 && d.supply != null; i++) MatchEngine.Advance(d, 1f / 60, steer);
        if (d.pickup != 0 || t.hp != 55 || d.supply != null)
            throw new Exception($"Failed to reach repair around concrete, offCenter={offCenter}, HP={t.hp}, X={t.x}");
    }

    private static void CheckFirstBlast(Spec[] specs, bool shellFirst)
    {
        var d = Game(specs, new Field {physics = PhysicsLevel.Standard, initialMines = 0});
        d.tanks[0].x = 0;
        d.tanks[1].hp = 0;
        d.bomb = new Duel.Bomb {z = 1.8f, eta = 0, remaining = shellFirst ? .8f : .2f};
        d.shots.Add(new Duel.Shell {owner = 1, x = -13, dx = 1, left = 12, total = 12});
        var pilot = new BotPilot(d, 0, (int)Difficulty.Sergeant, (int)Personality.Balanced, 42, new BotPilot[2]);
        pilot.Step(1f / 120);
        if (pilot.Action != BotPilot.Task.Evade || pilot.Dodges != (shellFirst ? 1 : 0))
            throw new Exception($"Survivor missed the first blast, shellFirst={shellFirst}");
    }

    private static void CheckHoldPosition(Spec[] specs, bool cover)
    {
        var field = new Field {physics = PhysicsLevel.Standard, initialMines = 0};
        if (cover) field.Add(9, 4, Field.Kind.Steel);
        var d = Game(specs, field);
        var t = d.tanks[0];
        t.x = .9f;
        t.z = cover ? 1.9f : 6;
        float x = t.x, z = t.z, angle = t.angle;
        // The shot ends near a steel corner or far from the only survivor.
        ResolveLastShot(d, Difficulty.General, new Duel.Shell
        {
            owner = 1, x = -15, z = .3f, dx = 1, total = 14.95f, left = 14.95f
        });
        if (d.winner != 0 || t.hp != t.spec.hp || t.x != x || t.z != z || t.angle != angle)
            throw new Exception($"A safe survivor should stay still, cover={cover}");
    }

    private static void CheckPortal(Spec[] specs, bool blockExit)
    {
        var d = Game(specs, new Field {initialMines = 0});
        d.gate = new Duel.Pair {x = -7, u = 7};
        d.tanks[0].x = -7;
        int arrivals = 0;
        d.effect = (kind, x, z, id) => { if (kind == "arrival") arrivals++; };
        d.Tick(.01f);
        if (d.gate.user != 0) throw new Exception("Portal fixture did not start");
        d.tanks[1].hp = 0;
        if (blockExit) d.field.Add(12, 4, Field.Kind.Crate);
        d.Tick(.1f);
        if (d.winner >= 0) throw new Exception("Round ended during transfer");
        d.Tick(.21f);
        if (d.winner != 0 || d.gate != null || arrivals != 1 || d.tanks[0].x != (blockExit ? -7 : 7))
            throw new Exception("Incomplete or unsafe final transfer");
    }

    private enum PortalCase { Clear, Blocked, Bomb, Landing }

    private static void CheckPilotPortal(Spec[] specs, PortalCase scenario)
    {
        var d = Game(specs, new Field { physics=PhysicsLevel.Standard, initialMines=0, drops=false });
        d.gate = new Duel.Pair { x=-9, u=5 };
        d.field.Add(9,4,Field.Kind.Steel);
        if (scenario == PortalCase.Blocked)
        {
            d.field.Add(11,5,Field.Kind.Concrete);
            d.field.At(11,5).z = 0; // Displaced onto the exit, away from its original grid cell.
        }
        if (scenario == PortalCase.Bomb) d.bomb = new Duel.Bomb { x=5, z=4, tiles=3, eta=0, remaining=1.5f };
        // The large radius becomes visible after the pilot has already committed to the portal.
        if (scenario == PortalCase.Landing) d.bomb = new Duel.Bomb { x=5, z=6, tiles=3, eta=.75f };
        var t = d.tanks[0];
        t.cool = 1.2f;
        var pilot = new BotPilot(d, 0, (int)Difficulty.Sergeant, (int)Personality.Balanced, 42, new BotPilot[2]);
        int warps = 0;
        d.effect = (kind,x,z,id) =>
        {
            if (kind != "warp") return;
            if (d.bomb != null) throw new Exception("Incidental portal crossing into a live blast");
            warps++;
        };
        for (int i=0; i<5*120 && d.gate!=null; i++)
        {
            pilot.Step(1f/120);
            if (scenario == PortalCase.Blocked && (pilot.Action==BotPilot.Task.Portal || (t.x+9)*(t.x+9)+t.z*t.z < .81f))
                throw new Exception("Pilot waited at a portal with an obstructed exit");
            if (scenario == PortalCase.Landing && i == 0 && pilot.Action != BotPilot.Task.Portal)
                throw new Exception("Pilot anticipated the large blast before landing");
            d.Tick(1f/120);
        }
        if (t.hp != t.spec.hp || (scenario == PortalCase.Clear && (warps!=1 || t.x!=5)))
            throw new Exception("Pilot failed a safe transfer or took avoidable damage");
    }

    private static void CheckPortalCrossing(Spec[] specs)
    {
        var d = Game(specs, new Field { initialMines=0 });
        var t = d.tanks[0];
        var route = new BotRoute(d.field);
        // A shortcut through the second endpoint must also check the opposite exit.
        d.gate = new Duel.Pair { x=5, u=-9 };
        if (!route.Safe(d,t,-7,0)) throw new Exception("Safe portal blocked a shortcut");
        d.mines.Add(new Duel.Mine { x=5 });
        if (route.Safe(d,t,-7,0)) throw new Exception("Shortcut ignored a mined exit");
        d.mines.Clear();
        d.tanks[1].x = 5;
        if (route.Safe(d,t,-7,0)) throw new Exception("Shortcut ignored an occupied exit");
    }

    private static void CheckBombVisibility(Spec[] specs)
    {
        // At four units only a revealed small bomb is safe. At six only a revealed large bomb is dangerous.
        foreach (int tiles in new[]{1,2,3})
        foreach (bool falling in new[]{true,false})
        foreach (int distance in new[]{4,6})
        {
            var d = Game(specs, new Field { initialMines=0 });
            d.bomb = new Duel.Bomb { x=1, tiles=tiles, eta=falling ? 1 : 0 };
            bool danger = distance <= (falling ? 4 : 2*tiles);
            var squad = new BotPilot[2];
            var pilot = squad[0] = new BotPilot(d, 0, (int)Difficulty.Sergeant, (int)Personality.Balanced, 42, squad);
            var t = d.tanks[0];
            var route = new BotRoute(d.field);
            float x = 1-distance;
            t.x = x-2;
            route.Build(d,t,squad,1);
            if ((route.Cost(route.Cell(x,0)) > 2) != danger || route.Safe(d,t,x,0) == danger)
                throw new Exception("Route used the wrong visible bomb radius");
            t.x = -14;
            d.gate = new Duel.Pair { x=-9, u=1+distance };
            if (route.Safe(d,t,-7,0) == danger) throw new Exception("Portal used the wrong visible bomb radius");
            d.gate = null;
            t.x = x;
            pilot.Step(1f/120);
            if ((pilot.Action==BotPilot.Task.Evade) != danger)
                throw new Exception($"Escape used the wrong bomb radius, tiles={tiles}, falling={falling}, distance={distance}");
        }
    }

    private static void CheckSupply(Spec[] specs)
    {
        var d = Game(specs, new Field {initialMines = 0});
        d.tanks[1].hp = 0;
        d.tanks[0].hp = 20;
        d.tanks[0].x = 1;
        d.gateClock = d.wait = 0;
        d.bomb = new Duel.Bomb {x = 3, eta = 0, remaining = .4f};
        d.supply = new Duel.Drop {x = 1, eta = .12f, kind = Duel.Bonus.Repair};
        d.Tick(.1f);
        if (d.gate != null || d.supply == null || d.supply.eta >= .1f || d.tanks[0].hp != 20)
            throw new Exception("Unexpected gate or frozen drop");
        d.Tick(.1f);
        if (d.pickup != 0 || d.supply != null || d.tanks[0].hp != 40)
            throw new Exception("Survivor missed the falling repair");
        d.Tick(.21f);
        if (d.winner != 0 || d.tanks[0].hp != 20) throw new Exception("Repair did not affect survival");

        d = Game(specs, new Field {initialMines = 0});
        d.tanks[1].hp = 0;
        d.supply = new Duel.Drop {x = 1};
        d.Tick(.01f);
        if (d.winner != 0) throw new Exception("A delivery alone delayed the result");

        d = Game(specs, new Field {initialMines = 0});
        d.tanks[1].hp = 0;
        d.bomb = new Duel.Bomb {x = 5, eta = 0, remaining = 1};
        d.supply = new Duel.Drop {x = 1, eta = 0, life = .05f};
        d.Tick(.1f);
        if (d.supply != null || d.pickup != -1) throw new Exception("Ground supply failed to expire");
    }

    private static void CheckExitInBlast(Spec[] specs)
    {
        var d = Game(specs, new Field {initialMines = 0});
        d.gate = new Duel.Pair {x = -7, u = 7};
        d.tanks[0].x = -7;
        d.bomb = new Duel.Bomb {x = 3, tiles = 3, eta = 0, remaining = .5f};
        d.Tick(.01f);
        d.tanks[1].hp = 0;
        d.Tick(.31f);
        if (d.tanks[0].x != 7 || d.gate != null || d.winner >= 0)
            throw new Exception("A bomb must not block an otherwise open exit");
        d.Tick(.2f);
        if (d.tanks[0].hp != 80) throw new Exception("Transfer granted blast immunity");
    }

    private static void CheckBlockedArena(Spec[] specs)
    {
        var field = new Field {initialMines = 0};
        var d = Game(specs, field);
        for (int i = 1; i < field.w - 1; i++)
            for (int j = 1; j < field.h - 1; j++)
                field.Add(i, j, Field.Kind.Steel);
        d.supply = new Duel.Drop {x = 1, eta = .01f};
        d.effect = (kind, x, z, id) =>
        {
            if (kind == "land") throw new Exception("False landing cue");
        };
        d.Tick(.02f);
        if (d.supply != null || d.wait <= 0) throw new Exception("No safe supply fallback");
    }

    private static void CheckLanding(Spec[] specs)
    {
        var field = new Field {physics = PhysicsLevel.Strong, initialMines = 0};
        field.Add(7, 4, Field.Kind.Crate);
        var d = Game(specs, field, 7);
        d.mines.Add(new Duel.Mine {x = -5});
        d.wait = 0;
        const float step = 1f / 120;
        d.Tick(step);
        var drop = d.supply;
        if (drop == null || drop.x != 1 || drop.z != 0) throw new Exception("Delivery fixture changed");
        var kind = drop.kind;
        d.shots.Add(new Duel.Shell {owner = 0, x = -14, dx = 1, total = 7, left = 7});
        int landings = 0;
        d.effect = (code, x, z, id) =>
        {
            if (code != "land") return;
            landings++;
            if (x != drop.x || z != drop.z || id != (int)kind) throw new Exception("Wrong landing cue");
        };
        for (int i = 0; i < 370; i++) d.Tick(step);
        if (landings != 1 || d.supply != drop || drop.kind != kind || field.Clear(1, 0, .94f) ||
            !field.Clear(drop.x, drop.z, .94f) || Math.Abs(drop.x - 1) + Math.Abs(drop.z) != 2)
            throw new Exception("A moving crate blocked the landing or the nearest free site was skipped");
        d.tanks[0].x = drop.x;
        d.tanks[0].z = drop.z;
        d.Tick(step);
        if (d.pickup != 0 || d.supply != null) throw new Exception("Relocated supply cannot be collected");
    }
}
