using Lunar.Simulation;
namespace Lunar.Bots
{
    using System;
    using static System.Math;
    using Tank = Lunar.Simulation.Duel.Tank;

    public sealed partial class BotPilot
    {
        public enum Task
        {
            Move,
            Cover,
            Flank,
            Collect,
            Portal,
            Evade,
            Aim,
            Bank,
            Breach,
            Recover
        }

        public Task Action
        {
            get;
            private set;
        }

        public int Next
        {
            get;
            private set;
        }

        = -1;
        public int Target => enemy == null ? -1 : enemy.id;
        public int Banks, Breaches, Dodges;
        private readonly Duel game;
        private readonly Field field;
        private readonly Tank me;
        private readonly BotPilot[] squad;
        private readonly BotRoute route;
        private readonly Random random;
        private readonly int level, role;
        private readonly float ideal, interval;
        private readonly bool swift, mobile, bastion, titan;
        private float evasiveTime, approachTime;
        private int evasiveDirection;
        private Tank enemy;
        private float RandomSign() => (float)random.NextDouble() * 2 - 1;
        private float idle;
        private float think, wait, goalX, goalZ, lastX, lastZ, travel, stuck, recover, strafe, retarget, check;
        private int escapeTurn;
        private bool aiming;

        public BotPilot(Duel d, int id, int skill, int style, int seed, BotPilot[] all)
        {
            game = d;
            field = d.field;
            me = d.tanks[id];
            squad = all;
            route = new BotRoute(field);
            skill = Max(0, Min(GameRules.RandomSkill - 1, skill));
            level = skill - (int)Difficulty.Soldier;
            trait = (Personality)style;
            role = style >= 0 && style < 6 ? style : (int)Personality.Balanced;
            swift = me.type == (int)TankModel.Swift;
            mobile = swift || me.type == (int)TankModel.Kestrel;
            bastion = me.type == (int)TankModel.Bastion;
            titan = me.type == (int)TankModel.Titan;
            // Keep the personality's range preference, then adapt it to the chassis.
            float preferred = new float[]{6, 21, 14, 9, 10, 12}[role];
            ideal = Max(5, preferred + (swift ? -4 : mobile ? -2 : bastion ? 1 : titan ? 3 : 0));
            random = new Random(unchecked(seed * 7919 + id * 197));
            interval = new float[]{1.50f, .95f, .59f, .39f, .26f, .17f}[skill];
            previousHp = me.hp;
            ScheduleTrait();
            wait = interval * (1.3f + RandomSign() * .32f);
            lastX = me.x;
            lastZ = me.z;
        }

        private void Select()
        {
            float best = float.MaxValue;
            Tank chosen = null;
            foreach (var u in game.tanks)
                if (u.side != me.side && u.hp > 0)
                {
                    float distance = Dist(me.x, me.z, u);
                    float price = distance + ((float)u.hp / u.spec.hp) * (role == 3 ? 23 : role == 4 ? 15 : 4);
                    if (u == enemy)
                        price -= 2;
                    if (ClearShot(me.x, me.z, u.x, u.z))
                        price -= role == 1 ? 11 : 6;
                    foreach (var ally in squad)
                        if (level > -2 && ally != null && ally != this && ally.me.side == me.side && ally.me.hp > 0 && ally.Target == u.id)
                            price += role == 4 ? 5 : role == 2 ? -3 : -1.1f;
                    if (price < best)
                    {
                        best = price;
                        chosen = u;
                    }
                }

            enemy = chosen;
            retarget = .6f + interval;
        }

        private bool Claim(Task task, float x, float z)
        {
            foreach (var ally in squad)
                if (level > -2 && ally != null && ally != this && ally.me.hp > 0 && ally.me.side == me.side && ally.Action == task && Dist(x, z, ally.me) < Dist(x, z, me) + 1)
                    return false;
            return true;
        }

