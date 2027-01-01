using Lunar.Bots;
using Lunar.Simulation;
using System;
using static Lunar.Simulation.Field.Kind;

class Tests
{
    private static void Check(bool ok, string s)
    {
        if (!ok)
            throw new Exception(s);
        Console.WriteLine("OK " + s);
    }

    private static Spec[] specs = {Spec.Default(0), Spec.Default(1), Spec.Default(2)};
    private static Duel New(Field f = null) => new Duel(1, 2, f ?? new Field(), specs, 77);
    private static Duel.Shell Shot(float x, float z, float dx, float dz, float d) => new Duel.Shell{x = x, z = z, dx = dx, dz = dz, total = d, left = d};
    private static void VerifyPickupTies()
    {
        var d = new Duel(new[]{1,1,1,1}, 2, new Field(), specs, 42);
        // The first seat is in range but farther away. The other three are equally close.
        d.tanks[0].x = 1.1f;
        d.tanks[1].x = -1;
        d.tanks[2].x = 1;
        d.tanks[3].x = 0;
        foreach (var t in d.tanks) t.z = 0;
        d.tanks[3].z = 1;
        var count = new int[4];
        for (int i = 0; i < 3000; i++)
        {
            d.supply = new Duel.Drop { eta = 0, kind = Duel.Bonus.Engine };
            d.Tick(1f / 120);
            count[d.pickup]++;
        }
        Check(count[0] == 0 && Array.TrueForAll(new[]{count[1],count[2],count[3]}, n => n > 900 && n < 1100),
            "three equally close tanks share pickups fairly");
        d.tanks[0].hp--;
        d.supply = new Duel.Drop { eta = 0, kind = Duel.Bonus.Repair };
        d.Tick(1f / 120);
        Check(d.pickup == 0, "nearer full-health tanks do not compete for repairs");
    }

