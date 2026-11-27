// The open-sided star, the spark cone off the surface, the chips, dust and smoke are adapted from Sprite Fusion's
// open-source impact (https://www.spritefusion.com/pixel-art-vfx/impact), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/impacts/bullet-impact.js@88ac95432599715b51462367f11203cff207ea95
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ImpactsLib;

namespace PixelFx.Effects
{
    public sealed class BulletImpact : Effect
    {
        public const string ID = "impacts/bullet-impact";

        private static readonly Meta META = new Meta
        {
            name = "Bullet impact",
            desc = "A bullet hits a wall on the right: a hot half-star, sparks sprayed back in a cone, a puff of grit, chips that fall and bounce, a pock mark cooling to soot.",
            tags = new[] { "impact", "bullet", "gun", "wall", "sparks", "debris", "directional", "one-shot" },
            size = new double[] { 152, 100 },
            origin = new double[] { 116, 84 },
            duration = 1.4,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#4a1712", "#c9281f", "#f2561d", "#ff8a2a", "#ffe26b", "#fff3a6", "#ffffff" }, ["stone"] = "#5b5079", ["height"] = 24.0, ["seed"] = 6.0 },
        };

        public override Meta meta => META;

        // the wall's face looks left (N); the bullet came in level, a touch downward, and the spray bounces back off it
        private const double N = Math.PI, IN = 0.08, B_ = Math.PI - IN;
        private static bool open(double a) => cos(a - N) > -0.25;

        private int[] C;
        private Stone st;
        private double X, Y, D;
        private Particles ps;
        private Lights lights;
        private List<Spike> sp;
        private readonly List<int[]> rim = new List<int[]>();
        private double[][] cracks;
        private double t;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            st = stone(o.color("stone"));
            var R = new Rng(o.num("seed"));
            X = 0;
            Y = -o.num("height");
            Func<double, double> floor = _ => 0;
            D = META.duration;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[6], C[5], C[4], C[2] } });
            lights = new Lights();
            sp = spikes(R, 9, B_, len0: 7, len1: 10.5, w0: 1.6, w1: 2.1, fwd: 1.8, back: 0.4);
            foreach (var s in sp)
                if (cos(s.a - N) < -0.2) s.len *= 0.3;
            // the pock mark: a ragged hole with a rim that glows and cools
            rim.Clear();
            for (var y = -2; y <= 2; y++)
                for (var x = 0; x <= 3; x++)
                {
                    var d = hypot((x - 1) / 1.6, y / 2.1) + rand(x, y, o.num("seed")) * 0.35;
                    if (d < 0.75) rim.Add(new[] { x, y, 0 });
                    else if (d < 1.25) rim.Add(new[] { x, y, 1 });
                }
            cracks = new double[3][];
            for (var i = 0; i < 3; i++)
            {
                double a = R.range(-1.2, 1.2), L = R.range(2, 4.5);
                cracks[i] = new[] { cos(a) * 2.2 + 1, sin(a) * 2.2, cos(a) * (2.2 + L) + 1, sin(a) * (2.2 + L) };
            }

            lights.add(X - 4, Y, 40, C[4], 0.6, 0.22);
            lights.add(X - 2, Y, 14, WHITE, 0.6, 0.06);
            // sparks bounce back off the wall in a cone
            for (var i = 0; i < 18; i++)
            {
                double a = B_ + R.range(-1, 1) * 0.8, v = R.range(170, 450);
                ps.spawn(P.SPARK, X - 1, Y, cos(a) * v, sin(a) * v - 30, R.range(0.12, 0.4), WHITE, 1, i > 13 ? R.range(0.01, 0.04) : 0);
            }
            // chips of the wall: flung out, falling, bouncing once and settling
            for (var i = 0; i < 8; i++)
            {
                double a = N + R.range(-0.8, 0.6), v = R.range(60, 190);
                ps.spawn(P.GRIT, X - 1, Y + R.range(-1, 1), cos(a) * v, sin(a) * v - R.range(20, 70), R.range(0.9, 1.3), R.pick(new[] { st.light, st.body, st.body, st.lip }), i < 3 ? 2 : 1);
            }
            // a puff of grit dust and a wisp of smoke drifting off
            for (var i = 0; i < 9; i++)
            {
                double a = N + R.range(-1.1, 1.1), v = R.range(15, 60);
                ps.spawn(P.DUST, X - 2, Y + R.range(-1.5, 1.5), cos(a) * v, sin(a) * v, R.range(0.3, 0.55), R.chance(0.5) ? st.dust : mix(st.dust, WHITE, 0.25), R.range(1.2, 2.3));
            }
            ps.spawn(P.SMOKE, X - 4, Y, R.range(-10, -4), R.range(-16, -8), R.range(0.8, 1.2), st.dust, R.range(1.8, 2.4), 0.05);
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // the pock mark: white-hot, cooling through the ramp to a dark rim, fading at the very end
            double heat = pow(clamp(1 - t / 0.9), 1.3), fade = 1 - smooth(D - 0.45, D - 0.1, t);
            if (fade > 0)
            {
                foreach (var c in cracks) p.line(X + c[0], Y + c[1], X + c[2], Y + c[3], heat > 0.5 ? C[3] : st.shade, fade * (heat > 0.5 ? 1 : 0.85));
                foreach (var q in rim)
                {
                    int x = q[0], y = q[1], k = q[2];
                    var h = heat * (k != 0 ? 0.85 : 1.15);
                    p.dot(X + x, Y + y, k == 0 && h < 0.75 ? SOOT : h > 0.85 ? WHITE : h > 0.6 ? C[5] : h > 0.4 ? C[4] : h > 0.22 ? C[3] : h > 0.1 ? C[2] : st.shade, fade);
                }
                if (heat > 0) p.glow(X + 1, Y, 6 + 6 * heat, C[3], 0.5 * heat);
            }
            // a half ring opening away from the wall
            var u = (t - 0.03) / 0.18;
            if (u >= 0 && u < 1)
            {
                var r = 5 + 12 * ease.outCubic(u);
                var c = u < 0.3 ? C[5] : u < 0.6 ? C[4] : C[3];
                for (double j = 0, n = Math.Ceiling(r * TAU * 1.3); j < n; j++)
                {
                    var g = (j / n) * TAU;
                    if (open(g)) p.dot(X + cos(g) * r, Y + sin(g) * r, c, 1.15 - u);
                }
            }
            ps.draw(p, "front");
            if (t < 0.03) star(p, X, Y, sp, 1, 1, new[] { C[2], C[5], C[4], WHITE }, 1, 2.2);
            else if (t < 0.06) star(p, X, Y, sp, 1.25, 0.55, new[] { C[1], C[4], C[3], C[5] }, 1, 2.2);
            var pop = exp(-t / 0.045);
            if (pop > 0.02)
            {
                p.glow(X - 2, Y, 22, C[3], 0.6 * pop);
                p.glow(X - 1, Y, 8, WHITE, 0.5 * pop);
                p.glowLine(X + 1, Y - 16, X + 1, Y + 16, 4, C[4], 0.4 * pop); // light grazing the wall's face
            }
            lights.draw(p);
        }
    }
}