        private int SpecialGoal()
        {
            var box = game.supply;
            if (box != null)
            {
                int k = route.Cell(box.x, box.z);
                bool repair = box.kind == Duel.Bonus.Repair;
                float max = repair ? 24 * (1 - (float)me.hp / me.spec.hp) + 7 : role == 2 ? 17 : 11;
                if ((trait == Personality.Collector && !float.IsInfinity(route.Cost(k))) || (!repair || me.hp < me.spec.hp) && route.Cost(k) < max && box.life * me.spec.forward > route.Cost(k) && Claim(Task.Collect, box.x, box.z))
                {
                    Action = Task.Collect;
                    return k;
                }
            }

            var g = game.gate;
            if (g != null && g.user < 0 && level > 0)
            {
                for (int a = 0; a < 2; a++)
                {
                    float x = a == 0 ? g.x : g.u, z = a == 0 ? g.z : g.v, u = a == 0 ? g.u : g.x, v = a == 0 ? g.v : g.z;
                    int k = route.Cell(x, z);
                    float after = Dist(u, v, enemy);
                    if (after < 3 || route.Cost(k) > g.life * me.spec.forward * .72f || route.Cost(k) + Abs(after - ideal) + 3 >= Abs(Dist(me.x, me.z, enemy) - ideal))
                        continue;
                    bool safe = game.bomb == null || Len(u-game.bomb.x, v-game.bomb.z) > game.bomb.Radius + .5f;
                    foreach (var m in game.mines)
                        if (Len(u - m.x, v - m.z) < 2.4f)
                            safe = false;
                    foreach (var t in game.tanks)
                        if (t.hp > 0 && t != me && Dist(u, v, t) < 2.1f)
                            safe = false;
                    if (safe && Claim(Task.Portal, x, z))
                    {
                        Action = Task.Portal;
                        return k;
                    }
                }
            }

            return -1;
        }

        private void Navigate()
        {
            route.Build(game, me, squad, level);
            int dest = level == -2 && trait != Personality.Collector ? -1 : SpecialGoal();
            if (idle > 6 && dest < 0 && Dist(me.x, me.z, enemy) > 4)
            {
                // Both opponents may be behind steel with no line of fire. Push through the corridor.
                dest = route.Cell(enemy.x, enemy.z);
                Action = Task.Move;
            }

            if (dest < 0)
                dest = ChooseCombatPosition();

            Next = route.NextStep(game, me, dest < 0 ? route.Cell(me.x, me.z) : dest);
            TryAlternateLane(dest);
            goalX = route.X(Next);
            goalZ = route.Z(Next);
        }

        private int ChooseCombatPosition()
        {
            int dest = -1;
            bool hide = me.cool > .45f && (role == 2 || role == 1 || me.hp < me.spec.hp * .4f);
            // Bastion can reach nearby cover on a reload, but must leave in time to shoot.
            hide |= bastion && me.cool > .85f && role != (int)Personality.Aggressor;
            bool circle = mobile && role != (int)Personality.Sniper && me.cool > .05f;
            bool flank = role == 4 || role == 3 || role == 2 || circle;
            bool hold = titan && !hide && !flank && role != (int)Personality.Aggressor
                && Abs(Dist(me.x, me.z, enemy) - ideal) < 4 && ClearShot(me.x, me.z, enemy.x, enemy.z);
            float best = float.MaxValue;
            float side = me.id % 2 == 0 ? 1 : -1;
            Action = hide ? Task.Cover : flank ? Task.Flank : Task.Move;
            for (int k = 0; k < field.w * field.h; k++)
            {
                float path = route.Cost(k);
                if (path > best * 4 + 32 || float.IsInfinity(path))
                    continue;
                float x = route.X(k), z = route.Z(k), range = Dist(x, z, enemy);
                if (range < 3.65f || range > me.range)
                    continue;
                float value = Abs(range - ideal) + path * (hide ? .94f : .48f);
                if (hold) value += path * 1.4f;
                if (circle && !hide) value -= Min(path, 5) * .55f;
                if (flank)
                {
                    float facing = ((x - enemy.x) * enemy.DX + (z - enemy.z) * enemy.DZ) / range;
                    float pressure = circle ? (swift ? 10 : 7) : role == 4 ? 7 : 3;
                    value += facing * pressure + side * (z - enemy.z) / range * 3;
                }

                if (path < 1 && !hold)
                    value += strafe > 0 ? 5 : 1;
                if (value > best + 10)
                    continue;
                bool visible = ClearShot(x, z, enemy.x, enemy.z);
                if (hide && bastion && path > 3) value += (path - 3) * 2;
                if (hide && visible)
                    value += role == 2 ? 12 : 7;
                if (!hide && !visible)
                    value += role == 1 ? 17 : 10;
                if (value < best)
                {
                    best = value;
                    dest = k;
                }
            }

            return dest;
        }

