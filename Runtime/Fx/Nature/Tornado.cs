// port-of: src/fx/nature/tornado.js@a2efc88293cd3be0a6a45e6b12a53d25d34304c3
using System;
using static PixelFx.Px;
using static PixelFx.Effects.NatureLib;

namespace PixelFx.Effects
{
    public sealed class Tornado : Effect
    {
        public const string ID = "nature/tornado";

        private static readonly Meta META = new Meta
        {
            name = "Tornado",
            desc = "A snaking funnel of spinning wind bands under a flared, churning top that flickers with lightning; leaves and debris whirl round it front and back, dust boils at its foot.",
            tags = new[] { "nature", "wind", "tornado", "storm", "hazard", "ground", "loop" },
            size = new double[] { 196, 168 },
            origin = new double[] { 98, 152 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#141221", "#231f33", "#36314a", "#4d4762", "#68617d", "#8a839e", "#b3adc4", "#e2def0" },
                ["dust"] = new[] { "#2a2018", "#4e3e2e", "#76624a", "#a08a6a", "#cbb894" },
                ["leaves"] = new[] { "#4a200c", "#a8541c", "#e8962e", "#ffd27a", "#123818", "#2f7a2a", "#6cb83a", "#c8f070" },
                ["height"] = 112.0,
                ["seed"] = 4.0,
            },
        };

        public override Meta meta => META;

        private const double SY = 0.28;

        private readonly struct Geo
        {
            public readonly double FH, ph;
            public Geo(double fh, double ph) { FH = fh; this.ph = ph; }
            public double ax(double u) => 8.5 * sin(ph - 2.6 * u) * (0.2 + 0.8 * u) + 3 * sin(2 * ph + 1.3 - 4.5 * u) * u;
            public double rad(double u) => 3 + 20 * pow(u, 1.5) + 17 * pow(smooth(0.78, 1, u), 2);
        }

        private static Geo geo(Opts o, double t) => new Geo(o.num("height"), (TAU * t) / META.duration);

        // the body: a translucent column, thicker through its middle, lit from the left, with streaks of dust that
        // shear past each other as rows spin at different speeds
        private static void body(Painter p, int[] C, int[] Dst, Geo g, double t, double seed)
        {
            double FH = g.FH;
            for (var y = -(int)Math.Ceiling(FH) + 2; y <= 0; y++)
            {
                double u = -y / FH, cx = g.ax(u), r = g.rad(u), K = 2 + (rand(y, seed) < 0.35 ? 1 : 0), rot = (TAU * K * t) / META.duration;
                var fade = Math.Min(1, u * 8 + 0.25) * (1 - smooth(0.9, 1.02, u));
                for (var x = (int)Math.Floor(cx - r); x <= Math.Ceiling(cx + r); x++)
                {
                    var c = (x + 0.5 - cx) / r;
                    if (Math.Abs(c) > 1) continue;
                    double n = tileNoise(((acos(c) + rot) * 6) / TAU, y * 0.34, 6, 0, seed), v = -c * 0.55 + 0.15 + n * 0.55;
                    var col = v > 0.6 ? C[6] : v > 0.28 ? C[5] : v > -0.05 ? C[4] : v > -0.4 ? C[3] : C[2];
                    if (u < 0.3) col = mix(col, Dst[v > 0.3 ? 3 : v > -0.2 ? 2 : 1], 0.7 * (1 - u / 0.3));
                    p.blend(x, y, col, (0.14 + 0.36 * Math.Sqrt(1 - c * c)) * fade);
                }
            }
        }

        // wind bands: 1 px streaks wrapped round the funnel, bright at the head, fading along the tail; the far half
        // goes behind, dimmer
        private static void bands(Painter p, int[] C, Geo g, double t, double seed, bool back)
        {
            double FH = g.FH;
            for (var j = 0; j < 58; j++)
            {
                var R = rng(seed, j);
                double u = (j + R.range(0.1, 0.9)) / 58, K = R.Int(2, 4), span = R.range(0.7, 2.1), lvl = R.next();
                double cx = g.ax(u), r = g.rad(u) * R.range(1.0, 1.1), y0 = -u * FH, head = R.range(0, TAU) + (TAU * K * t) / META.duration;
                if (u > 0.97) continue;
                for (double s = 0; s <= span; s += 0.5 / Math.Max(2, r))
                {
                    double th = head - s, sn = sin(th);
                    if (sn > 0 == back) continue;
                    double k = s / span, x = cx + r * cos(th), y = y0 + r * SY * sn;
                    var lit = cos(th) < 0.2;
                    var i = lvl < 0.18 ? 2 : k < 0.15 && lvl > 0.55 ? 7 : k < 0.45 ? (lit ? 6 : 5) : lit ? 5 : 4;
                    if (back) i = Math.Max(1, i - 2);
                    if (k < 0.5) p.dot(x, y, C[i]);
                    else p.blend(x, y, C[i], 2 * (1 - k));
                }
                if (!back && lvl > 0.6 && sin(head) > 0)
                {
                    double hx = cx + r * cos(head), hy = y0 + r * SY * sin(head);
                    p.dot(hx, hy, WHITE);
                    p.glow(hx, hy, 5, C[6], 0.3);
                }
            }
        }

