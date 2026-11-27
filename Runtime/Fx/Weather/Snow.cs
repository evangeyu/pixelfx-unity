// The snow recipe (depth layers falling at their own speeds with a sway, a gusty wind, flakes that settle on a
// drift for a while) is adapted from Sprite Fusion's open-source snow (https://www.spritefusion.com/pixel-art-vfx/snow),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/snow.js@b1307a4f4a41ea4efaada42895d2f3df1561afa8
using System;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class Snow : Effect
    {
        public const string ID = "weather/snow";

        private static readonly Meta META = new Meta
        {
            name = "Snow",
            desc = "Snow at three depths in a gusty breeze: far specks, drifting flakes, big near crystals that spin and glow; they settle on a sparkling drift and melt away.",
            tags = new[] { "weather", "snow", "winter", "cold", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 170 },
            duration = 12,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#0c1020", "#161d36", "#24304f", "#3a4a72", "#5f74a3", "#93abd6", "#cfe0fa", "#ffffff" },
                ["seed"] = 6.0,
            },
        };

        public override Meta meta => META;

        private const double D = 12;

        // the drift's top edge, and the gusts: a sway of the whole snowfall, periodic so the loop closes
        private static double bank(double x) => -3 + 1.6 * sin(x * 0.045 + 1.3) + 1.1 * sin(x * 0.12 + 0.4) + 0.6 * sin(x * 0.31 + 2);
        private static double gust(double t) => 10 * sin((TAU * t) / D + 0.6) + 4 * sin((TAU * 2 * t) / D + 2.1);

        // far to near: how many, falls a loop, share of a fall spent in the air (the rest lying on the drift), sway, wind
        private sealed class Layer
        {
            public int n;
            public double[] m, sway;
            public double air, wind, gust;
        }

        private static readonly Layer[] LAYERS =
        {
            new Layer { n = 230, m = new double[] { 1, 2 }, air = 1, sway = new double[] { 1, 3 }, wind = 3, gust = 0.4 },
            new Layer { n = 140, m = new double[] { 2, 3 }, air = 0.8, sway = new double[] { 3, 7 }, wind = 6, gust = 0.7 },
            new Layer { n = 24, m = new double[] { 2, 3 }, air = 0.74, sway = new double[] { 8, 15 }, wind = 9, gust = 1 },
        };

        private static readonly double[][] CROSS = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, 1 }, new double[] { 0, -1 } };
        private static readonly double[][] TRI = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, -1 } };

        public override void drawBack(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 8);
            // a cold haze, thicker low down, so the sky's stars don't read as snow
            var haze = mix(C[1], C[2], 0.4);
            pass(p, META, -170, 9, (x, y, out_) =>
            {
                out_.c = haze;
                out_.a = 0.26 + 0.22 * smooth(-170, 0, y);
                out_.b = 1;
            });
            layer(q, t, S, C, 0);
            drift(q, t, S, C);
            layer(q, t, S, C, 1);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 8);
            layer(q, t, S, C, 2);
        }

        private static void layer(Painter q, double t, double S, int[] C, int L)
        {
            var Ly = LAYERS[L];
            var sd = S * 13 + L;
            trips(t, D, Ly.n, sd, Ly.m[0], Ly.m[1], (u, k, m, i) =>
            {
                double j = wrap(k, m), dur = D / m;
                double R(double n) => rand(sd, i, j, n);
                double tf = dur * Ly.air, age = Math.Min(u * dur, tf), sw = Ly.sway[0] + R(3) * (Ly.sway[1] - Ly.sway[0]), f = 0.25 + R(4) * 0.35, ph = R(5) * TAU;
                double xAt(double a) => -175 + R(2) * 350 + Ly.wind * a + (gust(t - u * dur + a) - gust(t - u * dur)) * Ly.gust + sw * sin(TAU * f * a + ph);
                double x = xAt(age), xl = xAt(tf), y0 = -176, y1 = L != 0 ? bank(xl) - 0.5 : -110 + R(1) * 106;
                double y = y0 + (y1 - y0) * (age / tf), rest = u * dur - tf;
                if (L == 0)
                {
                    // far: a speck, thinning out before it's gone
                    var a = Math.Min(1, (1 - u) * 6);
                    q.dot(x, y, R(6) < 0.5 ? C[4] : C[5], a);
                    return;
                }
                var fade = rest > 0 ? 1 - rest / (dur - tf) : 1;
                if (L == 1)
                {
                    // a drifting flake: a point with a smaller one beside it, a plus when it's big
                    var big = R(6) < 0.3;
                    if (rest > 0)
                    {
                        q.dot(xl, y1, C[7], fade * 0.9);
                        return;
                    }
                    q.px(x, y, big ? WHITE : C[7]);
                    if (big)
                        foreach (var dd in CROSS) q.px(x + dd[0], y + dd[1], C[5]);
                    else
                    {
                        q.px(x + 1, y, C[6]);
                        q.px(x, y + 1, C[6]);
                        q.px(x + 1, y + 1, C[5]);
                    }
                    return;
                }
                // a near crystal: six arms with side branches, spinning, a white heart, a cold glow; it lies down on the drift
                double r = R(6) < 0.4 ? 3 : R(6) < 0.8 ? 4 : 5, spin = 1.5 + R(7) * 2.5;
                if (rest > 0)
                {
                    q.dot(xl - 1, y1, C[6], fade);
                    q.dot(xl, y1, WHITE, fade);
                    q.dot(xl + 1, y1, C[6], fade);
                    q.glow(xl, y1, 5, C[5], 0.25 * fade);
                    return;
                }
                crystal(q, x, y, r, (int)(Math.Floor(age * spin + R(8) * 2) % 2), C);
            });
        }

        // a near crystal, kept crisp: long arms on one set of four directions, short ones on the other, nubs near the
        // tips; turning means trading which set is long. Plates are a ring round a bright heart.
        private static readonly double[][] AXIS = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, 1 }, new double[] { 0, -1 } };
        private static readonly double[][] DIAG = { new double[] { 1, 1 }, new double[] { -1, -1 }, new double[] { 1, -1 }, new double[] { -1, 1 } };

        private static void crystal(Painter q, double x, double y, double r, int turn, int[] C)
        {
            double X = round(x), Y = round(y);
            var tn = turn != 0;
            double[][] lng = tn ? DIAG : AXIS, shrt = tn ? AXIS : DIAG;
            var R = tn ? r - 1 : r;
            // long arms with a white-blue tip; nubs only where they can't touch the next arm, so the gaps stay open
            foreach (var dv in lng)
            {
                double dx = dv[0], dy = dv[1];
                for (var d = 1; d <= R; d++) q.px(X + dx * d, Y + dy * d, d == R ? WHITE : C[6]);
                var nubs = tn ? (R >= 3 ? new[] { R - 1 } : new double[0]) : R >= 5 ? new[] { R - 1, R - 2 } : R >= 4 ? new[] { R - 1 } : new double[0];
                foreach (var n in nubs)
                {
                    double ox = tn ? dx : dy, oy = tn ? -dy : -dx;
                    q.px(X + dx * n + (tn ? 0 : ox), Y + dy * n + (tn ? oy : oy), C[4]);
                    q.px(X + dx * n + (tn ? -dx : -ox) + (tn ? dx : 0), Y + dy * n + (tn ? dy * 0 : -oy), C[4]);
                }
            }
            foreach (var dv in shrt)
                for (var d = 1; d <= (tn ? 1 : Math.Max(1, Math.Floor(R / 2))); d++) q.px(X + dv[0] * d, Y + dv[1] * d, d == 1 ? C[6] : C[5]);
            q.px(X, Y, WHITE);
            // a faint halo, wide enough not to fill the gaps between the arms
            q.glow(X + 0.5, Y + 0.5, r * 2.5 + 5, C[5], 0.13);
            q.light(X, Y, C[6], 0.4);
        }

        // the drift on the floor: a lumpy bank with a white crest, blue shade below, and glints that twinkle
        private static void drift(Painter q, double t, double S, int[] C)
        {
            pass(q, META, -7, 9, (x, y, out_) =>
            {
                double top = bank(x), d = y - top;
                if (d < 0) return;
                out_.c = d < 1 ? WHITE : d < 2 ? C[7] : d < 3.5 ? C[6] : d < 6 ? C[5] : C[4];
                if (d < 1)
                {
                    out_.l = C[6];
                    out_.k = 0.12;
                }
            });
            for (var i = 0; i < 18; i++)
            {
                double x = -156 + rand(S, i, 81) * 312, c = 1 + Math.Floor(rand(S, i, 82) * 3), tw = sin((TAU * c * t) / D + rand(S, i, 83) * TAU);
                if (tw < 0.55) continue;
                double y = Math.Ceiling(bank(x)) + Math.Floor(rand(S, i, 84) * 3), k = (tw - 0.55) / 0.45;
                q.px(x, y, WHITE);
                if (k > 0.5)
                    foreach (var dd in TRI) q.px(x + dd[0], y + dd[1], C[6]);
                q.glow(x + 0.5, y + 0.5, 6, C[6], 0.35 * k);
            }
        }
    }
}
