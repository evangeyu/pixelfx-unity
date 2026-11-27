// The flickering outline, the white silhouette flash and the body's own pixels flying off as bits of light are
// adapted from Sprite Fusion's open-source movement (https://www.spritefusion.com/pixel-art-vfx/movement),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/spawn/disintegrate.js@adaf697b58c9a48d8f6ea83157dccda897e824c6
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.SpawnLib;

namespace PixelFx.Effects
{
    public sealed class Disintegrate : Effect
    {
        public const string ID = "spawn/disintegrate";

        private static readonly Meta META = new Meta
        {
            name = "Disintegrate",
            desc = "The character crackles with light, flashes white, then peels away from the head down: each pixel flares white-hot and streams off on the wind as a cooling mote of light.",
            tags = new[] { "spawn", "death", "disintegrate", "dissolve", "pixels", "energy", "light", "one-shot" },
            size = new double[] { 176, 100 },
            origin = new double[] { 48, 86 },
            duration = 3.4,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#120a26", "#2a1658", "#3d2f9c", "#3f68d4", "#3fa8ec", "#86e0ff", "#d6f8ff", "#ffffff" },
                ["accent"] = new[] { "#7a3ae4", "#b682ff", "#ecd2ff" },
                ["wind"] = 1.0,
                ["seed"] = 5.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose AGONY = Pose.of("turn", 1.15, "crouch", 0, "hy", -1, "fx", -14, "fy", -36, "bx", 15, "by", -36, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(-0.2, READY),
                new Key(0.05, Pose.of("turn", 1, "crouch", 3, "fx", -9, "fy", -16, "bx", 10, "by", -16, "ffx", -3, "fbx", 4)),
                new Key(0.3, AGONY),
                new Key(3.4, AGONY),
            },
        };

        public override Act act => ACT;

        private const double FLASH = 0.42, WHITE_T = 0.07, P0 = FLASH + WHITE_T, PEEL = 1.2, CORE_Y = -20;

        public override double actorAlpha(double t, Opts o) => t < FLASH - 0.1 ? 1 : 0;

        private sealed class MoteItem
        {
            public double x, y, vx, vy, life, max, lift, seed;
            public int c, kind;
            public int[] cool;
            public bool own, rest;
        }

        private int[] C, A;
        private int[][] COOL;
        private double W, top, H, t;
        private bool flashed;
        private Rng R;
        private SpawnBody body;
        private List<RimCell> rim;
        private Particles ps;
        private Lights lights;
        private List<MoteItem> motes;

        private static double front(double t) => -0.06 + 1.14 * ease.inOutSine(clamp((t - P0) / PEEL));
        private static double gust(double t) => 0.7 + 0.5 * (noise(t * 1.6, 11) * 0.5 + 0.5);