        private void TryAlternateLane(int dest)
        {
            // A mine or displaced obstacle can block a grid route indefinitely.
            // Try a reachable neighbouring lane instead of returning to the same cell.
            int here = route.Cell(me.x, me.z);
            if (idle > 9 && Next == here && dest != here && Dist(me.x, me.z, enemy) > 4)
            {
                float best = float.MaxValue;
                int lane = ((int)(idle / 4) + me.id) % 2 == 0 ? 1 : -1;
                for (int k = 0; k < field.w * field.h; k++)
                {
                    if (k == here || float.IsInfinity(route.Cost(k))) continue;
                    float x = route.X(k), z = route.Z(k);
                    float distance = Dist(x, z, me);
                    if (distance > 5 || distance < 1.5f || !route.Safe(game, me, x, z)) continue;
                    float score = Dist(x, z, enemy) + .25f * route.Cost(k) - lane * (z - me.z);
                    if (ClearShot(x, z, enemy.x, enemy.z)) score -= 8;
                    if (score >= best) continue;
                    best = score;
                    Next = k;
                    Action = Task.Move;
                }
            }
        }

        // A light vehicle can keep charging during a short straight dodge.
        // Use observed shells, the pilot's normal decision cadence and the same controls as a player.
        private void ChargingDodge()
        {
            if (level < 1 || !me.loading || aim.axis != 0 || aim.breach || evasiveTime > 0) return;
            if (!Threat(out float hx, out float hz)) return;
            int direction = (me.x - hx) * me.DX + (me.z - hz) * me.DZ >= 0 ? 1 : -1;
            for (int i = 0; i < 2; i++, direction = -direction)
            {
                float travelDistance = direction * (swift ? 3.6f : 3);
                float x = me.x + travelDistance * me.DX, z = me.z + travelDistance * me.DZ;
                if (Dist(x,z,enemy) < me.spec.minimum || !route.Safe(game,me,x,z)) continue;
                evasiveDirection = direction;
                evasiveTime = swift ? .42f : .38f;
                Dodges++;
                break;
            }
        }

        // Close the distance during long direct shots. Check the whole run plus braking space.
        private float ApproachWindow()
        {
            if (!mobile || aim.breach || aim.axis != 0 || role == (int)Personality.Sniper ||
                aim.range < ideal + 2 || me.boost > 0) return 0;
            float duration = Min(swift ? .72f : .52f, (aim.range - ideal) / me.spec.forward);
            float path = me.spec.forward * duration + 1.5f;
            if (aim.range - path < me.spec.minimum) return 0;
            float x = me.x + me.DX * path, z = me.z + me.DZ * path;
            foreach (var t in game.tanks)
                if (t != me && t.hp > 0 && Dist(me.x,me.z,t) < path + 1.8f &&
                    (t.x-me.x)*me.DX + (t.z-me.z)*me.DZ > 0 &&
                    Abs((t.x-me.x)*me.DZ - (t.z-me.z)*me.DX) < 1.8f) return 0;
            return route.Safe(game,me,x,z) ? duration : 0;
        }

