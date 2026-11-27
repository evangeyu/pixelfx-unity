// Snow driven near-flat by the wind (depth layers of streaks, a gusty wind) after Sprite Fusion's open-source snow
// (https://www.spritefusion.com/pixel-art-vfx/snow), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/blizzard.js@c906269a2a79d4678a323741c8138a0bd447e51f
using System;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class Blizzard : Effect
    {
        public const string ID = "weather/blizzard";

        private static readonly Meta META = new Meta
        {
            name = "Blizzard",
            desc = "Snow driven almost flat by a gale: streaks at three depths race past, gusts throw translucent sheets of snow across the sky and spindrift streams off the drifts.",
            tags = new[] { "weather", "blizzard", "snow", "wind", "storm", "winter", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 170 },
            duration = 8,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#0d111f", "#182035", "#27324d", "#3e4d6e", "#64779c", "#9cb0d0", "#d8e4f6", "#ffffff" },
                ["seed"] = 9.0,
            },
        };

        public override Meta meta => META;

        private const double D = 8;

        // gusts: waves of wind rolling left to right, a whole number a loop
        private static double gustAt(double x, double t) => 0.5 + 0.5 * sin(TAU * ((x + 160) / 400 - (2 * t) / D) + 0.8);
        private static double bank(double x) => -2 + 1.2 * sin(x * 0.05 + 2) + 0.8 * sin(x * 0.15 + 1);

        // far to near: how many, crossings a loop, streak length, fall while crossing, colors (tail, body, head)
        private sealed class Layer
        {
            public int n;
            public double[] m, len, drop;
            public int[] col;
            public bool near;
        }

        private static readonly Layer[] LAYERS =
        {
            new Layer { n = 240, m = new double[] { 3, 4 }, len = new double[] { 2, 4 }, drop = new double[] { 10, 40 }, col = new[] { 3, 4, 5 } },
            new Layer { n = 130, m = new double[] { 4, 5 }, len = new double[] { 5, 8 }, drop = new double[] { 20, 60 }, col = new[] { 4, 5, 6 } },
            new Layer { n = 34, m = new double[] { 6, 7 }, len = new double[] { 10, 16 }, drop = new double[] { 30, 70 }, col = new[] { 4, 6, 7 }, near = true },
        };

        private sealed class RenderBuffers
        {
            public readonly double[] GX = new double[320], WV = new double[320];
        }

        [ThreadStatic] private static RenderBuffers renderBuffers;

        public override void drawBack(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 8);
            sheets(p, t, S, C, 0);
            streaks(q, t, S, C, 0);
            streaks(q, t, S, C, 1);
            ground(p, q, t, S, C);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 8);
            sheets(p, t, S, C, 1);
            streaks(q, t, S, C, 2);
        }

        // streaks: each slot crosses the canvas a whole number of times a loop at its own height, dipping as it goes;
        // the gusts stretch and brighten it
        private static void streaks(Painter q, double t, double S, int[] C, int L)
        {
            var Ly = LAYERS[L];
            var sd = S * 17 + L;
            int c0 = C[Ly.col[0]], c1 = C[Ly.col[1]], c2 = C[Ly.col[2]];
            trips(t, D, Ly.n, sd, Ly.m[0], Ly.m[1], (u, k, m, i) =>
            {
                var j = wrap(k, m);
                double R(double n) => rand(sd, i, j, n);
                var drop = Ly.drop[0] + R(3) * (Ly.drop[1] - Ly.drop[0]);
                double x = -190 + 380 * u, y = -178 + R(1) * 182 + drop * u + 3 * sin(u * TAU * (1 + R(5)) + R(6) * 6);
                if (y > bank(x) - 1) return;
                var g = gustAt(x, t);
                // between gusts the far snow thins out; in a gust it's everywhere
                if (!Ly.near && R(7) > 0.45 + 0.75 * g) return;
                double len = (Ly.len[0] + R(2) * (Ly.len[1] - Ly.len[0])) * (0.7 + 0.6 * g), dx = 380 / (D / m), dy = drop / (D / m), l = hypot(dx, dy);
                double ux = dx / l, uy = dy / l;
                q.line(x - ux * len, y - uy * len, x - ux * len * 0.45, y - uy * len * 0.45, c0, alphaFn(v => 0.3 + 0.7 * v));
                q.line(x - ux * len * 0.45, y - uy * len * 0.45, x - ux, y - uy, c1);
                q.px(x, y, g > 0.6 && Ly.near ? WHITE : c2);
                if (Ly.near) q.glow(x, y, 5, C[5], 0.12 + 0.12 * g);
            });
        }

        // sheets of blown snow: long thin translucent bands racing with the wind, thick in a gust and thin between
        private static void sheets(Painter p, double t, double S, int[] C, int near)
        {
            var buffers = renderBuffers ??= new RenderBuffers();
            var F = field(S * 3 + 7 + near, 256, 128);
            double shift = (256 * (near != 0 ? 3 : 2) * t) / D, y0 = near != 0 ? -110 : -170;
            int c = near != 0 ? C[6] : C[5], haze = mix(C[2], C[3], 0.5);
            double sy = near != 0 ? 4.5 : 3.2, th = near != 0 ? 0.58 : 0.54;
            for (var i = 0; i < 320; i++)
            {
                buffers.GX[i] = gustAt(i - 160 + 0.5, t);
                buffers.WV[i] = (5 * sin((i - 160) * 0.021 - (TAU * t) / D + near * 2));
            }
            rows(p, META, y0, 4, (y, R) =>
            {
                var fade = near != 0 ? smooth(-110, -40, y) : 1;
                for (var i = 0; i < 320; i++)
                {
                    double g = buffers.GX[i], n = sample(F, (i - 160) * 0.16 - shift, (y + buffers.WV[i]) * sy + 40), d = (n - th) * 2.2 * (0.35 + g) * fade;
                    // the far pass is also the whiteout haze behind everything, thicker in a gust
                    if (near != 0)
                    {
                        if (d <= 0.02) continue;
                        R.c[i] = c;
                        R.a[i] = Math.Min(0.5, d);
                    }
                    else
                    {
                        R.c[i] = d > 0.08 ? c : haze;
                        R.a[i] = (0.3 + 0.12 * g + Math.Min(0.42, Math.Max(0, d)));
                    }
                    R.b[i] = 1;
                    if (d > 0.05)
                    {
                        R.l[i] = C[5];
                        R.k[i] = (d * 0.08);
                    }
                }
            });
        }

        // the ground: a low drift with a white crest, spindrift streaming low along it, plumes blown off the crest
        private static void ground(Painter p, Painter q, double t, double S, int[] C)
        {
            var buffers = renderBuffers ??= new RenderBuffers();
            var F = field(S * 5 + 1, 256, 128);
            var shift = (256 * 4 * t) / D;
            for (var i = 0; i < 320; i++)
            {
                buffers.GX[i] = gustAt(i - 160 + 0.5, t);
                buffers.WV[i] = bank(i - 160 + 0.5);
            }
            rows(p, META, -16, 9, (y, R) =>
            {
                for (var i = 0; i < 320; i++)
                {
                    double x = i - 160 + 0.5, top = buffers.WV[i], d = y - top;
                    if (d >= 0)
                    {
                        R.c[i] = d < 1 ? WHITE : d < 2 ? C[6] : d < 4 ? C[5] : C[4];
                        if (d < 1)
                        {
                            R.l[i] = C[6];
                            R.k[i] = 0.1;
                        }
                        continue;
                    }
                    // spindrift: a low, fast, streaky haze hugging the drift
                    if (y < -14) continue;
                    double n = sample(F, x * 0.5 - shift, y * 3 + 9), s = (n - 0.5) * 3 * smooth(-14, -1, y) * (0.4 + buffers.GX[i]);
                    if (s > 0.02)
                    {
                        R.c[i] = C[6];
                        R.a[i] = Math.Min(0.55, s);
                        R.b[i] = 1;
                    }
                }
            });
            // grains skipping along the crest
            trips(t, D, 40, S * 23, 8, 10, (u, k, m, i) =>
            {
                var j = wrap(k, m);
                double x = -175 + 350 * u, y = bank(x) - 1 - rand(S, i, j, 1) * 6 * Math.Abs(sin(u * 9 + i));
                q.px(x, y, rand(S, i, j, 2) < 0.5 ? WHITE : C[6]);
                q.px(x - 1, y, C[5]);
            });
        }
    }
}