        private void letGo(SpawnBodyPx b)
        {
            b.gone = true;
            bool lo = b.y > -9 && R.chance(0.22);
            int kind = lo ? 2 : R.chance(0.42) ? 1 : R.chance(0.07) ? 3 : 0;
            if (kind == 3)
            {
                ps.spawn(P.STAR, b.x, b.y, R.range(-6, 14) * W, R.range(-26, -8), R.range(0.6, 1.1), R.chance(0.5) ? C[6] : WHITE, R.range(1, 2.2));
                return;
            }
            double life = kind == 2 ? R.range(0.7, 1.2) : kind == 1 ? R.range(0.25, 0.5) : R.range(0.9, 1.7);
            double @out = (b.x + 0.5) * R.range(2, 6);
            motes.Add(new MoteItem
            {
                x = b.x + 0.5,
                y = b.y + 0.5,
                vx = (@out + R.range(-6, 16)) * (kind == 2 ? 0.4 : 1),
                vy = kind == 2 ? R.range(-30, -8) : R.range(-46, -8),
                life = life,
                max = life,
                c = b.c,
                kind = kind,
                lift = R.range(0.4, 1.4),
                cool = COOL[R.chance(0.3) ? 1 : R.chance(0.3) ? 2 : 0],
                own = R.chance(0.2),
                seed = R.range(0, 100),
            });
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            A = fit(o.colors("accent"), 3);
            W = o.num("wind", 1);
            R = new Rng(o.num("seed", 5));
            COOL = new[]
            {
                new[] { C[6], C[5], C[5], C[4] },
                new[] { A[2], A[1], A[1], A[0] },
                new[] { WHITE, C[6], C[5], C[5] },
            };
            body = bodyOf(o.as_<Actor>("actor"), C);
            rim = rimOf(body);
            top = body.y;
            H = body.h;
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { C[7], C[6], C[5], C[3] } });
            lights = new Lights();
            motes = new List<MoteItem>();
            foreach (var b in body.list)
            {
                double u = (b.y - top) / H;
                b.key = u + 0.14 * (rand(b.mx, b.my, 3) - 0.5) + 0.05 * noise(b.mx * 0.45, 7) - (b.edge ? 0.03 : 0);
                b.gone = false;
            }
            t = 0;
            flashed = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < FLASH - 0.05 && R.chance(0.55))
            {
                double a = R.range(0, TAU), D = R.range(22, 44), T = R.range(0.16, 0.26), v = (D * 3) / (Math.Exp(3 * T) - 1);
                double x = cos(a) * D, y = Math.Min(CORE_Y + sin(a) * D * 0.9, -3), l = orOne(hypot(x, y - CORE_Y));
                ps.spawn(P.STREAK, x, y, (-x / l) * v, ((CORE_Y - y) / l) * v, T, R.chance(0.5) ? C[6] : C[5]);
            }
            if (!flashed && t >= FLASH)
            {
                flashed = true;
                lights.add(0, CORE_Y, 64, C[4], 0.85, 0.6);
                lights.add(0, CORE_Y, 30, WHITE, 0.8, 0.14);
                for (var i = 0; i < 14; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(50, 150);
                    ps.spawn(P.STAR, R.range(-6, 6), CORE_Y + R.range(-10, 10), cos(a) * sp, sin(a) * sp * 0.7 - 25, R.range(0.35, 0.8), R.pick(new[] { WHITE, C[6], C[5] }), R.range(0.6, 1.8));
                }
            }
            if (t >= P0)
            {
                double f = front(t);
                foreach (var b in body.list) if (!b.gone && b.key < f) letGo(b);
            }
            double g = gust(t) * (1 - 0.55 * smooth(P0 + PEEL, P0 + PEEL + 1.2, t));
            for (var i = motes.Count - 1; i >= 0; i--)
            {
                var m = motes[i];
                if ((m.life -= dt) <= 0) { motes.RemoveAt(i); continue; }
                if (m.kind == 2)
                {
                    if (m.rest) continue;
                    m.vx += (W * 30 * g - m.vx * 1.2) * dt;
                    m.vy += 260 * dt - m.vy * 1.2 * dt;
                    m.x += m.vx * dt;
                    double ny = m.y + m.vy * dt;
                    if (m.vy > 0 && ny >= -0.5)
                    {
                        if (m.vy > 50) { m.vy *= -0.35; m.vx *= 0.6; m.y = -0.6; }
                        else { m.rest = true; m.y = -0.5; }
                    }
                    else m.y = ny;
                    continue;
                }
                double age = m.max - m.life, k = Math.Min(1, age / 0.15);
                double fx = W * (100 * g + 30 * noise2(m.x * 0.07, m.y * 0.07 - t * 0.8, 3)) * k;
                double fy = (-30 * m.lift + 42 * noise2(m.x * 0.06 + 40, m.y * 0.06 - t * 1.1, 5)) * k;
                double drag = m.kind == 1 ? 3 : 1.5;
                m.vx += (fx - m.vx * drag) * dt;
                m.vy += (fy - m.vy * drag) * dt;
                m.x += m.vx * dt;
                m.y += m.vy * dt;
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            double k = (t - FLASH) / 0.5;
            if (k > 0 && k < 1) band(p, 0, 0, 6 + 30 * ease.outCubic(k), 0.18, Math.Max(1, 3.5 * (1 - k)), 1.15 - k, C, (g) => sin(g) < 0, k < 0.12);
            double pool = smooth(0.1, FLASH, t) * (1 - smooth(P0 + PEEL * 0.8, P0 + PEEL + 0.6, t));
            if (pool > 0) p.glow(0, -1, 30, C[4], 0.22 * pool);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            double f = front(t);
            if (t < FLASH)
            {
                double kd = t / FLASH;
                double fr = Math.Floor(t * 30);
                foreach (var c in rim)
                {
                    double h = rand(c.mx * 61 + c.my, fr, 7);
                    if (h < 0.12 + 0.62 * kd * kd) p.px(c.x, c.y, kd > 0.72 && rand(c.mx, c.my, fr) < 0.5 ? WHITE : h < 0.2 ? C[6] : C[5]);
                }
                p.glow(0, CORE_Y, 26, C[4], 0.42 * kd);
                p.glow(0, CORE_Y, 12, C[6], 0.25 * kd * kd);
            }
            if (t >= FLASH - 0.1)
            {
                double shake = t < FLASH ? (((int)Math.Floor(t * 60)) % 2 != 0 ? 1 : -1) * 0.6 : 0;
                bool white = t >= FLASH && t < P0;
                foreach (var b in body.list)
                {
                    if (b.gone) continue;
                    int c;
                    if (white) c = b.edge ? C[6] : WHITE;
                    else if (t < FLASH) c = b.edge ? mix(b.c, C[6], 0.7) : mix(b.c, C[5], 0.25);
                    else
                    {
                        double d = b.key - f;
                        var aboveCell = body.cell(b.mx, b.my - 1);
                        bool above = !body.on(b.mx, b.my - 1) || aboveCell.gone;
                        c = above && d < 0.06 ? WHITE : d < 0.03 ? mix(b.c, C[6], 0.7) : d < 0.1 ? mix(b.c, C[5], 0.4) : b.edge ? mix(b.c, C[5], 0.5) : mix(b.c, C[4], 0.16);
                    }
                    p.px(b.x + shake, b.y, c);
                }
                if (white)
                {
                    p.glow(0, CORE_Y, 34, C[5], 0.7);
                    sparkle(p, 0, CORE_Y - 3, 9, C[6], C[4], 0.5);
                }
            }
            if (t >= P0 && f < 1.05)
            {
                double fy = top + clamp(f) * H, k2 = 1 - smooth(0.85, 1.05, f);
                p.glowLine(-10, fy, 10, fy, 8, C[5], 0.32 * k2);
                p.glow(0, fy, 22, C[4], 0.2 * k2);
            }
            double k = (t - FLASH) / 0.5;
            if (k > 0 && k < 1) band(p, 0, 0, 6 + 30 * ease.outCubic(k), 0.18, Math.Max(1, 3.5 * (1 - k)), 1.15 - k, C, (g) => sin(g) >= 0, k < 0.12);
            foreach (var m in motes)
            {
                double age = m.max - m.life, k2 = m.life / m.max, a = k2 < 0.35 ? k2 / 0.35 : 1;
                int c;
                if (age < 0.034) c = mix(m.c, WHITE, 0.55);
                else if (age < 0.06) c = WHITE;
                else if (age < 0.15) c = m.cool[0];
                else
                {
                    double u = (age - 0.15) / Math.Max(0.05, m.max - 0.15);
                    int cc = m.cool[1 + Math.Min(2, (int)Math.Floor(u * 3))];
                    c = m.own && u < 0.5 ? mix(m.c, cc, 0.55) : cc;
                    if (m.kind == 0 && sin(t * 21 + m.seed) > 0.8) c = m.cool[0];
                }
                if (m.kind == 2)
                {
                    p.dot(m.x, m.y, c, a);
                    p.glow(m.x, m.y, 3, C[5], 0.3 * k2);
                    continue;
                }
                double sp = hypot(m.vx, m.vy), ux = m.vx / orOne(sp), uy = m.vy / orOne(sp);
                if (sp > 30 && m.kind == 0) p.dot(m.x - ux * 1.2, m.y - uy * 1.2, scale(c, 0.6), a * 0.85);
                if (sp > 85 && m.kind == 0) p.dot(m.x - ux * 2.4, m.y - uy * 2.4, scale(c, 0.4), a * 0.6);
                p.dot(m.x, m.y, c, a);
                if (k2 > 0.15) p.glow(m.x, m.y, 2.5, c, (m.kind == 1 ? 0.16 : 0.11) * k2);
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