        // a soft flattened puff: rx wide, ry tall, blended
        private static void blob(Painter p, double cx, double cy, double rx, double ry, int c, double a)
        {
            for (var y = (int)Math.Floor(cy - ry); y <= Math.Ceiling(cy + ry); y++)
                for (var x = (int)Math.Floor(cx - rx); x <= Math.Ceiling(cx + rx); x++)
                {
                    double dx = (x + 0.5 - cx) / rx, dy = (y + 0.5 - cy) / ry;
                    if (dx * dx + dy * dy <= 1) p.blend(x, y, c, a);
                }
        }

        // the flared top: a lid of cloud sheared into flat bands that ride round with the funnel, each thick in the
        // middle and drawn out to a thin tail behind, lit along its upper rim, dark beneath; a dark mass at its core
        private static void crown(Painter p, int[] C, Geo g, double t, double seed, bool back, double flash)
        {
            double FH = g.FH, cx = g.ax(1), r = g.rad(1), y0 = -FH - 3;
            int L(int c) => mix(c, C[7], flash * 0.6);
            if (back)
            {
                blob(p, cx, y0 + 1, r * 0.85, 6, C[1], 0.6);
                blob(p, cx - 4, y0 - 3, r * 0.6, 3.5, L(C[3]), 0.45);
            }
            for (var j = 0; j < 16; j++)
            {
                var R = rng(seed, j);
                double rr = r * R.range(0.4, 1.15);
                var K = R.Int(1, 2);
                double span = R.range(1.4, 2.8), head = R.range(0, TAU) + (TAU * K * t) / META.duration;
                double th0 = R.range(3.2, 6), lift = R.range(-4, 3) - (1 - rr / (r * 1.15)) * 5;
                for (double s2 = 0; s2 <= span; s2 += 0.6 / rr)
                {
                    double th = head - s2, sn = sin(th);
                    if (sn > 0 == back) continue;
                    double k = s2 / span, th2 = th0 * sin(Math.PI * pow(1 - k, 0.7)), x = cx + rr * cos(th), y = y0 + lift + rr * SY * sn;
                    int T = Math.Max(1, roundi(th2)), d = back ? 1 : 0;
                    var lit = cos(th) < 0.3;
                    for (var i = 0; i < T; i++)
                    {
                        var c = i == 0 ? L(C[(lit ? 6 : 5) - d]) : i == T - 1 && T > 2 ? C[1] : L(C[(i == 1 ? 4 : 3) - d]);
                        p.blend(x, y - T / 2.0 + i, c, (0.55 + 0.35 * (1 - k)) * (back ? 0.75 : 1));
                    }
                }
            }
        }

        // leaves, twigs and pebbles spiralling up round it and flung off the top
        private static void debris(Painter p, int[] C, int[] L, Geo g, double t, double seed, bool back, int[] S)
        {
            var FH = g.FH;
            cycle(t, META.duration, 24, seed, q => q.range(1.3, 1.95), (age, life, R, _) =>
            {
                // the first stretch skids in across the floor, then it spirals up and is flung off the top
                double k = age / life, sk = R.range(0.15, 0.3), q = clamp((k - sk) / (1 - sk)), u = lerp(0.03, 0.98, pow(q, 0.85));
                double th = R.range(0, TAU) + R.range(2, 3.2) * TAU * k, sn = sin(th);
                if (sn > 0 == back) return;
                double fling = smooth(0.78, 1, q), inward = 1 - smooth(0, sk, k), far = R.range(26, 44);
                double rr = lerp(Math.Min(68, g.rad(u) * (1.12 + fling * 1.1) + R.range(2, 7)), far, inward), x = g.ax(u) + rr * cos(th), y = Math.Min(-1, -u * FH + rr * SY * sn - fling * 8);
                double a = Math.Min(1, k * 8) * (1 - smooth(0.85, 1, k)), kind = R.next(), spin = R.range(-14, 14) * age;
                var dk = back ? 1 : 0;
                if (kind < 0.62)
                {
                    var o = R.next() < 0.5 ? 0 : 4;
                    var pal = new[] { L[o], L[o + 1], L[o + 2 - dk], L[o + 3 - dk] };
                    drawLeaf(p, x, y, R.range(6, 9), R.range(1.8, 2.6), spin, age * R.range(5, 10), pal, a);
                }
                else if (kind < 0.8)
                {
                    double ca = cos(spin) * 2.5, sa = sin(spin) * 2.5;
                    p.line(x - ca, y - sa, x + ca, y + sa, back ? L[0] : L[1], a);
                    p.dot(x + ca, y + sa, L[2], a);
                }
                else drawRock(p, x, y, R.range(1.6, 2.6), spin, stoneShape(R, 5), S, a);
            });
        }