        private void Decide()
        {
            think = interval;
            check = interval;
            if (enemy == null || enemy.hp == 0 || retarget <= 0)
                Select();
            if (enemy == null)
                return;
            if (level >= 1 && Threat(out float hx, out float hz))
            {
                float sign = (me.x - hx) * me.DX + (me.z - hz) * me.DZ >= 0 ? 1 : -1;
                for (int n = 0; n < 2; n++, sign = -sign)
                {
                    float x = me.x + me.DX * 3 * sign, z = me.z + me.DZ * 3 * sign;
                    if (!route.Safe(game, me, x, z))
                        continue;
                    Action = Task.Evade;
                    Dodges++;
                    goalX = x;
                    goalZ = z;
                    Next = -1;
                    think = .38f;
                    return;
                }
            }

            bool advance = role == 0 && Dist(me.x, me.z, enemy) > 12 && travel < 1.45f;
            bool healing = idle < 4 && game.supply != null && game.supply.kind == Duel.Bonus.Repair && me.hp < me.spec.hp * .48f && Len(me.x - game.supply.x, me.z - game.supply.z) < 11;
            if (trait == Personality.Collector && game.supply != null && game.supply.eta <= 0)
            {
                Navigate();
                if (Action == Task.Collect) return;
            }
            if (!advance && !healing && me.cool <= .13f && wait <= 0 && PlanShot())
            {
                aiming = true;
                Action = aim.breach ? Task.Breach : aim.axis != 0 ? Task.Bank : Task.Aim;
                Next = -1;
                stuck = 0;
                return;
            }

            Navigate();
            if (Action == Task.Collect || Action == Task.Portal)
                think = Min(think, .24f);
        }

        private int Turn(float delta, float dt)
        {
            float step = me.spec.turn * .017453293f * dt * (Abs(me.v) > .2f ? me.spec.movingTurn : 1);
            return Abs(delta) < step * .52f ? 0 : Sign(delta);
        }

        private bool escaping;

        // Use local clearance while escaping. Refresh the tactical route once on exit.
        private bool TryEvadeBomb(float dt, ref int move, ref int turn)
        {
            var b = game.bomb;
            if (b == null || Dist(b.x,b.z,me) >= b.Radius + .6f || game.Shield(b.x,b.z,me.x,me.z)) return false;
            float best = float.MinValue;
            for (int i = 0; i < 16; i++)
            {
                float angle = me.angle + (float)(i*PI/8);
                float dx = (float)Sin(angle), dz = (float)Cos(angle);
                float delta = Wrap(angle-me.angle);
                bool reverse = Abs(delta) > PI/2;
                if (reverse) delta = Wrap(delta+(float)PI);
                float x = me.x + dx*1.6f, z = me.z + dz*1.6f;
                float distance = Len(x-b.x,z-b.z);
                float score = distance - .55f*Abs(delta) - (reverse ? .12f : 0);
                if (score <= best || distance <= Dist(b.x,b.z,me) || !route.Safe(game,me,x,z)) continue;
                best = score;
                turn = Turn(delta,dt);
                move = Abs(delta) < .55f ? (reverse ? -1 : 1) : 0;
            }
            return best != float.MinValue;
        }

