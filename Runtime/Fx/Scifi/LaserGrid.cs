// The beam's build (the ramp across it, a hot core, light along it) is adapted from Sprite Fusion's open-source
// energy beam (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/scifi/laser-grid.js@88ba1f3225d30dea6ec6ed64690e7eb7a4cf94bb
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class LaserGrid : Effect
    {
        public const string ID = "scifi/laser-grid";

        private static readonly Meta META = new Meta
        {
            name = "Laser grid",
            desc = "Security lasers between two steel posts: red beams slide and scissor across, dust and haze light up only where they cut through, and the floor sweepers scorch and spark.",
            tags = new[] { "scifi", "laser", "security", "trap", "hazard", "beam", "ground", "loop" },
            size = new double[] { 128, 84 },
            origin = new double[] { 64, 76 },
            duration = 3,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#1a0408", "#4a0a12", "#8a1020", "#d01c2a", "#ff4a4a", "#ff9a90", "#ffe4e0", "#ffffff" },
                ["metal"] = new[] { "#0e0d14", "#1e1c27", "#312e3e", "#4b4759", "#6f6a82", "#9d98b0" },
                ["seed"] = 31.0,
            },
        };

        public override Meta meta => META;

        private const double D = 3;
        private const int PX = 48, TOP = -64, IN = PX - 4;
        private static readonly (double y, double a, double n, double f)[] SLIDE = { (-14, 8, 1, 0), (-31, 12, 2, 1.3), (-48, 9, 1, 3.6) };
        [ThreadStatic] private static Dictionary<string, Ghosts> _cache;
        private static Dictionary<string, Ghosts> cache => _cache ??= new Dictionary<string, Ghosts>();

        private static double sweepX(double t, int s) => s * (34 - 68 * (0.5 - 0.5 * cos(TAU * (t / D) + (s > 0 ? 0 : 1.9))));
        private static double slideY(double t, (double y, double a, double n, double f) b) => b.y + b.a * sin(TAU * b.n * (t / D) + b.f);

        private static double[][] beams(double t)
        {
            var @out = new double[5][];
            for (var i = 0; i < SLIDE.Length; i++)
            {
                double y = slideY(t, SLIDE[i]);
                @out[i] = new double[] { -IN, y, IN, y };
            }
            @out[3] = new double[] { -IN, TOP + 6, sweepX(t, -1), 0 };
            @out[4] = new double[] { IN, TOP + 6, sweepX(t, 1), 0 };
            return @out;
        }

        private static void laser(Painter p, double[] b, int[] C, double t, double seed)
        {
            double x0 = b[0], y0 = b[1], x1 = b[2], y1 = b[3];
            bool steep = Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
            int ox = steep ? 1 : 0, oy = steep ? 0 : 1;
            foreach (var s in new[] { -1, 1 }) p.line(x0 + s * ox, y0 + s * oy, x1 + s * ox, y1 + s * oy, s < 0 ? C[4] : C[3]);
            p.line(x0, y0, x1, y1, colorFn((double u) => ((((u * 5 - t * 3) % 1) + 1) % 1) < 0.12 ? C[6] : WHITE));
            double L = hypot(x1 - x0, y1 - y0);
            for (double d = 0; d <= L; d += 5)
            {
                double x = lerp(x0, x1, d / L), y = lerp(y0, y1, d / L), h = 0.5 + 0.5 * tileFbm(x / 14 + (t / D) * 4, y / 10, 4, 0, seed);
                p.glow(x, y, 6 + 4 * h, C[3], 0.14 + 0.3 * h * h);
            }
        }

        private static (double x, double y)? cross(double[] a, double[] b)
        {
            double x1 = a[0], y1 = a[1], x2 = a[2], y2 = a[3], x3 = b[0], y3 = b[1], x4 = b[2], y4 = b[3];
            double d = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4);
            if (Math.Abs(d) < 1e-6) return null;
            double u = ((x1 - x3) * (y3 - y4) - (y1 - y3) * (x3 - x4)) / d, v = -((x1 - x2) * (y1 - y3) - (y1 - y2) * (x1 - x3)) / d;
            return u >= 0 && u <= 1 && v >= 0 && v <= 1 ? (x1 + u * (x2 - x1), y1 + u * (y2 - y1)) : ((double, double)?)null;
        }

        private static double near(double[] b, double x, double y)
        {
            double x0 = b[0], y0 = b[1], x1 = b[2], y1 = b[3], dx = x1 - x0, dy = y1 - y0;
            double u = clamp(((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy)), ex = x0 + dx * u - x, ey = y0 + dy * u - y;
            return Math.Sqrt(ex * ex + ey * ey);
        }

        private static void post(Painter p, int s, int[] H, int[] C, double t)
        {
            int x0 = s * PX - 4;
            var B = new double[SLIDE.Length];
            for (var i = 0; i < SLIDE.Length; i++) B[i] = slideY(t, SLIDE[i]);
            for (var y = TOP + 4; y < 0; y++)
            {
                double glint = 0;
                foreach (var by in B)
                {
                    double dy = (y - by) / 2.5;
                    glint = Math.Max(glint, exp(-(dy * dy)));
                }
                for (var i = 0; i < 8; i++)
                {
                    int x = x0 + i;
                    bool inner = s < 0 ? i >= 6 : i <= 1;
                    int c = i == 0 || i == 7 ? H[0] : i == 1 ? H[4] : i == 2 ? H[3] : i == 4 ? H[1] : i == 6 ? H[2] : H[3];
                    if (inner && i != 0 && i != 7 && glint > 0.35) c = glint > 0.75 ? C[5] : C[3];
                    p.px(x, y, c);
                }
            }
            for (var y = TOP + 12; y < -4; y += 9) p.px(x0 + 3, y, H[5]);
            for (var y = TOP; y < TOP + 10; y++)
                for (var i = -1; i < 9; i++) p.px(x0 + i, y, i == -1 || i == 8 || y == TOP || y == TOP + 9 ? H[0] : y == TOP + 1 ? H[5] : i < 3 ? H[4] : H[2]);
            p.px(s * IN, TOP + 6, WHITE);
            p.px(s * IN, TOP + 5, C[5]);
            p.px(s * IN, TOP + 7, C[4]);
            for (var i = -3; i < 11; i++)
            {
                p.px(x0 + i, -2, i == -3 || i == 10 ? H[0] : H[4]);
                p.px(x0 + i, -1, i == -3 || i == 10 ? H[0] : H[2]);
                p.px(x0 + i, 0, H[1]);
            }
            foreach (var by in B)
            {
                int y = roundi(by);
                for (var j = -2; j <= 2; j++)
                    for (var i = 0; i < 4; i++) p.px(s < 0 ? x0 + 5 + i : x0 - 1 + i, y + j, Math.Abs(j) == 2 || i == (s < 0 ? 3 : 0) ? H[0] : j < 0 ? H[5] : H[3]);
                p.px(s * IN, y, WHITE);
                p.glow(s * IN, y, 7, C[4], 0.55);
            }
            p.glow(s * IN, TOP + 6, 8, C[4], 0.55);
        }

        private static Ghosts ghosts(double seed, int[] C)
        {
            string key = $"{seed}:{string.Join(",", C)}:{Rng.traceOn}";
            if (cache.TryGetValue(key, out var g)) return g;
            var rn = new Rng(seed);
            g = new Ghosts(D, ground: _ => 0, sparks: new[] { WHITE, C[6], C[4], C[3] }, box: new double[] { -62, -80, 62, 7 });
            int smokeCol = hex("#3a2a30");
            for (var i = 0; i < 36; i++)
            {
                double tb = (i / 36.0) * D + rn.range(0, 0.05);
                int s = i % 2 != 0 ? 1 : -1;
                double x = sweepX(tb, s), dir = sign(sweepX(tb + 0.02, s) - x);
                if (dir == 0) dir = 1;
                double a = -PI / 2 - dir * rn.range(0.2, 1.1);
                g.add(tb, P.SPARK, x, -1, cos(a) * rn.range(50, 140), sin(a) * rn.range(50, 140), rn.range(0.2, 0.45));
                if (i % 4 == 0) g.add(tb, P.SMOKE, x, -2, rn.range(-4, 4), -rn.range(6, 14), rn.range(0.8, 1.2), smokeCol, rn.range(1.6, 2.4));
            }
            cache[key] = g;
            return g;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var H = fit(o.colors("metal"), 6);
            double S = o.num("seed", 31);
            var B = beams(t);
            foreach (var s in new[] { -1, 1 })
                for (var k = 0; k < 14; k++)
                {
                    double ago = k * 0.025, x = sweepX(t - ago, s);
                    int c = k < 2 ? WHITE : k < 5 ? C[6] : k < 9 ? C[4] : C[3];
                    p.dot(x, 0, c, 1 - k / 14.0);
                    p.dot(x, 1, C[3], 0.6 - k / 24.0);
                }
            for (var x = -40; x <= 40; x += 20) p.glow(x, -2, 20, C[3], 0.12);
            double ph = t / D;
            for (var y = -60; y < 0; y++)
                for (var x = -IN + 1; x < IN; x++)
                {
                    double d = 99;
                    foreach (var b in B) d = Math.Min(d, near(b, x + 0.5, y + 0.5));
                    if (d > 11) continue;
                    double low = 0.35 + 0.65 * clamp((y + 60) / 50.0), n = 0.5 + 0.5 * tileFbm((x + 0.5) / 18 + ph * 3, (y + 0.5) / 7 + 0.4 * sin(TAU * ph), 3, 0, S + 7, 2), dens = clamp((n - 0.42) * 2.2) * low;
                    if (dens <= 0.02) continue;
                    double lit = exp(-d / 4.5);
                    p.blend(x + 0.5, y + 0.5, lit > 0.5 ? C[4] : lit > 0.15 ? C[3] : C[1], dens * 0.8 * lit);
                }
            foreach (var s in new[] { -1, 1 }) post(p, s, H, C, t);
            foreach (var b in B) laser(p, b, C, t, S);
            for (var i = 0; i < 90; i++)
            {
                double x = (rand(S, i) * 2 - 1) * (IN - 3) + 4 * sin(TAU * (t / D) + i), y = -2 - rand(S, i, 1) * 62 + 3 * sin(TAU * 2 * (t / D) + i * 1.7);
                double d = 9;
                foreach (var b in B) d = Math.Min(d, near(b, x, y));
                if (d < 1.6)
                {
                    p.px(x, y, d < 0.9 ? WHITE : C[6]);
                    p.glow(x, y, 3, C[5], 0.45);
                }
            }
            for (var i = 0; i < B.Length; i++)
                for (var j = i + 1; j < B.Length; j++)
                {
                    var c = cross(B[i], B[j]);
                    if (!c.HasValue) continue;
                    p.glow(c.Value.x, c.Value.y, 9, C[5], 0.4);
                    sparkle(p, c.Value.x, c.Value.y, 2, C[6], C[5], 0.3);
                }
            foreach (var s in new[] { -1, 1 })
            {
                double x = sweepX(t, s);
                p.px(x, -1, WHITE);
                p.px(x - 1, 0, C[6]);
                p.px(x + 1, 0, C[6]);
                p.glow(x, -1, 10, C[4], 0.55);
                p.glow(x, -1, 4, WHITE, 0.35);
            }
            ghosts(S, C).at(t).draw(p);
        }
    }
}
