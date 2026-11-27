// The crescent, echo, trail, glint and spark recipe is adapted from Sprite Fusion's open-source slash
// (https://www.spritefusion.com/pixel-art-vfx/slash), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/melee/sword-slash.js@8e9258f474a2461b85a2992d4d58c354f27054da
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class SwordSlash : Effect
    {
        public const string ID = "melee/sword-slash";

        private static readonly Meta META = new Meta
        {
            name = "Sword slash",
            desc = "A tilted crescent whips round in two frames, cools from white to deep blue as it trails off, glints at the tip and throws sparks.",
            tags = new[] { "melee", "slash", "sword", "combat", "directional", "one-shot" },
            size = new double[] { 136, 104 },
            origin = new double[] { 44, 92 },
            duration = 0.75,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#b8c9e8", "#e8f1ff", "#ffffff" },
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["radius"] = 42.0,
                ["seed"] = 2.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose GUARD = READY.with(Pose.of("weapon", "sword", "fx", 12, "fy", -21, "sa", -0.85));
        // the blade goes back past his head, then lags behind the hand on the way through, so the wrist breaks and it whips
        private static readonly Pose WIND = GUARD.with(Pose.of("x", -8, "crouch", 4, "lean", -4, "fx", -7, "fy", -35, "sa", -2.65, "bx", 9, "by", -25, "armsFront", true, "ffx", 9, "fbx", -8));
        private static readonly Pose CUT = GUARD.with(Pose.of("x", 0, "crouch", 2, "lean", 3, "fx", 16, "fy", -37, "sa", -1.45, "bx", -7, "by", -24, "ffx", 11, "fbx", -10, "ghost", 1));
        private static readonly Pose DOWN = GUARD.with(Pose.of("x", 2, "crouch", 5, "lean", 5, "fx", 20, "fy", -21, "sa", 0.62, "bx", -9, "by", -24, "ffx", 13, "fbx", -10, "toeB", true));
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 58 },
            poses = new List<Key>
            {
                new Key(-0.55, GUARD.with(Pose.of("x", -8))),
                new Key(-0.3, WIND),
                new Key(-0.08, WIND.with(Pose.of("crouch", 5, "lean", -5))),
                new Key(0, CUT, "snap"),
                new Key(0.06, DOWN, "snap"),
                new Key(0.3, DOWN.with(Pose.of("x", 3, "crouch", 6))),
                new Key(0.58, GUARD.with(Pose.of("x", 1, "crouch", 3, "fx", 15, "fy", -21, "sa", 0.1, "bx", -5, "by", -21, "ffx", 9, "fbx", -7))),
                new Key(0.86, GUARD.with(Pose.of("x", -8))),
            },
            hits = new List<Hit> { new Hit { t = 0.06, stop = 0.14, shake = 0.18, amp = 2, push = 2.8, straw = 18 } },
            dust = new List<Dust> { new Dust { t = 0.06, x = 16, n = 7, dir = 1 }, new Dust { t = 0.06, x = -11, n = 4, dir = -1 } },
        };

        public override Act act => ACT;

        // the slash's tilted ellipse, from a0 to a1, and how it plays: start, sweep, hold, trail
        private sealed class Arc
        {
            public double cx, cy, R, sy, rot, a0, a1, W, t0, sweep, hold, trail;
            public int[] ramp;

            public Arc copy() => (Arc)MemberwiseClone();
        }

        // a point on the slash's tilted ellipse
        private static (double x, double y) onArc(Arc s, double r, double a)
        {
            double lx = cos(a) * r, ly = sin(a) * r * s.sy, c = cos(s.rot), n = sin(s.rot);
            return (s.cx + lx * c - ly * n, s.cy + lx * n + ly * c);
        }

        // the smear: thickest just behind the leading edge, tapering to a hair at the tail, white on the outer rim,
        // cooling down the ramp with age and towards the tail; the tail dissolves through the dither
        private static void crescent(Painter p, Arc s, double ta, double L, double W, double age)
        {
            if (Math.Abs(L) < 0.02 || W < 0.3) return;
            var R = s.ramp;
            var n = R.Length;
            double dir = Math.Sign(L), span = Math.Abs(L), c = cos(s.rot), sn = sin(s.rot), B = s.R + 2;
            p.shade(s.cx - B, s.cy - B, s.cx + B, s.cy + B, (x, y, out_) =>
            {
                double dx = x - s.cx, dy = y - s.cy, lx = dx * c + dy * sn, ly = (-dx * sn + dy * c) / s.sy, r = hypot(lx, ly);
                if (r > s.R + 0.5 || r < s.R - W - 1) return 0;
                var u = (dir * (Math.Atan2(ly, lx) - ta)) % TAU;
                if (u < 0) u += TAU;
                if (u > span) return 0;
                double v = u / span, w = W * pow(sin(Math.PI * pow(v, 2.2)), 0.6);
                if (w < 0.35) return 0;
                var q = (s.R - r) / w;
                if (q < 0 || q > 1) return 0;
                // brightest step at the rim while it's young, then darker steps inward, with age and towards the tail
                var ci = q < 0.22 && age < 0.5 ? 0 : round(q * (n - 1) * 0.75 + age * 2.4 - v * 0.8 + 0.4);
                out_.c = R[n - 1 - (int)clamp(ci, 0, n - 1)];
                out_.a = Math.Min(1, v / 0.4);
                return 0;
            });
            for (double u = 0; u <= span; u += 0.3)
            {
                var (x, y) = onArc(s, s.R - W * 0.4, ta + dir * u);
                p.glow(x, y, 5 + W, R[n - 3], 0.22 * (1 - age) * (u / span));
            }
        }

        private static void drawSlash(Painter p, Arc s, double t)
        {
            var u = t - s.t0;
            if (u < 0) return;
            double span = s.a1 - s.a0, head = ease.outExpo(clamp(u / s.sweep)), tail = smooth(s.sweep + s.hold, s.sweep + s.hold + s.trail, u);
            var age = clamp(u / (s.sweep + s.hold + s.trail));
            if (tail < 1) crescent(p, s, s.a0 + span * tail, span * (head - tail), s.W * (1 - tail * 0.55), age);
            // a dotted trace of the blade's path lingers where the smear has already gone
            var th = 0.7 * (1 - clamp((u - s.sweep - s.hold) / (s.trail + 0.2)));
            if (tail > 0.02 && th > 0)
                for (double k = 0; k <= tail; k += 0.6 / (Math.Abs(span) * s.R))
                {
                    var (x, y) = onArc(s, s.R - 0.5, s.a0 + span * k);
                    p.dot(x, y, s.ramp[1], th * (0.4 + 0.6 * k));
                }
        }

        private static (double x, double y, double dx, double dy) tipOf(Arc s)
        {
            var (x, y) = onArc(s, s.R - s.W * 0.3, s.a1);
            var (x2, y2) = onArc(s, s.R - s.W * 0.3, s.a1 + Math.Sign(s.a1 - s.a0) * 0.05);
            var l = orOne(hypot(x2 - x, y2 - y));
            return (x, y, (x2 - x) / l, (y2 - y) / l);
        }

        private int[] C;
        private Rng Rg;
        private Particles ps;
        private double a0, a1;
        private Arc A, E;
        private (double x, double y, double dx, double dy) tip;
        private double t;
        private bool landed;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            Rg = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = Rg, ground = _ => 0, sparks = o.colors("sparks") });
            var R0 = o.num("radius");
            a0 = -2.55;
            a1 = 0.95;
            // the main smear, and a thinner echo just inside it a beat behind
            A = new Arc { cx = 6, cy = -26, R = R0, sy = 0.6, rot = -0.38, a0 = a0, a1 = a1, W = 12, t0 = 0, sweep = 0.06, hold = 0.06, trail = 0.24, ramp = C };
            E = A.copy();
            E.R = R0 * (33.0 / 42);
            E.W = R0 * (4.5 / 42);
            E.a0 = a0 + (a1 - a0) * 0.1;
            E.a1 = a1 - (a1 - a0) * (0.15 / 3.5);
            E.t0 = 0.017;
            E.hold = 0.03;
            E.trail = 0.2;
            E.ramp = new[] { C[0], C[1], C[2], C[3], C[4], C[5] };
            tip = tipOf(A);
            t = 0;
            landed = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!landed && t >= A.sweep)
            {
                landed = true;
                // sparks off the edge where it stops, and bright shavings flung off the arc
                for (var i = 0; i < 10; i++)
                {
                    double a = Math.Atan2(tip.dy, tip.dx) + Rg.range(-0.5, 0.5), sp = Rg.range(150, 400);
                    ps.spawn(P.SPARK, tip.x, tip.y, cos(a) * sp, sin(a) * sp, Rg.range(0.12, 0.35));
                }
                for (var i = 0; i < 16; i++)
                {
                    var a = a0 + (a1 - a0) * Rg.range(0.3, 1);
                    var (x, y) = onArc(A, A.R, a);
                    double ox = x - A.cx, oy = y - A.cy, l = orOne(hypot(ox, oy)), sp = Rg.range(30, 100);
                    ps.spawn(P.MOTE, x, y, (ox / l) * sp, (oy / l) * sp - 10, Rg.range(0.25, 0.55), C[4 + Rg.Int(0, 1)], 0.6);
                }
            }
            ps.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            drawSlash(p, E, t);
            drawSlash(p, A, t);
            // the tip glints as the edge arrives
            var g = t - A.sweep * 0.6;
            if (g > 0 && g < 0.22) sparkle(p, tip.x, tip.y, 9 * ease.outBack(Math.Min(1, g / 0.05)) * (1 - g / 0.22), C[5], C[3], 0.6);
            // light rides the head of the swing
            if (t < 0.3)
            {
                var (x, y) = onArc(A, A.R - 4, A.a0 + (A.a1 - A.a0) * ease.outExpo(clamp(t / A.sweep)));
                p.glow(x, y, 40, C[3], 0.5 * (1 - t / 0.3));
            }
            ps.draw(p);
        }
    }
}
