// The soft, top-lit smoke puffs (a body, a denser core, a lit cap) follow Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/spawn/poof.js@21beaeee7a5b83d79bae533862b967f901312956
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Poof : Effect
    {
        public const string ID = "spawn/poof";

        private static readonly Meta META = new Meta
        {
            name = "Poof",
            desc = "A cartoon death poof: a white pop, a ring of soft round smoke balls bursting out between speed lines, little stars spinning off, and the cloud lifting and thinning away.",
            tags = new[] { "spawn", "death", "despawn", "smoke", "poof", "cartoon", "one-shot" },
            size = new double[] { 112, 92 },
            origin = new double[] { 56, 80 },
            duration = 1.6,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#2a2440", "#5e5878", "#9a94b4", "#cdc8e0", "#f2f0fa", "#ffffff" },
                ["stars"] = new[] { "#ffd84a", "#fff3a6", "#ffffff" },
                ["seed"] = 21.0,
            },
        };

        public override Meta meta => META;

        private const double CY = -17;

        private sealed class Ball
        {
            public double x, y, vx, vy, r0, r1, life, max, delay;
        }

        private sealed class LineSpec
        {
            public double a, r1, d;
        }

        private int[] C, S;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private List<Ball> balls;
        private List<LineSpec> lines;
        private double t;

        private static double radius(Ball b)
        {
            double age = b.max - b.life, u = age / b.max;
            double grow = b.r0 + (b.r1 - b.r0) * ease.outBack(clamp(age / 0.22), 2), breathe = 1 + 0.06 * sin(age * 14 + b.r1);
            return grow * breathe * (u < 0.62 ? 1 : 1 - ease.inBack(clamp((u - 0.62) / 0.38), 1.4));
        }

        private void drawBall(Painter p, Ball b, int layer)
        {
            double age = b.max - b.life, r = radius(b), a = Math.Min(1, age * 20);
            bool lit = age < 0.12;
            if (r < 0.6) return;
            double hy = (b.y - CY + 6) / 14;
            bool lo = hy > 0.4, hi = hy < -0.3;
            if (layer == 0) p.disc(b.x + r * 0.16, b.y + r * 0.2, r, lit ? C[3] : lo ? C[1] : C[2], 0.8 * a);
            else if (layer == 1) p.disc(b.x - r * 0.06, b.y - r * 0.08, r * 0.86, lit ? C[4] : lo ? C[2] : C[3], 0.88 * a);
            else if (!lo || lit)
            {
                p.disc(b.x - r * 0.28, b.y - r * 0.34, r * 0.42, lit || hi ? WHITE : C[4], 0.85 * a);
                if (age < 0.25) p.disc(b.x - r * 0.3, b.y - r * 0.38, r * 0.2, WHITE, 0.9 * a * (1 - age / 0.25));
            }
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 6);
            S = fit(o.colors("stars"), 3);
            R = new Rng(o.num("seed", 21));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, S[1], S[0], C[2] } });
            lights = new Lights();
            balls = new List<Ball>(21);
            lines = new List<LineSpec>(12);
            const int ring = 9;
            for (var i = 0; i < ring; i++)
            {
                double a = ((double)i / ring) * TAU + R.range(-0.2, 0.2), sp = R.range(95, 140), r = R.range(5, 7);
                balls.Add(new Ball { x = cos(a) * 3, y = CY + sin(a) * 3, vx = cos(a) * sp, vy = sin(a) * sp * 0.8 - 12, r0 = r * 0.5, r1 = r, life = R.range(0.7, 1.05), delay = R.range(0, 0.03) });
            }
            for (var i = 0; i < 5; i++)
            {
                double a = R.range(0, TAU), sp = R.range(20, 60);
                balls.Add(new Ball { x = cos(a) * 2, y = CY + sin(a) * 2, vx = cos(a) * sp, vy = sin(a) * sp - 16, r0 = 4, r1 = R.range(6.5, 8.5), life = R.range(0.85, 1.2), delay = R.range(0.02, 0.06) });
            }
            for (var i = 0; i < 7; i++)
            {
                double a = R.range(0, TAU), sp = R.range(170, 240), r = R.range(2.2, 3.6);
                balls.Add(new Ball { x = cos(a) * 4, y = CY + sin(a) * 4, vx = cos(a) * sp, vy = sin(a) * sp * 0.75 - 10, r0 = r * 0.6, r1 = r, life = R.range(0.32, 0.5), delay = R.range(0.01, 0.04) });
            }
            foreach (var b in balls) b.max = b.life;
            for (var i = 0; i < 12; i++)
            {
                double a = (i / 12.0) * TAU + R.range(-0.12, 0.12) + 0.13, sa = sin(a);
                lines.Add(new LineSpec { a = a, r1 = Math.Min(R.range(24, 34), sa > 0.1 ? (-2 - CY) / sa : 99), d = R.range(0, 0.04) });
            }
            for (var i = 0; i < 7; i++)
            {
                double a = R.range(-PI, 0.3), sp = R.range(70, 125);
                ps.spawn(P.STAR, cos(a) * 6, CY + sin(a) * 6, cos(a) * sp, sin(a) * sp - 30, R.range(0.55, 0.95), R.pick(new[] { S[2], S[1], S[1], S[0] }), R.range(1.3, 2.4), R.range(0.02, 0.1));
            }
            for (var i = 0; i < 10; i++)
            {
                double a = R.range(0, TAU), sp = R.range(40, 110);
                ps.spawn(P.STAR, cos(a) * 5, CY + sin(a) * 5, cos(a) * sp, sin(a) * sp - 20, R.range(0.3, 0.6), R.pick(new[] { WHITE, S[1] }), 0.6, R.range(0, 0.08));
            }
            for (var i = 0; i < 6; i++)
            {
                double s = R.sign();
                ps.spawn(P.DUST, s * R.range(1, 6), -1, s * R.range(25, 70), -R.range(2, 10), R.range(0.4, 0.7), C[2], R.range(1.6, 3), R.range(0.02, 0.08));
            }
            lights.add(0, CY, 46, C[4], 0.8, 0.4);
            lights.add(0, CY, 22, WHITE, 0.8, 0.1);
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            for (var i = balls.Count - 1; i >= 0; i--)
            {
                var b = balls[i];
                if (b.delay > 0) { b.delay -= dt; continue; }
                if ((b.life -= dt) <= 0)
                {
                    if (b.r1 > 4) ps.spawn(P.STAR, b.x, b.y, 0, -8, 0.22, WHITE, 0.6);
                    balls.RemoveAt(i);
                    continue;
                }
                b.vx -= b.vx * 7 * dt;
                b.vy -= b.vy * 7 * dt + 30 * dt;
                b.x += b.vx * dt;
                b.y = Math.Min(b.y + b.vy * dt, -radius(b) * 0.7);
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            double s = 1 - smooth(0.1, 0.9, t);
            if (s > 0) p.glow(0, -1, 26, C[4], 0.25 * s);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            for (var layer = 0; layer < 3; layer++)
                foreach (var b in balls) if (b.delay <= 0) drawBall(p, b, layer);
            if (t < 0.07)
            {
                double k = t / 0.07;
                p.circle(0, CY, 9 + 3 * k, C[4]);
                p.circle(0, CY, 7 + 3 * k, WHITE);
                flare(p, 0, CY, 20 * (1 - k * 0.5), 1 - k, C);
            }
            double rk = (t - 0.03) / 0.2;
            if (rk > 0 && rk < 1) p.ring(0, CY, 8 + 18 * ease.outCubic(rk), Math.Max(1, 2.5 * (1 - rk)), rk < 0.3 ? WHITE : C[4], 1.1 - rk);
            foreach (var l in lines)
            {
                double u = (t - l.d) / 0.2;
                if (u <= 0 || u >= 1) continue;
                double head = 8 + (l.r1 - 8) * ease.outExpo(clamp(u / 0.6)), tail = 8 + (l.r1 - 8) * ease.inCubic(u), ca = cos(l.a), sa = sin(l.a);
                p.line(ca * tail, CY + sa * tail, ca * head, CY + sa * head, colorFn((double v) => v > 0.6 ? WHITE : C[4]));
                p.glowLine(ca * tail, CY + sa * tail, ca * head, CY + sa * head, 3, C[4], 0.25);
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
