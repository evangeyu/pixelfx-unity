// The glints and the twinkling pixel dust follow Sprite Fusion's open-source sparkle
// (https://www.spritefusion.com/pixel-art-vfx/sparkle), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/pixel-dissolve.js@63ce05499f0ccf8561092f03dcae9f03189ba57f
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class PixelDissolve : Effect
    {
        public const string ID = "transitions/pixel-dissolve";
        public static readonly Meta META = TransitionsLib.screenMeta(
            "Pixel dissolve",
            "Clumps of blocks wink in, each drawn in a white outline that fills black and cools, with glints; then they wink out, outlines collapsing, the last small ones sparkling away.",
            new[] { "dissolve", "pixel", "blocks", "glint" },
            2.2,
            ("palette", PAL.neon)
        );
        public override Meta meta => META;

        private const int W = TransitionsLib.W, H = TransitionsLib.H, CELL = 20;
        private const double P = 0.17, IN0 = 0.04, IN1 = 0.8, OUT0 = 1.12, OUT1 = 1.85;

        private sealed class Block
        {
            public int x, y, s;
            public double tin, tout, gx, gy, spin, L;
            public bool glint;
        }

        private static readonly ConcurrentDictionary<double, List<Block>> cache = new ConcurrentDictionary<double, List<Block>>();

        private static List<Block> layout(double seed)
        {
            if (cache.TryGetValue(seed, out var blocks)) return blocks;
            blocks = new List<Block>();
            for (int cy = 0; cy < H / CELL; cy++)
                for (int cx = 0; cx < W / CELL; cx++)
                {
                    double h = rand(cx, cy, seed);
                    int n = h < 0.32 ? 1 : h < 0.74 ? 2 : 4, s = CELL / n;
                    for (int j = 0; j < n; j++)
                        for (int i = 0; i < n; i++)
                            blocks.Add(new Block { x = cx * CELL + i * s, y = cy * CELL + j * s, s = s });
                }
            double[] rank(Func<Block, double> key)
            {
                var v = new double[blocks.Count];
                var idx = new int[blocks.Count];
                for (int i = 0; i < blocks.Count; i++) { v[i] = key(blocks[i]); idx[i] = i; }
                Array.Sort(idx, (a, b) => { int cmp = v[a].CompareTo(v[b]); return cmp != 0 ? cmp : a.CompareTo(b); });
                var outArr = new double[blocks.Count];
                for (int k = 0; k < idx.Length; k++) outArr[idx[k]] = ((double)k / (blocks.Count - 1));
                return outArr;
            }
            double at(Block b, double sd) => fbm((b.x + b.s / 2.0) / 64, (b.y + b.s / 2.0) / 64, sd, 3);
            var uin = rank(b => at(b, seed) + 0.22 * rand(b.x, b.y, seed + 1) + (b.s == 20 ? 0.12 : b.s == 5 ? -0.08 : 0));
            var uout = rank(b => at(b, seed + 7) + 0.22 * rand(b.x, b.y, seed + 2) + (b.s == 20 ? -0.14 : b.s == 5 ? 0.1 : 0));
            for (int i = 0; i < blocks.Count; i++)
            {
                var b = blocks[i];
                b.tin = IN0 + uin[i] * (IN1 - IN0);
                b.tout = OUT0 + uout[i] * (OUT1 - OUT0);
                b.glint = rand(b.x, b.y, seed + 3) < (b.s >= 10 ? 0.32 : 0.1);
                b.gx = b.x + (rand(b.x, b.y, seed + 4) < 0.5 ? 0 : b.s);
                b.gy = b.y + (rand(b.x, b.y, seed + 5) < 0.5 ? 0 : b.s);
                b.spin = (rand(b.x, b.y, seed + 6) - 0.5) * 3;
                b.L = b.s == 20 && rand(b.x, b.y, seed + 8) < 0.45 ? 9 + 6 * rand(b.x, b.y, seed + 9) : 2.5 + b.s * 0.32;
            }
            cache[seed] = blocks;
            return blocks;
        }

        private static readonly (int, int)[] CROSS = { (1, 0), (-1, 0), (0, 1), (0, -1) };
        private static readonly (int, int)[] PLUS5 = { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) };

        private static void mote(Painter p, double x, double y, int c, bool cross)
        {
            p.px(x, y, c);
            if (cross) foreach (var (dx, dy) in CROSS) p.px(x + dx, y + dy, c);
        }

        private static void square(Painter p, double x, double y, double s, int fill, int rim = 0)
        {
            int X = (int)round(x), Y = (int)round(y), S = Math.Max(1, (int)round(s));
            if (fill != 0) TransitionsLib.rect(p, X, Y, S, S, fill);
            if (rim != 0 && S > 2)
            {
                TransitionsLib.rect(p, X, Y, S, 1, rim);
                TransitionsLib.rect(p, X, Y + S - 1, S, 1, rim);
                TransitionsLib.rect(p, X, Y, 1, S, rim);
                TransitionsLib.rect(p, X + S - 1, Y, 1, S, rim);
            }
        }

        public override void draw(Painter p0, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            int ink = hex(o.str("color"));
            var p = TransitionsLib.clipTo(p0);
            var blocks = layout(o.num("seed"));
            var glints = new List<(Block b, double u, int dir)>();
            int frame = (int)Math.Floor(t * 15);
            for (int n = 0; n < blocks.Count; n++)
            {
                var b = blocks[n];
                double ki = (t - b.tin) / P, ko = (t - b.tout) / P;
                int s = b.s;
                double x = b.x, y = b.y, cx = x + s / 2.0, cy = y + s / 2.0;
                if (ki < 0 || ko >= 1.6) continue;
                if (ko < 0)
                {
                    if (ki >= 1) square(p0, x, y, s, ink);
                    else
                    {
                        double g = ki < 0.35 ? 0.35 + 0.65 * ease.outBack(ki / 0.35) : 1, h = s * g;
                        int rim = ki < 0.45 ? WHITE : ki < 0.6 ? C[6] : ki < 0.75 ? C[5] : ki < 0.9 ? C[4] : C[3];
                        square(p, cx - h / 2, cy - h / 2, h, ki > 0.2 ? ink : 0, rim);
                        if (ki < 0.3 && s >= 10)
                            foreach (var (dx, dy) in PLUS5) p.px(cx - 0.5 + dx, cy - 0.5 + dy, (dx != 0 || dy != 0) ? C[6] : WHITE);
                        p.glow(cx, cy, s * 0.8 + 4, C[5], 0.45 * (1 - ki));
                    }
                    if (b.glint && ki > 0.15 && ki < 1.6) glints.Add((b, (ki - 0.15) / 1.45, 1));
                    if (ki < 1.4 && rand(frame, n, 9) < 0.35)
                        mote(p, x + rand(frame, n, 10) * (s + 6) - 3, y + rand(frame, n, 11) * (s + 6) - 3, rand(frame, n, 12) < 0.5 ? WHITE : C[6], rand(frame, n, 17) < 0.25);
                }
                else
                {
                    if (ko < 0.35)
                    {
                        double q = ko / 0.35;
                        square(p0, x, y, s, ink, q < 0.4 ? C[4] : q < 0.75 ? C[5] : C[6]);
                        p.glow(cx, cy, s * 0.8 + 3, C[4], 0.35 * q);
                    }
                    else if (ko < 0.75)
                    {
                        double q = (ko - 0.35) / 0.4, h = s * (1 - ease.inQuad(q) * 0.85);
                        square(p, cx - h / 2, cy - h / 2, h, 0, q < 0.5 ? WHITE : C[6]);
                        p.glow(cx, cy, s * 0.8 + 4, C[5], 0.45 * (1 - q * 0.5));
                    }
                    else if (ko < 1)
                    {
                        double q = (ko - 0.75) / 0.25;
                        foreach (var (dx, dy) in PLUS5)
                            if ((dx == 0 && dy == 0) || q < 0.5) p.px(cx - 0.5 + dx, cy - 0.5 + dy, (dx != 0 || dy != 0) ? C[6] : WHITE);
                        p.glow(cx, cy, s * 0.5 + 3, C[5], 0.35 * (1 - q));
                    }
                    if (b.glint && ko > 0.3) glints.Add((b, (ko - 0.3) / 1.3, -1));
                    if (ko > 0.3 && ko < 1.5 && rand(frame, n, 13) < 0.3)
                        mote(p, x + rand(frame, n, 14) * (s + 6) - 3, y + rand(frame, n, 15) * (s + 6) - 3, rand(frame, n, 16) < 0.5 ? WHITE : C[6], rand(frame, n, 18) < 0.25);
                }
            }
            foreach (var (b, u, dir) in glints)
            {
                if (u <= 0 || u >= 1) continue;
                double L = b.L * pow(sin(Math.PI * u), 0.7);
                TransitionsLib.glint(p, b.gx, b.gy, L, b.spin * u * dir + 0.4, C[5], C[4]);
                if (b.L > 8) p.glow(b.gx, b.gy, 18 + L, C[5], 0.25 * sin(Math.PI * u));
            }
        }
    }
}
