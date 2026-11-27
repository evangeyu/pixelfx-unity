// The bubbles are adapted from Sprite Fusion's open-source bubbles (https://www.spritefusion.com/pixel-art-vfx/bubbles),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/critters/jellyfish.js@4b4ae31b79407a7054ea105af99e7affba32b61a
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class Jellyfish : Effect
    {
        public const string ID = "critters/jellyfish";
        private static readonly Meta META = new Meta
        {
            name = "Jellyfish",
            desc = "A see-through jellyfish pulses: its bell squeezes to shove it up and relaxes as it sinks, frilled arms and long tentacles trailing, a glow inside, bubbles drifting by.",
            tags = new[] { "critter", "jellyfish", "sea", "underwater", "glow", "swim", "loop" },
            size = new double[] { 96, 120 },
            origin = new double[] { 48, 38 },
            duration = 3.2,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#140b2b", "#2a1650", "#4b2386", "#7a3cb8", "#b066e0", "#e09cf5", "#ffd6ff", "#ffffff" },
                ["glow"] = new[] { "#0b3550", "#1f7fa8", "#4fd2e8", "#b8fbff" },
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 3.2, BEAT = D / 2, W0 = 32, H0 = 18;
        [ThreadStatic] private static CritterGrid grid;
        [ThreadStatic] private static CritterGrid arms;
        private static readonly double[] ARM_QS = { -0.32, -0.1, 0.12, 0.3 };

        private struct Bell { public double x, y, c, W, H; }

        private static double squeeze(double u)
        {
            if (u < 0.16) return ease.outCubic(u / 0.16);
            if (u < 0.22) return 1;
            if (u < 0.72) return lerp(1, -0.14, ease.inOutSine((u - 0.22) / 0.5));
            return lerp(-0.14, 0, ease.inOutSine((u - 0.72) / 0.28));
        }

        private static double lift(double u) =>
            u < 0.42 ? -6 * ease.outCubic(seg(u, 0.04, 0.42)) : -6 + 6 * ease.inOutSine((u - 0.42) / 0.58);

        private static Bell bell(double t)
        {
            t = wrap(t, D);
            double u = (t % BEAT) / BEAT, c = squeeze(u);
            return new Bell { x = 2 * sin((t / D) * TAU), y = lift(u), c = c, W = W0 * (1 - 0.3 * c), H = H0 * (1 + 0.24 * c) };
        }

        private static double halfW(double h, Bell B)
        {
            if (h > B.H) return -1;
            double hw = (B.W / 2) * Math.Sqrt(Math.Max(0, 1 - pow(Math.Max(0, h) / B.H, 2)));
            if (h < B.H * 0.3) hw -= B.c * 2.4 * (1 - h / (B.H * 0.3));
            return hw;
        }

        private static double scallop(double dx, Bell B) => 1.1 * Math.Max(0, sin((dx / (B.W / 2)) * PI * 4 + PI / 2));

        private static void drawBell(Painter p, int[] C, int[] G, Bell B, double t)
        {
            var g = (grid ??= new CritterGrid(-22, -28, 44, 36)).clear();
            int bx = (int)round(B.x), by = (int)round(B.y);
            bool inside(double x, double y)
            {
                double dx = x - B.x, h = B.y - y;
                if (h < -scallop(dx, B)) return false;
                double hw = halfW(Math.Max(0, h), B);
                return hw >= 0 && Math.Abs(dx) <= hw;
            }
            g.shade(-20, -26, 20, 3, (x, y, o) =>
            {
                double X = x + bx, Y = y + by;
                if (!inside(X, Y)) return 0;
                o.t = 1;
                return C[3];
            });
            g.depths(4);
            double iw = B.W * 0.36, ih = B.H * 0.66, lx = B.x - B.W * 0.22, ly = B.y - B.H * 0.78;
            g.recolor((x, y, c, a, tag) =>
            {
                if (tag != 1) return c;
                double X = x + bx + 0.5, Y = y + by + 0.5, dx = X - B.x, h = B.y - Y, v = h / B.H;
                int d = g.depth(x, y), i = g.idx(x, y);
                int col = C[3];
                double al = 0.26 + 0.2 * clamp(v);
                double ie = pow(dx / iw, 2) + pow(Math.Max(0, h) / ih, 2);
                if (ie > 0.8 && ie < 1.12 && h > 0.5) { col = C[4]; al = 0.55; }
                if (h < 1) { col = C[5]; al = 0.85; }
                if (d == 2) { col = v > 0.5 && dx < 0 ? C[5] : C[4]; al = 0.75; }
                if (d == 1) { col = dx < 0 && v > 0.25 ? C[6] : C[5]; al = 0.92; }
                double gx = X - lx, gy = Y - ly;
                if (d == 2 && dx < -1 && v > 0.45 && gx * gx + gy * gy < 26) { col = C[7]; al = 1; }
                g.a[i] = al;
                return col;
            });
            foreach (double s in new[] { -0.62, 0.62 })
                for (double h = 2; h < B.H - 2; h++)
                {
                    double hw = halfW(h, B), x = B.x + s * hw * 0.9, y = B.y - h;
                    if (g.depth(x - bx, y - by) >= 3) g.set(x - bx, y - by, C[4], 0.5);
                }
            double pulse = 0.5 + 0.5 * B.c, cy = B.y - B.H * 0.42, rx = B.W * 0.2, ry = B.H * 0.2;
            for (int y = (int)Math.Floor(cy - ry); y <= cy + ry; y++)
                for (int x = (int)Math.Floor(B.x - rx); x <= B.x + rx; x++)
                {
                    double d = pow((x + 0.5 - B.x) / rx, 2) + pow((y + 0.5 - cy) / ry, 2);
                    if (d > 1 || g.depth(x - bx, y - by) < 2) continue;
                    g.set(x - bx, y - by, d < 0.3 ? C[6] : d < 0.65 ? C[5] : C[4], d < 0.3 ? 0.9 : 0.6);
                }
            g.outline((x, y, nx, ny) => ny > 0 ? 0 : C[1], 0.9);
            g.draw(p, 1, bx, by);

            p.glow(B.x, B.y - B.H * 0.45, 30 + 6 * B.c, C[4], 0.22 + 0.12 * pulse);
            p.glow(B.x, B.y - B.H * 0.45, 11, C[6], 0.14 + 0.16 * pulse);
            foreach (int s in new[] { -1, 1 })
                foreach (double q in new[] { 0.14, 0.42, 0.78 })
                {
                    double x = B.x + s * halfW(0.5, B) * q, y = B.y + 1, tw = 0.6 + 0.4 * sin((t / D) * TAU * 3 + q * 9 + s);
                    p.px(x, y, tw > 0.85 ? G[3] : G[2]);
                    p.glow(x, y, 4, G[2], 0.4 * tw);
                }
        }

        private static List<(double x, double y)> strand(double t, Func<Bell, (double x, double y)> off, double len, double step, double lag, double sway, double ph, double pull)
        {
            var pts = new List<(double x, double y)>();
            var B1 = bell(t);
            var o1 = off(B1);
            for (double s = 0; s <= len; s += step)
            {
                var B = bell(t - s * lag);
                double relax = 1 - clamp(B.c), ox = lerp(o1.x, off(B).x, 0.4);
                double w = (0.3 + s * sway) * (0.55 + 0.65 * relax) * sin((t / D) * TAU * 2 - s * 0.11 + ph);
                pts.Add((B.x + ox + w + ox * s * (0.009 * relax - 0.005 * pull * B.c), B.y + o1.y + s * (0.88 + 0.05 * B.c)));
            }
            return pts;
        }

        private static void drawTentacle(Painter p, int[] C, int[] G, List<(double x, double y)> pts, bool back, double t, int i)
        {
            int n = pts.Count;
            for (int k = 1; k < n; k++)
            {
                double u = (double)k / (n - 1);
                var (x0, y0) = pts[k - 1];
                var (x1, y1) = pts[k];
                int c = back ? (u < 0.3 ? C[3] : u < 0.7 ? C[2] : C[1]) : u < 0.2 ? C[5] : u < 0.45 ? C[4] : u < 0.78 ? C[3] : C[2];
                p.line(x0, y0, x1, y1, c);
            }
            if (back) return;
            for (int k = 3; k < n; k += 4)
            {
                double tw = sin((t / D) * TAU * 2 - k * 0.5 + i * 1.7);
                if (tw < 0.3) continue;
                var (x, y) = pts[k];
                p.px(x, y, tw > 0.8 ? G[3] : G[2]);
                p.glow(x, y, 3.5, G[2], 0.35 * tw);
            }
        }

        private static void drawArms(Painter p, int[] C, List<(bool back, List<(double x, double y)> pts)> list, bool back)
        {
            var g = (arms ??= new CritterGrid(-40, -40, 80, 100)).clear();
            double a = back ? 0.6 : 0.88;
            foreach (var arm in list)
            {
                if (arm.back != back) continue;
                var pts = arm.pts;
                int n = pts.Count;
                double lastRow = -1e9;
                for (int k = 1; k < n; k++)
                {
                    var (x0, y0) = pts[k - 1];
                    var (x1, y1) = pts[k];
                    int m = Math.Max(1, (int)Math.Ceiling(Math.Abs(y1 - y0) * 2));
                    for (int j = 0; j < m; j++)
                    {
                        double q = (double)j / m, x = lerp(x0, x1, q), y = lerp(y0, y1, q), u = (k - 1 + q) / (n - 1), wd = lerp(2.2, 0.6, u);
                        int cw = (int)Math.Ceiling(wd);
                        for (int i = -cw; i <= cw; i++)
                        {
                            if (Math.Abs(i) > wd + 0.2) continue;
                            g.set(x + i, y, i < 0 ? C[back ? 4 : 6] : i > 0 ? C[back ? 2 : 4] : C[back ? 3 : 5], a);
                        }
                        int row = (int)Math.Floor(y);
                        if (row != lastRow && row % 3 == 0 && u < 0.85) g.set(x + ((row / 3) % 2 != 0 ? -wd - 1.2 : wd + 1.2), y, C[back ? 4 : 6], a);
                        lastRow = row;
                    }
                }
            }
            g.draw(p);
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 8);
            var G = fit(o.colors("glow"), 4);
            var B = bell(t);
            var bubCols = new[] { G[3], G[3], G[2], G[1] };

            cycle(t, D, 16, seed * 5 + 1, D, (age, L, r, _) =>
            {
                double x = r.range(-42, 42) + sin(age * 0.8 + r.next() * 6) * 3, y = r.range(-34, 66) + age * r.range(1, 4);
                double tw = sin(age * 2.2 + r.next() * 6), a = Math.Min(1, Math.Min(age * 2, (L - age) * 2)) * (0.35 + 0.35 * tw);
                p.dot(x, y, tw > 0.8 ? G[2] : C[3], a);
            });

            var tents = new List<(bool back, int i, List<(double x, double y)> pts)>();
            var arms = new List<(bool back, List<(double x, double y)> pts)>();
            for (int i = 0; i < 9; i++)
            {
                var r = rng(seed, i, 4);
                double q = -0.88 + (1.76 * i) / 8 + r.range(-0.05, 0.05);
                bool back = i % 2 == 1;
                tents.Add((back, i, strand(t, b => (q * halfW(0.5, b), 0.5), r.range(36, 50), 1.5, 0.022, 0.065, r.range(0, TAU), 1)));
            }
            for (int i = 0; i < 4; i++)
            {
                var r = rng(seed, i, 9);
                double q = ARM_QS[i];
                bool back = i == 1 || i == 2;
                arms.Add((back, strand(t, b => (q * b.W * 0.5, -1), r.range(20, 27), 1, 0.03, 0.06, r.range(0, TAU) + i, 0.4)));
            }

            for (int b = 0; b < 2; b++)
            {
                double age = wrap(t - b * BEAT - 0.05, D);
                if (age > 0.9) continue;
                var B0 = bell(b * BEAT + 0.05);
                double e = ease.outCubic(age / 0.9), k = 1 - age / 0.9;
                double cx = B0.x, cy = B0.y + 3 + 14 * e, rx = B0.W * 0.32 + 9 * e, ry = 1.5 + 2.5 * e;
                for (int j = 0; j < 8; j++)
                {
                    double a = (j / 8.0) * TAU + e * 0.8;
                    p.glow(cx + cos(a) * rx, cy + sin(a) * ry, 5 + 3 * e, C[5], 0.14 * k);
                }
                for (int j = 0; j < 7; j++)
                {
                    double a = (j / 7.0) * TAU + e * 2.4 + b, x = cx + cos(a) * rx * 1.05, y = cy + sin(a) * ry * 1.4 - cos(a * 2) * 0.6;
                    if (k < 0.15 && j % 2 != 0) continue;
                    p.dot(x, y, sin(a) > 0 ? G[3] : G[2], Math.Min(1, k * 2.5));
                    p.glow(x, y, 3, G[2], 0.3 * k);
                }
                for (int i = 0; i < 4; i++)
                {
                    var r = rng(seed, b, i, 13);
                    double L = r.range(1.4, 2.2), ag = wrap(t - b * BEAT - 0.08 - i * 0.04, D);
                    if (ag > L) continue;
                    double rad = r.range(0.6, 1.5), sx = r.sign(), x = B0.x + sx * (B0.W * 0.4 + r.range(0, 4) + ag * r.range(4, 10)), y = B0.y + 2 - (14 + 10 * rad) * ag + 6 * Math.Exp(-ag * 4);
                    if (y < -33) continue;
                    double fade = Math.Min(1, Math.Min(ag * 6, Math.Min((L - ag) * 3, (y + 33) / 6)));
                    bubble(p, x + sin(ag * 5 + i) * 0.8, y, rad, bubCols, fade);
                }
            }

            foreach (var a in tents) if (a.back) drawTentacle(p, C, G, a.pts, true, t, a.i);
            drawArms(p, C, arms, true);
            drawBell(p, C, G, B, t);
            drawArms(p, C, arms, false);
            foreach (var a in tents) if (!a.back) drawTentacle(p, C, G, a.pts, false, t, a.i);

            cycle(t, D, 7, seed * 5 + 2, r => r.range(1.8, 3), (age, L, r, _) =>
            {
                double rad = r.chance(0.6) ? r.range(0.6, 1.4) : r.range(1.6, 2.6), x0 = r.range(-30, 30), y0 = r.range(10, 70), v = 20 + 13 * rad;
                double end = Math.Min(L, (y0 + 30) / v);
                if (age > end) return;
                double ph = r.next() * TAU, x = x0 + sin(age * (4 + 2 / rad) + ph) * (0.6 + rad * 0.8), y = y0 - v * age;
                bubble(p, x, y, rad, bubCols, Math.Min(1, Math.Min(age * 3, (end - age) * 3)), 0.1 * sin(age * 9 + ph));
            });
            p.glow(B.x, B.y + 6, 58, C[3], 0.14);
        }
    }
}
