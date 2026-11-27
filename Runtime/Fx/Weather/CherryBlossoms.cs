// Things that flutter down (a fall timed to land as their time in the air runs out, a flip by squashing across,
// a rest on the ground and a fade) after Sprite Fusion's open-source falling leaves
// (https://www.spritefusion.com/pixel-art-vfx/falling-leaves), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/cherry-blossoms.js@768097439f72fb08a6a6f969e65761321d9bc763
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class CherryBlossoms : Effect
    {
        public const string ID = "weather/cherry-blossoms";

        private static readonly Meta META = new Meta
        {
            name = "Cherry blossoms",
            desc = "Pink petals flutter down on a spring breeze, tumbling in little spirals and flashing as they catch the light, with a few whole blossoms spinning among them.",
            tags = new[] { "weather", "cherry blossom", "sakura", "petals", "spring", "wind", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 170 },
            duration = 10,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1832", "#8e3460", "#d26a94", "#f2a2c0", "#ffd2e2", "#fff4f8" },
                ["seed"] = 12.0,
            },
        };

        public override Meta meta => META;

        private const double D = 10, FLOOR = 1;

        private static double gust(double t) => 22 * sin((TAU * t) / D + 0.4) + 7 * sin((TAU * 2 * t) / D - 1);

        public override void drawBack(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 6);
            // a soft plum dusk, so the sky's stars don't read as petals
            int top = hex("#0e0a14"), low = mix(hex("#1a0e1a"), C[0], 0.4);
            rows(p, META, -170, 9, (y, R) =>
            {
                var k = (y + 170) / 180;
                var c = mix(top, low, k * k);
                var a = (0.3 + 0.12 * k);
                for (var i = 0; i < R.w; i++)
                {
                    R.c[i] = c;
                    R.a[i] = a;
                    R.b[i] = 1;
                }
            });
            scatter(q, S, C);
            petals(q, t, S, C, 0);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 6);
            petals(q, t, S, C, 1);
            blossoms(q, t, S, C);
        }

        // petals: each tumbles in a little spiral as it falls and drifts on the breeze, flipping fast; turned full face
        // to the light it flashes
        private static void petals(Painter q, double t, double S, int[] C, int near)
        {
            var n = near != 0 ? 54 : 90;
            var sd = S * 7 + near;
            trips(t, D, n, sd, 1, 2, (u, k, m, i) =>
            {
                var j = wrap(k, m);
                double R(double c) => rand(sd, i, j, c);
                double dur = D / m, tf = dur * 0.84, a = Math.Min(u * dur, tf), rest = u * dur - tf;
                double born = t - u * dur, x0 = -200 + R(1) * 330, y0 = -184, vy = (FLOOR + (near != 0 ? 2 : 0) - y0) / tf, vx = 9 + R(2) * 10;
                double rho = (near != 0 ? 3 : 2) + R(3) * 3, w = 2.2 + R(4) * 2.8, ph = R(5) * TAU, gk = near != 0 ? 1 : 0.6;
                (double x, double y) at(double aa) => (x0 + vx * aa + (gust(born + aa) - gust(born)) * gk + rho * cos(w * aa + ph), y0 + vy * aa + rho * 0.6 * sin(w * aa + ph));
                var len = (near != 0 ? 3.6 : 2.6) + R(6) * 1.1;
                if (rest > 0)
                {
                    var (lx, ly) = at(tf);
                    // a landed petal settles and shrinks away (no dither, so the ground stays clean)
                    var fade = 1 - rest / (dur - tf);
                    if (fade > 0.15) petal(q.shade, lx, ly, len * (0.35 + 0.65 * fade), (R(7) - 0.5) * 1.2, 0.5, C, 1);
                    return;
                }
                var (x, y) = at(a);
                double flip = cos(R(8) * TAU + a * (3 + R(9) * 5)), ang = R(10) * TAU + a * (R(11) - 0.5) * 3;
                petal(q.shade, x, y, len, ang, flip, C, 1);
                if (flip > 0.9)
                {
                    var g = (flip - 0.9) / 0.1;
                    q.px(x, y - 1, WHITE);
                    q.glow(x, y, near != 0 ? 7 : 5, C[4], (near != 0 ? 0.32 : 0.22) * g);
                }
            });
        }

        // a petal: a little notched teardrop, squashed across as it flips; its pale face or its deeper back. shade is
        // the painter's shade, or the recorder scatter() uses
        private static void petal(Action<double, double, double, double, Shader> shade, double x, double y, double len, double ang, double flip, int[] C, double a)
        {
            var fs = 0.3 + 0.7 * Math.Abs(flip);
            var back = flip < -0.2;
            double c = cos(ang), s = sin(ang), e = len + 1;
            // deeper at the base, palest at the tip, lit on one side; the back is a step deeper all over
            var face = back ? new[] { C[1], C[2], C[3] } : new[] { C[2], C[3], C[4] };
            var tip = back ? C[3] : C[5];
            shade(x - e, y - e, x + e, y + e, (px, py, out_) =>
            {
                double dx = px - x, dy = py - y, u = (dx * c + dy * s) / len, v = (-dx * s + dy * c) / (len * fs);
                if (u < -1 || u > 1) return 0;
                var hw = 0.55 * Math.Sqrt(1 - u * u) * (1 + 0.35 * u);
                if (Math.Abs(v) > hw || (u > 0.7 && Math.Abs(v) < 0.12)) return 0;
                out_.c = u > 0.45 && v < 0.1 ? tip : u < -0.45 ? face[0] : v < 0 ? face[2] : face[1];
                out_.a = a;
                return 0;
            });
        }

        // a whole blossom: five petals round a gold heart, spinning slowly as it sinks
        private static void blossoms(Painter q, double t, double S, int[] C)
        {
            trips(t, D, 7, S * 31, 1, 1, (u, k, m, i) =>
            {
                double R(double c) => rand(S * 31, i, c);
                double y = -190 + (FLOOR + 2 + 190) * Math.Min(1, u / 0.9), born = t - u * D;
                if (u > 0.9) return;
                double x = -190 + R(1) * 330 + 14 * u * D * 0.1 + (gust(t) - gust(born)) + 6 * sin(u * TAU * 2 + R(2) * 6), rot = R(3) * TAU + u * D * (R(4) - 0.5) * 2;
                var r = 3.6 + R(5) * 1.2;
                for (var pp = 0; pp < 5; pp++)
                {
                    var an = rot + (pp * TAU) / 5;
                    petal(q.shade, x + cos(an) * r * 0.75, y + sin(an) * r * 0.75, r * 0.7, an, 1, C, 1);
                }
                q.px(x, y, hex("#ffe08a"));
                q.glow(x, y, 8, C[4], 0.2);
            });
        }

        // petals already fallen, scattered along the floor; they never move, so they're shaded once and replayed
        private static readonly ConcurrentDictionary<string, List<double>> SCATTER = new ConcurrentDictionary<string, List<double>>();

        private static void scatter(Painter q, double S, int[] C)
        {
            var key = S.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" + string.Join(",", C);
            if (!SCATTER.TryGetValue(key, out var px))
            {
                px = new List<double>();
                var rec = px;
                // JS's recorder: c is cleared each pixel, a is not
                var o = new ShadeOut { c = 0, a = 1 };
                void shade(double x0, double y0, double x1, double y1, Shader fn)
                {
                    for (var y = Math.Floor(y0); y <= Math.Ceiling(y1); y++)
                        for (var x = Math.Floor(x0); x <= Math.Ceiling(x1); x++)
                        {
                            o.c = 0;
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
                for (var i = 0; i < 46; i++) petal(shade, -164 + rand(S, i, 71) * 328, FLOOR + Math.Floor(rand(S, i, 72) * 3) * 2, 2.6 + rand(S, i, 73), (rand(S, i, 74) - 0.5) * 1.2, 0.5, C, 1);
                SCATTER[key] = px;
            }
            for (var i = 0; i < px.Count; i += 4) q.dot(px[i], px[i + 1], (int)px[i + 2], px[i + 3]);
        }
    }
}
