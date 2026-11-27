// port-of: src/fx/water/ripples.js@d3352f45bc85a93811e0aa628c49cbc36cc5c027
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WaterLib;

namespace PixelFx.Effects
{
    public sealed class RipplesFx : Effect
    {
        public const string ID = "water/ripples";

        private static readonly Meta META = new Meta
        {
            name = "Ripples",
            desc = "A drop plinks on still dark water and rings spread out across it at a low angle: the swell of each ring catches the light, crests glint, and they fade into the calm.",
            tags = new[] { "water", "ripples", "rings", "surface", "pond", "ambient", "loop" },
            size = new double[] { 136, 52 },
            origin = new double[] { 68, 30 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = WATER, ["seed"] = 2.0 },
        };

        public override Meta meta => META;

        private const double SY = 0.26, EVERY = 0.5, LIFE = 2, RMAX = 60, PATCH = 64;
        private static readonly double[][] CROSS = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, 1 }, new double[] { 0, -1 } };

        // one ring at age a: its radius (fast out, slowing) and strength
        private static double radius(double a) => 2 + (RMAX - 2) * ease.outCubic(a / LIFE);
        private static double power(double a) => pow(1 - a / LIFE, 1.5) * Math.Min(1, a / 0.08);

        // the rings alive at t, newest first: (age, index)
        private static List<(double a, double i)> alive(double t)
        {
            var D = META.duration;
            var output = new List<(double a, double i)>();
            for (var k = 0; k * EVERY < LIFE; k++)
            {
                var a = (((t - k * EVERY) % D) + D) % D;
                if (a < LIFE) output.Add((a, round((((t - a) % D) + D) % D / EVERY)));
            }
            return output;
        }

        // the water: dark and see-through, shading with the slope of the swell each ring carries, so the rings read as
        // waves catching the light from the far left, not just lines
        private static void surface(Painter p, int[] C, double t)
        {
            var rs = new List<double[]>();
            foreach (var (a, _) in alive(t)) rs.Add(new[] { radius(a), power(a), 3 + a * 2.2 });
            for (var Y = Math.Floor(-PATCH * SY); Y < PATCH * SY; Y++)
                for (var X = -PATCH; X < PATCH; X++)
                {
                    double x = X + 0.5, y = Y + 0.5, z = y / SY, r = hypot(x, z), e = r / PATCH;
                    if (e > 1) continue;
                    var edge = 1 - smooth(0.6, 1, e);
                    p.blend(x, y, C[1], 0.55 * edge);
                    double slope = 0;
                    foreach (var q in rs)
                    {
                        double R = q[0], k = q[1], w = q[2], d = r - R;
                        if (d > 2.2 * w || d < -2.2 * w) continue;
                        slope += k * exp(-pow(d / w, 2)) * -sin(d * 1.15) * 1.15;
                    }
                    if (slope == 0) continue;
                    // the side of a swell facing the light (back and left) catches it; the side away from it goes dark
                    var face = slope * (-(x * -0.55 + z * -0.84) / Math.Max(1, r));
                    if (face > 0.18) p.blend(x, y, face > 0.6 ? C[5] : C[4], Math.Min(0.9, (face - 0.18) * 2.2) * edge);
                    else if (face < -0.25) p.blend(x, y, C[0], Math.Min(0.8, (-face - 0.25) * 2) * edge);
                }
        }

        private static void rings(Painter p, int[] C, double t, int half)
        {
            foreach (var (a, i) in alive(t))
            {
                double R = radius(a), k = power(a);
                ring(p, 0, 0, R, SY, 0.85 * k, C, n: 2, gap: 3 + a * 1.4, half: half, hot: a < 0.14, glint: half > 0 && a > 0.1 ? k : 0, seed: i + 1, wob: 0.4 + a * 1.1);
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            surface(p, C, t);
            rings(p, C, t, -1);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double D = META.duration, S = o.num("seed");
            rings(p, C, t, 1);
            // each ring starts with a drop: a white fleck, a bead thrown up and back down, a little light
            foreach (var (a, _) in alive(t))
            {
                if (a < 0.08)
                {
                    p.px(0, 0, WHITE);
                    p.px(-1, 0, C[6]);
                    p.px(1, 0, C[6]);
                    p.glow(0, 0, 8, C[5], 0.5 * (1 - a / 0.08));
                }
                double b = a - 0.04, h = 90 * b - 0.5 * 700 * b * b;
                if (b > 0 && h > 0)
                {
                    p.px(0, -h, WHITE);
                    p.px(0, -h + 1, C[5]);
                }
            }
            // glints ride the near crests, winking
            cycle(t, D, 10, S + 5, g => g.range(0.25, 0.45), (age, life, r, _) =>
            {
                var all = alive(t);
                var j = (int)Math.Floor(r.next() * all.Count);
                var a = j < all.Count ? all[j].a : 0;
                double ang = r.range(0.3, Math.PI - 0.3), R = radius(a), k = sin((Math.PI * age) / life) * power(a);
                if (k < 0.15 || R < 6) return;
                double x = cos(ang) * R, y = sin(ang) * R * SY;
                p.px(x, y, WHITE);
                if (k > 0.5)
                    foreach (var dd in CROSS) p.px(x + dd[0], y + dd[1], C[6]);
                p.glow(x, y, 5, C[5], 0.4 * k);
            });
            // a cool light on the water, brightest where the rings start
            p.glow(0, 0, 40, C[4], 0.14);
            p.glow(0, 0, 14, C[5], 0.12);
        }
    }
}
