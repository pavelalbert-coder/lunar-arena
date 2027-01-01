using Lunar.Simulation;
using Lunar.Transport;
using System;
using System.IO;
using System.Collections.Generic;
using static System.Math;

static class ImpactTests
{
    static readonly Spec[] specs = {Spec.Default(0), Spec.Default(1), Spec.Default(2)};
    static Duel Game(int type = 1, bool enabled = true)
    {
        var f = new Field { physics = enabled ? PhysicsLevel.Standard : PhysicsLevel.Off, gates = false, drops = false };
        var d = new Duel(type, 1, f, specs, 123);
        d.StartEvents(231);
        d.mines.Clear();
        d.tanks[0].x = d.tanks[0].angle = 0;
        return d;
    }

    static void Check(bool success, string label)
    {
        if (!success) throw new Exception(label);
        Console.WriteLine(label);
    }

    static void Hit(Duel d, float x = 0, float z = 0)
    {
        d.shots.Add(new Duel.Shell { x=x, z=z, owner=1, dx=1, total=1 });
        d.Tick(1f / 120);
    }

    static void Settle(Duel d)
    {
        for (int i=0; i<200; i++) d.Tick(1f / 120);
    }

    static float Distance(int type)
    {
        var d = Game(type);
        Hit(d);
        Settle(d);
        return d.tanks[0].x;
    }

    // Compare the accelerated path and point queries with a full scan.
    static void VerifyClearance()
    {
        var random = new Random(4103);
        for (int map = 0; map < 40; map++)
        {
            var field = Field.Generate(171 + map, 9 + map % 5, map % 3, 2, true);
            field.physics = PhysicsLevel.Standard;
            foreach (var cell in field.tiles)
            {
                if (cell.hp <= 0) continue;
                cell.x += (float)random.NextDouble() * 6 - 3;
                cell.z += (float)random.NextDouble() * 6 - 3;
                cell.RotateTo((float)(random.NextDouble() * 2 * PI));
                if (random.Next(4) == 0) cell.hp = 0;
            }

            foreach (float radius in new[] { .86f * .88f, .86f, 1f, 1.25f })
            {
                var weights = new float[field.w * field.h];
                field.MarkBlocked(weights, radius);
                for (int k = 0; k < weights.Length; k++)
                {
                    float x = 2 * (k % field.w) - field.w + 1;
                    float z = 2 * (k / field.w) - field.h + 1;
                    bool blocked = field.tiles.Exists(c => c.Solid && c.Distance2(x, z) < radius * radius);
                    bool inside = Abs(x) <= field.w - radius && Abs(z) <= field.h - radius;
                    if ((weights[k] < 0) != blocked || field.Clear(x, z, radius) != (inside && !blocked))
                        throw new Exception($"Clearance mismatch on map {map}, cell {k}, radius {radius}");
                }
            }
        }
        Check(true, "Navigation and collision clearance agree with exhaustive checks");
    }

    // Reproduce a stacked contact using only normal controls on a generated map.
    // The Orion reverses its aim next to two modules, or the other player
    // shoots with both tanks against the rim.
    static bool CanLeaveContact(int seed, PhysicsLevel level, bool rim = false)
    {
        const float dt = 1f / 120;
        var field = Field.Generate(seed, 9, rim ? 0 : 2, 0, false);
        field.physics = level;
        field.initialMines = 0;
        field.drops = field.gates = field.bombs = false;
        var game = new Duel(1,1,field,specs,seed);
        game.StartEvents(seed);
        game.StartSupplies();
        var a = game.tanks[0];
        var b = game.tanks[1];
        int stop = rim ? 1200 : 1440;
        for (int step=0; step<stop; step++)
        {
            int turn = !rim && step >= 840 && step < 984 ? 1 : 0;
            game.Drive(0, step < 720 ? 1 : 0, turn, !rim && step == 1080, dt);
            game.Drive(1, rim && step < 360 ? -1 : 0, 0, rim && step == 840, dt);
            game.Tick(dt);
        }

        float radius = .86f * a.spec.size;
        float dx = b.x - a.x, dz = b.z - a.z;
        bool clear = field.Clear(a.x, a.z, radius) && dx*dx + dz*dz >= 4*radius*radius;
        float start = a.z;
        // Turn 90 degrees to face along the obstacle and hold forward for two seconds.
        for (int step=0; step<72+240; step++)
        {
            game.Drive(0, step < 72 ? 0 : 1, step < 72 ? (rim ? -1 : 1) : 0, false, dt);
            game.Drive(1, 0, 0, false, dt);
            game.Tick(dt);
        }
        // Seed 12794 has a second wall only 0.17 units along the lane.
        bool passed = clear && a.z - start > .1f && a.fired + b.fired == 1;
        if (!passed) Console.WriteLine($"Contact seed {seed} clear={clear} travel={a.z-start}");
        return passed;
    }

