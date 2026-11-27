// The bubble shading (a lit rim top-left, a shaded rim bottom-right, a see-through body, a highlight and a
// refraction fleck, 2x2 and 1 px forms when small) and the surface line are adapted from Sprite Fusion's
// open-source bubbles (https://www.spritefusion.com/pixel-art-vfx/bubbles), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/water/bubbles.js@6ba609c5b2ee85100e075a515c75264678ec1911
using System;
using static PixelFx.Px;
using static PixelFx.Effects.WaterLib;

namespace PixelFx.Effects
{
    public sealed class Bubbles : Effect
    {
        public const string ID = "water/bubbles";

        private static readonly Meta META = new Meta
        {
            name = "Bubbles",
            desc = "Bubbles stream up from a vent of pebbles, wobbling and swelling as they rise, flare as they cross shafts of light from the surface, then dome up and pop there.",
            tags = new[] { "water", "bubbles", "underwater", "vent", "ambient", "loop" },
            size = new double[] { 104, 112 },
            origin = new double[] { 52, 104 },
            duration = 4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = WATER, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private const double TOP = -92, HALF = 48;
        private static double D => META.duration;
        private static readonly double[] MOUTHS = { -5, 1, 6 };
        private static readonly double[][] PEBBLES =
        {
            new[] { -9, -1.5, 2.4 }, new[] { -4, -1, 1.8 }, new[] { 3.5, -1.2, 2.2 }, new[] { 9, -1.4, 2.6 }, new[] { 0, -0.6, 1.4 }, new[] { -12.5, -0.8, 1.6 },
        };

        // the surface: a wavy lit line, a darker band under it
        private static double surfaceY(double x, double ph) => TOP + sin(x * 0.13 + ph * TAU * 2) * 1.1 + sin(x * 0.051 - ph * TAU) * 1.3;

        // light shafts slanting down from the surface, drifting: how much of one a point is in
        private static double shaft(double x, double y, double ph)
        {
            double u = x + (y - TOP) * 0.32, s = sin(u * 0.16 + ph * TAU) * 0.6 + sin(u * 0.07 - ph * TAU + 1) * 0.4;
            return Math.Max(0, s - 0.35) / 0.65;
        }

        // one bubble at (x, y), radius r, squash q: tiny ones a pixel or a shaded 2x2, bigger ones a lit rim round a
        // see-through body with a highlight and a fleck of light refracted through it
        private static void bubble(Painter p, int[] C, double x, double y, double r, double q, double lit)
        {
            if (r < 0.9)
            {
                p.px(x, y, lit > 0.3 ? WHITE : r < 0.7 ? C[5] : C[6]);
                return;
            }
            if (r < 1.5)
            {
                double X = Math.Floor(x), Y = Math.Floor(y);
                p.px(X, Y, WHITE);
                p.px(X + 1, Y, C[6]);
                p.px(X, Y + 1, C[5]);
                p.px(X + 1, Y + 1, C[4]);
                p.glow(x + 0.5, y + 0.5, 3, C[5], 0.12 + 0.2 * lit);
                return;
            }
            double rx = r * (1 + q), ry = r * (1 - q);
            p.shade(x - rx - 1, y - ry - 1, x + rx + 1, y + ry + 1, (px, py, out_) =>
            {
                double dx = (px - x) / rx, dy = (py - y) / ry, d = hypot(dx, dy) * r;
                if (d > r + 0.5) return 0;
                var l = (-dx - dy) / Math.Sqrt(2) / Math.Max(0.01, d / r);
                if (d > r - 0.6) out_.c = l > 0.45 ? C[6] : l < -0.55 ? C[3] : C[4];
                else p.blend(px, py, C[5], 0.16 + 0.2 * lit);
                return 0;
            });
            p.px(round(x - rx * 0.45), round(y - ry * 0.45), WHITE);
            if (r >= 2.5) p.px(round(x - rx * 0.45) + 1, round(y - ry * 0.45), C[6]);
            if (r >= 2) p.px(round(x + rx * 0.5), round(y + ry * 0.5), C[6]);
            p.glow(x, y, r * 2.4 + 2, C[5], 0.12 + 0.3 * lit);
        }

        private struct Bub
        {
            public double x, y, r, q, age, vy;
            public int i;
        }

        // the bubbles, from the vent's three mouths: each rises faster the bigger it is, swells as the pressure drops,
        // wobbles side to side, and pops at the surface
        private static void each(double t, double S, Action<Bub> fn)
        {
            cycle(t, D, 46, S, g => g.range(2.2, 3.4), (age, life, r, i) =>
            {
                var m = MOUTHS[i % 3];
                var r0 = r.next() < 0.7 ? r.range(0.5, 1.4) : r.range(1.6, 2.6);
                var vy = 30 + 9 * r0 + r.range(-4, 4);
                double wf = r.range(3, 6), wa = 0.8 + r0 * 1.2, ph0 = r.range(0, TAU), drift = r.range(-4, 4);
                double y = -2 - vy * age, k = clamp(-y / -TOP), x = m + drift * k + sin(age * wf + ph0) * wa * k;
                fn(new Bub { x = x, y = y, r = r0 * (1 + 0.45 * k), q = 0.12 * sin(age * wf * 2 + ph0) * Math.Min(1, r0 / 2), i = i, age = age, vy = vy });
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var ph = t / D;
            // the water: deeper toward the floor, light falling through it in shafts
            for (var Y = TOP - 2; Y < 0; Y++)
                for (var X = -HALF; X < HALF; X++)
                {
                    double x = X + 0.5, y = Y + 0.5, sy = surfaceY(x, ph);
                    if (y < sy) continue;
                    double e = 1 - smooth(HALF - 14, HALF, Math.Abs(x)), depth = (y - TOP) / -TOP;
                    p.blend(x, y, C[1], (0.22 + 0.22 * depth) * e);
                    var s = shaft(x, y, ph) * (1 - depth * 0.7) * e;
                    if (s > 0.05) p.light(x, y, C[4], 0.2 * s);
                }
            // where the shafts reach the floor, caustic light dances on it
            for (var X = -HALF; X < HALF; X++)
            {
                double x = X + 0.5, e = 1 - smooth(HALF - 14, HALF, Math.Abs(x)), s = shaft(x, -2, ph);
                var c = Math.Max(0, 1 - Math.Abs(sin(x * 0.42 + sin(x * 0.11 + ph * TAU * 2) * 2.2)) * 2.4);
                if (s * c * e > 0.05)
                {
                    p.light(x, -1, C[5], 0.5 * s * c * e);
                    p.light(x, -2, C[4], 0.25 * s * c * e);
                    p.light(x, 0, C[4], 0.3 * s * c * e);
                }
            }
            // the vent: a little heap of pebbles round a dark mouth
            var ST = rock();
            foreach (var pb in PEBBLES)
            {
                double x = pb[0], y = pb[1], rr = pb[2];
                p.shade(x - rr - 1, y - rr - 1, x + rr + 1, y + rr + 1, (px, py, out_) =>
                {
                    double dx = px - x, dy = py - y, d = hypot(dx * 1.1, dy);
                    if (d > rr + 0.7 || py > 0) return 0;
                    out_.c = d > rr ? ST[0] : dx + dy < -rr * 0.6 ? ST[5] : dx + dy < rr * 0.3 ? ST[3] : ST[2];
                    return 0;
                });
            }
            foreach (var m in MOUTHS) p.px(m, -1, ST[0]);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double ph = t / D, S = o.num("seed");
            // specks drifting in the water, flaring in the light
            cycle(t, D, 26, S + 7, D, (age, life, r, _) =>
            {
                double x = r.range(-HALF + 6, HALF - 6) + sin((age / D) * TAU + r.range(0, TAU)) * 3, y = TOP + 6 + ((r.range(0, 86) + age * 4) % 86);
                double s = shaft(x, y, ph), tw = sin((age / D) * TAU * 3 + r.range(0, TAU));
                if (tw < -0.3 && s < 0.2) return;
                p.px(x, y, s > 0.4 ? WHITE : tw > 0.6 ? C[5] : C[4]);
                if (s > 0.4) p.glow(x, y, 3, C[5], 0.25 * s);
            });
            // the bubbles; when one reaches the surface it domes up, then pops with a ring and a couple of flecks
            each(t, S, b =>
            {
                var sy = surfaceY(b.x, ph);
                if (b.y > sy + b.r) bubble(p, C, b.x, b.y, b.r, b.q, shaft(b.x, b.y, ph));
                else
                {
                    var since = (sy + b.r - b.y) / b.vy;
                    if (since < 0.12 && b.r >= 1.4)
                    {
                        for (var a = Math.PI; a <= TAU + 0.01; a += 0.4 / b.r) p.px(b.x + cos(a) * b.r, sy + sin(a) * b.r * 0.9, C[6]);
                        p.px(b.x - b.r * 0.4, sy - b.r * 0.6, WHITE);
                    }
                    else if (since < (b.r >= 1.4 ? 0.32 : 0.2))
                    {
                        double k = clamp((since - (b.r >= 1.4 ? 0.12 : 0)) / 0.2), w = Math.Max(1, b.r + 1 + k * 4);
                        for (double a = 0; a < Math.PI; a += 0.5 / w)
                            if (sin(a) > 0.15) p.dot(b.x + cos(a) * w, sy + sin(a) * w * 0.3, k < 0.4 ? WHITE : C[5], 1.2 - k);
                        if (b.r >= 1.4 && k < 0.6)
                        {
                            p.px(b.x - 2, sy - 2 - k * 4, C[6]);
                            p.px(b.x + 2, sy - 3 - k * 5, C[6]);
                        }
                    }
                }
            });
            // the surface: a lit line with glints running along it, a darker band under it
            for (var X = (int)-HALF; X < HALF; X++)
            {
                double x = X + 0.5, y = surfaceY(x, ph), e = 1 - smooth(HALF - 12, HALF, Math.Abs(x));
                var glint = sin(x * 0.37 - ph * TAU * 3) * sin(x * 0.13 + ph * TAU) > 0.55;
                p.dot(X, y, glint ? WHITE : C[5], e * 1.3);
                p.dot(X, y + 1, C[3], e * 1.3);
                if ((X & 3) == 0) p.glow(x, y + 1, 7, C[5], (glint ? 0.22 : 0.1) * e);
            }
        }
    }
}
