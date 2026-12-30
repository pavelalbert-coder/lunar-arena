using Lunar.Simulation;
namespace Lunar.Transport
{
    using System;
    using System.IO;
    using System.Collections.Generic;
    using static Lunar.Transport.LanWire;

    // Only the host advances Duel. Remote peers reconstruct presentation and effects.
    public static class LanFrame
    {
        public struct Cue
        {
            public string code;
            public float x, z;
            public int id;
        }

        private static float F(BinaryReader r)
        {
            float n = r.ReadSingle();
            if (!(Math.Abs(n) < 1000000))
                throw new InvalidDataException();
            return n;
        }

        private static void Size<T>(List<T> list, int count)
            where T : new()
        {
            if (list.Count > count)
                list.RemoveRange(count, list.Count - count);
            while (list.Count < count)
                list.Add(new T());
        }

        public static void Write(BinaryWriter w, Duel d, List<Cue> cues)
        {
            w.Write(d.winner);
            w.Write(d.tanks.Length);
            foreach (var t in d.tanks)
            {
                w.Write(t.x);
                w.Write(t.z);
                w.Write(t.angle);
                w.Write(t.v);
                w.Write(t.vx);
                w.Write(t.vz);
                w.Write(t.hp);
                w.Write(t.charge);
                w.Write(t.cool);
                w.Write(t.kick);
                w.Write(t.hit);
                w.Write(t.limp);
                w.Write(t.boost);
                w.Write(t.loader);
                w.Write(t.loading);
                w.Write(t.held);
                w.Write(t.kills);
                w.Write(t.damage);
                w.Write(t.fired);
                w.Write(t.hits);
                w.Write(t.killer);
                if (d.field.dynamicPhysics)
                {
                    w.Write(t.pushX);
                    w.Write(t.pushZ);
                }
            }

            w.Write(d.field.tiles.Count);
            foreach (var c in d.field.tiles)
            {
                w.Write((byte)c.hp);
                if (d.field.dynamicPhysics && c.initial > 0)
                {
                    w.Write(c.X);
                    w.Write(c.Z);
                    w.Write(c.angle);
                }
            }
            w.Write(d.shots.Count);
            foreach (var s in d.shots)
            {
                w.Write(s.x);
                w.Write(s.z);
                w.Write(s.dx);
                w.Write(s.dz);
                w.Write(s.left);
                w.Write(s.total);
                w.Write(s.owner);
            }

            w.Write(d.holes.Count);
            foreach (var h in d.holes)
            {
                w.Write(h.x);
                w.Write(h.z);
                w.Write(h.radius);
                w.Write(h.age);
                w.Write(h.depth);
            }

            w.Write(d.mines.Count);
            foreach (var m in d.mines)
            {
                w.Write(m.x);
                w.Write(m.z);
                w.Write(m.fuse);
            }
            w.Write(d.bomb != null);
            if (d.bomb != null)
            {
                w.Write(d.bomb.x);
                w.Write(d.bomb.z);
                w.Write(d.bomb.eta);
                w.Write(d.bomb.remaining);
                w.Write(d.bomb.tiles);
            }

            var g = d.gate;
            w.Write(g != null);
            if (g != null)
            {
                w.Write(g.x);
                w.Write(g.z);
                w.Write(g.u);
                w.Write(g.v);
                w.Write(g.life);
                w.Write(g.user);
                w.Write(g.remaining);
                w.Write(g.exitX);
                w.Write(g.exitZ);
            }

            var a = d.supply;
            w.Write(a != null);
            if (a != null)
            {
                w.Write(a.x);
                w.Write(a.z);
                w.Write(a.life);
                w.Write(a.eta);
                w.Write((int)a.kind);
            }

            w.Write(d.pickup);
            w.Write(d.notice);
            w.Write((int)d.received);
            w.Write(cues.Count);
            foreach (var cue in cues)
            {
                w.Write(cue.code);
                w.Write(cue.x);
                w.Write(cue.z);
                w.Write(cue.id);
            }
            foreach (var t in d.tanks)
            {
                w.Write(t.points);
                w.Write(t.bankHits);
            }
        }

