// The star, its key frames and the spark spray are adapted from Sprite Fusion's open-source impact
// (https://www.spritefusion.com/pixel-art-vfx/impact), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/impacts/crit-hit.js@53c1bff8401b3348561b9b158044370c45e82d0c
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ImpactsLib;

namespace PixelFx.Effects
{
    public sealed class CritHit : Effect
    {
        public const string ID = "impacts/crit-hit";

        private static readonly Meta META = new Meta
        {
            name = "Critical hit",
            desc = "A critical hit: a jagged starburst slams in white and overshoots, a ring breaks into flying arcs, sparks streak off, shards tumble to the floor under a big flare.",
            tags = new[] { "impact", "hit", "crit", "critical", "combat", "directional", "one-shot" },
            size = new double[] { 216, 136 },
            origin = new double[] { 84, 106 },
            duration = 0.9,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#2a0510", "#5c0a1c", "#a3142a", "#e0302c", "#ff7a2a", "#ffc23d", "#fff09a", "#ffffff" }, ["height"] = 26.0, ["aim"] = 0.12, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        // the star's key frames: from t, scale, thickness, alpha, colors (rim, body, inner, core) as steps of the ramp; the last
        // only ends the one before it
        private static readonly (double t, double sc, double th, double a, int[] cols)[] KEYS =
        {
            (0, 1, 1, 1, new[] { 6, 7, 7, 7 }),
            (0.025, 1.3, 1, 1, new[] { 2, 5, 6, 7 }),
            (0.058, 1.05, 0.72, 1, new[] { 2, 4, 5, 6 }),
            (0.092, 1.22, 0.3, 1, new[] { 1, 2, 3, 4 }),
            (0.125, 0, 0, 0, null),
        };

        // a lens flare: a long level streak, thick and white at the heart, a shorter upright one, on a bed of light
        private static void flare(Painter p, double x, double y, double L, double k, IReadOnlyList<int> C)
        {
            var arms = new[] { new[] { 1, 0, L }, new[] { 0, 1, L * 0.45 }, new[] { 0.7, 0.7, L * 0.16 }, new[] { 0.7, -0.7, L * 0.16 } };
            foreach (var arm in arms)
            {
                double dx = arm[0], dy = arm[1], len = arm[2];
                foreach (var s in new[] { -1, 1 })
                    for (double d = 1; d <= len; d++)
                    {
                        double u = d / len, a = u < 0.7 ? 1 : k * (1.6 - u);
                        p.dot(x + s * dx * d, y + s * dy * d, u < 0.35 ? WHITE : u < 0.7 ? C[6] : C[5], a);
                        if (dy == 0 && u < 0.42)
                            foreach (var e in new[] { -1, 1 }) p.dot(x + s * d, y + e, u < 0.2 ? C[6] : C[5], u < 0.3 ? 1 : k);
                    }
            }
            p.glowLine(x - L, y, x + L, y, 6, C[6], 0.5 * k);
            p.glowLine(x, y - L * 0.45, x, y + L * 0.45, 4, C[6], 0.3 * k);
        }

        private int[] C;
        private double X, Y, A;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private List<Spike> sp;
        private Seg[] segs;
        private double t;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            var R = new Rng(o.num("seed"));
            X = 0;
            Y = -o.num("height");
            A = o.num("aim");
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[3] } });
            bits = new Bits(floor);
            lights = new Lights();
            sp = spikes(R, 14, A, len0: 11, len1: 15, w0: 1.8, w1: 2.5, fwd: 1.4, back: 0.6, jag: 0.5);
            var longest = sort(sp.ToArray(), (a, b) => b.len - a.len);
            for (var i = 0; i < Math.Min(2, longest.Length); i++) longest[i].len *= 1.3;
            segs = new Seg[7];
            for (var i = 0; i < 7; i++)
            {
                var a = A + (i / 7.0) * TAU;
                var gap = R.range(0.55, 0.85);
                segs[i] = new Seg { a = a, gap = gap, dr = R.range(0.08, 0.4) + 0.15 * Math.Max(0, cos(a - A)), w = 0.7 + 0.5 * Math.Max(0, cos(a - A)) };
            }

            lights.add(X, Y, 84, C[5], 0.6, 0.5);
            lights.add(X, Y, 30, WHITE, 0.7, 0.1);
            lights.add(X, -4, 44, C[4], 0.3, 0.45);
            // sparks: most sprayed on along the blow, a few kicked back
            for (var i = 0; i < 36; i++)
            {
                var back = R.chance(0.22);
                double a = (back ? A + Math.PI : A) + R.range(-1, 1) * (back ? 0.6 : 0.8), v = R.range(170, 430) * (back ? 0.6 : 1);
                ps.spawn(P.SPARK, X, Y, cos(a) * v, sin(a) * v - 50, R.range(0.15, 0.5), WHITE, 1, R.chance(0.3) ? R.range(0, 0.04) : 0);
            }
            // shards: bright splinters that tumble down, bounce and settle
            for (var i = 0; i < 10; i++)
            {
                double a = A + R.range(-1, 1) * 1.1 - 0.35, v = R.range(110, 280);
                bits.add(new Bit { kind = B.SHARD, x = X, y = Y, vx = cos(a) * v, vy = sin(a) * v - 40, g = 0.8, drag = 0.7, bounce = 0.35, life = R.range(0.55, 0.85), a = R.range(0, TAU), va = R.range(-25, 25), s = R.range(2, 4.5), c = R.pick(new[] { C[7], C[6], C[6], C[5] }) });
            }
            // embers of light drifting up and off, and glints that pop round the ring after the hit
            for (var i = 0; i < 12; i++)
            {
                double a = A - Math.PI / 2 + R.range(-1.4, 1.4), v = R.range(35, 110);
                ps.spawn(P.MOTE, X + cos(a) * 4, Y + sin(a) * 4, cos(a) * v, sin(a) * v - 15, R.range(0.35, 0.7), R.pick(new[] { C[6], C[5], C[5] }), 0.6, R.range(0, 0.05));
            }
            for (var i = 0; i < 5; i++)
            {
                double a = R.range(0, TAU), d = R.range(14, 34);
                ps.spawn(P.STAR, X + cos(a) * d, Y + sin(a) * d * 0.8, 0, -4, R.range(0.22, 0.38), R.chance(0.5) ? C[6] : WHITE, R.range(1.6, 3), R.range(0.08, 0.32));
            }
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            ps.update(dt);
            bits.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // the ring: it swells off the star, then breaks into arcs that fly on and cool
            var u = clamp((t - 0.03) / 0.37);
            if (t >= 0.03 && u < 1)
            {
                double r = 10 + 30 * ease.outCubic(u), brk = smooth(0.12, 0.6, u), th = Math.Max(1, 3.6 * pow(1 - u, 1.2));
                var i = u < 0.12 ? 7 : u < 0.3 ? 6 : u < 0.5 ? 5 : u < 0.75 ? 4 : 3;
                brokenRing(p, X, Y, r, th, segs, brk, C[i], C[Math.Max(2, i - 2)], u < 0.6 ? 1 : (1 - u) / 0.4, 1, 0);
                if (u < 0.6) p.glowRing(X, Y, r, 6, C[5], 0.35 * pow(1 - u / 0.6, 2));
            }
            bits.draw(p);
            ps.draw(p);
            // the flare blooms as the star collapses
            var f = (t - 0.04) / 0.28;
            if (f > 0 && f < 1)
            {
                flare(p, X, Y, 64 * pow(1 - f, 1.3), 1 - f, C);
                p.glow(X, Y, 56, C[5], 0.4 * (1 - f));
            }
            // the starburst slams in: a white frame, an overshoot, a settle, then it breaks up
            for (var i = 0; i < KEYS.Length - 1; i++)
                if (t >= KEYS[i].t && t < KEYS[i + 1].t)
                {
                    var key = KEYS[i];
                    var cols = new int[key.cols.Length];
                    for (var j = 0; j < cols.Length; j++) cols[j] = C[key.cols[j]];
                    star(p, X, Y, sp, key.sc, key.th, cols, key.a, 2.6);
                }
            var pop = exp(-t / 0.05);
            if (pop > 0.02)
            {
                p.glow(X, Y, 44, C[5], 0.4 * pop);
                p.glow(X, Y, 12, WHITE, 0.6 * pop);
            }
            lights.draw(p);
        }
    }
}
