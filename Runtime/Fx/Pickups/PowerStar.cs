// The rays and the white-hearted glints follow Sprite Fusion's open-source sparkle
// (https://www.spritefusion.com/pixel-art-vfx/sparkle), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/pickups/power-star.js@03a5ab9dcb67f0ae26ece7ae9fbb36b81d89b711
using System;
using static PixelFx.Px;
using static PixelFx.Effects.PickupsLib;

namespace PixelFx.Effects
{
    public sealed class PowerStar : Effect
    {
        public const string ID = "pickups/power-star";

        private static readonly Meta META = new Meta
        {
            name = "Power star",
            desc = "A fat bevelled star rocks side to side and swells on each beat, rays of light turning slowly behind it, sparks spinning off its points.",
            tags = new[] { "pickup", "star", "power-up", "invincible", "bonus", "loop" },
            size = new double[] { 88, 84 },
            origin = new double[] { 44, 76 },
            duration = 1.6,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#2a1604", "#5e3208", "#a05c0c", "#e09414", "#ffc626", "#ffe866", "#fff8c4", "#ffffff" }, ["seed"] = 9.0 },
        };

        public override Meta meta => META;

        private const double HOVER = 25, RO = 11.5, RI = 5.2;
        private const int RAYS = 10;
        private static readonly int INK = hex("#1a0e04");
        private static readonly double[] BEATS = { 0.25, 0.75 };
        private static readonly double LA = Math.Atan2(-0.8, -0.6);
        private readonly Layer L = new Layer(44, 44);

        private static double swell(double ph)
        {
            double s = 0;
            foreach (var b in BEATS)
            {
                double u = (((ph - b) % 1) + 1) % 1;
                s += Math.Exp(-u * 14) * (1 - u * 2.5 > 0 ? 1 : 0);
            }
            return s;
        }

