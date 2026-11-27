// The speed lines are adapted from Sprite Fusion's open-source dash and the ray star from his sparkle
// (https://www.spritefusion.com/pixel-art-vfx), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/melee/thrust.js@9714b58585b79ece12a4be3cb170e2d31f435d63
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Thrust : Effect
    {
        public const string ID = "melee/thrust";

        private static readonly Meta META = new Meta
        {
            name = "Thrust",
            desc = "A piercing stab: a bundle of streaks shoots out from the hand to a point, a long four-point star flares at the tip with a pierce ring, sparks and speed lines.",
            tags = new[] { "melee", "thrust", "stab", "spear", "rapier", "pierce", "combat", "directional", "one-shot" },
            size = new double[] { 196, 76 },
            origin = new double[] { 34, 62 },
            duration = 0.75,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#2a1608", "#6b3c10", "#b8701a", "#f0b42e", "#ffe27a", "#fff6cf", "#ffffff" },
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["reach"] = 66.0,
                ["seed"] = 4.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose STANCE = READY.with(Pose.of("weapon", "sword", "x", -14, "fx", 12, "fy", -21, "sa", -0.3));
        // the hand comes back to the hip with the point forward, then the whole arm goes out along the blade
        private static readonly Pose BACK = STANCE.with(Pose.of("crouch", 5, "lean", -3, "fx", -3, "fy", -19, "sa", -0.05, "bx", 8, "by", -30, "armsFront", true, "ffx", 10, "fbx", -8));
        private static readonly Pose LUNGE = STANCE.with(Pose.of("crouch", 6, "lean", 6, "fx", 23, "fy", -20, "sa", 0, "bx", -8, "by", -24, "ffx", 15, "fbx", -11, "toeB", true));
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 80 },
            poses = new List<Key>
            {
                new Key(-0.46, STANCE),
                new Key(-0.24, BACK),
                new Key(-0.05, BACK.with(Pose.of("crouch", 6, "fx", -5))),
                new Key(0, LUNGE.with(Pose.of("ghost", 1)), "snap"),
                new Key(0.07, LUNGE, "snap"),
                new Key(0.3, LUNGE.with(Pose.of("crouch", 5, "lean", 5))),
                new Key(0.7, STANCE),
            },
            hits = new List<Hit> { new Hit { t = 0.07, stop = 0.12, shake = 0.14, amp = 2, push = 2.8, straw = 16, y = -26 } },
            dust = new List<Dust> { new Dust { t = 0, x = -24, n = 6, dir = -1 }, new Dust { t = 0.07, x = 1, n = 6, dir = 1 } },
        };

        public override Act act => ACT;

        private const double OUT = 0.07; // the point arrives
        private const double HOLD = 0.06, PULL = 0.2;
        private static readonly double[] OFFS = { -7, -4, -2, 0, 2, 4, 7 };
        private static readonly double[][] DIAG = { new double[] { 1, 1 }, new double[] { 1, -1 }, new double[] { -1, 1 }, new double[] { -1, -1 } };

        // a long four-point star: the forward and back arms long, up and down shorter, thick at the heart
        private static void longStar(Painter p, double x, double y, double L, double k, IReadOnlyList<int> C)
        {
            if (L < 1) return;
            var arms = new[] { new[] { 1, 0, L }, new[] { -1, 0, L * 0.7 }, new[] { 0, -1, L * 0.42 }, new[] { 0, 1, L * 0.42 } };
            foreach (var arm in arms)
            {
                double dx = arm[0], dy = arm[1], len = arm[2];
                for (double d = 1; d <= len; d += 0.5)
                {
                    var u = d / len;
                    var c = u < 0.3 ? WHITE : u < 0.65 ? C[5] : C[4];
                    p.dot(x + dx * d, y + dy * d, c, u < 0.7 ? 1 : 1 - (u - 0.7) / 0.35);
                    if (u < 0.25 && len > 6)
                    {
                        p.dot(x + dx * d - dy, y + dy * d + dx, C[5]);
                        p.dot(x + dx * d + dy, y + dy * d - dx, C[5]);
                    }
                }
            }
            foreach (var dd in DIAG)
                for (double d = 1; d <= Math.Min(3, L * 0.14); d++) p.px(x + dd[0] * d, y + dd[1] * d, d < 2 ? C[5] : C[4]);
            p.px(x, y, WHITE);
            p.glow(x, y, 6 + L * 1.3, C[4], 0.35 * k);
            p.glow(x, y, 3 + L * 0.4, WHITE, 0.3 * k);
        }

        private sealed class Streak
        {
            public double off, x0, t0, w, len;
            public bool hot;
        }

        private sealed class Line
        {
            public double x, y, l, v, t;
        }

        private int[] C;
        private Rng Rg;
        private Particles ps;
        private Lights lights;
        private double reach;
        private const double HX = 9, HY = -20;
        private double TX, TY;
        private Streak[] streaks;
        private readonly List<Line> lines = new List<Line>();
        private double t;
        private bool struck;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            Rg = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = Rg, ground = _ => 0, sparks = o.colors("sparks") });
            lights = new Lights();
            reach = o.num("reach");
            TX = HX + reach;
            TY = HY;
            // the bundle: streaks fanned at the hand, meeting at the point; the middle one hottest
            streaks = new Streak[OFFS.Length];
            for (var i = 0; i < OFFS.Length; i++)
            {
                var off = OFFS[i];
                streaks[i] = new Streak { off = off, x0 = HX + 1 + Rg.range(0, 5) + Math.Abs(off) * 0.6, t0 = Rg.range(0, 0.02) + Math.Abs(off) * 0.003, w = off == 0 ? 2 : 1, hot = off == 0, len = Rg.range(0.75, 1) };
            }
            lines.Clear();
            t = 0;
            struck = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // speed lines race forward beside the bundle while it shoots out and just after
            if (t < OUT + 0.08 && Rg.chance(0.5))
            {
                var s = Rg.sign();
                lines.Add(new Line { x = HX + Rg.range(0, reach * 0.6), y = HY + s * Rg.range(7, 17), l = Rg.range(18, 42), v = Rg.range(200, 340), t = t });
            }
            for (var i = lines.Count - 1; i >= 0; i--)
                if (t - lines[i].t > 0.24) lines.RemoveAt(i);
            foreach (var l in lines) l.x += l.v * dt;
            if (!struck && t >= OUT)
            {
                struck = true;
                lights.add(TX, TY, 44, C[4], 0.45, 0.3);
                lights.add(TX, TY, 14, WHITE, 0.6, 0.06);
                for (var i = 0; i < 12; i++)
                {
                    double a = Rg.range(-0.55, 0.45), sp = Rg.range(150, 330);
                    ps.spawn(P.SPARK, TX, TY, cos(a) * sp, sin(a) * sp - 30, Rg.range(0.12, 0.35));
                }
                for (var i = 0; i < 10; i++)
                {
                    double a = Rg.range(-0.9, 0.9) + (Rg.chance(0.3) ? Math.PI : 0), sp = Rg.range(40, 120);
                    ps.spawn(P.MOTE, TX + Rg.range(-6, 2), TY + Rg.range(-2, 2), cos(a) * sp, sin(a) * sp, Rg.range(0.25, 0.5), Rg.chance(0.5) ? C[5] : C[4], 0.6);
                }
                for (var i = 0; i < 4; i++) ps.spawn(P.STAR, TX + Rg.range(-10, 8), TY + Rg.range(-9, 9), 0, -3, Rg.range(0.2, 0.4), Rg.chance(0.5) ? C[5] : WHITE, Rg.range(1, 2), Rg.range(0.06, 0.2));
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // the point catches the light before it goes
            if (t < 0.05) sparkle(p, HX + 2, HY, 5 * (1 - t / 0.05) + 1, C[5], C[3], 0.4);
            // speed lines: dotted, white at the head, dimming back along their length
            foreach (var l in lines)
            {
                var k = (t - l.t) / 0.24;
                for (double d = 0; d < l.l * (1 - k * 0.6); d++) p.dot(l.x - d, l.y, d < 3 ? WHITE : d < l.l * 0.4 ? C[5] : C[3], (1 - d / l.l) * (1 - k));
            }
            // the bundle: each streak shoots from the hand to the point, holds, then is drawn in to the point
            var pull = smooth(OUT + HOLD, OUT + HOLD + PULL, t);
            foreach (var s in streaks)
            {
                double u = clamp((t - s.t0) / OUT), head = ease.outExpo(u);
                if (u <= 0 || pull >= 1) continue;
                // the outer streaks stop short of the point and trail a little behind, so each reads on its own
                double y0 = HY + s.off, end = s.x0 + (TX - s.x0) * s.len, x1 = s.x0 + (end - s.x0) * head, xa = s.x0 + (end - s.x0) * Math.Max(pull, head * 0.35 * (1 - s.len) * 3);
                double yAt(double xx) => y0 + (TY - y0) * clamp((xx - s.x0) / (TX - s.x0)) * 0.85;
                for (var x = xa; x <= x1; x += 0.5)
                {
                    var v = (x - xa) / Math.Max(1, x1 - xa);
                    var c = v > 0.88 ? WHITE : s.hot ? (v > 0.35 ? C[6] : C[5]) : v > 0.55 ? C[5] : v > 0.25 ? C[4] : C[3];
                    p.dot(x, yAt(x), c, v < 0.12 ? v / 0.12 : 1);
                    if (s.w > 1 && v > 0.1) p.dot(x, yAt(x) + 1, v > 0.6 ? C[5] : C[3], v < 0.2 ? v / 0.2 : 1);
                }
            }
            if (t < OUT + HOLD + PULL) p.glowLine(HX + (TX - HX) * pull, HY, HX + (TX - HX) * ease.outExpo(clamp(t / OUT)), TY, 6, C[4], 0.22 * (1 - pull));
            // the long star at the point, and a pierce ring shed from it
            var q = t - OUT;
            if (q >= 0 && q < 0.4)
            {
                var g = ease.outBack(clamp(q / 0.04), 2.4) * (1 - smooth(0.08, 0.4, q)) * (1 + 0.12 * sin(q * 70));
                longStar(p, TX, TY, 24 * g, 1 - q / 0.4, C);
            }
            if (q >= 0 && q < 0.2)
            {
                double k = q / 0.2, rx = 2 + 7 * ease.outCubic(k), ry = 4 + 12 * ease.outCubic(k);
                for (double a = 0; a < TAU; a += 0.05) p.dot(TX + 4 + 10 * k + cos(a) * rx, TY + sin(a) * ry, k < 0.3 ? WHITE : C[5], 1.15 - k);
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
