// The layered flame tongue is adapted from Sprite Fusion's open-source fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/candle.js@a2b32eefcb47b8bb88edd5e6d02900d9693a5724
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class Candle : Effect
    {
        public const string ID = "fire/candle";

        private static readonly Meta META = new Meta
        {
            name = "Candle",
            desc = "A wax candle in a brass dish: a calm flame with a blue root that sways and stretches, a halo of light, motes drifting in it, a bead of wax running down a drip.",
            tags = new[] { "fire", "candle", "prop", "light", "calm", "ambient", "loop" },
            size = new double[] { 56, 76 },
            origin = new double[] { 28, 64 },
            duration = 4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["root"] = new[] { "#1b2a8a", "#3a62e0", "#7fb4ff" },
                ["wax"] = new[] { "#2e201e", "#5e4436", "#8e6e58", "#b8957a", "#d8b896", "#f0dcc0" },
                ["brass"] = new[] { "#2a1a10", "#6a4a1e", "#b4862e", "#e8c060", "#fff0b0" },
                ["seed"] = 2.0,
            },
        };

        public override Meta meta => META;

        private static readonly double D = META.duration;
        private static readonly LoopNoise NL = noiseFor(D);
        private const double TOP = -16, WICK = TOP - 3;
        // a calm flame: an orange rim round gold, yellow, a pale heart and a small white core low down
        private static readonly double[][] CALM = { new[] { 1, 1, 5.0 }, new[] { 0.8, 0.88, 3 }, new[] { 0.6, 0.72, 2 }, new[] { 0.38, 0.52, 1 }, new[] { 0.18, 0.3, 0 } };
        // the bead runs down this drip, from the rim to its bulb
        private const double DRIP_X = 4, DRIP_Y0 = TOP + 2, DRIP_Y1 = -7;

        private static void dish(Painter p, int[] B, int[] H, double fl)
        {
            p.ellipse(0, 1, 10, 2.6, colorFn((d, a) => d > 0.82 ? B[0] : sin(a) < -0.2 ? (d > 0.6 ? mix(B[3], H[3], 0.3 * fl) : B[2]) : d > 0.55 ? B[1] : B[2]));
            p.rect(-8, 2, 17, 1, B[1]);
            p.rect(-7, 3, 15, 1, B[0]);
        }

        // the candle: a wax pillar with a dark outline, a highlight band on the lit side, a shadow side, a pool of melted wax
        // lit by the flame, a long glossy drip down the right ending in a bulb and a short one on the left
        private static void candle(Painter p, int[] X, int[] H, double fl)
        {
            const double L = TOP;
            var cols = new[] { X[1], X[4], X[5], X[4], X[4], X[3], X[3], X[2], X[0] };
            for (var i = 0; i < 9; i++)
            {
                var x = i - 4;
                p.rect(x, L + 1, 1, -L - 2, cols[i]);
                if (i == 2) p.rect(x, -8, 1, 7, X[4]);
            }
            p.rect(-3, -1, 7, 1, X[2]);
            p.px(-4, -1, X[0]);
            p.px(4, -1, X[0]);
            // the rim and the pool of melted wax round the wick, lit by the flame
            p.rect(-3, L, 7, 1, mix(X[5], H[2], 0.25 * fl));
            p.px(-4, L, X[1]);
            p.px(4, L, X[1]);
            p.rect(-2, L + 1, 5, 1, mix(X[5], H[1], 0.5 * fl));
            p.rect(-1, L + 1, 3, 1, mix(X[4], H[2], 0.45 * fl));
            // the long drip: a lighter, glossy run down the right that bulges past the side into a bulb
            const double y1 = DRIP_Y1;
            p.rect(3, L + 1, 1, y1 - L - 1, X[4]);
            p.rect(4, L + 2, 1, y1 - L - 2, X[3]);
            p.px(5, L + 3, X[0]);
            p.rect(5, L + 4, 1, y1 - L - 4, X[0]);
            p.rect(3, y1, 2, 2, X[4]);
            p.px(5, y1, X[3]);
            p.px(5, y1 + 1, X[2]);
            p.px(6, y1, X[0]);
            p.px(6, y1 + 1, X[0]);
            p.rect(3, y1 + 2, 3, 1, X[0]);
            p.px(3, L + 2, X[5]);
            // the short drip on the left
            p.rect(-4, L + 1, 1, 4, X[4]);
            p.px(-5, L + 3, X[1]);
            p.px(-5, L + 4, X[1]);
            p.px(-4, L + 5, X[3]);
        }

        private sealed class Wisp : Looped
        {
            public double vx, vy, s;
        }

        private sealed class Mote : Looped
        {
            public double x, y, vx, vy, ph;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            var H = hotFirst(F);
            int[] RT = fit(o.colors("root"), 3), X = fit(o.colors("wax"), 6), B = fit(o.colors("brass"), 5);
            var S = o.num("seed");
            // calm: everything moves slowly, the flame now and then stretches tall
            FrameNoise N = (rate, seed, off) => NL(t, rate * 0.35, seed, off);
            double fl = 0.86 + 0.08 * NL(t, 2, S + 1) + 0.06 * NL(t, 7, S + 2), stretch = Math.Max(0, NL(t, 0.75, S + 3) - 0.3) * 0.6;
            double h = 12 * (1 + stretch) * (0.94 + 0.06 * fl), sway = NL(t, 0.5, S + 4) * 1.6 + NL(t, 1.5, S + 5) * 0.5;
            var GLOW = mix(mix(H[3], H[4], 0.5), WHITE, 0.3);
            var cy = WICK - h * 0.4;

            // a pool of warm light on the floor and the halo behind the flame
            floorLight(p, 0, 1, 26, 5, GLOW, 0.3 * fl);
            p.glow(sway * 0.3, cy, 38 * fl, GLOW, 0.42 * fl);
            p.glowRing(sway * 0.3, cy, 10, 4, H[2], 0.12 * fl);
            dish(p, B, H, fl);
            candle(p, X, H, fl);
            // the bead of wax: it swells at the rim, runs down the drip and sets into its bulb
            double run = (t % D) / D, swell = smooth(0, 0.3, run), slide = smooth(0.3, 0.85, run), set = smooth(0.85, 1, run);
            if (set < 1 && swell > 0.15)
            {
                var by = round(DRIP_Y0 + (DRIP_Y1 - DRIP_Y0) * slide);
                p.px(DRIP_X, by, mix(X[5], H[1], 0.4 * fl));
                if (swell > 0.6 && set < 0.5)
                {
                    p.px(DRIP_X + 1, by, X[4]);
                    p.px(DRIP_X + 1, by + 1, X[2]);
                }
            }
            // the wick, glowing at its tip
            p.line(0, TOP, 0, WICK + 1, X[0]);
            p.px(0, WICK + 1, H[4]);
            // the flame and its blue root
            flameTongue(p, 0, WICK + 1, h, 2.6, sway, N, S * 31, H, CALM, 0.25, 0.6);
            for (var dx = -2; dx <= 2; dx++)
            {
                var a = 1 - Math.Abs(dx) * 0.2;
                p.dot(dx, WICK + 1, Math.Abs(dx) == 2 ? RT[0] : RT[1], a);
                if (Math.Abs(dx) <= 1) p.dot(dx, WICK + 2, RT[0], 0.7);
            }
            p.px(0, WICK, RT[2]);
            // a thread of smoke now and then off the tip
            looped(t, D, 6, S + 300, (r, i) =>
            {
                var q = new Wisp { vx = r.range(-1.5, 1.5), vy = -r.range(8, 12) };
                q.life = r.range(1.4, 2.2);
                q.s = r.range(0.8, 1.2);
                return q;
            }, (q, age, i) =>
            {
                var (x, y, _, _) = drift(sway, WICK - h, q.vx, q.vy, age, 1, -6, 1, 0.8);
                smokePuff(p, x + NL(t - age, 0.6, S + 60) * (1 + age * 2), y, 1 - age / q.life, q.s, 0, false, 0.6);
            });
            // motes drifting in the candlelight, catching it as they pass close
            looped(t, D, 10, S + 400, (r, i) =>
            {
                var q = new Mote { x = r.range(-20, 20), y = r.range(-44, -8), vx = r.range(-3, 3), vy = r.range(-4, 2) };
                q.life = r.range(2.5, 4);
                q.ph = r.range(0, 6.3);
                return q;
            }, (q, age, i) =>
            {
                double x = q.x + q.vx * age + sin(age * 1.3 + q.ph) * 2, y = q.y + q.vy * age, d = hypot(x, y - cy);
                var k = Math.Min(Math.Min(1, age * 2), (q.life - age) * 2) * clamp(1.2 - d / 26);
                if (k > 0.15)
                {
                    p.dot(x, y, k > 0.6 ? H[1] : H[3], k);
                    p.glow(x, y, 3, H[2], 0.2 * k);
                }
            });
            // the hot core of the light
            p.glow(sway * 0.5, WICK - h * 0.3, 10, H[1], 0.35 * fl);
        }
    }
}