        private void star(Painter p, int[] C, double cx, double cy, double rot, double sc)
        {
            int x0 = (int)Math.Floor(cx) - 21, y0 = (int)Math.Floor(cy) - 21;
            L.begin(x0, y0);
            L.fill(x0, y0, (int)Math.Floor(cx) + 20, (int)Math.Floor(cy) + 20, (px, py) =>
            {
                double dx = (px - cx) / sc, dy = (py - cy) / sc, r = hypot(dx, dy);
                if (r > RO + 0.5) return 0;
                double a = Math.Atan2(dy, dx) - rot + PI / 2;
                a = ((a % TAU) + TAU) % TAU;
                int k = (int)Math.Floor(a / (PI / 5)), half = k % 2;
                double tip = ((k / 2) + half) * ((2 * PI) / 5);
                double tA = tip - PI / 2 + rot, iA = tA + (half != 0 ? -1 : 1) * (PI / 5);
                double tx = cos(tA) * RO, ty = sin(tA) * RO, ix = cos(iA) * RI, iy = sin(iA) * RI;
                double ex = ix - tx, ey = iy - ty, side = (dx - tx) * ey - (dy - ty) * ex, cside = -tx * ey + ty * ex;
                if (side * cside < 0) return 0;
                double n = tA + (half != 0 ? -1 : 1) * (PI / 2), l = cos(n - LA);
                bool ridge = Math.Abs(sin(Math.Atan2(dy, dx) - tA)) * r < 0.6;
                if (r < 1.2) return WHITE;
                double toLight = cos(tA - LA);
                if (ridge) return toLight > 0.3 ? WHITE : toLight > -0.4 ? C[6] : C[5];
                return C[l > 0.6 ? 6 : l > 0.15 ? 5 : l > -0.35 ? 4 : l > -0.75 ? 3 : 2];
            });
            L.outline(INK).draw(p);
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double ph = t / META.duration, y = -HOVER - 1.5 * sin(ph * TAU * 2), sw = swell(ph);
            blobShadow(p, 0, 9 + 2 * sw, 0.7);
            double spin = ph * ((TAU / RAYS) * 2);
            for (var i = 0; i < RAYS; i++)
            {
                double a = spin + (i * TAU) / RAYS, len = (i % 2 != 0 ? 22 : 34) * (1 + 0.18 * sw), ca = cos(a), sa = sin(a), w = i % 2 != 0 ? 0.06 : 0.09;
                p.shade(-len - 2, y - len - 2, len + 2, y + len + 2, (x, yy, @out) =>
                {
                    double rx = x, ry = yy - y, d = rx * ca + ry * sa;
                    if (d < 8 || d > len) return 0;
                    double q = Math.Abs(rx * sa - ry * ca), hw = 0.5 + d * w;
                    if (q > hw + 1.5) return 0;
                    @out.l = q < hw * 0.5 ? C[6] : C[5];
                    @out.k = (0.32 + 0.22 * sw) * (q < hw ? 1 : 1 - (q - hw) / 1.5) * pow(1 - d / len, 1.2) * Math.Min(1, (d - 8) / 4);
                    return 0;
                });
                if (i % 2 == 0)
                {
                    double d0 = RO + 3, d1 = Math.Min(len * 0.88, sa > 0.05 ? (-2 - y) / sa : double.PositiveInfinity);
                    if (d1 > d0)
                        p.line(ca * d0, y + sa * d0, ca * d1, y + sa * d1,
                            colorFn((double u) => u < 0.35 ? C[6] : C[5]),
                            alphaFn((double u) => (u < 0.5 ? 1 : 1.6 - u * 1.4) * (0.75 + 0.35 * sw)));
                }
            }
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double seed = o.num("seed", 9), ph = t / META.duration, y = -HOVER - 1.5 * sin(ph * TAU * 2), sw = swell(ph);
            double rot = 0.22 * sin(ph * TAU), sc = 1 + 0.13 * sw;
            p.glowRing(0, y, RO * sc + 3, 13, C[4], 0.32 + 0.25 * sw);
            p.glow(0, y, 6, C[6], 0.12 + 0.2 * sw);
            star(p, C, 0, y, rot, sc);
            foreach (var b in BEATS)
            {
                double age = ((((ph - b) % 1) + 1) % 1) * META.duration;
                if (age > 0.45) continue;
                for (var i = 0; i < 5; i++)
                {
                    double a = rot + (i * TAU) / 5 - PI / 2, sp = 70 + rand(i, b * 10, 3) * 30, tan = 35;
                    double vx = cos(a) * sp - sin(a) * tan, vy = sin(a) * sp + cos(a) * tan;
                    var (x, yy) = fly(cos(a) * RO * sc, y + sin(a) * RO * sc, vx, vy, age, 60, 4);
                    double k = 1 - age / 0.45;
                    glint(p, x, yy, round(2 * k), k > 0.5 ? WHITE : C[6], 0.45 * k);
                }
            }
            double f = Math.Floor(ph * 24);
            for (var i = 0; i < 18; i++)
            {
                if (rand(f + i * 3, i, seed) > 0.32) continue;
                double a = rand(i, 1, seed) * TAU, d = 13 + rand(i, 2, seed) * 20, sy = y + sin(a) * d * 0.85;
                if (sy < -2) p.px(cos(a) * d, sy, rand(f, i, 5) < 0.5 ? WHITE : C[6]);
            }
            for (var i = 0; i < 4; i++)
            {
                double life = 0.3, age = (((t - ((i + 0.3) / 4) * META.duration) % META.duration) + META.duration) % META.duration;
                if (age > life) continue;
                double a = rand(i, 7, seed) * TAU, d = 15 + rand(i, 8, seed) * 12, k = sin((age / life) * PI);
                glint(p, cos(a) * d, y + sin(a) * d * 0.85, round(2.5 * k), i % 2 != 0 ? C[6] : WHITE, 0.4 * k);
            }
            double g = ((ph + 0.1) % 0.5) / 0.5;
            if (g < 0.14) glint(p, -2 + rot * 4, y - 6, 3 * sin((g / 0.14) * PI), WHITE, 0.5);
        }
    }
}
