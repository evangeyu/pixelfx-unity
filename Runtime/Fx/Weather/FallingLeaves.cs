// The falling leaf (a pendulum swing that speeds through the bottom of each arc, a tilt that follows it, a flip
// by squashing across, a rest on the ground, a litter of fallen leaves) is adapted from Sprite Fusion's
// open-source falling leaves (https://www.spritefusion.com/pixel-art-vfx/falling-leaves), MIT License,
// Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/falling-leaves.js@d758e3b1cee0272df06280d928cde1d3e6452bf0
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class FallingLeaves : Effect
    {
        public const string ID = "weather/falling-leaves";

        private static readonly Meta META = new Meta
        {
            name = "Falling leaves",
            desc = "Autumn leaves swing down through the air, tilting and flipping to show their pale backs, ride a gust, land flat in the litter and fade.",
            tags = new[] { "weather", "leaves", "autumn", "fall", "wind", "nature", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 170 },
            duration = 10,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1d0c", "#8a3a14", "#c8621e", "#f0982e", "#ffcf72", "#fff0c4" },
                ["reds"] = new[] { "#40101a", "#7c1c22", "#b8302a", "#e85a3c", "#ff9a72", "#ffd8c4" },
                ["golds"] = new[] { "#3e300c", "#7a5c14", "#b8901e", "#e8c23a", "#fff09a", "#fffbe0" },
                ["seed"] = 8.0,
            },
        };

        public override Meta meta => META;

        private const double D = 10, FLOOR = 1;

        private static double gust(double t) => 16 * sin((TAU * t) / D - 1.2) + 5 * sin((TAU * 3 * t) / D);

        // the integral of |cos| from the start of a swing: speeds up through the bottom of each arc, so the drop does too
        private static double Hc(double th)
        {
            var k = Math.Floor((th + Math.PI / 2) / Math.PI);
            return 2 * k + 1 + sin(th - k * Math.PI);
        }

        // a leaf's outline in its own frame: u along it (-1 stem .. 1 tip), v across; 0 inside, > 1 outside
        private static readonly Func<double, double, double>[] SHAPES =
        {
            (u, v) => Math.Abs(u) >= 1 ? 9 : (v * v) / (0.36 * (1 - u * u) * (1.15 - 0.3 * u)), // a beech: a long oval, pointed tip
            (u, v) =>
            {
                double r = hypot(u, v * 1.1), a = Math.Atan2(v, u);
                return r / (0.62 + 0.38 * pow(Math.Abs(cos(2.5 * a)), 1.5)); // a maple: five lobes
            },
            (u, v) => Math.Abs(u) >= 1 ? 9 : (v * v) / (0.16 * (1 - u * u)), // a willow: long and thin
        };

        private static readonly int BACK0 = hex("#9c8a78"), BACK1 = hex("#c8b49c"), BACK2 = hex("#e0d0b8"), VEIN = hex("#e8dcc8");

        public override void drawBack(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            var R3 = ramps(o);
            var C = R3[0];
            // a faint dusk haze, warmer low down, that keeps the sky's stars out of the leaves' way
            int top = hex("#0e0a12"), low = mix(hex("#140c14"), C[0], 0.3);
            rows(p, META, -170, 9, (y, R) =>
            {
                var k = (y + 170) / 180;
                var c = mix(top, low, k * k);
                var a = (0.32 + 0.1 * k);
                for (var i = 0; i < R.w; i++)
                {
                    R.c[i] = c;
                    R.a[i] = a;
                    R.b[i] = 1;
                }
            });
            litter(q, S, R3);
            leaves(q, t, S, R3, false);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            leaves(clip(p, META), t, o.num("seed"), ramps(o), true);
        }

        private static int[][] ramps(Opts o) => new[] { fit(o.colors("palette"), 6), fit(o.colors("reds"), 6), fit(o.colors("golds"), 6) };

        private static void leaves(Painter q, double t, double S, int[][] R3, bool front)
        {
            trips(t, D, 62, S * 19, 2, 3, (u, k, m, i) =>
            {
                var j = wrap(k, m);
                double R(double n) => rand(S * 19, i, j, n);
                var near = R(1) < 0.35;
                if (near != front) return;
                double dur = D / m, air = 0.72, tf = dur * air, a = Math.Min(u * dur, tf), rest = u * dur - tf;
                double w = 1.7 + R(2) * 1.2, ph0 = R(3) * TAU, amp = (near ? 14 : 8) + R(4) * 10, x0 = -180 + R(5) * 340, y0 = -186;
                // the drop speed that lands it on the floor just as its time in the air runs out
                double path(double aa) => 0.45 * aa + (0.9 * (Hc(w * aa + ph0) - Hc(ph0))) / w;
                var vy = (FLOOR - y0) / path(tf);
                var born = t - u * dur;
                double xAt(double aa) => x0 + 7 * aa + sin(w * aa + ph0) * amp + (gust(born + aa) - gust(born)) * (near ? 1 : 0.7);
                var size = (near ? 5.8 : 4.2) + R(6) * 1.6;
                var shape = (int)Math.Floor(R(7) * 3);
                var col = R3[(int)Math.Floor(R(8) * 3)];
                if (rest > 0)
                {
                    // lying flat in the litter, fading
                    var fade = 1 - rest / (dur - tf);
                    leaf(q.shade, xAt(tf), FLOOR - 1, size, (R(9) - 0.5) * 0.5, 0.42, shape, col, fade);
                    return;
                }
                double x = xAt(a), y = y0 + vy * path(a), tilt = cos(w * a + ph0) * 0.75 + (near ? 0 : 0.3);
                var flip = cos(R(10) * TAU + a * (R(11) < 0.3 ? 5 : 1.2));
                leaf(q.shade, x, y, size, tilt, flip, shape, col, 1);
                // a leaf turned full face to the light catches it for a moment
                if (flip > 0.86)
                {
                    double kk = (flip - 0.86) / 0.14, hx = x - cos(tilt) * size * 0.3, hy = y - sin(tilt) * size * 0.3 - 1;
                    q.px(hx, hy, col[5]);
                    q.glow(hx, hy, 5 + size * 0.5, col[4], 0.22 * kk);
                }
            });
        }

        // draw a leaf: squash it across by `flip` (the sign says which face shows), tilt it, outline it, a midrib down
        // the middle, the face lit on one side; the back face is paler and duller. shade is the painter's shade, or the
        // recorder litter() uses
        private static void leaf(Action<double, double, double, double, Shader> shade, double x, double y, double size, double ang, double flip, int shape, int[] col, double a)
        {
            // like a card turning: never thinner than a third, and the back shows only past edge-on
            var back = flip < -0.25;
            double fs = 0.35 + 0.65 * Math.Abs(flip), c = cos(ang), s = sin(ang);
            double L = size, Wd = size * 0.9, ext = L + 1.5;
            var shapeFn = SHAPES[shape];
            var face = back ? new[] { mix(col[1], BACK0, 0.2), mix(col[2], BACK1, 0.22), mix(col[3], BACK2, 0.22) } : new[] { col[2], col[3], col[4] };
            int rim = col[0], vein = back ? mix(col[2], VEIN, 0.5) : col[1];
            shade(x - ext, y - ext, x + ext, y + ext, (px, py, out_) =>
            {
                double dx = px - x, dy = py - y, lu = (dx * c + dy * s) / L, lv = (-dx * s + dy * c) / (Wd * fs);
                var d = shapeFn(lu, lv);
                if (lu < -1.25 || lu > 1.1) return 0;
                // the stem pokes out past the base
                if (lu < -0.92 && Math.Abs(lv * Wd * fs) < 0.5)
                {
                    out_.c = rim;
                    out_.a = a;
                    return 0;
                }
                if (d > 1.32) return 0;
                out_.a = a;
                if (d > 1) out_.c = rim;
                else if (Math.Abs(lv * Wd * fs) < 0.45 && lu > -0.9 && lu < 0.75) out_.c = vein;
                else out_.c = lv < -0.15 ? face[2] : lv < 0.35 ? face[1] : face[0];
                return 0;
            });
        }

        // fallen leaves lying in a band along the floor, overlapping. They never move, so they're shaded once per seed
        // and palette and the pixels replayed
        private static readonly ConcurrentDictionary<string, List<double>> LITTER = new ConcurrentDictionary<string, List<double>>();

        private static void litter(Painter q, double S, int[][] R3)
        {
            var key = S.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + string.Join(",", R3[0]) + "," + string.Join(",", R3[1]) + "," + string.Join(",", R3[2]);
            if (!LITTER.TryGetValue(key, out var px))
            {
                px = new List<double>();
                var rec = px;
                var o = new ShadeOut { c = 0, a = 1 };
                void shade(double x0, double y0, double x1, double y1, Shader fn)
                {
                    for (var y = Math.Floor(y0); y <= Math.Ceiling(y1); y++)
                        for (var x = Math.Floor(x0); x <= Math.Ceiling(x1); x++)
                        {
                            o.c = 0;
                            o.a = 1;
                            var ret = fn(x + 0.5, y + 0.5, o);
                            var c = ret != 0 ? ret : o.c;
                            if (c != 0)
                            {
                                rec.Add(x + 0.5);
                                rec.Add(y + 0.5);
                                rec.Add(c);
                                rec.Add(o.a);
                            }
                        }
                }
                for (var i = 0; i < 64; i++)
                {
                    double x = -164 + rand(S, i, 91) * 328, y = FLOOR - 2 + Math.Floor(rand(S, i, 92) * 4) * 2;
                    var col = R3[(int)Math.Floor(rand(S, i, 93) * 3)];
                    var dim = new int[col.Length];
                    for (var n = 0; n < col.Length; n++) dim[n] = mix(col[n], col[0], 0.12);
                    leaf(shade, x, y, 3.6 + rand(S, i, 94) * 1.8, (rand(S, i, 95) - 0.5) * 0.7, 0.45 + rand(S, i, 96) * 0.25, (int)Math.Floor(rand(S, i, 97) * 3), dim, 1);
                }
                LITTER[key] = px;
            }
            for (var i = 0; i < px.Count; i += 4) q.dot(px[i], px[i + 1], (int)px[i + 2], px[i + 3]);
        }
    }
}