    private static void VerifyEvents()
    {
        var settings = new Field();
        int[] counts = {0, 2, 4, 5};
        for (int i = 0; i < counts.Length; i++)
        {
            settings.ConfigureMines(i);
            Check(settings.initialMines == counts[i] && settings.mines == (i > 0), "mine setting " + i);
        }
        int belts = 0;
        for (int n = 0; n < 1000; n++)
        {
            var g = New(Field.Generate(n));
            g.StartEvents(n);
            if (g.mines.Count < 2 || g.mines.Count > 4 || !g.SafeRoute())
                throw new Exception("layout " + n);
            if (g.mines.Count == 4)
                belts++;
            int previousMines = g.mines.Count;
            for (int t = 0; t < 120; t++)
            {
                g.Tick(1);
                if (g.mines.Count > previousMines)
                    throw new Exception("mine spawned during play");
                previousMines = g.mines.Count;
                if (g.gate != null)
                {
                    var a = g.gate;
                    if (!g.field.Clear(a.x, a.z, 1.3f) || !g.field.Clear(a.u, a.v, 1.3f))
                        throw new Exception("unsafe gate");
                    foreach (var m in g.mines)
                        if (Math.Pow(m.x - a.x, 2) + Math.Pow(m.z - a.z, 2) < 2.7 || Math.Pow(m.x - a.u, 2) + Math.Pow(m.z - a.v, 2) < 2.7)
                            throw new Exception("overlap");
                }
            }

            if (!g.SafeRoute())
                throw new Exception("supply route");
        }

        Check(belts > 0 && belts < 1000, "1000 maps with safe paths and 120 s of events each, belts " + belts);
        for (int i = 0; i < 3; i++)
        {
            var g = new Duel(i, 2, new Field(), specs, 77);
            g.StartEvents(22);
            g.mines.Clear();
            g.mines.Add(new Duel.Mine{x = g.tanks[0].x, z = g.tanks[0].z});
            g.Tick(.01f);
            Check(g.tanks[0].hp == specs[i].hp * 4 / 5, "mine 20% " + Duel.Names[i]);
        }

        var d = New();
        d.StartEvents(2);
        d.mines.Clear();
        d.mines.Add(new Duel.Mine{x = 0});
        d.mines.Add(new Duel.Mine{x = 1.8f});
        d.tanks[0].x = 0;
        d.Tick(.01f);
        Check(d.tanks[0].hp == 80 && d.mines.Count == 1 && d.holes.Count == 1, "contact damage and pit");
        d.Tick(.14f);
        Check(d.mines.Count == 1, "chain delay");
        d.Tick(.011f);
        Check(d.tanks[0].hp == 60 && d.mines.Count == 0, "chain damage");
        d = New();
        d.StartEvents(3);
        d.mines.Clear();
        d.mines.Add(new Duel.Mine{x = 0});
        d.shots.Add(Shot(-3, 0, 1, 0, 3));
        d.Tick(.15f);
        Check(d.mines.Count == 0, "artillery destroys mine");
        d.field.Add(9, 4, Steel);
        Check(d.Shield(-.45f, .68f, .39f, 1.23f), "steel corner shield");
        d.mines.Add(new Duel.Mine{x = -.45f, z = .68f, fuse = 0});
        d.mines.Add(new Duel.Mine{x = .39f, z = 1.23f});
        d.Tick(.01f);
        Check(d.mines.Count == 1 && d.mines[0].fuse < 0, "steel blocks chain");
        d = New();
        d.StartEvents(1);
        d.mines.Clear();
        d.field.bombs = true;
        d.bombClock = 0;
        d.Tick(.01f);
        Check(d.bomb != null && d.mines.Count == 0, "bomb inbound");
        d.Tick(3);
        Check(d.bomb.remaining == 3 && d.bomb.eta == 0, "three seconds from landing");
        d.Tick(3);
        Check(d.bomb == null && d.holes.Count == 1, "bomb detonates");
        int debris = 0;
        d.effect = (kind, px, pz, owner) => { if (kind == "debris") debris++; };
        d.field.Add(9, 4, Concrete);
        d.field.Add(8, 5, Fiber);
        d.field.Add(8, 3, Crate);
        d.mines.Add(new Duel.Mine{x = -1, fuse = 0});
        d.Tick(.01f);
        Check(d.field.At(9, 4).hp == 2 && d.field.At(8, 5).hp == 0 && d.field.At(8, 3).hp == 1, "mine structural damage");
        Check(debris == 1, "mine signals each destroyed obstacle once");
        d.effect = null;
        for (int i = 0; i < 2; i++)
        {
            d = New();
            d.StartEvents(1);
            d.mines.Clear();
            d.gate = new Duel.Pair{x = -7, u = 7};
            var t = d.tanks[i];
            t.x = i == 0 ? -7 : 7;
            t.v = 3;
            t.angle = 1.7f;
            t.loading = true;
            t.charge = .9f;
            d.Tick(.01f);
            d.Drive(i, 0, 0, false, .12f);
            d.Tick(.31f);
            Check(d.gate == null && t.x == (i == 0 ? 7 : -7) && t.v == 3 && t.angle == 1.7f && t.charge == .9f, "transfer " + i);
        }

        d = New();
        d.StartEvents(55);
        d.gateClock = 0;
        d.Tick(.01f);
        Check(d.gate != null, "pair generated");
        d.Tick(15);
        Check(d.gate == null, "expiry");
        d.gate = new Duel.Pair{x = -7, u = 7};
        d.tanks[0].x = -7;
        d.tanks[1].x = 7;
        d.Tick(.1f);
        Check(d.gate.user < 0, "occupied exits blocked");
    }

    private static Duel BombGame(PhysicsLevel physics = PhysicsLevel.Off)
    {
        var d = New(new Field { physics = physics, initialMines = 0, drops = false, gates = false });
        d.StartEvents(88);
        d.bomb = new Duel.Bomb { eta = 0, remaining = .001f };
        return d;
    }

