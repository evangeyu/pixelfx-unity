// The two-tone spark spray and the light pop are adapted from Sprite Fusion's open-source impact
// (https://www.spritefusion.com/pixel-art-vfx/impact), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/impacts/hit-spark.js@970f6a183cf1f0c4c46415b634f283ffe71469db
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class HitSpark : Effect
    {
        public const string ID = "impacts/hit-spark";

        private static readonly Meta META = new Meta
        {
            name = "Hit spark",
            desc = "The everyday hit: a sharp, lopsided cross flare with one long ray along the blow round a white diamond core, then a cone of sparks and hot chips that fall and bounce.",
            tags = new[] { "impact", "hit", "spark", "combat", "directional", "one-shot" },
            size = new double[] { 136, 80 },
            origin = new double[] { 44, 64 },
            duration = 0.5,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#4a1712", "#c9281f", "#f2561d", "#ff8a2a", "#ffe26b", "#fff3a6", "#ffffff" }, ["height"] = 20.0, ["aim"] = 0.1, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        // one ray of the cross: fat at the root, a hair at the tip, white cooling outward; from..to draws a stretch of it
        private static void ray(Painter p, double x, double y, double a, double L, double w, IReadOnlyList<int> C, double from = 0)
        {
            double c = Math.Cos(a), s = Math.Sin(a);
            for (var d = from * L; d <= L; d += 0.5)
            {
                double u = d / L, hw = w * Math.Pow(1 - u, 1.6);
                var col = u < 0.3 ? WHITE : u < 0.62 ? C[5] : u < 0.88 ? C[4] : C[3];
                p.px(x + c * d, y + s * d, col);
                if (hw > 0.45)
                    for (var o = 0.5; o <= hw; o += 0.5)
                    {
                        var oc = u < 0.3 && o < 1 ? C[5] : C[4];
                        foreach (var e in new[] { -o, o }) p.px(x + c * d - s * e, y + s * d + c * e, oc);
                    }
            }
        }

        // the core: a crisp white diamond with a pale rim
        private static void diamond(Painter p, double x, double y, double r, IReadOnlyList<int> C)
        {
            for (var dy = -r - 1; dy <= r + 1; dy++)
                for (var dx = -r - 1; dx <= r + 1; dx++)
                {
                    var m = Math.Abs(dx) + Math.Abs(dy);
                    if (m <= r) p.px(x + dx, y + dy, WHITE);
                    else if (m == r + 1) p.px(x + dx, y + dy, C[3]);
                }
        }

        private sealed class Ray
        {
            public double a, L, w;
        }

        private int[] C;
        private double X, Y, A;
        private Particles ps;
        private Lights lights;
        private Ray[] rays;
        private double t;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            var R = new Rng(o.num("seed"));
            X = 0;
            Y = -o.num("height");
            A = o.num("aim");
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[6], C[5], C[4], C[2] } });
            lights = new Lights();
            // the cross: a long thin ray along the blow, a stub behind, two unequal arms across, and a glint between
            var tilt = R.range(-0.08, 0.08);
            rays = new[]
            {
                new Ray { a = A + tilt, L = R.range(33, 37), w = 2.2 },
                new Ray { a = A + Math.PI + tilt, L = R.range(8, 10), w = 2.2 },
                new Ray { a = A - Math.PI / 2 + tilt, L = R.range(15, 18), w = 2.6 },
                new Ray { a = A + Math.PI / 2 + tilt, L = R.range(10, 12), w = 2.3 },
                new Ray { a = A - Math.PI / 4 + tilt, L = R.range(5, 7), w = 1 },
            };

            lights.add(X, Y, 38, C[4], 0.35, 0.18);
            lights.add(X + Math.Cos(A) * 10, Y + Math.Sin(A) * 10, 22, C[5], 0.45, 0.1);
            lights.add(X, -2, 26, C[3], 0.22, 0.22);
            // a cone of sparks sprayed on along the blow: they fall, bounce off the floor and die
            for (var i = 0; i < 9; i++)
            {
                double a = A + R.range(-0.6, 0.6) - 0.15, v = R.range(170, 360);
                ps.spawn(P.SPARK, X + 1, Y, Math.Cos(a) * v, Math.Sin(a) * v - 40, R.range(0.25, 0.45), WHITE, 1, i > 6 ? R.range(0.01, 0.03) : 0);
            }
            // hot pixel chips knocked off, tumbling down to tick off the floor
            for (var i = 0; i < 6; i++)
            {
                double a = A + R.range(-1.1, 0.5) - 0.3, v = R.range(70, 170);
                ps.spawn(P.GRIT, X + 1, Y, Math.Cos(a) * v, Math.Sin(a) * v - R.range(30, 80), R.range(0.35, 0.45), R.pick(new[] { C[5], C[4], C[4], C[3] }), 1);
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
            ps.draw(p);
            if (t < 0.025)
            {
                // the flash: the whole cross round the diamond
                foreach (var r in rays) ray(p, X, Y, r.a, r.L, r.w, C);
                diamond(p, X, Y, 4, C);
            }
            else if (t < 0.058)
            {
                // reaching further and thinning, the diamond still crisp
                foreach (var r in rays) ray(p, X, Y, r.a, r.L * 1.2, r.w * 0.55, C, 0.12);
                diamond(p, X, Y, 3, C);
            }
            else if (t < 0.092)
            {
                // only the long ray lingers, its root burning away
                var r = rays[0];
                ray(p, X, Y, r.a, r.L * 1.3, 0.6, new[] { C[0], C[1], C[2], C[3], C[3], C[4] }, 0.4);
            }
            var pop = exp(-t / 0.045);
            if (pop > 0.02)
            {
                p.glow(X, Y, 22, C[4], 0.3 * pop);
                p.glow(X, Y, 7, WHITE, 0.15 * pop);
                p.glowLine(X, Y, X + Math.Cos(A) * 26, Y + Math.Sin(A) * 26, 4, C[5], 0.25 * pop);
            }
            lights.draw(p);
        }
    }
}
