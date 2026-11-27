// The crescent, trace, glint and spark recipe is adapted from Sprite Fusion's open-source slash
// (https://www.spritefusion.com/pixel-art-vfx/slash), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/melee/dagger-flurry.js@03a5906d812a90c92533f98713497158a3deb008
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.MeleeLib;

namespace PixelFx.Effects
{
    public sealed class DaggerFlurry : Effect
    {
        public const string ID = "melee/dagger-flurry";

        private static readonly Meta META = new Meta
        {
            name = "Dagger flurry",
            desc = "A flurry of small quick crescents at every angle in front of the fighter, each with a flick of sparks, finished by one big cut that glints and bursts.",
            tags = new[] { "melee", "slash", "dagger", "combo", "flurry", "fast", "combat", "directional", "one-shot" },
            size = new double[] { 148, 104 },
            origin = new double[] { 36, 86 },
            duration = 0.95,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#1b1630", "#3a2f63", "#6150a3", "#9480d8", "#c7b8f5", "#efe9ff", "#ffffff" },
                ["sparks"] = new[] { "#ffffff", "#efe9ff", "#c7b8f5", "#9480d8" },
                ["seed"] = 12.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose BASE = READY.with(Pose.of("weapon", "dagger", "offWeapon", "dagger", "sa", -0.5, "sb", -0.9, "crouch", 4, "lean", 3, "ffx", 11, "fbx", -9, "fx", 12, "fy", -24, "bx", 9, "by", -24));
        // a stab with one hand while the other comes back to the chest; the shoulders turn into each one
        private static Pose near(double fx, double fy, double sa, Pose o = null) => BASE.with(Pose.of("fx", fx, "fy", fy, "sa", sa, "bx", 4, "by", -24, "sb", -1)).with(o);
        private static Pose far(double bx, double by, double sb, Pose o = null) => BASE.with(Pose.of("bx", bx, "by", by, "sb", sb, "fx", 1, "fy", -23, "sa", -1)).with(o);
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 60 },
            poses = new List<Key>
            {
                new Key(-0.4, BASE.with(Pose.of("x", -4))),
                new Key(-0.14, BASE.with(Pose.of("x", -6, "lean", -2, "crouch", 5, "fx", 2, "fy", -22, "sa", -1.2, "bx", 2, "by", -26, "sb", -1.5))),
                new Key(-0.03, BASE.with(Pose.of("x", -6, "lean", -3, "crouch", 6, "fx", 1, "fy", -21, "sa", -1.2, "bx", 1, "by", -25, "sb", -1.5))),
                new Key(0, near(20, -31, -0.5, Pose.of("x", 2, "ghost", 1)), "snap"),
                new Key(0.055, far(21, -23, 0.5, Pose.of("x", 3)), "snap"),
                new Key(0.11, near(18, -36, -1, Pose.of("x", 4)), "snap"),
                new Key(0.165, far(22, -31, -0.6, Pose.of("x", 5)), "snap"),
                new Key(0.22, near(20, -22, 0.2, Pose.of("x", 5)), "snap"),
                new Key(0.275, far(21, -27, 0.05, Pose.of("x", 6)), "snap"),
                new Key(0.33, BASE.with(Pose.of("x", 4, "lean", -3, "crouch", 5, "fx", -1, "fy", -33, "sa", -2.5, "bx", 2, "by", -23, "sb", -1.2)), "snap"),
                new Key(0.37, BASE.with(Pose.of("x", 7, "lean", 2, "crouch", 4, "fx", 16, "fy", -34, "sa", -1, "bx", -7, "by", -24, "sb", -2.4, "ghost", 1)), "snap"),
                new Key(0.43, BASE.with(Pose.of("x", 9, "lean", 6, "crouch", 6, "fx", 22, "fy", -23, "sa", 0.15, "bx", -9, "by", -24, "sb", -2.6, "ffx", 13, "fbx", -10, "toeB", true)), "snap"),
                new Key(0.68, BASE.with(Pose.of("x", 9, "lean", 5, "crouch", 5, "fx", 21, "fy", -22, "sa", 0.2, "bx", -8, "by", -24, "sb", -2.6))),
                new Key(1.05, BASE.with(Pose.of("x", -4))),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.05, stop = 0.015, push = 0.5, straw = 3, flash = 0.02 },
                new Hit { t = 0.105, stop = 0.015, push = -0.3, straw = 3, flash = 0.02 },
                new Hit { t = 0.16, stop = 0.015, push = 0.5, straw = 3, flash = 0.02 },
                new Hit { t = 0.215, stop = 0.015, push = -0.3, straw = 3, flash = 0.02 },
                new Hit { t = 0.27, stop = 0.015, push = 0.5, straw = 3, flash = 0.02 },
                new Hit { t = 0.325, stop = 0.015, push = -0.3, straw = 3, flash = 0.02 },
                new Hit { t = 0.42, stop = 0.12, shake = 0.18, amp = 2, push = 2.6, straw = 16 },
            },
            dust = new List<Dust> { new Dust { t = 0.43, x = 20, n = 7, dir = 1 }, new Dust { t = 0, x = -6, n = 3, dir = -1 } },
        };

        public override Act act => ACT;

        private const double EVERY = 0.055;
        // small cuts: where, how they're turned, which way they go
        private static readonly double[][] CUTS =
        {
            new double[] { 21, -27, -0.5, 1 }, new double[] { 33, -16, 0.9, -1 }, new double[] { 26, -38, 2.4, 1 },
            new double[] { 37, -30, -1.8, -1 }, new double[] { 19, -17, 0.2, 1 }, new double[] { 30, -24, 1.4, -1 },
        };
        private static readonly double[] SLIVER_A = { -2.6, -1.5, -0.4, 0.7 };

        private sealed class Sliver
        {
            public double a, r, v, arc;
        }

        private int[] C;
        private Rng Rg;
        private Particles ps;
        private Lights lights;
        private Swing big;
        private List<Swing> all;
        private (double x, double y, double dx, double dy, double a)[] ends;
        private bool[] done;
        private Sliver[] slivers;
        private double t;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            Rg = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = Rg, ground = _ => 0, sparks = o.colors("sparks") });
            lights = new Lights();
            all = new List<Swing>();
            for (var i = 0; i < CUTS.Length; i++)
            {
                double x = CUTS[i][0], y = CUTS[i][1], rot = CUTS[i][2], dir = CUTS[i][3];
                all.Add(new Swing { cx = x, cy = y, R = Rg.range(12, 15), sy = Rg.range(0.55, 0.75), rot = rot, a0 = Rg.range(-2.8, -2.2), dir = dir, span = Rg.range(2.3, 2.8), W = Rg.range(5.2, 6.4), t0 = i * EVERY, sweep = 0.035, hold = 0.03, trail = 0.13, ramp = C });
            }
            // the finisher: one wide flat cut right across the front, left to right
            big = new Swing { cx = 24, cy = -26, R = 30, sy = 0.36, k = 0.24, rot = 0.12, a0 = 3.0, dir = -1, span = 2.85, W = 11, t0 = CUTS.Length * EVERY + 0.04, sweep = 0.055, hold = 0.06, trail = 0.24, ramp = C };
            all.Add(big);
            ends = new (double, double, double, double, double)[all.Count];
            for (var i = 0; i < all.Count; i++) ends[i] = slashEnd(all[i]);
            done = new bool[all.Count];
            slivers = new Sliver[SLIVER_A.Length];
            for (var i = 0; i < SLIVER_A.Length; i++) slivers[i] = new Sliver { a = SLIVER_A[i] + Rg.range(-0.2, 0.2), r = Rg.range(4, 7), v = Rg.range(70, 110), arc = Rg.range(0.4, 0.7) };
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            for (var i = 0; i < all.Count; i++)
            {
                var s = all[i];
                if (done[i] || t < s.t0 + s.sweep) continue;
                done[i] = true;
                var e = ends[i];
                var last = s == big;
                lights.add(e.x, e.y, last ? 56 : 26, C[3], last ? 0.6 : 0.4, last ? 0.4 : 0.14);
                if (last) lights.add(e.x, e.y, 16, WHITE, 0.7, 0.08);
                for (var k = 0; k < (last ? 12 : 3); k++)
                {
                    double a = Math.Atan2(e.dy, e.dx) + Rg.range(-0.5, 0.5), sp = Rg.range(100, last ? 340 : 220);
                    ps.spawn(P.SPARK, e.x, e.y, cos(a) * sp, sin(a) * sp, Rg.range(0.1, last ? 0.35 : 0.22));
                }
                shavings(ps, Rg, s, last ? 14 : 4, new[] { C[4], C[5] });
                if (last)
                    for (var k = 0; k < 5; k++) ps.spawn(P.STAR, s.cx + Rg.range(-22, 22), s.cy + Rg.range(-14, 14), 0, -4, Rg.range(0.2, 0.45), Rg.chance(0.5) ? C[5] : WHITE, Rg.range(1, 2.2), Rg.range(0.05, 0.25));
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            foreach (var s in all) slash(p, s, t);
            for (var i = 0; i < all.Count; i++)
            {
                var s = all[i];
                var e = ends[i];
                double g = t - s.t0 - s.sweep * 0.6;
                var last = s == big;
                var life = last ? 0.24 : 0.12;
                if (g > 0 && g < life) sparkle(p, e.x, e.y, (last ? 10 : 4) * ease.outBack(Math.Min(1, g / 0.04)) * (1 - g / life), C[5], C[3], last ? 0.6 : 0.35);
                // light rides each edge while it's moving
                var u = t - s.t0;
                if (u > 0 && u < s.sweep + 0.1)
                {
                    var c = s.copy();
                    c.span = s.span * ease.outExpo(clamp(u / s.sweep));
                    var h = slashEnd(c);
                    p.glow(h.x, h.y, last ? 40 : 22, C[3], (last ? 0.5 : 0.35) * (1 - u / (s.sweep + 0.1)));
                }
            }
            // the finisher throws slivers off its end
            var q = t - big.t0 - big.sweep;
            if (q > 0.02 && q < 0.14)
            {
                var k = (q - 0.02) / 0.12;
                var e = ends[ends.Length - 1];
                foreach (var s in slivers) sliver(p, e.x, e.y, s.a + Math.Atan2(e.dy, e.dx), s.r + s.v * (q - 0.02), s.arc * (1 - 0.4 * k), k < 0.4 ? C[6] : k < 0.7 ? C[5] : C[4], 1 - k);
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