    private static void VerifyBombs()
    {
        for (int scenario = 0; scenario < 3; scenario++)
        {
            var duel = BombGame();
            var tank = duel.tanks[0];
            tank.x = tank.z = tank.angle = 0;
            tank.hp = 1;
            tank.loading = tank.held = true;
            tank.charge = .3f;
            duel.tanks[1].hp = 0;
            duel.bomb = new Duel.Bomb { eta = 0, tiles = 3 };
            var pilot = new BotPilot(duel, 0, 1, 0, 99, new BotPilot[2]);
            for (int step = 0; step < 200; step++)
                MatchEngine.Advance(duel, 1f/60, (index, dt) =>
                {
                    if (scenario == 2) pilot.Step(dt);
                    else duel.Drive(index, scenario, step < 3 ? 1 : 0, step > 0, dt);
                });
            Check(tank.fired == 0 && !tank.loading, "no shot during resolution " + scenario);
            Check(duel.winner == (scenario == 0 ? 2 : 0), "draw, manual or NPC escape " + scenario);
            if (scenario == 1) Check(tank.angle != 0, "survivor can turn");
        }

        foreach (int hz in new[] {30, 60, 120})
        {
            var d = BombGame();
            d.bomb = new Duel.Bomb();
            d.tanks[0].x = 0;
            int land = 0, blasts = 0;
            d.effect = (k,x,z,id) => { if (k == "touchdown") land++; if (k == "mine") blasts++; };
            for (int i = 1; i <= 6*hz; i++)
            {
                d.Tick(1f/hz);
                if (land != (i < 3*hz ? 0 : 1) || blasts != (i < 6*hz ? 0 : 1))
                    throw new Exception("bomb timing " + hz + " at tick " + i);
            }
            Check(d.bomb == null && d.tanks[0].hp == 80 && d.holes.Count == 1, "bomb on occupied tile " + hz);
        }

        var counts = new int[4];
        for (int n=0; n<100; n++) counts[ExplosionRules.SizeForRoll(n)]++;
        Check(counts[1]==15 && counts[2]==35 && counts[3]==50, "bomb probabilities 15/35/50");

        for (int size=1; size<=3; size++)
        {
            float radius = 2*size;
            var round = BombGame(PhysicsLevel.Standard);
            round.bomb.tiles = size;
            round.tanks[0].x = radius+.6f;
            round.tanks[1].x = -radius-1.5f;
            round.Tick(.01f);
            Check(round.tanks[0].x>radius+.6f && round.tanks[0].hp==100 &&
                round.tanks[1].x==-radius-1.5f, "shock boundary size " + size);

            round = BombGame();
            round.bomb.tiles = size;
            round.mines.Add(new Duel.Mine{x=radius});
            round.mines.Add(new Duel.Mine{x=radius+2.01f});
            round.mines.Add(new Duel.Mine{x=-radius-.01f});
            round.Tick(.01f);
            Check(round.mines[0].fuse>0 && round.mines[2].fuse<0, "chain range size " + size);
            round.Tick(.16f);
            Check(round.mines.Count==2 && round.mines[0].fuse<0, "chained mine keeps one tile range " + size);

            round = BombGame();
            round.bomb.tiles = size;
            round.field.Add(8+size,4,Concrete);
            round.field.Add(9+size,4,Crate);
            round.Tick(.01f);
            Check(round.field.At(8+size,4).hp==2 && round.field.At(9+size,4).hp==1, "structure boundary " + size);
        }

        for (int size=1; size<=3; size++)
        for (int model=0; model<GameRules.ModelCount; model++)
        {
            var fleet = new Spec[GameRules.ModelCount];
            for (int i=0; i<fleet.Length; i++) fleet[i] = Spec.Default(i);
            var d = new Duel(model,model,new Field { initialMines=0, mines=false },fleet,37);
            d.StartEvents(38);
            d.bomb = new Duel.Bomb {eta=0,remaining=.001f};
            d.bomb.tiles=size;
            d.tanks[0].x=2*size;
            d.tanks[1].x=-2*size-.001f;
            d.Tick(.01f);
            int hp=fleet[model].hp;
            Check(d.tanks[0].hp==hp-(int)Math.Round(.2*hp) && d.tanks[1].hp==hp, "blast boundary " + size + " " + Duel.Names[model]);
        }
        var g = BombGame();
        g.bomb.x = -1;
        g.field.Add(9,4,Concrete);
        g.field.Add(8,5,Fiber);
        g.field.Add(8,3,Crate);
        g.Tick(.01f);
        Check(g.field.At(9,4).hp==2 && g.field.At(8,5).hp==0 && g.field.At(8,3).hp==1, "bomb structure damage");
        g = BombGame();
        g.field.Add(9,4,Steel);
        g.bomb.x=-.45f;
        g.bomb.z=.68f;
        g.tanks[0].x=.39f;
        g.tanks[0].z=1.23f;
        g.Tick(.01f);
        Check(g.tanks[0].hp==100, "steel blocks bomb");
        g = BombGame();
        g.mines.Add(new Duel.Mine{x=2});
        g.mines.Add(new Duel.Mine{x=4});
        g.mines.Add(new Duel.Mine{x=-2.01f});
        g.Tick(.01f);
        // The bomb explodes 1 ms into a 10 ms step, leaving 9 ms of chain countdown.
        Check(Math.Abs(g.mines[0].fuse - (ExplosionRules.ChainDelay - .009f)) < .000001f &&
            g.mines[1].fuse < 0 && g.mines[2].fuse < 0, "chain radius inclusive");
        g.Tick(.16f);
        g.Tick(.16f);
        Check(g.mines.Count==1 && g.mines[0].x<0 && g.holes.Count==3, "secondary mine chain");
        foreach (var level in new[] {PhysicsLevel.Off, PhysicsLevel.Standard})
        {
            g = BombGame(level);
            g.tanks[0].x=2.6f;
            g.tanks[1].x=-3.5f;
            g.Tick(.01f);
            Check((g.tanks[0].x>2.6f)==(level!=PhysicsLevel.Off) && g.tanks[0].hp==100 &&
                g.tanks[1].x==-3.5f, "shock range " + level);
        }
        g=BombGame();
        g.tanks[1].hp=0;
        g.tanks[0].x=0;
        g.tanks[0].hp=10;
        g.bomb.remaining=.5f;
        g.Tick(.25f);
        Check(g.winner<0, "wait for active countdown");
        g.Tick(.25f);
        Check(g.winner==2 && g.tanks[0].killer==ExplosionRules.BombSource, "bomb draw and kill attribution");

        foreach (bool mines in new[]{false,true})
        foreach (bool bombs in new[]{false,true})
        {
            g = New(new Field { mines=mines, bombs=bombs, initialMines=2, gates=false, drops=false });
            g.StartEvents(17);
            g.bombClock=0;
            g.Tick(.01f);
            Check((g.bomb!=null)==bombs && g.mines.Count==(mines ? 2 : 0), "independent switches " + mines + "/" + bombs);
        }
        for (int size=1;size<=3;size++)
        for (int level=0;level<6;level++)
        {
            g=BombGame();
            g.bomb.tiles=size;
            g.bomb.remaining=3;
            g.tanks[0].x=0;
            var squad=new BotPilot[2];
            squad[0]=new BotPilot(g,0,level,0,90,squad);
            for (int step=0;step<360;step++)
            {
                squad[0].Step(1f/120);
                g.Tick(1f/120);
            }
            Check(g.tanks[0].hp==100 && g.bomb==null, "NPC escape " + level + " radius " + size);
        }
    }