        public void Step(float dt)
        {
            if (me.hp <= 0 || game.gate?.user == me.id)
                return;
            bool resolving = game.ResolvingRound;
            if (!resolving && OverrideDrive(dt)) return;
            int escapeMove = 0, escapeSteer = 0;
            bool evade = TryEvadeBomb(dt, ref escapeMove, ref escapeSteer);
            if (escaping && !evade) think = 0;
            escaping = evade;
            if (escaping)
            {
                Action = Task.Evade;
                Next = -1;
            }
            if (resolving)
            {
                game.Drive(me.id, escapeMove, escapeSteer, false, dt);
                return;
            }
            idle += dt;
            think -= dt;
            wait -= dt;
            check -= dt;
            retarget -= dt;
            strafe -= dt;
            recover -= dt;
            evasiveTime -= dt;
            approachTime -= dt;
            if (aiming && !me.loading && (enemy == null || enemy.hp == 0))
            {
                aiming = false;
                think = 0;
            }

            if (!escaping && !aiming && think <= 0 && recover <= 0)
                Decide();
            int move = 0, turn = 0;
            bool fire = false;
            if (aiming)
            {
                if (check <= 0 && enemy.hp > 0)
                {
                    Adjust();
                    if (mobile) ChargingDodge();
                    check = interval;
                }

                if (mobile && me.loading && aim.axis == 0 && !aim.breach)
                {
                    if (evasiveTime > 0) move = evasiveDirection;
                    else if (approachTime > 0) move = 1;
                    // Compensate for our own displacement, retaining the sampled aiming error.
                    aim.range = Min(me.range, Max(me.spec.minimum, Len(aim.x - me.x, aim.z - me.z)));
                }
                float delta = Wrap(aim.angle - me.angle);
                turn = Turn(delta, dt);
                if (me.loading)
                {
                    float step = (me.range - me.spec.minimum) * dt / me.spec.chargeTime;
                    fire = me.Distance + step * .5f < aim.range;
                    if (!fire && !CanRelease(me.Distance) && me.Distance < me.range - step)
                        fire = true;
                }
                else if (me.cool <= 0 && !me.held && Abs(delta) < .021f && Abs(me.v) < (swift ? 3.8f : mobile ? 2.4f : .6f))
                {
                    if (CanRelease(aim.range))
                    {
                        approachTime = ApproachWindow();
                        fire = true;
                    }
                    else
                    {
                        aiming = false;
                        think = 0;
                        wait = .32f;
                    }
                }
            }
            else if (!escaping && recover > 0)
            {
                move = -1;
                turn = escapeTurn;
                Action = Task.Recover;
            }
            else if (!escaping && enemy != null)
            {
                float dx = goalX - me.x, dz = goalZ - me.z, r = Len(dx, dz);
                float delta = Wrap(Angle(dx, dz) - me.angle);
                bool reverse = Abs(delta) > 2.04f;
                if (reverse)
                    delta = Wrap(delta + (float)PI);
                if (r > .23f)
                {
                    turn = Turn(delta, dt);
                    if (Abs(delta) < (r < 1.25f ? .29f : .49f))
                        move = reverse ? -1 : 1;
                }
                else
                    think = Min(think, .04f);
                if (move != 0)
                {
                    travel += dt;
                    stuck += dt;
                    if (Dist(lastX, lastZ, me) > .22f)
                    {
                        stuck = 0;
                        lastX = me.x;
                        lastZ = me.z;
                    }

                    if (stuck > .66f)
                    {
                        recover = .34f;
                        escapeTurn = RandomSign() > 0 ? 1 : -1;
                        stuck = 0;
                        think = 0;
                    }
                }
            }

            if (mobile && evasiveTime > 0 && !aiming && recover <= 0)
            {
                move = evasiveDirection;
                turn = 0;
                Action = Task.Evade;
            }
            ModifyDrive(dt, ref turn, ref move);
            if (escaping)
            {
                move = escapeMove;
                turn = escapeSteer;
            }
            int old = me.fired;
            game.Drive(me.id, move, turn, fire, dt);
            if (me.fired != old)
            {
                if (aim.axis != 0)
                    Banks++;
                if (aim.breach)
                    Breaches++;
                aiming = false;
                idle = 0;
                travel = 0;
                think = 0;
                strafe = swift ? 1.35f : mobile ? 1.1f : .9f;
                wait = interval;
            }
        }
    }
}
