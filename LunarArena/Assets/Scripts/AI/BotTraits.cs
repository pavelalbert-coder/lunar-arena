using Lunar.Simulation;
namespace Lunar.Bots
{
    using System;
    using static System.Math;

    // Mistakes use ordinary controls and projectiles. Only the authoritative pilot rolls timers.
    public sealed partial class BotPilot
    {
        private readonly Personality trait;
        private float traitClock, interruption, wobble, badAngle, badRange;
        private int previousHp, drift;
        private bool badShot;

        private float Between(float min, float max) => min + (max-min) * (float)random.NextDouble();

        private void ScheduleTrait()
        {
            switch (trait)
            {
                case Personality.Traitor: traitClock = Between(12,25); break;
                case Personality.Reckless: traitClock = Between(15,30); break;
                case Personality.Sleeper: traitClock = Between(7,15); break;
                case Personality.Confused: traitClock = Between(2,5); break;
                default: traitClock = float.PositiveInfinity; break;
            }
        }

        private void ModifyDrive(float dt, ref int turn, ref int move)
        {
            if (trait != Personality.Drunk || aiming) return;
            wobble -= dt;
            if (wobble <= 0)
            {
                wobble = Between(.22f,.64f);
                drift = random.Next(-1,2);
            }
            if (move != 0 && drift != 0) turn = drift;
        }

        private bool OverrideDrive(float dt)
        {
            traitClock -= dt;
            bool panic = trait == Personality.Coward && me.hp < previousHp;
            previousHp = me.hp;
            if (badShot)
            {
                int before = me.fired;
                float delta = Wrap(badAngle - me.angle);
                bool fire = me.loading ? me.Distance < badRange :
                    me.cool <= 0 && !me.held && Abs(delta) < .035f;
                game.Drive(me.id, 0, Turn(delta, dt), fire, dt);
                if (me.fired != before || (interruption -= dt) <= 0)
                {
                    badShot = false;
                    interruption = 0;
                    wait = interval;
                    ScheduleTrait();
                }
                return true;
            }
            if (panic || traitClock <= 0 && (trait == Personality.Confused || !me.loading) && me.cool <= 0)
            {
                ScheduleTrait();
                aiming = false;
                think = retarget = recover = 0;
                Next = -1;
                if (trait == Personality.Sleeper) interruption = Between(2,5);
                else if (panic) interruption = Between(1.6f,3.2f);
                else if (trait == Personality.Confused)
                {
                    interruption = Between(.45f,1.15f);
                    drift = RandomSign() < 0 ? -1 : 1;
                    enemy = null;
                }
                else if (PlanMistake())
                {
                    badShot = true;
                    Action = Task.Aim;
                    interruption = 6;
                    return true;
                }
            }
            if (interruption <= 0) return false;
            interruption -= dt;
            bool flee = trait == Personality.Coward;
            int turn = trait == Personality.Confused ? drift : 0;
            if (flee && enemy != null)
                turn = Turn(Wrap(Angle(me.x-enemy.x, me.z-enemy.z)-me.angle), dt);
            Action = flee ? Task.Evade : Task.Recover;
            game.Drive(me.id, flee ? 1 : 0, turn, false, dt);
            return true;
        }

        private bool PlanMistake()
        {
            if (trait == Personality.Traitor)
            {
                int candidates = 0;
                foreach (var ally in game.tanks)
                {
                    if (ally == me || ally.side != me.side || ally.hp <= 0) continue;
                    float r = Dist(me.x, me.z, ally);
                    if (r > me.range || random.Next(++candidates) != 0) continue;
                    badAngle = Angle(ally.x-me.x, ally.z-me.z);
                    badRange = Max(me.spec.minimum,r);
                }
                return candidates > 0;
            }
            // Try nearby mines and test actual returning trajectories against walls and cover.
            float best = float.MaxValue;
            foreach (var m in game.mines)
            {
                float r = Dist(m.x,m.z,me);
                if (r >= 2 || r >= best) continue;
                best = r;
                badAngle = Angle(m.x-me.x,m.z-me.z);
                badRange = me.spec.minimum;
            }
            if (best < 2) return true;
            for (int i = 0; i < 16; i++)
            {
                float angle = (float)PI * i / 8;
                probe.x = me.x;
                probe.z = me.z;
                probe.dx = (float)Sin(angle);
                probe.dz = (float)Cos(angle);
                // Advance each trajectory once, including any rebounds.
                float step = me.spec.minimum;
                for (float r = step; r <= me.range; r += .5f)
                {
                    bool blocked = field.Travel(probe, step, null);
                    float miss = Dist(probe.x,probe.z,me);
                    if (miss < best)
                    {
                        best = miss;
                        badRange = r;
                        badAngle = angle;
                        if (best < .25f) return true;
                    }
                    if (blocked) break;
                    step = .5f;
                }
            }
            return true;
        }
    }
}