    private static void VerifyTeams()
    {
        int count = 0;
        foreach (int height in new[]{9, 11, 13})
            for (int n = 2; n <= 8; n++)
                for (int a = 1; a < n; a++)
                    for (int seed = 1; seed <= 12; seed++)
                    {
                        var f = Field.Generate(seed, height, seed % 3, seed % 4, seed % 2 == 0);
                        if (!f.Connected() || f.tiles.Count < 5)
                            throw new Exception("terrain");
                        var types = new int[n];
                        for (int i = 0; i < n; i++)
                            types[i] = i % 3;
                        var d = new Duel(types, a, f, specs, seed);
                        d.StartEvents(seed);
                        foreach (var t in d.tanks)
                        {
                            if (!f.Clear(t.x, t.z, 1) || t.range != f.w * 2)
                                throw new Exception("spawn");
                            foreach (var u in d.tanks)
                                if (t != u && Math.Pow(t.x - u.x, 2) + Math.Pow(t.z - u.z, 2) < 4)
                                    throw new Exception("overlap");
                        }

                        for (int frame = 0; frame < 240; frame++)
                        {
                            for (int i = 0; i < n; i++)
                                d.Drive(i, 1, frame % 100 < 15 ? 1 : 0, frame % 80 < 50, .025f);
                            d.Tick(.025f);
                            if (d.winner >= 0)
                                break;
                        }

                        if (!d.SafeRoute())
                            throw new Exception("route");
                        count++;
                    }

        Check(true, count + " team layouts / movement & fire");
        var game = new Duel(new[]{1, 1, 1, 1}, 2, new Field(), specs, 77);
        var mate = game.tanks[1];
        mate.hp = 1;
        game.shots.Add(Shot(mate.x - 1, mate.z, 1, 0, 1));
        game.Tick(.1f);
        Check(mate.hp == 0 && mate.killer == 0 && game.winner < 0, "friendly lethal and continued play");
        game.supply = new Duel.Drop{x = mate.x, z = mate.z, eta = 0};
        game.Tick(.1f);
        Check(mate.hp == 0 && game.supply != null, "no resurrection");
        game.Hurt(game.tanks[2], 100, 0);
        game.Hurt(game.tanks[3], 100, 0);
        game.Tick(.1f);
        Check(game.winner == 0, "team victory");
        var final = New();
        final.tanks[0].hp = 1;
        var shell = Shot(-10, 0, -1, 0, 4);
        shell.owner = 1;
        final.shots.Add(shell);
        final.Hurt(final.tanks[1], 120, 0);
        final.Tick(.01f);
        Check(final.winner < 0, "pending projectile");
        final.Tick(.5f);
        Check(final.winner == 2, "posthumous draw");
    }

