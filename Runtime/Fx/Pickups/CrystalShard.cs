// The crystal shading (a lit ridge, bright faces turned to the light, a dark rim) and the orbiting motes
// follow Sprite Fusion's open-source ice crystals and pickup (https://www.spritefusion.com/pixel-art-vfx/ice),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/pickups/crystal-shard.js@71f91a951640f64a9c3b5eaaf007572ac482984c
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.PickupsLib;

namespace PixelFx.Effects
{
    public sealed class CrystalShard : Effect
    {
        public const string ID = "pickups/crystal-shard";

        private static readonly Meta META = new Meta
        {
            name = "Crystal shard",
            desc = "A broken amber shard hovers and sways: chipped uneven faces, its top sheared off, light pulsing up through glowing cracks and flaring out of the break; splinters orbit it.",
            tags = new[] { "pickup", "crystal", "shard", "relic", "broken", "loop" },
            size = new double[] { 64, 76 },
            origin = new double[] { 32, 68 },
            duration = 3.2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#1a0a04", "#3e1606", "#702a08", "#a8480c", "#e07818", "#ffa838", "#ffd890", "#ffffff" }, ["seed"] = 8.0 },
        };

        public override Meta meta => META;

        private const double HALF = 6, TILT = 0.18, LEAN = 0.2, HOVER = 27, RX = 15, RY = 3.8;
        private static readonly GemSolid SOLID = buildSolid();
        private static readonly double[][][] CRACKS =
        {
            new[] { new[] { 0.5, -9.0, 0.3 }, new[] { -0.8, -5.0, 0.5 }, new[] { 0.6, -1.0, 0.2 }, new[] { -0.4, 3.0, 0.6 }, new[] { 1.4, 6.5, 0.4 }, new[] { 2.2, 8.5, 0.6 } },
            new[] { new[] { 0.6, -1.0, 0.2 }, new[] { 2.4, 1.5, 1.0 }, new[] { 3.4, 4.2, 1.2 } },
            new[] { new[] { -0.4, 3.0, 0.6 }, new[] { -2.0, 6.5, 0.4 }, new[] { -2.6, 10.5, 0.2 }, new[] { -2.4, 14.5, 0.1 } },
            new[] { new[] { -0.8, -5.0, 0.5 }, new[] { -2.8, -3.0, 0.8 } },
        };

        private static double[] roll(double[] v) => new[] { v[0] * cos(LEAN) - v[1] * sin(LEAN), v[0] * sin(LEAN) + v[1] * cos(LEAN), v[2] };
        private static double[] unit(double x, double y, double z) { double l = hypot(x, y, z); return new[] { x / l, y / l, z / l }; }

        private static GemSolid buildSolid()
        {
            var planes = new List<GemPlane>();
            double deg = PI / 180;
            int[] jit = { 0, 8, -6, 4, -9, 5 };
            double[] rr = { 1, 0.86, 1.08, 0.94, 0.82, 1.04 };
            double[] low = { 6.5, 5.5, 7, 6, 5, 6.8 };
            for (var k = 0; k < 6; k++)
            {
                double a = (k * 60 + jit[k]) * deg, r = 4.8 * rr[k], ct = Math.Atan2(13, r), cb = Math.Atan2(low[k], r);
                planes.Add(new GemPlane { n = new[] { cos(a), 0, sin(a) }, d = r, kind = 6 });
                planes.Add(new GemPlane { n = new[] { sin(ct) * cos(a), cos(ct), sin(ct) * sin(a) }, d = sin(ct) * r + cos(ct) * HALF, kind = 7 });
                planes.Add(new GemPlane { n = new[] { sin(cb) * cos(a), -cos(cb), sin(cb) * sin(a) }, d = sin(cb) * r + cos(cb) * HALF, kind = 8 });
            }
            var shear = unit(0.7, 0.62, 0.34);
            planes.Add(new GemPlane { n = shear, d = shear[1] * 7.2 + shear[0] * -0.6, kind = 9 });
            planes.Add(new GemPlane { n = unit(-0.7, -0.25, 0.65), d = 4.0, kind = 10 });
            planes.Add(new GemPlane { n = unit(0.75, 0.15, 0.6), d = 3.9, kind = 10 });
            planes.Add(new GemPlane { n = unit(-0.55, 0.5, 0.3), d = 6.8, kind = 10 });
            foreach (var q in planes) q.n = roll(q.n);
            return new GemSolid { planes = planes, r = 8, top = HALF + 13, bottom = HALF + 8 };
        }

        private readonly Layer L = new Layer(32, 52), SL = new Layer(16, 16);

        private static (double y, double spin) pose(double ph) => (-HOVER - 1.8 * sin(ph * TAU), 0.3 + 0.62 * sin(ph * TAU));
        private static double climb(double ph) => ((ph * 2) % 1) * 1.7 - 0.3;

        private static (double x, double y) project(double[] pt, double spin, double cy)
        {
            var r = roll(pt);
            double x = r[0], y = r[1], z = r[2], xr = x * cos(spin) - z * sin(spin), zr = x * sin(spin) + z * cos(spin);
            return (xr, cy - (y * cos(TILT) - zr * sin(TILT)));
        }

