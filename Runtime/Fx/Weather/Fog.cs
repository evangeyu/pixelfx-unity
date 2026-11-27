// The banded fog (a baked tiling noise, warped, cut into a few translucent tones with Bayer edges, a lit crest
// wherever a band's top meets thinner fog) is adapted from Sprite Fusion's open-source fog
// (https://www.spritefusion.com/pixel-art-vfx/fog), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/fog.js@68785cbc590bd950fd124ba18be6f85f62a4cf3c
using System;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class Fog : Effect
    {
        public const string ID = "weather/fog";

        private static readonly Meta META = new Meta
        {
            name = "Fog",
            desc = "Slow banks of moonlit fog at three depths drift past each other, crests catching the light, while thin streaks of mist slide by in front.",
            tags = new[] { "weather", "fog", "mist", "haze", "night", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 170 },
            duration = 12,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#14121e", "#24213a", "#363250", "#4f4a6c", "#6d688b", "#918cab", "#bdb8d4", "#ece8f6" },
                ["seed"] = 5.0,
            },
        };

        public override Meta meta => META;

        private const double D = 12, BW = 0.06;
        private const int W = 320;
        private static readonly double[] T = { 0.3, 0.5, 0.7 };

        // far to near: where each bank's top thins out (top..base), how far down it reaches, noise scale (the tile it
        // scrolls each loop is 256 / sx px wide), tiles a loop, how opaque, tones [thin, body, dense], crest tone
        private sealed class Bank
        {
            public double top, bse, bot, sx, sy, lap, alpha, warp;
            public int[] tone;
            public int crest, crestFrom;
        }

        private static readonly Bank[] BANKS =
        {
            new Bank { top = -84, bse = -40, bot = -20, sx = 1.6, sy = 2.2, lap = 1, alpha = 0.24, tone = new[] { 2, 3, 4 }, crest = 5, warp = 16, crestFrom = 3 },
            new Bank { top = -62, bse = -24, bot = -2, sx = 1.0667, sy = 2.5, lap = 1, alpha = 0.3, tone = new[] { 2, 3, 4 }, crest = 5, warp = 22, crestFrom = 2 },
            new Bank { top = -42, bse = -8, bot = 10, sx = 0.8, sy = 2.8, lap = 1, alpha = 0.36, tone = new[] { 2, 3, 5 }, crest = 6, warp = 28, crestFrom = 1 },
        };

        private sealed class RenderBuffers
        {
            public readonly double[] BR = new double[W], WARP = new double[W];
            public readonly double[][] P1 = { new double[W], new double[W], new double[W] }, P2 = { new double[W], new double[W], new double[W] };
        }

        [ThreadStatic] private static RenderBuffers renderBuffers;

        public override void drawBack(Painter p, double t, Opts o)
        {
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 8);
            bank(p, t, S, C, 0);
            bank(p, t, S, C, 1);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var S = o.num("seed");
            var C = fit(o.colors("palette"), 8);
            bank(p, t, S, C, 2);
            streaks(p, t, S, C, 1);
        }

        private static void bank(Painter p, double t, double S, int[] C, int n)
        {
            var buffers = renderBuffers ??= new RenderBuffers();
            var B = BANKS[n];
            WField F = field(S * 7 + n, 256, 128), G = field(S * 7 + 11, 256, 128, new[] { 4, 8, 16 });
            double drift = (256 * B.lap * t) / D, boil = (128 * t) / D;
            double[] prev1 = buffers.P1[n], prev2 = buffers.P2[n];
            var tones = new[] { C[B.tone[0]], C[B.tone[1]], C[B.tone[2]] };
            var crest = mix(C[B.crest], WHITE, 0.12 + 0.08 * n);
            Array.Clear(prev1, 0, W);
            Array.Clear(prev2, 0, W);
            // the fog breathes: its top rises and falls a little along its length
            for (var i = 0; i < W; i++) buffers.BR[i] = (2 * sin((TAU * t) / D + (i - 160) * 0.006 + n * 1.7));
            rows(p, META, B.top - 2, B.bot, (y, R) =>
            {
                var prof = smooth(B.top, B.bse, y) * (1 - smooth(B.bot - (B.bot < 10 ? 14 : 4), B.bot + 1, y));
                for (var i = 0; i < W; i += 2) buffers.WARP[i] = buffers.WARP[i + 1] = (sample(G, i * 0.35 + n * 70, y * 0.5 + boil) - 0.5);
                for (var i = 0; i < W; i++)
                {
                    double x = i - 160 + 0.5, w = buffers.WARP[i];
                    // the noise is pushed hard and clamped so it, not the height, shapes the fog: blobs, not stripes
                    var nn = clamp((sample(F, x * B.sx + drift + w * B.warp, (y + buffers.BR[i]) * B.sy + w * 8) - 0.5) * 2.6 + 0.5) - 0.5;
                    var f = prof <= 0.01 ? 0 : (prof * 0.72 + nn * 0.95) * (0.6 + 0.5 * prof);
                    double above = prev2[i];
                    prev2[i] = prev1[i];
                    prev1[i] = f;
                    if (f <= T[0]) continue;
                    var th = bayer(i, y) * BW;
                    int band = f > T[2] + th ? 2 : f > T[1] + th ? 1 : 0, solid = f > T[2] ? 2 : f > T[1] ? 1 : 0;
                    // a lit crest, one pixel thick, where this band's top meets thinner fog
                    if (solid >= B.crestFrom && above < T[solid])
                    {
                        R.c[i] = crest;
                        R.a[i] = (B.alpha * 0.95);
                        R.l[i] = C[6];
                        R.k[i] = 0.07;
                    }
                    else
                    {
                        // dense fog scatters the most moonlight: it's the brightest part, with a little glow
                        R.c[i] = tones[band];
                        R.a[i] = (B.alpha * (0.55 + 0.25 * band));
                        if (band == 2)
                        {
                            R.l[i] = C[5];
                            R.k[i] = (0.03 + 0.02 * n);
                        }
                    }
                    R.b[i] = 1;
                }
            });
        }

        // thin streaks of mist sliding by faster than the banks, a few behind the near bank and a few in front
        private static void streaks(Painter p, double t, double S, int[] C, int front)
        {
            // one tile a loop: the back streaks slide at 43 px/s, the front ones at 53
            var F = field(S * 7 + 20 + front, 256, 128);
            double drift = (256 * t) / D, sx = front != 0 ? 0.4 : 0.5, y0 = front != 0 ? -40 : -96, y1 = front != 0 ? 6 : -30;
            rows(p, META, y0, y1, (y, R) =>
            {
                var env = smooth(y0, y0 + 10, y) * (1 - smooth(y1 - 10, y1, y));
                for (var i = 0; i < W; i++)
                {
                    double x = i - 160 + 0.5, s = (sample(F, x * sx + drift, y * 6.5 + 30) - 0.64) * 3 * env;
                    if (s <= 0.05) continue;
                    R.c[i] = s > 0.35 ? C[5] : C[4];
                    R.a[i] = Math.Min(0.4, s);
                    R.b[i] = 1;
                    R.l[i] = C[5];
                    R.k[i] = (s * 0.05);
                }
            });
        }
    }
}