    private static void VerifyPoints()
    {
        var d = new Duel(new[]{1,1,1},2,new Field(),specs,77);
        d.Hurt(d.tanks[1],5,0);
        Check(d.tanks[0].points == -5, "team damage");
        d.Hurt(d.tanks[1],200,0);
        Check(d.tanks[0].points == -200 && d.tanks[0].kills == 0, "teamkill and HP cap");
        d.Hurt(d.tanks[0],10,0);
        d.Hurt(d.tanks[2],200,0);
        Check(d.tanks[0].points == -50 && d.tanks[0].kills == 1, "enemy kill, self damage");
        d = New();
        d.shots.Add(Shot(17,0,1,0,5));
        d.Tick(.3f);
        Check(d.tanks[0].bankHits == 1 && d.tanks[0].points == d.tanks[0].damage+25, "wall bonus");
        d = New();
        d.StartEvents(27);
        d.mines.Clear();
        d.mines.Add(new Duel.Mine{x=1});
        d.mines.Add(new Duel.Mine{x=2.9f});
        d.tanks[1].x=4.5f;
        d.tanks[1].hp=10;
        d.shots.Add(Shot(-1,0,1,0,1));
        d.Tick(.05f);
        d.Tick(.2f);
        Check(d.tanks[0].points == 85 && d.tanks[1].killer == 0, "mine chain credit");
        d = New();
        d.StartEvents(27);
        d.mines.Clear();
        d.mines.Add(new Duel.Mine{x=d.tanks[1].x});
        d.Tick(.05f);
        Check(d.tanks[1].hp < d.tanks[1].spec.hp && d.tanks[0].points == 0, "neutral mine");
    }

