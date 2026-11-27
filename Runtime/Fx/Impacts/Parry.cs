// The star's key frames and the spark spray are adapted from Sprite Fusion's open-source impact
// (https://www.spritefusion.com/pixel-art-vfx/impact), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/impacts/parry.js@4c9960eb8015112b20dd8118240c9920c8300b15
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ImpactsLib;

namespace PixelFx.Effects
{
    public sealed class Parry : Effect
    {
        public const string ID = "impacts/parry";

        private static readonly Meta META = new Meta
        {
            name = "Parry",
            desc = "Two blades clash: their edges flash in an X, a white four-point star rings out, a ring breaks into arcs and a fan of gold sparks sprays up and rains down.",
            tags = new[] { "impact", "parry", "block", "clash", "sword", "metal", "sparks", "one-shot" },
            size = new double[] { 200, 112 },
            origin = new double[] { 100, 96 },
            duration = 1,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#2a1a08", "#6a4410", "#b07a1a", "#e8b030", "#ffe066", "#fff6c4", "#ffffff" }, ["height"] = 30.0, ["seed"] = 11.0 },
        };

        public override Meta meta => META;

        private int[] C;
        private double X, Y;
        private Particles ps;
        private Lights lights;
        private List<Spike> sp;
        private Seg[] segs;
        private double[] edges;
        private double t;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            var R = new Rng(o.num("seed"));
            X = 0;
            Y = -o.num("height");
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[4], C[4], C[3], C[2] } });
            lights = new Lights();
            // a hard four-point star: long arms on the axes, short ones between
            sp = new List<Spike>();
            for (var i = 0; i < 8; i++)
            {
                var a = (i * Math.PI) / 4 + R.range(-0.04, 0.04);
                var len = i % 2 != 0 ? R.range(6, 8) : i % 4 == 0 ? R.range(19, 22) : R.range(14, 17);
                sp.Add(new Spike { a = a, len = len, w = i % 2 != 0 ? 1.2 : 2.2 });
            }
            segs = new Seg[6];
            for (var i = 0; i < 6; i++)
            {
                var a = (i / 6.0) * TAU + R.range(-0.1, 0.1);
                var gap = R.range(0.55, 0.8);
                segs[i] = new Seg { a = a, gap = gap, dr = R.range(0.1, 0.35) };
            }
            // the two edges that met: lines crossing in an X
            var e0 = -0.62 + R.range(-0.08, 0.08);
            edges = new[] { e0, Math.PI + 0.62 + R.range(-0.08, 0.08) };

            lights.add(X, Y, 60, C[4], 0.65, 0.4);
            lights.add(X, Y, 22, WHITE, 0.8, 0.08);
            // the fan: sparks thrown up and out to both sides, arcing over and raining down to bounce on the floor
            for (var i = 0; i < 24; i++)
            {
                double s = i % 2 != 0 ? 1 : -1, a = -Math.PI / 2 + s * R.range(0.3, 1.3), v = R.range(130, 290);
                ps.spawn(P.SPARK, X + s * R.range(1, 3), Y, cos(a) * v, sin(a) * v, R.range(0.45, 0.85), WHITE, 1, i > 17 ? R.range(0.02, 0.07) : 0);
            }
            for (var i = 0; i < 8; i++)
            {
                double a = R.range(0, TAU), v = R.range(40, 110);
                ps.spawn(P.MOTE, X, Y, cos(a) * v, sin(a) * v - 20, R.range(0.3, 0.55), R.pick(new[] { C[5], C[6] }), 0.6, R.range(0, 0.04));
            }
            for (var i = 0; i < 3; i++)
            {
                double a = R.range(0, TAU), d = R.range(12, 26);
                ps.spawn(P.STAR, X + cos(a) * d, Y + sin(a) * d, 0, -3, R.range(0.22, 0.34), WHITE, R.range(1.6, 2.6), R.range(0.1, 0.3));
            }
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // the ring: rings out off the star and breaks into arcs that fly on and cool
            var u = (t - 0.03) / 0.36;
            if (u >= 0 && u < 1)
            {
                double r = 8 + 24 * ease.outCubic(u), brk = smooth(0.15, 0.6, u);
                var i = u < 0.15 ? 6 : u < 0.35 ? 5 : u < 0.6 ? 4 : 3;
                brokenRing(p, X, Y, r, Math.Max(1, 2.6 * pow(1 - u, 1.2)), segs, brk, C[i], C[Math.Max(2, i - 2)], u < 0.6 ? 1 : (1 - u) / 0.4, 1, 0);
                if (u < 0.5) p.glowRing(X, Y, r, 5, C[4], 0.3 * (1 - u / 0.5));
            }
            ps.draw(p);
            // the edges flash where they met
            if (t < 0.058)
                foreach (var a in edges)
                {
                    double ca = cos(a), sa = sin(a), L = t < 0.025 ? 26 : 32, k = t < 0.025 ? 1 : 0.6;
                    for (var d = -L; d <= L; d += 0.5)
                    {
                        var q = Math.Abs(d) / L;
                        p.dot(X + ca * d, Y + sa * d, q < 0.4 ? WHITE : q < 0.75 ? C[5] : C[4], q < 0.6 ? 1 : k * (1.3 - q));
                    }
                    p.glowLine(X - ca * L, Y - sa * L, X + ca * L, Y + sa * L, 4, C[5], 0.35 * k);
                }
            // the star: white, then bigger and gold as it thins, then just a glint
            if (t < 0.025) star(p, X, Y, sp, 1, 1, new[] { C[4], WHITE, WHITE, WHITE }, 1, 2.6);
            else if (t < 0.058) star(p, X, Y, sp, 1.25, 0.65, new[] { C[2], C[5], C[6], WHITE }, 1, 2.6);
            else if (t < 0.092) star(p, X, Y, sp, 1.4, 0.3, new[] { C[2], C[4], C[5], C[6] }, 1, 2);
            var pop = exp(-t / 0.05);
            if (pop > 0.02)
            {
                p.glow(X, Y, 30, C[4], 0.5 * pop);
                p.glow(X, Y, 10, WHITE, 0.4 * pop);
            }
            lights.draw(p);
        }
    }
}
