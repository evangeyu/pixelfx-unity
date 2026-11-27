// port-of: src/fx/critters/bat.js@bb60862a9fe26d3e00fe58773a460dbcd266bc5c
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class Bat : Effect
    {
        public const string ID = "critters/bat";
        private static readonly Meta META = new Meta
        {
            name = "Bat",
            desc = "A bat flaps in four snappy wing frames along a figure-eight, its body lifting on each downbeat, moonlight on its wing bones, red eyes glowing and glinting.",
            tags = new[] { "critter", "bat", "night", "flying", "spooky", "loop" },
            size = new double[] { 112, 80 },
            origin = new double[] { 56, 40 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#0c0912", "#1f1629", "#382645", "#5b3f66", "#866089", "#b88fb0", "#e8cfe0" },
                ["eyes"] = new[] { "#8a1020", "#ff3b30", "#ffb04a", "#fff0c0" },
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 2.4;
        private const int FLAPS = 6;
        [ThreadStatic] private static CritterGrid grid;

        private struct WingFrame { public double arm, al, lift; public double[] f, fl; }
        private static readonly WingFrame[] FRAMES =
        {
            new WingFrame { arm = -58, al = 8, f = new double[] { -112, -76, -38 }, fl = new double[] { 9, 11, 9 }, lift = 1 },
            new WingFrame { arm = -18, al = 9, f = new double[] { -40, -12, 16 }, fl = new double[] { 10, 11, 9 }, lift = 0 },
            new WingFrame { arm = 28, al = 8, f = new double[] { 50, 72, 94 }, fl = new double[] { 9, 10, 8 }, lift = -2 },
            new WingFrame { arm = -42, al = 6, f = new double[] { -66, -38, -10 }, fl = new double[] { 7, 8, 6 }, lift = -1 },
        };

        private static double rad(double d) => (d * Math.PI) / 180;
        private static (double x, double y, double vx) at(double t) { double a = (t / D) * TAU; return (22 * sin(a), 7 * sin(2 * a), cos(a)); }
        private static int frameAt(double t) => ((int)Math.Floor(wrap((t / D) * FLAPS, 1) * 4)) % 4;

        private static (double[] sh, double[] wr, double[][] tips, double[][] poly) wingPts(WingFrame F, int s)
        {
            double[] sh = { s * 2.5, -2 };
            double ar = rad(F.arm);
            double[] wr = { sh[0] + s * cos(ar) * F.al, sh[1] + sin(ar) * F.al };
            var tips = new double[3][];
            for (int i = 0; i < 3; i++)
            {
                double rd = rad(F.f[i]);
                tips[i] = new[] { wr[0] + s * cos(rd) * F.fl[i], wr[1] + sin(rd) * F.fl[i] };
            }
            double[] pull(double[] a, double[] b, double k) => new[] { lerp((a[0] + b[0]) / 2, wr[0], k), lerp((a[1] + b[1]) / 2, wr[1], k) };
            double[] hip = { s * 2, 3.5 };
            var poly = new[] { sh, wr, tips[0], pull(tips[0], tips[1], 0.22), tips[1], pull(tips[1], tips[2], 0.22), tips[2], pull(tips[2], hip, 0.38), hip };
            return (sh, wr, tips, poly);
        }

        private static void bat(CritterGrid g, int[] C, int[] E, WingFrame F)
        {
            g.clear();
            foreach (int s in new[] { -1, 1 })
            {
                var (sh, wr, tips, poly) = wingPts(F, s);
                double lead(double x, double y)
                {
                    double ax = wr[0], ay = wr[1], bx = tips[0][0], by = tips[0][1], dx = bx - ax, dy = by - ay, L = orOne(hypot(dx, dy));
                    return Math.Abs(((x - ax) * dy - (y - ay) * dx) / L);
                }
                g.poly(poly, (x, y) =>
                {
                    double near = hypot(x - sh[0], y - sh[1]);
                    if (lead(x, y) < 1.2 && F.arm < 20) return C[3];
                    return near < 4.5 ? C[1] : C[2];
                });
                g.line(sh[0], sh[1], wr[0], wr[1], C[4]);
                foreach (var tip in tips) g.line(wr[0], wr[1], tip[0], tip[1], u => u < 0.6 ? C[4] : C[3]);
                g.set(wr[0], wr[1] - 1, C[5]);
            }
            g.ellipse(0, 0.5, 3.8, 4.8, (nx, ny) => nx * -0.6 + ny * -0.8 > 0.45 ? C[4] : nx * 0.6 + ny * 0.8 > 0.55 ? C[2] : ny > 0.1 && Math.Abs(nx) < 0.5 ? C[4] : C[3]);
            foreach (int s in new[] { -1, 1 })
            {
                g.poly(new[] { new[] { s * 0.6, -3.5 }, new[] { s * 3.6, -9.5 }, new[] { s * 3.8, -3 } }, s < 0 ? C[4] : C[3]);
                g.line(s * 2.6, -4, s * 3.2, -7.5, C[5]);
            }
            g.set(-2, -1, E[1]); g.set(1, -1, E[1]);
            g.set(-1, 0, C[1]); g.set(0, 0, C[1]);
            g.set(-1, 1, C[6]); g.set(0, 1, C[6]);
            g.set(-2, 5, C[3]); g.set(1, 5, C[3]);
            g.outline(C[0]);
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var E = fit(o.colors("eyes"), 4);
            var S = at(t);
            int fi = frameAt(t);
            var F = FRAMES[fi];
            double X = round(S.x), Y = round(S.y + F.lift);
            for (int k = 2; k <= 16; k++)
            {
                var A = at(t - (k - 1) * 0.022);
                var B2 = at(t - k * 0.022);
                double u = 1 - k / 17.0;
                foreach (double ex in new[] { -1.5, 1.5 }) p.glowLine(A.x + ex, A.y - 0.5, B2.x + ex, B2.y - 0.5, 2.6, E[1], 0.16 * u);
            }
            cycle(t, D, 9, seed * 11 + 1, D, (age, L, r, _) =>
            {
                double x = r.range(-50, 50) + sin(age * 1.1 + r.next() * 6) * 3, y = r.range(-34, 34) + age * r.range(-2, 3);
                double tw = sin(age * 2.6 + r.next() * 6), a = Math.Min(1, Math.Min(age * 2, (L - age) * 2)) * (0.4 + 0.5 * tw);
                p.dot(x, y, tw > 0.7 ? C[6] : C[5], a);
                if (tw > 0.5) p.glow(x, y, 3, C[5], 0.2 * a);
            });
            var g = (grid ??= new CritterGrid(-24, -22, 48, 40));
            if (fi == 2)
            {
                bat(g, C, E, FRAMES[1]);
                g.recolor((_, _, c, _, _) => mix(c, C[4], 0.35));
                Array.Fill(g.a, 0.35);
                g.draw(p, 1, X, Y - FRAMES[1].lift + F.lift);
            }
            bat(g, C, E, F);
            g.draw(p, 1, X, Y);
            p.glow(X - 3, Y - 6, 10, C[5], 0.12);
            foreach (double ex in new[] { -1.5, 1.5 }) { p.glow(X + ex, Y - 0.5, 7, E[1], 0.6); p.glow(X + ex, Y - 0.5, 2.5, E[2], 0.5); }
            p.glow(X, Y, 22, E[0], 0.25);
            foreach (double g0 in new[] { 0.3, 1.5 })
            {
                double k = wrap(t - g0, D) / 0.24;
                if (k < 1) sparkle(p, X - 2, Y - 1, 1 + 2.5 * sin(Math.PI * k), E[3], E[2], 0.4 * sin(Math.PI * k));
            }
        }
    }
}