    private static void VerifyPlanetDeck()
    {
        var deck = new PlanetDeck(new Random(425));
        int last = -1;
        bool valid = true;
        for (int cycle = 0; cycle < 100; cycle++)
        {
            int mask = 0;
            for (int i = 0; i < PlanetDeck.Count; i++)
            {
                int id = deck.Draw();
                valid &= id != last && id >= 0 && id < PlanetDeck.Count;
                mask |= 1 << id;
                last = id;
            }
            valid &= mask == 63;
        }
        Check(valid, "600 planet draws, six unique surfaces per cycle, no consecutive repeats");
    }

    private static void VerifyFeed()
    {
        var feed = new EliminationFeed();
        feed.Add("A", "Target A", false, 0);
        feed.Add("B", "Target B", false, 1);
        feed.Expire(2);
        Check(feed.Count == 1 && feed[0].Source == "B", "Independent elimination expiry");
        feed.Add("C", "Target C", false, 10);
        Check(feed.Count == 1 && feed[0].Source == "C", "Old entries stay hidden after a quiet period");
        feed.Add("D", "Target D", true, 10);
        feed.Add("E", "Target E", false, 10);
        feed.Add("F", "Target F", false, 10);
        Check(feed.Count == 3 && feed[0].Source == "F" && feed[2].Source == "D" && feed[2].Victim == "Target D" && feed[2].Award && !feed[0].Award, "Newest three eliminations");
        feed.Clear();
        feed.Add("G", "Target G", false, 0);
        feed.Expire(2);
        Check(feed.Count == 0, "Round reset and exact expiry");
    }

    private static void CheckInitialState()
    {
        var rates = new Field();
        var drops = New(rates);
        rates.supplyRates[0] = 2;
        rates.supplyRates[1] = rates.supplyRates[2] = 0;
        drops.StartSupplies();
        Check(drops.wait == 3.5f, "initial delay for repair-only supply");
        rates.supplyRates[0] = 0;
        drops.StartSupplies();
        Check(drops.wait == 7f, "initial delay with all supplies disabled");
    }

    private static bool TravelAt(Field field, Duel.Shell shot, int hz)
    {
        float step = 24 * (1f / hz);
        for (float left = shot.left; left > 0; left -= step)
            if (field.Travel(shot, Math.Min(left, step), null)) return true;
        return false;
    }