        public static void Read(BinaryReader r, Duel d, Action<string, float, float, int> play)
        {
            int max = d.tanks.Length - 1;
            d.winner = r.Number(2, -1);
            r.Number(max + 1, max + 1);
            foreach (var t in d.tanks)
            {
                t.x = F(r);
                t.z = F(r);
                t.angle = F(r);
                t.v = F(r);
                t.vx = F(r);
                t.vz = F(r);
                t.hp = r.Number(100000);
                t.charge = F(r);
                t.cool = F(r);
                t.kick = F(r);
                t.hit = F(r);
                t.limp = F(r);
                t.boost = F(r);
                t.loader = F(r);
                t.loading = r.ReadBoolean();
                t.held = r.ReadBoolean();
                t.kills = r.ReadInt32();
                t.damage = r.ReadInt32();
                t.fired = r.ReadInt32();
                t.hits = r.ReadInt32();
                t.killer = r.Number(max, ExplosionRules.BombSource);
                if (d.field.dynamicPhysics)
                {
                    t.pushX = F(r);
                    t.pushZ = F(r);
                }
            }

            r.Number(d.field.tiles.Count, d.field.tiles.Count);
            foreach (var c in d.field.tiles)
            {
                int hp = r.ReadByte();
                if (hp > c.initial)
                    throw new InvalidDataException();
                c.hp = hp;
                if (d.field.dynamicPhysics && c.initial > 0)
                {
                    c.x = F(r);
                    c.z = F(r);
                    c.RotateTo(F(r));
                    if (Math.Abs(c.x) > d.field.w || Math.Abs(c.z) > d.field.h)
                        throw new InvalidDataException();
                }
            }

            Size(d.shots, r.Number(1024));
            foreach (var s in d.shots)
            {
                s.x = F(r);
                s.z = F(r);
                s.dx = F(r);
                s.dz = F(r);
                s.left = F(r);
                s.total = F(r);
                s.owner = r.Number(max);
                if (s.total <= 0)
                    throw new InvalidDataException();
            }

            Size(d.holes, r.Number(8192));
            foreach (var h in d.holes)
            {
                h.x = F(r);
                h.z = F(r);
                h.radius = F(r);
                h.age = F(r);
                h.depth = F(r);
            }

            Size(d.mines, r.Number(6));
            foreach (var m in d.mines)
            {
                m.x = F(r);
                m.z = F(r);
                m.fuse = F(r);
            }
            if (r.ReadBoolean())
            {
                var bomb = d.bomb ?? (d.bomb = new Duel.Bomb());
                bomb.x = F(r);
                bomb.z = F(r);
                bomb.eta = F(r);
                bomb.remaining = F(r);
                bomb.tiles = r.Number(ExplosionRules.MaxTiles, ExplosionRules.MinTiles);
            }
            else d.bomb = null;

            if (r.ReadBoolean())
            {
                var g = d.gate ?? (d.gate = new Duel.Pair());
                g.x = F(r);
                g.z = F(r);
                g.u = F(r);
                g.v = F(r);
                g.life = F(r);
                g.user = r.Number(max, -1);
                g.remaining = F(r);
                g.exitX = F(r);
                g.exitZ = F(r);
            }
            else
                d.gate = null;
            if (r.ReadBoolean())
            {
                var a = d.supply ?? (d.supply = new Duel.Drop());
                a.x = F(r);
                a.z = F(r);
                a.life = F(r);
                a.eta = F(r);
                a.kind = (Duel.Bonus)r.Number(2);
            }
            else
                d.supply = null;
            d.pickup = r.Number(max, -1);
            d.notice = F(r);
            d.received = (Duel.Bonus)r.Number(2);
            int n = r.Number(2048);
            for (int i = 0; i < n; i++)
            {
                string kind = r.Label(20);
                float x = F(r), z = F(r);
                int id = r.Number(8, -1);
                play?.Invoke(kind, x, z, id);
            }
            foreach (var t in d.tanks)
            {
                t.points = r.ReadInt32();
                t.bankHits = r.Number(int.MaxValue);
            }
        }
    }
}
