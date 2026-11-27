// The glowing line (a white core, a pale fringe, an outer fringe while it's fresh, light along it) follows
// Sprite Fusion's open-source lightning strike (https://www.spritefusion.com/pixel-art-vfx/lightning),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/crt-off.js@7320aea552f34cb932908078583ad52d4a1a94b5
using System;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class CrtOff : Effect
    {
        public const string ID = "transitions/crt-off";
        public static readonly Meta META = TransitionsLib.screenMeta(
            "CRT off",
            "The picture squeezes into a white-hot glowing line, the line into a dot that lingers as a fading afterglow; then it switches back on, dot to line to picture, with a warm-up glow.",
            new[] { "crt", "tv", "retro", "switch", "wipe" },
            2.0,
            ("palette", new[] { "#060a14", "#0e1a33", "#1a3360", "#2a5a9a", "#4a8fd0", "#8cc4f0", "#d4ecff", "#ffffff" })
        );
        public override Meta meta => META;

        private const int W = TransitionsLib.W, H = TransitionsLib.H;
        private const double YC = H / 2.0, XC = W / 2.0;
        private const double SQ0 = 0.06, SQ1 = 0.34, LN1 = 0.56, DOT1 = 0.86, ON0 = 1.06, ON1 = 1.16, OPEN1 = 1.42;

        private static (double h, double w) shape(double t)
        {
            if (t < SQ0) return (H, XC);
            if (t < SQ1) return (Math.Max(1, H * (1 - ease.inCubic((t - SQ0) / (SQ1 - SQ0)))), XC);
            if (t < LN1) return (1, XC * (1 - ease.inQuad((t - SQ1) / (LN1 - SQ1))));
            if (t < ON0) return (0, 0);
            if (t < ON1) return (1, XC * ease.outExpo((t - ON0) / (ON1 - ON0)));
            return (Math.Max(1, H * ease.outCubic(clamp((t - ON1) / (OPEN1 - ON1)))), XC);
        }

        public override void draw(Painter p0, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            int ink = hex(o.str("color"));
            double seed = o.num("seed");
            var p = TransitionsLib.clipTo(p0);
            var (h, w) = shape(t);
            double fl = 0.85 + 0.15 * rand(Math.Floor(t * 30), 7, seed);
            if (t >= OPEN1 + 0.02 && t < OPEN1 + 0.6)
            {
                double u = (t - OPEN1) / 0.6, band = -20 + u * (H + 40);
                for (int y = 0; y < H; y++)
                {
                    double k = 0.22 * (1 - u) * (1 - u)
                        + 0.3 * Math.Pow(Math.Max(0, 1 - Math.Abs(y - band) / 10), 2) * (1 - u)
                        + ((y & 1) != 0 ? 0.05 * (1 - u) : 0);
                    if (k > 0.01) for (int x = 0; x < W; x++) p0.light(x, y, C[5], k);
                }
                return;
            }
            if (h >= H) return;
            int top = (int)round(YC - h / 2), bot = (int)round(YC + h / 2);
            if (top > 0) TransitionsLib.rect(p0, 0, 0, W, top, ink);
            if (bot < H) TransitionsLib.rect(p0, 0, bot, W, H - bot, ink);
            if (h > 2)
            {
                double sq = 1 - h / H;
                for (int y = top; y < bot; y++)
                {
                    double e = Math.Min(y - top, bot - 1 - y);
                    double k = 0.55 * sq * sq + ((y & 1) != 0 ? 0.08 * sq : 0) + 0.35 * Math.Pow(Math.Max(0, 1 - e / 6), 2);
                    for (int x = 0; x < W; x++) p0.light(x, y, C[5], k * fl);
                }
                foreach (int y in new[] { top - 1, bot })
                    if (y >= 0 && y < H) TransitionsLib.rect(p0, 0, y, W, 1, sq > 0.6 ? C[6] : C[5]);
                return;
            }
            bool dotPhase = t >= LN1 && t < ON0;
            int x0 = (int)Math.Floor(XC - w), x1 = (int)Math.Ceiling(XC + w);
            bool fresh = t < SQ1 + 0.08 || (t > ON0 && t < ON1 + 0.04);
            if (h > 0 && w >= 1)
            {
                double fr = Math.Floor(t * 30);
                for (int x = Math.Max(0, x0); x < Math.Min(W, x1); x++)
                {
                    double u = Math.Abs(x + 0.5 - XC) / w;
                    double y = YC + round(noise(x / 23.0 + t * 9, seed) * (0.7 + 0.5 * u));
                    p0.px(x, y, u < 0.85 ? WHITE : C[6]);
                    if (u < 0.92) { p0.px(x, y - 1, C[6]); p0.px(x, y + 1, u < 0.6 ? C[6] : C[5]); }
                    if (fresh && u < 0.8) { p0.dot(x, y - 2, C[4], 0.5); p0.dot(x, y + 2, C[4], 0.5); }
                    if (rand(x, fr, seed + 3) < 0.06)
                        p.px(x, y + (rand(x, fr, seed + 4) < 0.5 ? -1 : 1) * (2 + Math.Floor(rand(x, fr, seed + 5) * 4)), rand(x, fr, 6) < 0.5 ? WHITE : C[5]);
                    p0.light(x, y, C[6], 0.5 * fl * (1 - u * 0.6));
                }
                for (int x = x0; x <= x1; x += 9) p.glow(x, YC, 10, C[5], 0.35 * fl);
                p.glow(XC, YC, Math.Min(70, 16 + w * 0.4), C[5], 0.4 * fl);
            }
            if (dotPhase)
            {
                double u = (t - LN1) / (DOT1 - LN1);
                if (u < 0.35) TransitionsLib.glint(p, XC, YC, 10 * (1 - u / 0.35) + 3, 0.2 + u * 2, C[6], C[5]);
                if (u < 1)
                {
                    p.px(XC, YC, u < 0.5 ? WHITE : u < 0.75 ? C[6] : C[4]);
                    p.px(XC - 1, YC, u < 0.4 ? C[6] : C[4]);
                    int sm = (int)round(9 * (1 - u));
                    for (int k = 2; k <= sm; k++)
                    {
                        p.dot(XC - k, YC, C[4], 1 - (double)k / (sm + 1));
                        p.dot(XC + k - 1, YC, C[4], 1 - (double)k / (sm + 1));
                    }
                    p.glow(XC, YC, 22 * (1 - u * 0.5), C[5], 0.55 * pow(1 - u, 1.5));
                }
            }
            double s = t - ON0;
            if (s >= 0 && s < 0.14)
            {
                TransitionsLib.glint(p, XC, YC, 12 * (1 - s / 0.14) + 2, 0.4 + s * 6, C[6], C[5]);
                p.glow(XC, YC, 40, WHITE, 0.5 * (1 - s / 0.14));
            }
        }
    }
}
