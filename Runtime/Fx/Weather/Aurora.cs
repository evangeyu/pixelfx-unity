// The banded light (posterized steps from a white-hot core out to deep color, fine strands running through it,
// pulses travelling along, light laid over the top) is adapted from Sprite Fusion's open-source holy light
// (https://www.spritefusion.com/pixel-art-vfx/holy-light), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/aurora.js@64b81a2be72cb56f49bc9c37ab228f54322d64f2
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class Aurora : Effect
    {
        public const string ID = "weather/aurora";

        private static readonly Meta META = new Meta
        {
            name = "Aurora",
            desc = "Rippling curtains of green-to-violet light over a starfield: folding hems burn bright, rays shimmer up into violet, and the whole sky slowly breathes.",
            tags = new[] { "weather", "aurora", "northern lights", "sky", "night", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 180 },
            duration = 12,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#081a1e", "#0d3a36", "#13664e", "#1fa06a", "#3fd88e", "#9af7bf", "#e6fff0" },
                ["upper"] = new[] { "#120b2a", "#26164f", "#41208a", "#6a34c0", "#9c62e8", "#d2b4ff", "#f6eeff" },
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private const double D = 12;
        private const int W = 320, H = 180;
        private static readonly double[] BAY = MakeBay();
        private sealed class RenderBuffers
        {
            public readonly double[] I = new double[W * H], HV = new double[W * H], BL = new double[W * H], TMP = new double[W * H];
        }

        [ThreadStatic] private static RenderBuffers renderBuffers;

        private static double[] MakeBay()
        {
            var v = new[] { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            var o = new double[16];
            for (var i = 0; i < 16; i++) o[i] = (v[i] + 0.5) / 16;
            return o;
        }

        // a curtain's light from its hem (v = 0) up its rays (v = 1): a bright hem, a body that holds, rays fading up
        // into the dark. Tabled in steps of 1/200. Below the hem there's only a skirt of glow a few pixels deep.
        private static readonly double[] PROF = MakeProf();

        private static double[] MakeProf()
        {
            var o = new double[201];
            for (var i = 0; i < 201; i++)
            {
                var v = i / 200.0;
                o[i] = (v < 0.035 ? 2.6 : v < 0.22 ? 1.15 - v : pow(1 - v, 1.5) * 0.9);
            }
            return o;
        }

        // a soft bloom of the light: a box blur of radius r, across then down, by running sums
        private static void blur(double[] src, double[] dst, int r)
        {
            var buffers = renderBuffers ??= new RenderBuffers();
            var n = 2 * r + 1;
            for (var y = 0; y < H; y++)
            {
                double acc = 0;
                var o = y * W;
                for (var x = -r; x < W + r; x++)
                {
                    if (x + r < W) acc += src[o + Math.Min(W - 1, x + r)];
                    if (x - r - 1 >= 0) acc -= src[o + x - r - 1];
                    if (x >= 0 && x < W) buffers.TMP[o + x] = (acc / n);
                }
            }
            for (var x = 0; x < W; x++)
            {
                double acc = 0;
                for (var y = -r; y < H + r; y++)
                {
                    if (y + r < H) acc += buffers.TMP[Math.Min(H - 1, y + r) * W + x];
                    if (y - r - 1 >= 0) acc -= buffers.TMP[(y - r - 1) * W + x];
                    if (y >= 0 && y < H) dst[y * W + x] = (acc / n);
                }
            }
        }

        private static double cyc(double t, double c, double ph = 0) => (TAU * c * t) / D + ph;

        // the curtains, back to front: where each hangs, how it folds and ripples, how tall its rays reach
        private sealed class Curtain
        {
            public double y, slope, amp, lam, fold, flam, height, k, s0, s1, rip, hue;
            public double[] c;
        }

        private static readonly Curtain[] CURTAINS =
        {
            new Curtain { y = -132, slope = -0.08, amp = 8, lam = 210, fold = 14, flam = 150, height = 40, k = 0.6, s0 = -210, s1 = 210, rip = 1.6, c = new double[] { 1, 1, 2 }, hue = 0.35 },
            new Curtain { y = -88, slope = 0.22, amp = 13, lam = 250, fold = 19, flam = 165, height = 82, k = 1.5, s0 = -195, s1 = 180, rip = 2.4, c = new double[] { 1, 2, 3 }, hue = 0 },
            new Curtain { y = -38, slope = -0.05, amp = 5, lam = 150, fold = 10, flam = 110, height = 20, k = 0.45, s0 = -210, s1 = 210, rip = 1.4, c = new double[] { 2, 1, 3 }, hue = 0 },
        };

        private sealed class Ray
        {
            public double x, hem, h, k;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var buffers = renderBuffers ??= new RenderBuffers();
            var q = clip(p, META);
            var B = box(META);
            var S = o.num("seed");
            int[] G = fit(o.colors("palette"), 7), U = fit(o.colors("upper"), 7);
            stars(q, t, S, G, U);
            Array.Clear(buffers.I, 0, buffers.I.Length);
            Array.Clear(buffers.HV, 0, buffers.HV.Length);
            var F = field(S * 5 + 1, 256, 128, new[] { 8, 16, 32 });
            var breath = 0.75 + 0.25 * sin(cyc(t, 1, -1.2));
            var rays = new List<Ray>();
            for (var n = 0; n < CURTAINS.Length; n++) curtain(CURTAINS[n], n, t, F, breath, rays);
            blur(buffers.I, buffers.BL, 5);
            // shade: hue by height (green at the hem, violet up the rays), brightness by intensity in posterized steps.
            // Faint light is only light, so the stars shine through it; the bright parts get crisp color too.
            var GM = new int[G.Length];
            for (var i = 0; i < G.Length; i++) GM[i] = mix(G[i], U[i], 0.5);
            rows(p, META, B.y0, -12, (y, R) =>
            {
                int bse = (int)(Math.Floor(y) - B.y0) * W, by = (i32(Math.Floor(y)) & 3) << 2;
                for (var xi = 0; xi < W; xi++)
                {
                    var i = bse + xi;
                    double raw = buffers.I[i], bl = buffers.BL[i];
                    var k = bl > 0.015 ? Math.Min(0.4, bl * 0.6) : 0;
                    if (raw >= 0.03)
                    {
                        double e = (raw * 1.5) / (1 + raw * 1.5), v = buffers.HV[i] / raw, th = e > 0.45 ? BAY[by | (xi & 3)] * 0.06 : 0;
                        var lv = e > 0.86 + th ? 6 : e > 0.72 + th ? 5 : e > 0.56 + th ? 4 : e > 0.4 + th ? 3 : e > 0.24 ? 2 : 1;
                        if (v > 0.35) lv = Math.Min(lv, 5);
                        var c = v < 0.3 ? G[lv] : v < 0.5 ? GM[lv] : U[lv];
                        if (lv >= 3)
                        {
                            R.c[xi] = c;
                            R.a[xi] = clamp((e - 0.3) * 2.2);
                            R.b[xi] = (byte)(lv < 5 ? 1 : 0);
                        }
                        R.l[xi] = lv >= 3 ? (v < 0.4 ? G[4] : U[4]) : c == G[lv] ? G[4] : c == U[lv] ? U[4] : GM[4];
                        k += e * (lv >= 3 ? 0.28 : 0.72);
                    }
                    else R.l[xi] = G[4];
                    R.k[xi] = k;
                }
            });
            // the brightest rays as fine strands of light, fading up into violet
            foreach (var r in rays)
            {
                var n = round(r.h);
                for (var j = 1; j < n; j++)
                {
                    var u = j / n;
                    q.blend(r.x, r.hem - j, u < 0.35 ? G[5] : u < 0.6 ? mix(G[5], U[5], 0.5) : U[5], r.k * pow(1 - u, 1.3));
                }
                q.px(r.x, r.hem, G[6]);
            }
        }

        // one curtain: walk along it, drop each ray's light into the columns it covers; where it folds back on itself
        // along the line of sight the light piles up, so folds burn brightest
        private static void curtain(Curtain c, int n, double t, WField F, double breath, List<Ray> rays)
        {
            var buffers = renderBuffers ??= new RenderBuffers();
            double X0 = -160, Y0 = -180, fast = (256 * 2 * t) / D, slow = (256 * t) / D;
            double p1 = 0, p2 = 0, lastX = -999;
            for (var s = c.s0; s < c.s1; s += 0.5)
            {
                var x = s + c.fold * sin((TAU * s) / c.flam + cyc(t, c.c[0], n * 2)) + 5 * sin((TAU * s) / 64 + cyc(t, c.c[2], n));
                if (x < X0 - 2 || x >= X0 + W + 1) continue;
                var hem = c.y + c.slope * s + c.amp * sin((TAU * s) / c.lam + cyc(t, c.c[1], n * 1.7)) + c.rip * sin((TAU * s) / 23 - cyc(t, 7, n));
                var env = smooth(c.s0, c.s0 + 60, s) * (1 - smooth(c.s1 - 70, c.s1, s));
                // rays: fine strands drifting along the curtain, each with its own height; bright patches running along it
                double r1 = clamp((sample(F, s * 5 - fast + n * 40, 10 + n * 30) - 0.38) * 3.2), r2 = clamp((sample(F, s * 4.3 + fast * 0.7 + n * 90, 50 + n * 13) - 0.35) * 3);
                var patch = sample(F, s * 0.7 + slow + n * 17, 80 + n * 9);
                var k = c.k * env * breath * (0.2 + 0.8 * r1) * (0.3 + 1.4 * Math.Max(0, patch - 0.3));
                if (k < 0.01) continue;
                var h = c.height * (0.45 + 0.75 * r2) * (0.75 + 0.5 * patch);
                var xi = (int)Math.Floor(x - X0);
                var fr = x - X0 - xi;
                // a ray peaks here: keep it as a strand; and a soft bloom along the bright hem
                if (p1 > 0.75 && p1 >= p2 && p1 >= r1 && Math.Abs(x - lastX) > 2 && k > 0.25)
                {
                    rays.Add(new Ray { x = x, hem = hem - 1, h = h * 0.9, k = Math.Min(0.85, k * 0.9) });
                    lastX = x;
                }
                p2 = p1;
                p1 = r1;
                if (xi < -1 || xi >= W) continue;
                int top = (int)Math.Max(0, Math.Floor(hem - h - Y0)), bot = (int)Math.Min(H - 1, Math.Floor(hem - Y0) + 3);
                double inv = 1 / h, k0 = k * 0.5 * (1 - fr), k1 = k * 0.5 * fr;
                var v = (hem - Y0 - 0.5 - top) * inv;
                for (var yi = top; yi <= bot; yi++, v -= inv)
                {
                    // above the hem: the ray; below it: a skirt of glow gone within three pixels
                    double pr = v >= 0 ? PROF[Math.Min(200, i32(v * 200))] : Math.Max(0, 0.45 + v * h * 0.16);
                    var o = yi * W + xi;
                    var hv = v + c.hue < 0 ? 0 : v + c.hue > 1 ? 1 : v + c.hue;
                    if (pr <= 0) continue;
                    if (xi >= 0)
                    {
                        buffers.I[o] = (buffers.I[o] + k0 * pr);
                        buffers.HV[o] = (buffers.HV[o] + k0 * pr * hv);
                    }
                    if (xi + 1 < W)
                    {
                        buffers.I[o + 1] = (buffers.I[o + 1] + k1 * pr);
                        buffers.HV[o + 1] = (buffers.HV[o + 1] + k1 * pr * hv);
                    }
                }
            }
        }

        // the starfield: dim specks, steady stars, a few bright ones that twinkle with a glint
        private static void stars(Painter q, double t, double S, int[] G, int[] U)
        {
            for (var i = 0; i < 150; i++)
            {
                double x = -160 + rand(S, i, 1) * 320, y = -180 + rand(S, i, 2) * 175, r = rand(S, i, 3), c = 1 + Math.Floor(rand(S, i, 4) * 4);
                var tw = 0.5 + 0.5 * sin(cyc(t, c, rand(S, i, 5) * TAU));
                var col = r < 0.6 ? mix(U[3], WHITE, 0.2) : r < 0.9 ? mix(U[5], WHITE, 0.5) : WHITE;
                if (r < 0.6) q.dot(x, y, col, 0.35 + 0.5 * tw);
                else if (r < 0.95)
                {
                    q.px(x, y, col);
                    q.glow(x + 0.5, y + 0.5, 3, U[5], 0.25 * tw);
                }
                else sparkle(q, x, y, 1 + round(tw * 2), mix(U[5], WHITE, 0.6), U[4], 0.35 * tw);
            }
        }
    }
}
