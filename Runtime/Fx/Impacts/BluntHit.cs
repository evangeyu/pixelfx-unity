// The clods and the dust they kick up are adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/impacts/blunt-hit.js@f21317155d505cf1a7e923da26bff062a062edeb
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ImpactsLib;

namespace PixelFx.Effects
{
    public sealed class BluntHit : Effect
    {
        public const string ID = "impacts/blunt-hit";

        private static readonly Meta META = new Meta
        {
            name = "Blunt hit",
            desc = "A heavy, soft thud: a white-hot lumpy blob cools to cream in a warm pool of light, inked wedges jab out and snap back, a squashed ring of dust puffs swells and drifts, clods drop.",
            tags = new[] { "impact", "hit", "blunt", "punch", "club", "thump", "dust", "comic", "one-shot" },
            size = new double[] { 128, 88 },
            origin = new double[] { 64, 72 },
            duration = 0.9,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#1d1620", "#4a3a3c", "#7d6a66", "#b09c90", "#dccab4", "#f6ead2", "#ffffff" },
                ["warm"] = "#ffc98a",
                ["dust"] = "#b7a8a6",
                ["clod"] = "#6e5a5a",
                ["height"] = 22.0,
                ["seed"] = 9.0,
            },
        };

        public override Meta meta => META;

        // a lumpy outline: radius at angle a for a blob of radius r
        private static double lump(double r, double a, double ph) => r * (1 + 0.15 * sin(5 * a + ph) + 0.08 * sin(9 * a + ph * 2.3));

        private sealed class Wedge
        {
            public double a, len, w, r0, t0, out_, back;
        }

        private sealed class Puff
        {
            public double x, y, vx, vy, r, life, max, t0, lift;
        }

