using Lunar.Simulation;
using System;

internal static class ShotTests
{
    private const float Step = 1f / 120;
    private static readonly Spec[] Specs = {Spec.Default(0), Spec.Default(1)};

    private static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        Console.WriteLine("OK " + description);
    }

    private static Duel Game(Field field, int seed = 294)
    {
        field.bombs = field.gates = field.drops = false;
        field.mines = true;
        var d = new Duel(new[]{1, 1, 1}, 2, field, Specs, seed);
        d.StartEvents(seed);
        return d;
    }

    private static Duel.Shell Shot(int owner, float x, float left) =>
        new Duel.Shell {owner = owner, x = x, dx = 1, total = 5, left = left};

    private static void Race(bool reverse, bool split)
    {
        var d = Game(new Field {physics = PhysicsLevel.Standard, initialMines = 0});
        d.mines.Add(new Duel.Mine {x = 1});
        d.mines.Add(new Duel.Mine {x = 2.77f});
        var a = d.tanks[0];
        var b = d.tanks[1];
        var target = d.tanks[2];
        a.x = -6.55f;
        a.z = b.x = b.angle = 0;
        b.z = -6.55f;
        target.x = 4.5f;
        target.hp = 10;
        // A fires one tick earlier. Both shells run out of range in the same 120 Hz step.
        for (int i = 0; i < 22; i++)
        {
            d.Drive(0, 0, 0, i < 20, Step);
            d.Drive(1, 0, 0, i > 0 && i <= 20, Step);
            d.Tick(Step);
        }
        float travel = a.spec.shellSpeed * Step;
        while (d.shots.Count == 2 && d.shots[0].left > travel) d.Tick(Step);
        Check(d.shots.Count == 2 && d.shots[0].left < travel / 2 &&
            d.shots[1].left > travel / 2 && d.shots[1].left <= travel, "distinct times in one step");
        if (reverse) d.shots.Reverse();
        if (split)
        {
            d.Tick(Step / 2);
            d.Tick(Step / 2);
        }
        else d.Tick(Step);
        for (int i = 0; i < 35 && d.winner < 0; i++) d.Tick(Step);
        Check(target.killer == 0 && a.points == 85 && b.points == 0,
            $"first blast owns the chain, reverse={reverse}, split={split}");
    }

    private static void Obstacle(bool reverse, PhysicsLevel level)
    {
        var field = new Field {physics = level, initialMines = 0};
        field.Add(9, 4, Field.Kind.Fiber);
        var d = Game(field);
        d.shots.Add(Shot(0, -.05f, 5));
        d.shots.Add(Shot(1, -.15f, 5));
        if (reverse) d.shots.Reverse();
        d.Tick(Step);
        Check(d.shots.Count == 1 && d.shots[0].owner == 1 && Math.Abs(d.shots[0].x - .05f) < .00001f,
            $"later shell passes the destroyed wall exactly once, reverse={reverse}, physics={level}");
    }

    private static void Generated(int seed, int charge, int hz, float x, float z, int expected)
    {
        var field = Field.Generate(seed, 9, 0, 0, false);
        field.physics = PhysicsLevel.Standard;
        field.initialMines = 5;
        var d = Game(field, seed);
        var mine = d.mines.Find(m => Math.Abs(m.x - x) < .0001f && m.z == z);
        int frame = 0;
        Action<int, float> control = (i, dt) => d.Drive(i, 0, 0, i < 2 && frame < charge * hz / 120, dt);
        for (; frame < hz * 2 && d.winner < 0; frame++)
            MatchEngine.Advance(d, 1f / hz, control);
        Check(mine != null && mine.source == expected, $"mine owner on map {seed} at {hz} Hz, charge {charge}");
    }

    private static void Tie(bool reverse)
    {
        var d = Game(new Field {initialMines = 0});
        var mine = new Duel.Mine {x = 1};
        d.mines.Add(mine);
        d.shots.Add(Shot(0, -.1f, .1f));
        d.shots.Add(Shot(1, -.1f, .1f));
        if (reverse) d.shots.Reverse();
        d.Tick(Step);
        Check(mine.source == 0, "exact tie uses stable player order");
    }

    private static void Ricochet(bool reverse)
    {
        var field = new Field {physics = PhysicsLevel.Standard, initialMines = 0};
        field.Add(7, 4, Field.Kind.Steel);
        field.Add(9, 4, Field.Kind.Fiber);
        var d = Game(field);
        var bank = Shot(0, -.5f, 5);
        var direct = Shot(1, 4.75f, 5);
        bank.dx = direct.dx = -1;
        // The bank shot travels 1.5 + 2 units. The other shot destroys the wall after 2.75.
        d.shots.Add(bank);
        d.shots.Add(direct);
        d.shots.Add(Shot(2, 6, 5));
        if (reverse) d.shots.Reverse();
        int bounces = 0, blasts = 0;
        d.effect = (kind, x, z, id) =>
        {
            if (kind == "bounce") bounces++;
            if (kind == "blast") blasts++;
        };
        d.Tick(.17f);
        Check(d.shots.Count == 2 && d.shots.Contains(bank) && bank.bounced && bounces == 1 && blasts == 1 &&
            Math.Abs(bank.x - .58f) < .0001f && Math.Abs(d.shots.Find(s => s.owner == 2).x - 10.08f) < .0001f,
            "retrace after earlier impact preserves one ricochet and one step per shell");
    }

    private static void TimedMine()
    {
        var field = new Field {physics = PhysicsLevel.Standard, initialMines = 0};
        field.Add(9, 4, Field.Kind.Fiber);
        var d = Game(field);
        d.mines.Add(new Duel.Mine {x = -1, fuse = .002f});
        d.shots.Add(Shot(0, -.15f, 5));
        d.Tick(Step);
        Check(d.mines.Count == 0 && d.shots.Count == 1 && d.shots[0].x > 0,
            "earlier mine removes wall before shell arrives");
    }

    private static void Advance(Duel d, bool split)
    {
        if (split) d.Tick(.003f);
        d.Tick(split ? Step - .003f : Step);
    }

    private static void BombRace(bool split)
    {
        var field = new Field {physics = PhysicsLevel.Standard, initialMines = 0};
        field.Add(9, 4, Field.Kind.Fiber);
        var d = Game(field);
        field.bombs = true;
        d.bomb = new Duel.Bomb {x = -1, eta = 0, remaining = .002f};
        d.shots.Add(Shot(0, -.15f, 5));
        Advance(d, split);
        Check(d.bomb == null && field.At(9, 4).hp == 0 && d.shots.Count == 1 &&
            Math.Abs(d.shots[0].x - .05f) < .00001f, "2 ms bomb clears wall before 6.25 ms shot, split=" + split);

        d = Game(new Field {physics = PhysicsLevel.Standard, initialMines = 0});
        d.field.bombs = true;
        d.bomb = new Duel.Bomb {x = -1, eta = 0, remaining = .002f};
        d.mines.Add(new Duel.Mine {x = 1});
        d.tanks[2].x = 2.6f;
        d.tanks[2].hp = 10;
        d.shots.Add(Shot(0, -.15f, .15f));
        Advance(d, split);
        Check(d.bomb == null && d.shots.Count == 0 && d.mines.Count == 0 && d.tanks[2].hp == 0 &&
            d.tanks[2].killer == ExplosionRules.BombSource && d.tanks[0].points == 0,
            "later shot cannot steal an earlier bomb's chain, split=" + split);
    }

    private static void FuseRace(bool reverse, bool split, bool tie)
    {
        var d = Game(new Field {initialMines = 0});
        d.tanks[2].x = 0;
        d.tanks[2].hp = 10;
        d.mines.Add(new Duel.Mine {x = -1, fuse = .002f, source = 0});
        d.mines.Add(new Duel.Mine {x = 1, fuse = tie ? .002f : .006f, source = 1});
        if (reverse) d.mines.Reverse();
        Advance(d, split);
        Check(d.mines.Count == 0 && d.tanks[2].killer == 0 && d.tanks[0].points == 85 && d.tanks[1].points == 0,
            $"mine credit follows deadline then position, reverse={reverse}, split={split}, tie={tie}");
    }

    private static void ChainTiming(bool split)
    {
        var d = Game(new Field {initialMines = 0});
        d.field.bombs = true;
        d.bomb = new Duel.Bomb {x = -1, eta = .001f, remaining = .001f};
        d.mines.Add(new Duel.Mine {x = 1});
        d.mines.Add(new Duel.Mine {x = 6, fuse = .02f});
        Advance(d, split);
        Check(d.bomb == null && d.mines.Count == 2 &&
            Math.Abs(d.mines[0].fuse - (ExplosionRules.ChainDelay + .002f - Step)) < .000001f &&
            Math.Abs(d.mines[1].fuse - (.02f - Step)) < .000001f,
            "new chains start at detonation, existing fuses count down once, split=" + split);
    }

    private static void BlastTie()
    {
        var d = Game(new Field {initialMines = 0});
        d.field.bombs = true;
        float time = .125f / d.tanks[0].spec.shellSpeed;
        d.mines.Add(new Duel.Mine {x = 4, fuse = time});
        d.bomb = new Duel.Bomb {x = -4, eta = 0, remaining = time};
        d.shots.Add(Shot(0, -.125f, .125f));
        string order = "";
        d.effect = (kind, x, z, id) =>
        {
            if (kind == ExplosionRules.Cue) order += id == ExplosionRules.MineCode ? "M" : "B";
            if (kind == "blast") order += "S";
        };
        d.Tick(Step);
        Check(order == "MBS", "exact tie resolves mine, bomb and shell in that order");
    }

    private static void SteelCover(PhysicsLevel level, bool protectedTank)
    {
        var field = new Field {physics = level, initialMines = 0};
        if (protectedTank) field.Add(9, 4, Field.Kind.Steel);
        var d = Game(field);
        var target = d.tanks[2];
        target.x = .9f;
        target.z = 1.9f;
        var shell = Shot(0, -.2f, .15f);
        shell.z = .3f;
        shell.bounced = true;
        d.shots.Add(shell);
        d.Tick(Step);
        bool unharmed = target.hp == target.spec.hp && target.limp == 0 &&
            target.x == .9f && target.z == 1.9f;
        var shooter = d.tanks[0];
        Check(unharmed == protectedTank && shooter.hits == (protectedTank ? 0 : 1) &&
            shooter.bankHits == shooter.hits && shooter.points == target.spec.hp - target.hp + 25 * shooter.bankHits,
            $"steel corner blocks damage, impulse and ricochet credit, cover={protectedTank}, physics={level}");
    }

    private static void Main()
    {
        foreach (PhysicsLevel level in Enum.GetValues(typeof(PhysicsLevel)))
        {
            SteelCover(level, true);
            SteelCover(level, false);
        }
        TimedMine();
        BlastTie();
        foreach (bool split in new[]{false, true})
        {
            BombRace(split);
            ChainTiming(split);
            foreach (bool reversed in new[]{false, true})
            {
                FuseRace(reversed, split, false);
                FuseRace(reversed, split, true);
            }
        }
        foreach (bool reverse in new[]{false, true})
        {
            Race(reverse, false);
            Race(reverse, true);
            Obstacle(reverse, PhysicsLevel.Off);
            Obstacle(reverse, PhysicsLevel.Standard);
            Tie(reverse);
            Ricochet(reverse);
        }
        foreach (int hz in new[]{120, 144, 240})
        {
            Generated(532, 15, hz, -7, -.25f, 1);
            Generated(3294, 5, hz, -9, 0, 0);
            if (hz == 144) continue; // These charge lengths do not align with 144 Hz frames.
            Generated(4322, 27, hz, -5.25f, 0, 0);
            Generated(4322, 38, hz, -3.48f, 0, 0);
        }
    }
}
