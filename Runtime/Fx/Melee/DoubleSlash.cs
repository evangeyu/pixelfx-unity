// The crescent, trace, glint and spark recipe is adapted from Sprite Fusion's open-source slash
// (https://www.spritefusion.com/pixel-art-vfx/slash), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/melee/double-slash.js@2aa6e6e0918f3e0f3083f611be9a4c5b2bd91962
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.MeleeLib;

namespace PixelFx.Effects
{
    public sealed class DoubleSlash : Effect
    {
        public const string ID = "melee/double-slash";

        private static readonly Meta META = new Meta
        {
            name = "Double slash",
            desc = "A down cut, then an up cut that crosses it: the moment the X closes both strokes flash white, the crossing bursts with light and sparks, and a dotted X lingers.",
            tags = new[] { "melee", "slash", "combo", "sword", "cross", "combat", "directional", "one-shot" },
            size = new double[] { 164, 108 },
            origin = new double[] { 44, 92 },
            duration = 0.8,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#2a0a22", "#5e1238", "#a01f4e", "#e0386a", "#ff86a6", "#ffd2dd", "#ffffff" },
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["seed"] = 6.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose STANCE = READY.with(Pose.of("weapon", "sword", "fx", 12, "fy", -21, "sa", -0.85));
        private static readonly Pose HIGH = STANCE.with(Pose.of("x", -7, "crouch", 4, "lean", -4, "fx", -7, "fy", -35, "sa", -2.65, "bx", 9, "by", -25, "armsFront", true, "ffx", 9, "fbx", -8));
        private static readonly Pose LOW = STANCE.with(Pose.of("x", 3, "crouch", 6, "lean", 6, "fx", 22, "fy", -20, "sa", 0.62, "bx", -8, "by", -24, "ffx", 13, "fbx", -10, "toeB", true));
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 62 },
            poses = new List<Key>
            {
                new Key(-0.42, STANCE.with(Pose.of("x", -7))),
                new Key(-0.18, HIGH),
                new Key(-0.04, HIGH.with(Pose.of("crouch", 5))),
                new Key(0, STANCE.with(Pose.of("x", 0, "crouch", 2, "lean", 3, "fx", 16, "fy", -37, "sa", -1.45, "bx", -7, "by", -24, "ffx", 11, "fbx", -9, "ghost", 1)), "snap"),
                new Key(0.06, LOW, "snap"),
                new Key(0.14, LOW.with(Pose.of("x", 4, "crouch", 6, "lean", 5, "fx", 20, "fy", -17, "sa", 0.85, "ghost", 1))),
                new Key(0.17, LOW.with(Pose.of("x", 5, "crouch", 3, "lean", 5, "fx", 22, "fy", -28, "sa", 0.1, "by", -18, "toeB", true, "ghost", 1)), "snap"),
                new Key(0.21, LOW.with(Pose.of("x", 6, "crouch", 1, "lean", 6, "fx", 19, "fy", -37, "sa", -0.95, "by", -18, "ffx", 13, "fby", -6)), "snap"),
                new Key(0.5, LOW.with(Pose.of("x", 6, "crouch", 3, "lean", 3, "fx", 18, "fy", -36, "sa", -1.05, "by", -19, "ffx", 12))),
                new Key(0.92, STANCE.with(Pose.of("x", -7))),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.06, stop = 0.05, shake = 0.08, amp = 1, push = 1.4, straw = 8 },
                new Hit { t = 0.16, stop = 0.14, shake = 0.2, amp = 2, push = 2.8, straw = 18, y = -28 },
            },
            dust = new List<Dust> { new Dust { t = 0.06, x = 16, n = 5, dir = 1 }, new Dust { t = 0.17, x = -8, n = 4, dir = -1 } },
        };

        public override Act act => ACT;

        private const double UP = 0.14; // the second cut starts
        private const double R0 = 62;
        private const double X = 34, Y = -23;
        private const double CLOSE = UP + 0.012;
        private static readonly double[] SLIVER_A = { -2.4, -1.1, 0.2, 1.6 };

        private static Swing cut(double x, double y, double th, double dir, double span, Action<Swing> extra) => through(x, y, th, dir, R0, span, 0.55, extra);

        private sealed class Sliver
        {
            public double a, r, v, arc;
        }

        private int[] C;
        private Rng Rg;
        private Particles ps;
        private Lights lights;
        private Swing down, up;
        private (double x, double y, double dx, double dy, double a)[] ends;
        private Sliver[] slivers;
        private double t;
        private bool cut1, cut2, closed;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            Rg = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = Rg, ground = _ => 0, sparks = o.colors("sparks") });
            lights = new Lights();
            down = cut(X, Y, 0.72, 1, 0.84, s =>
            {
                s.W = 10;
                s.t0 = 0;
                s.sweep = 0.06;
                s.hold = 0.07;
                s.trail = 0.24;
                s.ramp = C;
                s.lens = true;
            });
            up = cut(X, Y, -0.66, -1, 0.84, s =>
            {
                s.W = 11;
                s.t0 = UP;
                s.sweep = 0.06;
                s.hold = 0.06;
                s.trail = 0.26;
                s.ramp = C;
                s.lens = true;
            });
            ends = new[] { slashEnd(down), slashEnd(up) };
            slivers = new Sliver[SLIVER_A.Length];
            for (var i = 0; i < SLIVER_A.Length; i++) slivers[i] = new Sliver { a = SLIVER_A[i] + Rg.range(-0.2, 0.2), r = Rg.range(5, 8), v = Rg.range(70, 120), arc = Rg.range(0.4, 0.7) };
            t = 0;
            cut1 = false;
            cut2 = false;
            closed = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!cut1 && t >= down.sweep)
            {
                cut1 = true;
                shavings(ps, Rg, down, 10, new[] { C[4], C[5] });
                for (var i = 0; i < 6; i++)
                {
                    double a = Math.Atan2(ends[0].dy, ends[0].dx) + Rg.range(-0.5, 0.5), sp = Rg.range(120, 300);
                    ps.spawn(P.SPARK, ends[0].x, ends[0].y, cos(a) * sp, sin(a) * sp, Rg.range(0.12, 0.3));
                }
            }
            if (!closed && t >= CLOSE)
            {
                closed = true;
                lights.add(X, Y, 56, C[3], 0.45, 0.4);
                lights.add(X, Y, 18, WHITE, 0.6, 0.08);
                for (var i = 0; i < 18; i++)
                {
                    double a = Rg.range(-Math.PI, Math.PI) * 0.8, sp = Rg.range(140, 360);
                    ps.spawn(P.SPARK, X, Y, cos(a) * sp, sin(a) * sp - 40, Rg.range(0.14, 0.4));
                }
                for (var i = 0; i < 5; i++) ps.spawn(P.STAR, X + Rg.range(-14, 14), Y + Rg.range(-12, 12), 0, -4, Rg.range(0.2, 0.4), Rg.chance(0.5) ? C[5] : WHITE, Rg.range(1, 2.2), Rg.range(0.05, 0.2));
            }
            if (!cut2 && t >= UP + up.sweep)
            {
                cut2 = true;
                shavings(ps, Rg, up, 12, new[] { C[4], C[5] });
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // both strokes flash white for two frames when the X closes
            var flash = t >= CLOSE && t < CLOSE + 0.07 ? 1 : 0;
            down.hot = flash;
            up.hot = flash;
            slash(p, down, t);
            slash(p, up, t);
            // glints at the ends of the strokes
            var pairs = new[] { (down, ends[0]), (up, ends[1]) };
            foreach (var (s, e) in pairs)
            {
                var g = t - s.t0 - s.sweep * 0.6;
                if (g > 0 && g < 0.2) sparkle(p, e.x, e.y, 7 * ease.outBack(Math.Min(1, g / 0.05)) * (1 - g / 0.2), C[5], C[3], 0.5);
            }
            // the crossing: a flare, slivers flying off it, light
            var q = t - CLOSE;
            if (q >= 0 && q < 0.26)
            {
                var k = q / 0.26;
                flare(p, X, Y, 22 * pow(1 - k, 1.4), 1 - k, C);
                p.glow(X, Y, 34, C[4], 0.35 * (1 - k));
            }
            if (q >= 0.03 && q < 0.15)
            {
                var k = (q - 0.03) / 0.12;
                foreach (var s in slivers) sliver(p, X, Y, s.a, s.r + s.v * (q - 0.03), s.arc * (1 - 0.4 * k), k < 0.4 ? C[6] : k < 0.7 ? C[5] : C[4], 1 - k);
            }
            // light rides each edge as it goes
            foreach (var s in new[] { down, up })
            {
                var u = t - s.t0;
                if (u <= 0 || u >= 0.25) continue;
                var c = s.copy();
                c.span = s.span * ease.outExpo(clamp(u / s.sweep));
                var e = slashEnd(c);
                p.glow(e.x, e.y, 40, C[3], 0.5 * (1 - u / 0.25));
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
