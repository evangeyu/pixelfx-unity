// The glancing star, the tracer that streaks off, the skid on the surface and the spark spray are adapted from
// Sprite Fusion's open-source impact (https://www.spritefusion.com/pixel-art-vfx/impact), MIT License,
// Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/impacts/ricochet.js@1bc4202629dcd6399dc32e914e423e7c68e4f90a
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ImpactsLib;

namespace PixelFx.Effects
{
    public sealed class Ricochet : Effect
    {
        public const string ID = "impacts/ricochet";

        private static readonly Meta META = new Meta
        {
            name = "Ricochet",
            desc = "A tracer streaks down onto the floor, glances off with a white-hot star and skips away at an angle, leaving a glowing skid while sparks skitter along the ground.",
            tags = new[] { "impact", "ricochet", "bullet", "tracer", "sparks", "ground", "directional", "one-shot" },
            size = new double[] { 232, 84 },
            origin = new double[] { 64, 60 },
            duration = 1.1,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#4a1712", "#c9281f", "#f2561d", "#ff8a2a", "#ffe26b", "#fff3a6", "#ffffff" }, ["stone"] = "#5b5079", ["seed"] = 8.0 },
        };

        public override Meta meta => META;

        private const double HIT = 0.05, SPEED = 760, IN = 0.32, OUT = -0.21; // when it lands, how fast it flies, the angles in and out

        // a tracer: a white head, a hot body cooling to a dim tail, from (hx, hy) back along angle a for L px
        private static void tracer(Painter p, double hx, double hy, double a, double L, IReadOnlyList<int> C, double k = 1)
        {
            double c = cos(a), s = sin(a);
            for (double d = 0; d <= L; d += 0.5)
            {
                var u = d / L;
                p.dot(hx - c * d, hy - s * d, u < 0.12 ? WHITE : u < 0.45 ? C[5] : u < 0.75 ? C[4] : C[2], u < 0.45 ? 1 : k * (1.25 - u));
            }
            p.glow(hx, hy, 9, C[4], 0.6 * k);
        }

        private int[] C;
        private Stone st;
        private Rng R;
        private double D;
        private Particles ps;
        private Lights lights;
        private List<Spike> sp;
        private double t;
        private bool hit;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            st = stone(o.color("stone"));
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            D = META.duration;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[6], C[5], C[4], C[2] } });
            lights = new Lights();
            // the star leans hard along the way out, and barely digs into the floor
            sp = spikes(R, 9, OUT, len0: 6, len1: 9, w0: 1.4, w1: 1.9, fwd: 2.6, back: 0.6);
            foreach (var s in sp)
            {
                if (sin(s.a) > 0.2) s.len *= 0.3;
                if (Math.Abs(sin(s.a - OUT)) > 0.6) s.len *= 0.65;
            }
            t = 0;
            hit = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!hit && t >= HIT)
            {
                hit = true;
                lights.add(0, -2, 44, C[4], 0.65, 0.25);
                lights.add(0, -1, 14, WHITE, 0.6, 0.06);
                // sparks skitter on along the floor, skipping, and a few spray higher
                for (var i = 0; i < 18; i++)
                {
                    var low = i < 12;
                    double a = OUT + (low ? R.range(-0.22, 0.12) : R.range(-0.7, 0.25)), v = R.range(260, 520) * (low ? 1 : 0.7);
                    ps.spawn(P.SPARK, R.range(-1, 2), -1, cos(a) * v, sin(a) * v, R.range(0.15, 0.42) * (low ? 1.3 : 1), WHITE, 1, low ? R.range(0, 0.05) : 0);
                }
                // grit kicked up and a scuff of dust
                for (var i = 0; i < 7; i++)
                {
                    double a = -Math.PI / 2 + R.range(-0.2, 0.9), v = R.range(60, 170);
                    ps.spawn(P.GRIT, R.range(0, 4), -1, cos(a) * v, sin(a) * v, R.range(0.6, 0.95), R.pick(new[] { st.light, st.body, st.lip }), i < 2 ? 2 : 1);
                }
                for (var i = 0; i < 4; i++) ps.spawn(P.DUST, R.range(0, 8), -1, R.range(20, 70), -R.range(4, 16), R.range(0.25, 0.45), mix(st.dust, WHITE, R.range(0.1, 0.3)), R.range(1.2, 2));
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            // the skid: a gouge along the floor that glows where the round dragged, cooling from its far end
            var u = t - HIT;
            if (u >= 0)
            {
                double heat = pow(clamp(1 - u / 0.85), 1.2), fade = 1 - smooth(D - 0.4, D - 0.05, t), L = 12 * Math.Min(1, u / 0.03);
                for (var x = -3; x <= L; x++)
                {
                    double q = (x + 3) / 15.0, h = heat * (1.15 - q * 0.6);
                    p.dot(x, 0, h > 0.8 ? WHITE : h > 0.55 ? C[5] : h > 0.35 ? C[4] : h > 0.18 ? C[3] : h > 0.08 ? C[2] : SOOT, fade);
                    if (x > -2 && x < L - 2 && (x & 1) == 0) p.dot(x, 1, h > 0.4 ? C[3] : SOOT, fade * 0.7);
                }
                if (heat > 0) p.glowLine(-3, 0, L, 0, 5, C[3], 0.45 * heat);
            }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            ps.draw(p, "front");
            if (t < HIT)
            {
                // incoming: the tracer races down to the floor
                var d = (HIT - t) * SPEED;
                tracer(p, -cos(IN) * d, -sin(IN) * d, IN, 22, C);
            }
            else
            {
                var u = t - HIT;
                // glancing off: a stretched star, then the round skips away, its tail stretching out behind it
                if (u < 0.03) star(p, 0, -1, sp, 1, 1, new[] { C[2], C[5], C[4], WHITE }, 1, 2);
                else if (u < 0.06) star(p, 0, -1, sp, 1.25, 0.55, new[] { C[1], C[4], C[3], C[5] }, 1, 2);
                if (u < 0.2)
                {
                    double head = 4 + u * SPEED, k = 1 - u / 0.2;
                    tracer(p, cos(OUT) * head, -1 + sin(OUT) * head, OUT, Math.Min(head - 2, 18 + u * 200), C, k);
                }
                // a thin half ring hugging the floor, swelling and cooling
                var g = (u - 0.02) / 0.2;
                if (g >= 0 && g < 1)
                {
                    var r = 5 + 12 * (1 - pow(1 - g, 3));
                    var c = g < 0.3 ? C[5] : g < 0.6 ? C[4] : C[3];
                    for (double j = 0, n = Math.Ceiling(r * Math.PI * 1.3); j <= n; j++)
                    {
                        var a = -Math.PI + (j / n) * Math.PI;
                        p.dot(cos(a) * r, -1 + sin(a) * r, c, 1.15 - g);
                    }
                }
                var pop = exp(-u / 0.045);
                if (pop > 0.02)
                {
                    p.glow(0, -2, 22, C[3], 0.75 * pop);
                    p.glow(0, -1, 8, WHITE, 0.5 * pop);
                }
            }
            lights.draw(p);
        }
    }
}
