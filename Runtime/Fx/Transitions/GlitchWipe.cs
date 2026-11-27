// The specks of white, cyan and magenta a body breaks into follow Sprite Fusion's open-source blink
// (https://www.spritefusion.com/pixel-art-vfx/movement), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/glitch-wipe.js@f6cfb7df143c02e540d169b564b9bbb0dbd9964d
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class GlitchWipe : Effect
    {
        public const string ID = "transitions/glitch-wipe";
        public static readonly Meta META = TransitionsLib.screenMeta(
            "Glitch wipe",
            "Torn bands of black stutter across the screen, freezing and jerking back, their ragged edges split into magenta and cyan ghosts spitting data slivers; then they tear on through.",
            new[] { "glitch", "digital", "rgb", "bands", "wipe" },
            1.8,
            ("palette", PAL.cyber), ("split", "#ff2d6f")
        );
        public override Meta meta => META;

        private const int W = TransitionsLib.W, H = TransitionsLib.H;
        private const double TICK = 1.0 / 18, IN0 = 0.03, IN1 = 0.78, OUT0 = 0.98, OUT1 = 1.66;

        private struct Band { public int i, y, h, dir; public double off, t0, t1, o0, o1; }
        private static readonly ConcurrentDictionary<double, List<Band>> cache = new ConcurrentDictionary<double, List<Band>>();

        private static List<Band> bands(double seed)
        {
            if (cache.TryGetValue(seed, out var outList)) return outList;
            outList = new List<Band>();
            for (int y = 0, i = 0; y < H; i++)
            {
                double r = rand(i, seed);
                int h = Math.Min(H - y, r < 0.4 ? 5 + (int)Math.Floor(rand(i, seed + 1) * 6) : r < 0.85 ? 10 + (int)Math.Floor(rand(i, seed + 1) * 10) : 20 + (int)Math.Floor(rand(i, seed + 1) * 12));
                double a = clamp(0.5 + 0.55 * noise(y / 40.0, seed + 9) + (rand(i, seed + 2) - 0.5) * 0.25);
                double b = clamp(0.5 + 0.55 * noise(y / 40.0, seed + 19) + (rand(i, seed + 3) - 0.5) * 0.25);
                double span = 0.32 + rand(i, seed + 6) * 0.12;
                outList.Add(new Band
                {
                    i = i, y = y, h = h,
                    dir = rand(i, seed + 4) < 0.82 ? 1 : -1,
                    off = rand(i, seed + 5),
                    t0 = IN0 + a * (IN1 - IN0 - span), t1 = IN0 + a * (IN1 - IN0 - span) + span,
                    o0 = OUT0 + b * (OUT1 - OUT0 - span), o1 = OUT0 + b * (OUT1 - OUT0 - span) + span,
                });
                y += h;
            }
            cache[seed] = outList;
            return outList;
        }

        private static double tear(Band b, double t, double t0, double t1, double salt)
        {
            if (t <= t0) return 0;
            if (t >= t1) return 1;
            int n = (int)Math.Floor((t + b.off * TICK) / TICK);
            while (n > 0 && rand(n, b.i, salt) < 0.22) n--;
            double tq = n * TICK - b.off * TICK, u = clamp((tq - t0) / (t1 - t0));
            return clamp(ease.inOutQuad(u) + (rand(n, b.i, salt + 1) - 0.6) * 0.12 * sin(Math.PI * u));
        }

        public override void draw(Painter p0, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            int ink = hex(o.str("color")), RED = hex(o.str("split"));
            var p = TransitionsLib.clipTo(p0);
            var B = bands(o.num("seed"));
            int fr = (int)Math.Floor(t / TICK);
            bool isOut = t >= OUT0;
            int[] pal4 = { WHITE, C[6], C[5], RED };
            foreach (var b in B)
            {
                double k = isOut ? tear(b, t, b.o0, b.o1, 7) : tear(b, t, b.t0, b.t1, 3);
                if ((!isOut && k <= 0) || (isOut && k >= 1)) continue;
                bool moving = k > 0 && k < 1;
                double slip = moving && rand(fr, b.i, 11) < 0.12 ? round((rand(fr, b.i, 12) - 0.5) * 18) : 0;
                int fwd = b.dir;
                double e = (b.dir > 0 ? k * W : W - k * W) + slip;
                bool behind = (fwd > 0) != isOut;
                for (int y = b.y; y < b.y + b.h; y++)
                {
                    double jag = moving ? round((rand(fr, y, 14) - 0.5) * 6 + (rand(fr >> 1, b.i, 15) - 0.5) * 6) : 0;
                    int ex = (int)clamp(round(e + jag), 0, W);
                    if (behind) { if (ex > 0) TransitionsLib.rect(p0, 0, y, ex, 1, ink); }
                    else { if (ex < W) TransitionsLib.rect(p0, ex, y, W - ex, 1, ink); }
                    if (!moving) continue;
                    int e1 = behind ? ex - 1 : ex, side = behind ? 1 : -1, sp = 2 + ((b.i + fr) % 3);
                    p.px(e1, y, WHITE);
                    p.px(e1 + side * sp, y, RED); p.px(e1 + side * (sp + 1), y, RED);
                    p.px(e1 - side * (sp + 1), y, C[5]); p.px(e1 - side * (sp + 2), y, C[4]);
                    p.light(e1, y, WHITE, 0.45);
                    p.light(e1 + side * (sp + 1), y, RED, 0.5); p.light(e1 + side * (sp + 3), y, RED, 0.22);
                    p.light(e1 - side * (sp + 1), y, C[5], 0.45); p.light(e1 - side * (sp + 3), y, C[5], 0.22);
                }
                if (!moving) continue;
                int ex0 = (int)clamp(round(e), 0, W), open = ((fwd > 0) != isOut) ? 1 : -1;
                p.glow(ex0, b.y + b.h / 2.0, b.h * 0.7 + 7, (b.i & 1) != 0 ? RED : C[5], 0.28);
                for (int s = 0; s < b.h; s++)
                {
                    if (rand(fr, b.i, 100 + s) > 0.55) continue;
                    double r1 = rand(fr, b.i, 200 + s), x = ex0 + open * round(r1 * r1 * 22 - 4), y = b.y + Math.Floor(rand(fr, b.i, 300 + s) * b.h);
                    p.px(x, y, pal4[(int)Math.Floor(rand(fr, b.i, 400 + s) * 4)]);
                }
                for (int s = 0; s < 4; s++)
                {
                    if (rand(fr, b.i, 20 + s) > 0.5) continue;
                    double rl = rand(fr, b.i, 30 + s);
                    int len = 2 + (int)Math.Floor(rl * rl * 60);
                    bool ahead = rand(fr, b.i, 40 + s) < 0.6;
                    int d = (int)Math.Floor(pow(rand(fr, b.i, 50 + s), 1.5) * 70) + 4;
                    int y = b.y + (int)Math.Floor(rand(fr, b.i, 60 + s) * b.h);
                    int x = ahead ? (open > 0 ? ex0 + d : ex0 - d - len) : open > 0 ? ex0 - d - len : ex0 + d;
                    int c = pal4[(int)Math.Floor(rand(fr, b.i, 70 + s) * 4)];
                    p.rect(x, y, len, 1, c);
                    for (int q = 0; q < len; q += 3) p.light(x + q, y, c, 0.35);
                }
                if (b.h >= 8 && rand(fr, b.i, 80) < 0.35)
                {
                    int bw = 6 + (int)Math.Floor(rand(fr, b.i, 81) * 10);
                    int bh = 3 + (int)Math.Floor(rand(fr, b.i, 82) * Math.Min(6, b.h - 3));
                    int x = ex0 + open * (int)Math.Floor(rand(fr, b.i, 83) * 24 - 4) - (open < 0 ? bw : 0);
                    int y = b.y + (int)Math.Floor(rand(fr, b.i, 84) * (b.h - bh));
                    int c = rand(fr, b.i, 85) < 0.5 ? C[5] : RED;
                    p.rect(x, y, bw, 1, c); p.rect(x, y + bh - 1, bw, 1, c); p.rect(x, y, 1, bh, c); p.rect(x + bw - 1, y, 1, bh, c);
                    for (int q = 0; q < bw; q += 2) p.light(x + q, y, c, 0.25);
                }
            }
            if (t > IN1 && t < OUT0 + 0.05)
                for (int s = 0; s < 3; s++)
                {
                    if (rand(fr, s, 90) > 0.4) continue;
                    int y = (int)Math.Floor(rand(fr, s, 91) * H), x = (int)Math.Floor(rand(fr, s, 92) * W);
                    double rl = rand(fr, s, 93);
                    int len = 3 + (int)Math.Floor(rl * rl * 40);
                    p.rect(x, y, len, 1, s == 0 ? C[4] : s == 1 ? C[3] : RED);
                }
        }
    }
}
