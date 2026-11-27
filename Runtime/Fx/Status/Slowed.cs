// port-of: src/fx/status/slowed.js@6ca80b739ec54f9acfe7347480042d4fe9e71785
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Slowed : Effect
    {
        public const string ID = "status/slowed";

        private static readonly Meta META = new Meta
        {
            name = "Slowed",
            desc = "Dragged through time: a glassy clock dial behind the head ticks round in heavy steps, flashing with each, while drops sink in slow motion and spread slow rings.",
            tags = new[] { "status", "slow", "time", "clock", "debuff", "loop" },
            size = new double[] { 64, 76 },
            origin = new double[] { 32, 68 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#081a24", "#0e3446", "#165a6e", "#2a8a9a", "#52bcc4", "#9ee6e0", "#e2fff8", "#ffffff" }, ["seed"] = 7.0 },
        };

        public override Meta meta => META;

        private static readonly Pose S1 = Pose.of("turn", 0.3, "lean", 3, "crouch", 3, "ffx", 11, "ffy", -5, "fbx", -9, "fby", -5, "toeB", true, "fx", -5, "fy", -19, "bx", 11, "by", -26);
        private static readonly Pose S2 = Pose.of("turn", 0.3, "lean", 3, "crouch", 3, "ffx", -9, "ffy", -5, "toeF", true, "fbx", 11, "fby", -5, "fx", 13, "fy", -26, "bx", -4, "by", -19);

        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, S1),
                new Key(1.2, S2),
                new Key(2.4, S1),
            },
        };

        public override Act act => ACT;

        private const double D = 2.4, R = 18;
        private const int TICKS = 4;
        private const double STEP = D / TICKS;

        private static (double ang, double flash, double ph) hand(double t)
        {
            double k = Math.Floor(t / STEP), ph = (t - k * STEP) / STEP, @base = -PI / 2 + (k * TAU) / TICKS, q = TAU / TICKS;
            if (ph < 0.62) return (@base, 0, ph);
            if (ph < 0.72) return (@base - 0.1 * sin(((ph - 0.62) / 0.1) * PI * 0.5), 0, ph);
            double s = (ph - 0.72) / 0.28, snap = ease.outBack(clamp(s / 0.35), 2.2), wob = exp(-s * 6) * sin(s * 22) * 0.05;
            return (@base - 0.1 * (1 - clamp(s / 0.2)) + q * snap + wob, exp(-s * 5), ph);
        }

        private static double afterglow(double t)
        {
            double s = (((t - STEP * 0.72) % STEP) + STEP) % STEP;
            return exp(-s * 4);
        }

        private static void dial(Painter p, int[] C, double cx, double cy, double t)
        {
            var (hang, hflash, _) = hand(t);
            double fl = Math.Max(hflash, afterglow(t));
            p.disc(cx, cy, R - 1, C[2], 0.2);
            p.disc(cx - R * 0.25, cy - R * 0.3, R * 0.5, C[4], 0.08);
            p.ring(cx, cy, R + 1, 1, C[0]);
            p.ring(cx, cy, R, 2, colorFn((v, ang) => sin(ang + 0.8) < -0.3 ? (fl > 0.4 ? C[7] : C[6]) : v > 0.5 ? C[5] : C[4]));
            p.ring(cx, cy, R - 3.5, 1, C[3], 0.6);
            for (var i = 0; i < 60; i++)
            {
                if (i % 5 == 0) continue;
                double a = (i / 60.0) * TAU;
                p.dot(cx + cos(a) * (R - 2.6), cy + sin(a) * (R - 2.6), C[4], 0.8);
            }
            for (var i = 0; i < 12; i++)
            {
                double a = (i / 12.0) * TAU;
                bool big = i % 3 == 0;
                double r0 = R - 2.5, r1 = R - (big ? 6 : 4.5), c = cos(a), s = sin(a);
                p.line(cx + c * r0, cy + s * r0, cx + c * r1, cy + s * r1, big ? C[6] : C[5]);
            }
            double shud = hflash * sin(t * 60) * 0.06, ha = -PI / 2 + 2.2 + shud;
            p.beam(cx, cy, cx + cos(ha) * R * 0.5, cy + sin(ha) * R * 0.5, 2.2, C[5]);
            double tx = cx + cos(hang) * (R - 4), ty = cy + sin(hang) * (R - 4);
            p.beam(cx, cy, tx, ty, 2.4, colorFn(u => u > 0.8 ? C[7] : C[6]));
            p.circle(cx, cy, 2, C[6]);
            p.px(cx, cy, C[1]);
            p.glow(cx, cy, R + 8, C[4], 0.14 + 0.2 * fl);
            p.glowRing(cx, cy, R, 3, C[5], 0.12 + 0.35 * fl);
            p.glow(tx, ty, 5, C[6], 0.3 + 0.3 * hflash);
            if (hflash > 0.02)
            {
                double s = 1 - hflash;
                p.ring(cx, cy, R + 2 + 10 * s, 1, C[5], hflash);
                p.glowRing(cx, cy, R + 2 + 10 * s, 3, C[4], 0.3 * hflash);
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var a = o.as_<Actor>("actor");
            dial(p, C, 0, a.y + 3, t);
            double lag = afterglow(t);
            if (lag > 0.05) p.outline(a.mask, a.x - 1 - round(2 * lag), a.y, C[5], 0.55 * lag);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var a = o.as_<Actor>("actor");
            var S = StatusLib.shape(a);
            double fl = Math.Max(hand(t).flash, afterglow(t));
            foreach (var (mx, my) in S.body) p.blend(a.x + mx, a.y + my, C[5], 0.08 + 0.12 * fl);
            cycle(t, D, 6, o.num("seed") + 3, r => r.range(1.6, 2.2), (age, life, r, _) =>
            {
                double side = r.next() < 0.5 ? -1 : 1, x = side * r.range(10, 17), y0 = a.y + r.range(6, 22), v0 = r.range(18, 30), k = 1.1;
                double yAt(double g) => y0 + (v0 * (1 - exp(-k * g))) / k + 4 * g;
                double y = yAt(age), u = age / life;
                if (y < -1)
                {
                    foreach (var (lag, al) in new[] { (0.22, 0.35), (0.11, 0.6) })
                        if (age > lag) p.dot(x, yAt(age - lag), C[4], al);
                    p.px(x, y - 1, C[5]);
                    p.px(x, y, C[6]);
                    p.px(x, y + 1, C[5]);
                    p.px(x - 1, y + 1, C[4]);
                    p.px(x - 1, y, C[7]);
                    p.glow(x, y, 4, C[5], 0.3 * (1 - u));
                }
                else
                {
                    double g = age;
                    while (g > 0 && yAt(g) >= -1) g -= 0.02;
                    double s = clamp((age - g) / 0.9);
                    if (s < 1)
                    {
                        double rx = 1 + 7 * Math.Sqrt(s);
                        int c = C[s < 0.3 ? 6 : 5];
                        foreach (var sd in new[] { -1, 1 }) p.line(x + sd * rx, -0.5, x + sd * (rx - 1.5), -0.5, c, (1 - s) * 1.2);
                        for (double dx = -rx + 2; dx <= rx - 2; dx += 1) p.dot(x + dx, -1.5, C[4], (1 - s) * 0.5 * (1 - Math.Abs(dx) / rx));
                        p.glow(x, -1, 4 + rx, C[4], 0.12 * (1 - s));
                    }
                }
            });
        }
    }
}