        private int[] C;
        private Rng R;
        private double X, Y, PH;
        private int WARM, DUST;
        private Stone st;
        private Lights lights;
        private Bits bits;
        private Wedge[] wedges;
        private List<Puff> puffs;
        private List<Puff> kicks;
        private double t;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            R = new Rng(o.num("seed"));
            X = 0;
            Y = -o.num("height");
            PH = R.range(0, TAU);
            Func<double, double> floor = _ => 0;
            WARM = o.color("warm");
            DUST = o.color("dust");
            st = stone(o.color("clod"));
            lights = new Lights();
            bits = new Bits(floor);
            // a warm pool of light, a white-hot heart, and a glow on the floor below
            lights.add(X, Y, 48, WARM, 0.6, 0.4);
            lights.add(X, Y, 16, WHITE, 0.6, 0.07);
            lights.add(X, -2, 36, WARM, 0.25, 0.4);
            // inked wedges: each jabs out at its own length and pace, then snaps back
            wedges = new Wedge[9];
            for (var i = 0; i < 9; i++)
                wedges[i] = new Wedge { a = (i / 9.0) * TAU + R.range(-0.2, 0.2), len = R.range(6, 15), w = R.range(3.2, 5), r0 = R.range(13, 16), t0 = R.range(0.015, 0.04), out_ = R.range(0.04, 0.06), back = R.range(0.09, 0.14) };
            // the squash ring: soft puffs flung out from the blob's rim, wider than tall, each its own size, pace and life
            puffs = new List<Puff>();
            for (var i = 0; i < 30; i++)
            {
                var a = (i / 30.0) * TAU + R.range(-0.12, 0.12);
                var side = Math.Abs(cos(a));
                var v = R.range(40, 140) * (0.6 + 0.5 * side);
                puffs.Add(new Puff { x = X + cos(a) * 9, y = Y + sin(a) * 6, vx = cos(a) * v, vy = sin(a) * v * 0.5, r = R.range(2.4, 6.2) * (0.75 + 0.35 * side), life = R.range(0.35, 0.85), max = 0, t0 = R.range(0.03, 0.1), lift = R.range(4, 16) });
            }
            // and a few that billow up off the top and hang longer
            for (var i = 0; i < 5; i++)
                puffs.Add(new Puff { x = X + R.range(-6, 6), y = Y - R.range(3, 6), vx = R.range(-30, 30), vy = -R.range(20, 45), r = R.range(3.5, 5.5), life = R.range(0.6, 0.85), max = 0, t0 = R.range(0.05, 0.1), lift = R.range(14, 24) });
            foreach (var q in puffs) q.max = q.life;
            // heavier clods knocked loose: they arc out, drop to the floor, bounce once and settle
            for (var i = 0; i < 5; i++)
            {
                var s = R.sign();
                double a = -Math.PI / 2 + s * R.range(0.5, 1.3), v = R.range(70, 140);
                bits.add(new Bit { kind = B.CHUNK, x = X + s * R.range(4, 8), y = Y + R.range(-3, 3), vx = cos(a) * v, vy = sin(a) * v, g = 1, drag = 0.6, bounce = 0.28, life = R.range(0.65, 0.85), a = R.range(0, TAU), va = s * R.range(8, 16), s = R.chance(0.4) ? 2 : 1, data = rockShape(R), aux = 0 });
            }
            kicks = new List<Puff>();
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            foreach (var q in puffs)
            {
                if (t < q.t0) continue;
                q.life -= dt;
                q.vx -= q.vx * 4.5 * dt;
                q.vy -= q.vy * 4.5 * dt + q.lift * dt; // they slow, and lift a little as they thin
                q.x += q.vx * dt;
                q.y += q.vy * dt;
            }
            foreach (var b in bits.list) b.aux = b.vy;
            bits.update(dt);
            // a clod hitting the floor kicks a little dust
            foreach (var b in bits.list)
                if (b.aux > 60 && b.vy <= 0)
                {
                    for (var i = 0; i < 2; i++) kicks.Add(new Puff { x = b.x, y = -1, vx = R.sign() * R.range(8, 22), vy = -R.range(3, 10), r = R.range(1.2, 2), life = 0.4, max = 0.4, t0 = 0 });
                    b.aux = 0;
                }
            foreach (var q in kicks)
            {
                q.life -= dt;
                q.vx -= q.vx * 4 * dt;
                q.vy -= q.vy * 4 * dt;
                q.x += q.vx * dt;
                q.y += q.vy * dt;
            }
            lights.update(dt);
        }

        private void puff(Painter p, Puff q)
        {
            var k = q.life / q.max;
            if (t < q.t0 || k <= 0) return;
            double r = q.r * (0.7 + (1 - k) * 0.85), a = pow(k, 1.25) * Math.Min(1, (t - q.t0) / 0.03);
            var c = mix(DUST, WARM, clamp(1 - (t - 0.03) / 0.25) * 0.55);
            p.disc(q.x, q.y, r, c, alphaFn(d => 0.58 * a * (1 - d * d * 0.75)));
            p.disc(q.x - r * 0.22, q.y - r * 0.32, r * 0.58, mix(c, WHITE, 0.55), alphaFn(d => 0.48 * a * (1 - d * d)));
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // dust: each puff swells and thins, warm-lit at first, its top catching the light
            foreach (var q in puffs) puff(p, q);
            foreach (var q in kicks) puff(p, q);
            foreach (var b in bits.list) rock(p, b, st);
            // the blob: white-hot and lumpy for a frame, then cream and a little bigger, then gone into the dust
            if (t < 0.058)
            {
                var f = t < 0.025 ? 0 : 1;
                double R0 = f != 0 ? 13.5 : 11.5;
                p.shade(X - R0 * 1.4, Y - R0 * 1.4, X + R0 * 1.4, Y + R0 * 1.4, (x, y, out_) =>
                {
                    double dx = x - X, dy = (y - Y) * (f != 0 ? 1.25 : 1.1), d = hypot(dx, dy), ro = lump(R0, Math.Atan2(dy, dx), PH + f * 0.6);
                    if (d > ro) return 0;
                    var q = d / ro;
                    return f == 0 ? (q < 0.55 ? WHITE : q < 0.86 ? C[5] : C[4]) : q < 0.3 ? WHITE : q < 0.72 ? C[5] : q < 0.9 ? C[4] : C[3];
                });
            }
            // inked wedges jab out from the blob and snap back
            foreach (var w in wedges)
            {
                var u = t - w.t0;
                if (u < 0 || u > w.out_ + w.back) continue;
                double s = u < w.out_ ? ease.outCubic(u / w.out_) : 1 - ease.inQuad((u - w.out_) / w.back), L = w.len * s;
                if (L < 1.5) continue;
                double ca = cos(w.a), sa = sin(w.a), r0 = w.r0 + 2 * s, hw = (w.w * (0.6 + 0.4 * s)) / 2;
                double tip0 = X + ca * r0, tip1 = Y + sa * r0, end0 = X + ca * (r0 + L), end1 = Y + sa * (r0 + L), n0 = -sa * hw, n1 = ca * hw;
                double[][] wedge(double g) => new[]
                {
                    new[] { tip0 - ca * g, tip1 - sa * g },
                    new[] { end0 + n0 * (1 + g * 0.45) + ca * g, end1 + n1 * (1 + g * 0.45) + sa * g },
                    new[] { end0 - n0 * (1 + g * 0.45) + ca * g, end1 - n1 * (1 + g * 0.45) + sa * g },
                };
                p.poly(wedge(1), C[1]);
                p.poly(wedge(0), u < w.out_ + 0.02 ? WHITE : C[5]);
            }
            var pop = exp(-t / 0.06);
            if (pop > 0.02) p.glow(X, Y, 28, WARM, 0.5 * pop);
            lights.draw(p);
        }
    }
}