    private static void VerifyShellContacts()
    {
        foreach (var level in new[] {PhysicsLevel.Off, PhysicsLevel.Standard})
        {
            foreach (var kind in new[] {Steel, Concrete, Crate})
            {
                var f = new Field {physics = level};
                f.Add(9, 4, kind); // x = 0..2, z = -1..1
                foreach (float side in new[] {-1f, 1f})
                {
                    var alongZ = Shot(1 + side, -4, 0, 1, 6);
                    var alongX = Shot(-3, side, 1, 0, 6);
                    bool hitZ = f.Travel(alongZ, 6, null, out float distanceZ);
                    bool hitX = f.Travel(alongX, 6, null, out float distanceX);
                    bool correct = kind == Steel
                        ? !hitX && !hitZ && alongX.dx < 0 && alongZ.dz < 0 && distanceX == 6 && distanceZ == 6
                        : hitX && hitZ && distanceX == 3 && distanceZ == 3;
                    var miss = Shot(1 + side * 1.001f, -4, 0, 1, 6);
                    Check(correct && !f.Travel(miss, 6, null) && !miss.bounced, $"tangents and near miss {level} {kind} {side}");
                }
            }

            var map = new Field {physics = level};
            map.Add(9, 4, Steel);
            float length = (float)Math.Sqrt(37);
            foreach (int hz in new[] {120, 144})
            {
                var corner = Shot(3, 7, -1 / length, -6 / length, length + .5f);
                Check(!TravelAt(map, corner, hz) && corner.dx > 0 && corner.dz > 0, $"steep corner {level} {hz} Hz");
            }

            map.Add(9, 5, Crate);
            var shared = Shot(-3, -2, .7071068f, .7071068f, 5);
            Check(map.Travel(shared, 5, null) && !shared.bounced && Math.Abs(shared.x) < .001f && Math.Abs(shared.z - 1) < .001f,
                $"shared corner hits crate before steel reflection {level}");
            if (map.dynamicPhysics)
            {
                map.At(9, 5).x += 2;
                var cleared = Shot(-3, -2, .7071068f, .7071068f, 5);
                Check(!map.Travel(cleared, 5, null) && cleared.dx < 0 && cleared.dz > 0, "a displaced crate clears the steel corner");
            }

            map.Add(7, 4, Concrete);
            var rebound = Shot(-1, 0, 1, 0, 6);
            Check(map.Travel(rebound, 6, null, out float distance) && rebound.bounced && distance == 3,
                $"distance to concrete includes steel rebound {level}");
        }

        var arena = Field.Generate(27, 13);
        arena.physics = PhysicsLevel.Standard;
        var a = Shot(-22, 0, -.672673345f, .7399396f, 29.3985386f);
        var b = Shot(a.x, a.z, a.dx, a.dz, a.left);
        Check(TravelAt(arena, a, 120) == TravelAt(arena, b, 144) && a.bounced && b.bounced && a.dx == b.dx && a.dz == b.dz &&
            Math.Abs(a.x - b.x) < .005f && Math.Abs(a.z - b.z) < .005f, "rim and corner ricochets agree at 120 and 144 Hz");
    }