        // at its foot: dust boiling round and out, grit hopping, scuffs swept round the floor
        private static void skirt(Painter p, int[] D, Geo g, double t, double seed, bool back)
        {
            var cx0 = g.ax(0);
            cycle(t, META.duration, 40, seed, q => q.range(0.7, 1.3), (age, life, R, _) =>
            {
                double k = age / life, th = R.range(0, TAU) + R.range(5, 9) * age, sn = sin(th);
                if (sn > 0 == back) return;
                double rr = 4 + k * R.range(14, 28), x = cx0 + rr * cos(th), y = -1.5 - k * R.range(4, 16) + rr * 0.3 * sn, s = R.range(3, 6) * (0.6 + 0.8 * k);
                var a = Math.Min(1, k * 6) * (1 - k) * 0.6;
                p.disc(x, y + s * 0.2, s, D[back ? 1 : 2], a);
                p.disc(x - s * 0.2, y - s * 0.3, s * 0.55, D[back ? 2 : 3], a * 0.8);
            });
            if (back) return;
            cycle(t, META.duration, 16, seed + 7, q => q.range(0.35, 0.6), (age, life, R, _) =>
            {
                double th = R.range(0, TAU), v = R.range(25, 55), x = cx0 + cos(th) * (4 + v * age), y = sin(th) * 2 - R.range(40, 80) * age + 260 * age * age;
                if (y < 0.5) p.dot(x, Math.Min(0, y), R.next() < 0.5 ? D[3] : D[4], 1 - age / life);
            });
            for (var j = 0; j < 7; j++)
            {
                var R = rng(seed + 3, j);
                double rr = R.range(12, 28), th0 = R.range(0, TAU) + (TAU * 3 * t) / META.duration, span = R.range(0.5, 1.1);
                for (double s = 0; s < span; s += 0.6 / rr)
                {
                    var th = th0 - s;
                    p.dot(cx0 + rr * cos(th), 0.5 + rr * 0.18 * sin(th), D[s < span * 0.4 ? 3 : 2], 1 - s / span);
                }
            }
        }

        // once a loop the crown lights up from inside
        private static double flashAt(double t)
        {
            var q = t / META.duration;
            return Math.Max(0, 1 - Math.Abs(q - 0.62) / 0.025) + 0.6 * Math.Max(0, 1 - Math.Abs(q - 0.69) / 0.015);
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            int[] C = fit(o.colors("palette"), 8), D = fit(o.colors("dust"), 5);
            double S = o.num("seed"), f = flashAt(t);
            var g = geo(o, t);
            skirt(p, D, g, t, S * 5 + 1, true);
            crown(p, C, g, t, S * 7 + 2, true, f);
            bands(p, C, g, t, S * 3 + 5, true);
            debris(p, C, fit(o.colors("leaves"), 8), g, t, S * 11 + 3, true, C);
            body(p, C, D, g, t, S);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            int[] C = fit(o.colors("palette"), 8), D = fit(o.colors("dust"), 5);
            double S = o.num("seed"), f = flashAt(t);
            var g = geo(o, t);
            var cx = g.ax(1);
            bands(p, C, g, t, S * 3 + 5, false);
            crown(p, C, g, t, S * 7 + 2, false, f);
            skirt(p, D, g, t, S * 5 + 1, false);
            debris(p, C, fit(o.colors("leaves"), 8), g, t, S * 11 + 3, false, C);
            // light: a soft pale column, a cold pool at its foot, the crown's lightning
            p.glowLine(g.ax(0.1), -g.FH * 0.1, cx, -g.FH * 0.9, 26, C[5], 0.08);
            p.glow(g.ax(0), -2, 30, D[3], 0.12);
            if (f > 0.05)
            {
                var R = rng(S, 99, Math.Floor((t / META.duration) * 7));
                var path = bolt(R, cx - 18, -g.FH - 6, cx + 16, -g.FH + 2, 0.3, 3);
                p.polyline(path, f > 0.6 ? WHITE : C[7], Math.Min(1, f * 1.5));
                p.glow(cx, -g.FH - 2, 70, C[7], 0.45 * f);
            }
        }
    }
}
