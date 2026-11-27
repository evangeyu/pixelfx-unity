// Tongues built from nested layers, each narrower and shorter than the last, are adapted from Sprite Fusion's
// open-source fire (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// Here the layers run the other way: a pale skin outside, violet within, a black heart at the core.
// port-of: src/fx/shadow/shadow-flames.js@e1228257fcc5af65dba6014b69afcf6f6b287bac
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class ShadowFlames : Effect
    {
        public const string ID = "shadow/shadow-flames";

        private static readonly Meta META = new Meta
        {
            name = "Shadow flames",
            desc = "Inside-out fire on the floor: a black heart wrapped in violet flame with pale skin and tips, shedding embers and dark smoke.",
            tags = new[] { "shadow", "fire", "flame", "ground", "dark", "magic", "loop" },
            size = new double[] { 104, 112 },
            origin = new double[] { 52, 102 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = ShadowLib.VOID, ["seed"] = 12.0 },
        };

        public override Meta meta => META;

        private const double D = 2.4;
        private const int GX = 22, GY = 60;

        private static readonly (double dx, double H0, double w, double n)[] TONGUES =
        {
            (-11, 20, 4.2, 1),
            (11, 22, 4.4, 2),
            (-6, 31, 5.4, 3),
            (6, 29, 5.2, 4),
            (0, 40, 6.6, 5),
        };
        private static readonly (double lw, double lh, sbyte tone)[] LAYERS =
        {
            (1, 1, 0),
            (0.8, 0.88, 1),
            (0.54, 0.68, 2),
            (0.32, 0.48, 3),
        };

        private static double lnoise(double t, double v, double seed, double speed = 5) =>
            noise2(cos((TAU * t) / D) * speed + v, sin((TAU * t) / D) * speed, seed);

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double S = o.num("seed");
            p.ellipse(0, 0.5, 22, 3.2, colorFn(d => d < 0.6 ? C[0] : C[1]), alphaFn(d => d < 0.85 ? 1 : (1 - d) * 6));
            p.glow(0, -2, 46, C[4], 0.3);
            cycle(t, D, 14, S + 1, r => r.range(1.2, 1.9), (age, L, r, _) =>
            {
                double u = age / L, x = r.range(-6, 6) + sin(u * 4 + r.range(0, 6)) * 5 * u, y = -30 - u * r.range(36, 52), rad = 3 + u * 6;
                double a = Math.Min(1, u * 6) * (1 - u) * 0.7;
                p.disc(x, y, rad, mix(mix(C[3], C[2], 0.5), C[1], u), a);
                p.disc(x - rad * 0.2, y - rad * 0.3, rad * 0.5, C[3], a * 0.4);
                p.disc(x, y + rad * 0.45, rad * 0.55, C[5], a * 0.45 * (1 - u));
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double S = o.num("seed");
            int[] TONE = { C[6], C[4], C[2], C[0] };
            var grid = new sbyte[GX * 2 * GY];
            Array.Fill(grid, (sbyte)-1);
            void set(int x, int y, sbyte v)
            {
                int i = x + GX, j = y + GY;
                if (i >= 0 && j >= 0 && i < GX * 2 && j < GY) grid[j * GX * 2 + i] = v;
            }
            var order = new List<int>(TONGUES.Length);
            for (var i = 0; i < TONGUES.Length; i++) order.Add(i);
            sort(order, (a, b) => Math.Abs(TONGUES[b].dx).CompareTo(Math.Abs(TONGUES[a].dx)));
            foreach (var idx in order)
            {
                var (dx, H0, w, n) = TONGUES[idx];
                double h = H0 * (0.78 + 0.22 * lnoise(t, n * 3, n, 4)), sway = lnoise(t, n * 7, n + 9, 3) * 3;
                foreach (var (lw, lh, tone) in LAYERS)
                {
                    double Hl = h * lh;
                    for (var r = 0; r <= Hl; r++)
                    {
                        double u = r / Math.Max(1, Hl);
                        double half = w * lw * pow(1 - u, 0.85) * Math.Min(1, (r + 1.5) / 3.5) + lnoise(t, r * 0.45 + n, n + 20, 6) * 1.1 + lnoise(t, r * 1.3 + n * 5, n + 50, 9) * 0.6;
                        double cx = dx + sway * u * u * lh + lnoise(t, r * 0.2 + n * 2, n + 30, 5) * u * 1.4;
                        if (half < 0.3) continue;
                        int xStart = roundi(cx - half), xEnd = roundi(cx + half);
                        for (var x = xStart; x <= xEnd; x++)
                        {
                            if (tone == 0 && u > 0.45 && lnoise(t, x * 0.9 + r * 0.7 + n, n + 60, 8) > 0.35) continue;
                            set(x, -r, tone);
                        }
                    }
                }
            }
            for (var j = 0; j < GY; j++)
                for (var i = 0; i < GX * 2; i++)
                {
                    sbyte v = grid[j * GX * 2 + i];
                    if (v < 0) continue;
                    int x = i - GX, y = j - GY;
                    int c = TONE[v];
                    if (v == 0 && y < -24 && (j > 0 ? grid[(j - 1) * GX * 2 + i] : -1) < 0) c = y < -32 ? WHITE : C[7];
                    p.px(x + 0.5, y + 0.5, c);
                }
            cycle(t, D, 34, S, r => r.range(0.25, 0.5), (age, L, r, _) =>
            {
                double u = age / L;
                int k = r.Int(0, 4);
                var (dx, H0, __, ___) = TONGUES[k];
                double x = dx + r.range(-4, 4) + u * r.range(-5, 5), y = -H0 * r.range(0.45, 0.85) - u * r.range(10, 20);
                double rad = r.range(1, 2.2) * (1 - u) + 0.3;
                p.circle(x, y, rad + 0.6, u < 0.5 ? C[6] : C[4]);
                if (rad > 1) p.circle(x, y + 0.4, rad * 0.5, u < 0.3 ? C[2] : C[4]);
            });
            cycle(t, D, 30, S + 2, r => r.range(1, 1.8), (age, L, r, _) =>
            {
                double u = age / L, x = r.range(-12, 12) + sin(u * 6 + r.range(0, 6)) * 5 * u, y = -10 - u * r.range(40, 70);
                if (u > 0.7 && sin(age * 40 + x) < 0) return;
                p.px(x, y, u < 0.3 ? WHITE : u < 0.6 ? C[7] : C[6]);
                p.glow(x, y, 3, C[6], 0.35 * (1 - u));
            });
            double fl = 0.85 + 0.15 * lnoise(t, 0, 77, 6);
            p.glow(0, -16, 52, C[4], 0.5 * fl);
            p.glow(0, -12, 26, C[6], 0.34 * fl);
            for (var j = 0; j < GY; j++)
                for (var i = 0; i < GX * 2; i++)
                    if (grid[j * GX * 2 + i] == 3)
                    {
                        int sx = p.cellX(i - GX + 0.5, j - GY + 0.5) - p.ox, sy = p.cellY(i - GX + 0.5, j - GY + 0.5) - p.oy;
                        if (sx >= 0 && sy >= 0 && sx < p.w && sy < p.h) p.L[sy * p.w + sx] = 0;
                    }
        }
    }
}