    private static void Main()
    {
        CheckInitialState();
        VerifyFeed();
        VerifyPlanetDeck();
        VerifyPoints();
        VerifyEvents();
        VerifyPickupTies();
        VerifyBombs();
        VerifyTeams();
        VerifyShellContacts();
        var d = New();
        for (int m = 0; m < 500; m++)
        {
            var f1 = Field.Generate(m);
            var game = new Duel(0, 2, f1, specs, m);
            game.Tick(7.1f);
            var a = game.supply;
            if (a == null || !f1.Clear(a.x, a.z, .94f) || f1.Mud(a.x, a.z))
                throw new Exception("supply site");
        }

        Check(true, "500 supply sites");
        d.Tick(7.1f);
        var drop = d.supply;
        drop.kind = Duel.Bonus.Repair;
        var t = d.tanks[0];
        t.x = drop.x;
        t.z = drop.z;
        t.hp = 60;
        d.Tick(2.9f);
        Check(t.hp == 60 && d.supply != null, "beacon before drop");
        d.Tick(.15f);
        Check(d.supply == null && t.hp == 80, "repair 20%");
        d.supply = new Duel.Drop{x = t.x, z = t.z, eta = 0, kind = Duel.Bonus.Engine};
        d.Tick(.01f);
        t.v = t.vx = t.spec.forward;
        float start = t.x;
        d.Drive(0, 1, 0, false, .01f);
        Check(Math.Abs(t.x - start - t.spec.forward * .013f) < .001f && t.boost == 8, "speed +30%");
        d.Tick(8);
        Check(t.boost == 0, "motor expires");
        d.supply = new Duel.Drop{x = t.x, z = t.z, eta = 0, kind = Duel.Bonus.Loader};
        d.Tick(.01f);
        t.cool = 1.2f;
        d.Drive(0, 0, 0, false, .721f);
        Check(t.cool == 0 && t.loader == 8, "reload -40%");
        d.Tick(8);
        Check(t.loader == 0, "reload expires");
        d = New();
        for (int n = 0; n < 164; n++)
            d.Drive(0, 0, 0, true, .01f);
        Check(d.shots.Count == 0, "no premature shot");
        d.Drive(0, 0, 0, true, .01f);
        for (int n = 0; n < 500; n++)
            d.Drive(0, 0, 0, true, .01f);
        Check(d.shots.Count == 1 && !d.tanks[0].loading, "auto only once");
        d.Drive(0, 0, 0, false, .01f);
        d.Drive(0, 0, 0, true, .3f);
        d.Drive(0, 0, 0, false, .01f);
        Check(d.shots.Count == 2 && d.shots[1].total < 12, "release and rearm");
        var map = new Field();
        map.Add(9, 4, Steel);
        map.Add(10, 4, Steel);
        var s = Shot(2, -4, 0, 1, 6);
        int b = 0;
        map.Travel(s, 6, (k, x, z, i) => b++);
        Check(b == 1 && s.dz < 0 && Math.Abs(s.z + 4) < .001, "steel seam");
        s = Shot(-3, -4, .7071068f, .7071068f, 6);
        map.Travel(s, 6, null);
        Check(s.dx < 0 && s.dz < 0, "corner");
        s = Shot(-1, -4, .7071068f, .7071068f, 6);
        map.Travel(s, 6, null);
        Check(s.dx > 0 && s.dz < 0, "diagonal seam");
        var f = new Field();
        f.Add(9, 4, Concrete);
        f.Add(9, 5, Crate);
        f.Add(9, 3, Fiber);
        d = New(f);
        for (int n = 1; n <= 3; n++)
        {
            d.shots.Add(Shot(-3, 0, 1, 0, 15));
            d.Tick(.2f);
            Check(d.shots.Count == 0 && f.At(9, 4).hp == 3 - n && f.At(9, 5).hp == Math.Max(0, 2 - n) && !f.At(9, 3).Solid, "direct and splash " + n);
            Check(f.Clear(1, 0, .9f) == (n == 3), "movement gate " + n);
        }

        Check(d.holes.Count == 1, "overlap");
        d.tanks[0].x = -1;
        d.Tick(21);
        Check(d.holes.Count == 1, "no healing under tank");
        d.tanks[0].x = -10;
        d.Tick(2);
        Check(d.holes.Count == 0, "healing");
        d = New();
        d.shots.Add(Shot(-14, 0, 1, 0, 34));
        d.Tick(1.25f);
        Check(d.tanks[1].hp == 120, "flyover");
        f = new Field();
        f.Add(1, 4, Mud);
        f.Add(2, 4, Mud);
        d = New(f);
        var dry = New();
        for (int q = 0; q < 35; q++)
        {
            d.Drive(0, 1, 0, false, .01f);
            dry.Drive(0, 1, 0, false, .01f);
        }

        Check(Math.Abs((dry.tanks[0].x + 14) - 2 * (d.tanks[0].x + 14)) < .001, "half speed");
        for (int seed = 0; seed < 1000; seed++)
        {
            f = Field.Generate(seed);
            if (!f.Connected() || f.tiles.Count != 30 || !f.Clear(-14, 0, 1) || !f.Clear(14, 0, 1))
                throw new Exception("map");
            for (int a = 0; a < 15; a++)
            {
                double ang = a * .33 + seed;
                s = Shot(-14, 0, (float)Math.Cos(ang), (float)Math.Sin(ang), 36);
                for (int q = 0; q < 180; q++)
                {
                    if (f.Travel(s, .2f, null))
                        break;
                    if (Math.Abs(s.x) > 18.0001 || Math.Abs(s.z) > 9.0001)
                        throw new Exception("bounds");
                    if (f.tiles.Exists(cell => cell.Solid && Math.Abs(s.x - cell.X) < .99999f && Math.Abs(s.z - cell.Z) < .99999f))
                        throw new Exception("wall penetration " + seed + "/" + a + " " + s.x + " " + s.z);
                }
            }
        }

        Check(true, "1000 maps / 15000 trajectories");
    }
}