        private void cracks(Painter p, int[] C, double spin, double cy, double ph)
        {
            double s0 = climb(ph);
            uint rim = (uint)C[0];
            foreach (var crack in CRACKS)
                for (var i = 1; i < crack.Length; i++)
                {
                    var (x0, y0) = project(crack[i - 1], spin, cy);
                    var (x1, y1) = project(crack[i], spin, cy);
                    int n = (int)Math.Ceiling(hypot(x1 - x0, y1 - y0) * 2);
                    for (var j = 0; j <= n; j++)
                    {
                        double u = (double)j / n, x = x0 + (x1 - x0) * u, y = y0 + (y1 - y0) * u, h = crack[i - 1][1] + (crack[i][1] - crack[i - 1][1]) * u;
                        uint c = (uint)L.get(x, y);
                        if (c == 0 || c == rim) continue;
                        double d = ((h + 9) / 22 - s0) / 0.14;
                        double b = 0.3 + Math.Exp(-(d * d));
                        p.px(x, y, b > 0.9 ? WHITE : b > 0.55 ? C[6] : C[5]);
                        if (j % 4 == 0 && b > 0.5) p.glow(x + 0.5, y + 0.5, 2 + 3 * b, C[5], 0.16 * b);
                    }
                }
        }

        private void splinter(Painter p, int[] C, double x, double y, double len, double a, bool far)
        {
            double ca = cos(a), sa = sin(a);
            int X = roundi(x), Y = roundi(y);
            SL.begin(X - 7, Y - 7);
            SL.fill(X - 7, Y - 7, X + 6, Y + 6, (px, py) =>
            {
                double dx = px - X, dy = py - Y, u = dx * ca + dy * sa, v = -dx * sa + dy * ca;
                if (Math.Abs(u) / len + Math.Abs(v) / (u > 0 ? 1.7 : 1.1) > 1) return 0;
                double lit = -(ca * 0.6 + sa * 0.8) * Math.Sign(v != 0 ? v : 1);
                return far ? (v < 0 ? C[4] : C[3]) : Math.Abs(v) < 0.5 && u < 0 ? WHITE : (v < 0) == (lit > 0) ? C[6] : C[4];
            });
            SL.outline(C[far ? 1 : 0]).draw(p);
        }

        private void splinters(Painter p, int[] C, double ph, double cy, bool back)
        {
            for (var i = 0; i < 3; i++)
            {
                double a = ph * TAU + (i * TAU) / 3, s = sin(a);
                if ((s < 0) != back) continue;
                double x = cos(a) * RX, y = cy + 1 + s * RY - cos(a) * 1.5, near = (s + 1) / 2;
                splinter(p, C, x, y, 3 + 1.6 * near, a * 2 + i * 1.7, back);
                p.glow(x, y, 6 + 3 * near, C[5], (back ? 0.18 : 0.32) * (0.6 + 0.4 * near));
                if (!back && s > 0.92) glint(p, x - 1, y - 1, (2.5 * (s - 0.92)) / 0.08, WHITE, 0.4);
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double ph = t / META.duration;
            var (y, _) = pose(ph);
            blobShadow(p, 0, 6, 0.75);
            pool(p, 0, 0.5, 20, 3.5, C[4], 0.3);
            p.glowRing(0, y, 7, 20, C[4], 0.22);
            splinters(p, C, ph, y, true);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = PickupsLib.fit(o.colors("palette"), 8);
            double seed = o.num("seed", 8);
            double ph = t / META.duration;
            var (y, spin) = pose(ph);
            double s0 = climb(ph);
            drawGem(L, p, SOLID, 0, y, spin, C, tilt: TILT, gain: 0.6);
            cracks(p, C, spin, y, ph);
            double d = (s0 - 0.45) / 0.45;
            double inside = Math.Exp(-(d * d));
            p.glow(0, y, 10, C[5], 0.2 * inside);
            splinters(p, C, ph, y, false);
            var (fx, fy) = project(new[] { 1.8, 8.4, 0.9 }, spin, y);
            double @out = clamp(1 - Math.Abs(s0 - 1.05) / 0.18);
            if (@out > 0)
            {
                glint(p, fx, fy, 3.5 * @out, WHITE, 0.55 * @out);
                p.glow(fx, fy, 12, C[5], 0.4 * @out);
            }
            double P2 = META.duration / 2, burst = ((1.05 + 0.3) / 1.7) * P2;
            for (var i = 0; i < 7; i++)
            {
                double born = burst + rand(i, seed, 1) * 0.12, at = (((t - born) % P2) + P2) % P2, life = 0.6 + rand(i, seed, 2) * 0.45;
                if (at > life) continue;
                double k = 1 - at / life, x = fx + (rand(i, seed, 3) - 0.5) * 4 + sin(at * 5 + i) * 2 * (at / life), yy = fy - at * (14 + rand(i, seed, 4) * 14);
                p.px(x, yy, k > 0.6 ? WHITE : k > 0.3 ? C[6] : C[5]);
                p.glow(x + 0.5, yy + 0.5, 3, C[5], 0.35 * k);
            }
        }
    }
}