    static void CheckContactChains()
    {
        bool free = CanLeaveContact(10818, PhysicsLevel.Standard);
        free &= CanLeaveContact(10600, PhysicsLevel.Simple);
        free &= CanLeaveContact(10818, PhysicsLevel.Strong);
        free &= CanLeaveContact(12794, PhysicsLevel.Chaos);
        free &= CanLeaveContact(10426, PhysicsLevel.Chaos, true);
        Check(free, "tank escapes stacked contacts along a free lane");

        var game = Game();
        game.field.Add(9,4,Field.Kind.Steel);
        var tank = game.tanks[0];
        tank.x = -1;
        tank.angle = (float)PI / 2;
        for (int step=0; step<240; step++) game.Drive(0,1,0,false,1f/120);
        Check(tank.x <= -.86f*tank.spec.size && tank.x > -1, "steel blocks forward drive");
    }

    static void Main()
    {
        VerifyClearance();
        CheckContactChains();
        float[] caps = {0, 3, 6, 8, 10};
        float previous = -1;
        foreach (PhysicsLevel level in Enum.GetValues(typeof(PhysicsLevel)))
        {
            var game = Game();
            game.field.physics = level;
            Hit(game);
            Settle(game);
            Check(game.tanks[0].x > previous && game.tanks[0].hp == 68, "shot power and unchanged damage " + level);
            previous = game.tanks[0].x;

            game = Game();
            game.field.physics = level;
            game.tanks[0].x = -10;
            game.field.Add(9,2, Field.Kind.Crate);
            var crate = game.field.tiles[0];
            float startZ = crate.Z;
            game.mines.Add(new Duel.Mine {x=crate.X, z=crate.Z, fuse=0});
            Settle(game);
            Check(crate.hp == 1 && crate.Z - startZ <= caps[(int)level] + .001f && !crate.Moving, "mine slide limit " + level);
            if (level == PhysicsLevel.Chaos)
                Check(crate.Z - startZ > 9.97f, "Chaos reaches five modules");

            game = Game(0);
            game.field.physics = level;
            game.tanks[0].spec = new Spec {hp=1000, mass=.1f};
            game.tanks[0].hp = game.tanks[0].spec.hp;
            for (int i=0; i<3; i++)
            {
                Hit(game,game.tanks[0].x);
                for (int j=0; j<12; j++) game.Tick(1f/120);
            }
            Settle(game);
            Check(Abs(game.tanks[0].x - caps[(int)level]) < .02, "shared slide budget " + level);
        }
        var d = Game(1, false);
        Hit(d);
        Settle(d);
        Check(d.tanks[0].hp < 100 && d.tanks[0].x == 0 && d.tanks[0].angle == 0, "classic shot");
        d.mines.Add(new Duel.Mine());
        Settle(d);
        Check(d.tanks[0].z == 0 && d.tanks[0].x == 0 && d.mines.Count == 0, "classic mine");
        float medium = Distance(1);
        Check(Abs(medium - 2) < .03 && Distance(0) > medium && Distance(2) < medium, "mass and central shot");
        d = Game();
        Hit(d,-.7f,.7f);
        Settle(d);
        Check(d.tanks[0].x > 0 && d.tanks[0].z < 0 && Abs(d.tanks[0].angle) > .1 && !d.tanks[0].Moving, "corner torque and friction");
        d = Game();
        d.mines.Add(new Duel.Mine());
        Settle(d);
        Check(Abs(d.tanks[0].z - 3) < .03, "mine throws tank");
        d = Game();
        d.mines.Add(new Duel.Mine {x=2.7f});
        Hit(d);
        Settle(d);
        Check(d.mines.Count == 0 && d.tanks[0].hp < 65, "slide triggers mine");
        d = Game();
        d.field.gates = true;
        d.gate = new Duel.Pair {x=2, u=-8};
        Hit(d);
        Settle(d);
        Check(d.gate == null && d.tanks[0].x == -8, "slide triggers teleport");
        d = Game();
        d.tanks[1].x = 2.7f;
        Hit(d);
        Settle(d);
        Check(d.tanks[1].x > 2.7f && d.tanks[1].hp == 100, "tank contact without damage");
        d = Game();
        d.tanks[0].x = -1;
        d.field.Add(9,4,Field.Kind.Steel);
        Hit(d,-1);
        Settle(d);
        Check(d.tanks[0].x <= -.82 && d.field.tiles[0].X == 1, "fixed steel");
        d = Game();
        d.tanks[0].x = -9;
        d.field.Add(9,4,Field.Kind.Concrete);
        d.field.Add(10,4,Field.Kind.Crate);
        d.field.Add(9,6,Field.Kind.Mud);
        Hit(d,0,.68f);
        Settle(d);
        var a = d.field.tiles[0];
        var b = d.field.tiles[1];
        Check(a.hp == 2 && b.hp == 1 && a.X > 1 && b.X > 3 && a.angle != b.angle, "independent damaged modules");
        Check(d.field.tiles[2].X == 1 && d.field.tiles[2].angle == 0, "mud stationary");

        var remote = Game();
        foreach (var c in d.field.tiles) remote.field.Add(c.i,c.j,c.kind);
        using (var stream = new MemoryStream())
        {
            LanFrame.Write(new BinaryWriter(stream),d,new List<LanFrame.Cue>());
            stream.Position = 0;
            LanFrame.Read(new BinaryReader(stream),remote,null);
            var copy = remote.field.tiles[0];
            Check(copy.X == a.X && copy.Z == a.Z && copy.angle == a.angle && copy.hp == a.hp &&
                  stream.Position == stream.Length, "LAN module pose");
        }

        d = Game();
        d.field.Add(9,4,Field.Kind.Concrete);
        a = d.field.tiles[0];
        a.x = 6;
        a.RotateTo((float)PI/4);
        var s = new Duel.Shell {x=-3, dx=1};
        Check(d.field.Clear(1,0,.86f) && !d.field.Clear(4,0,.86f) && d.field.Travel(s,12,null) &&
              Abs(s.x - (6-Sqrt(2))) < .001, "rotated collision and projectile");
        Hit(d,s.x);
        Hit(d,a.x);
        Hit(d,a.x);
        Check(!a.Solid, "destruction after moving");
        d = Game();
        d.tanks[0].x = 17;
        Hit(d,17);
        Settle(d);
        Check(d.tanks[0].x < 17.17f && d.tanks[0].x > 16, "rim rebound");
        d = Game();
        d.tanks[0].x = -9;
        d.field.Add(9,4,Field.Kind.Concrete);
        d.field.Add(8,4,Field.Kind.Steel);
        d.field.Add(10,4,Field.Kind.Steel);
        Hit(d,.6f,.7f);
        Settle(d);
        Check(Abs(d.field.tiles[0].X-1) < .001 && d.field.tiles[0].angle == 0, "rotation constrained between walls");
        d = Game();
        d.mines.Add(new Duel.Mine {x=-.3f});
        d.mines.Add(new Duel.Mine {x=-1.42f});
        Settle(d);
        Check(d.mines.Count == 0 && d.tanks[0].x > 2.7 && d.tanks[0].x <= 6.01, "chained mines");
        d = Game();
        d.tanks[0].x = 3.1f;
        d.field.Add(9,4,Field.Kind.Crate);
        Hit(d,0);
        Settle(d);
        Check(d.tanks[0].x > 3.7f && d.tanks[0].hp == 100, "sliding module pushes tank");
    }
}
