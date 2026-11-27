// The faceted shading (a lit ridge, a bright face toward the light, a dark one away, a bright rim) follows
// Sprite Fusion's open-source ice crystals (https://www.spritefusion.com/pixel-art-vfx/ice), MIT License,
// Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/diamond-wipe.js@518680ebe5412e8684915bf2a5c7314ddc37a59e
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class DiamondWipe : Effect
    {
        public const string ID = "transitions/diamond-wipe";
        public static readonly Meta META = TransitionsLib.screenMeta(
            "Diamond wipe",
            "A wave of faceted diamonds swells across the screen, rims bright and ridges lit, cooling to black as they lock; then they rise as gems again and shrink away with glints.",
            new[] { "diamond", "lattice", "geometric", "wipe" },
            2.0,
            ("palette", PAL.arcane)
        );
        public override Meta meta => META;

        private const int W = TransitionsLib.W, H = TransitionsLib.H, S = 32;
        private const double HD = S / 2.0 + 1, GROW = 0.24, IN0 = 0.04, IN1 = 0.66, OUT0 = 1.05, OUT1 = 1.56;

        private struct Diamond { public double cx, cy, tin, tout, spin; public bool glint; }
        private static readonly ConcurrentDictionary<double, List<Diamond>> cache = new ConcurrentDictionary<double, List<Diamond>>();

        private static List<Diamond> lattice(double seed)
        {
            if (cache.TryGetValue(seed, out var list)) return list;
            list = new List<Diamond>();
            int rows = (int)Math.Ceiling(H / (S / 2.0)) + 1, cols = (int)Math.Ceiling((double)W / S) + 1;
            for (int j = -1; j <= rows; j++)
                for (int i = -1; i <= cols; i++)
                {
                    double cx = i * S + ((j & 1) != 0 ? S / 2.0 : 0), cy = (j * S) / 2.0;
                    if (cx + HD < 0 || cy + HD < 0 || cx - HD > W || cy - HD > H) continue;
                    double u = clamp((cx + 0.45 * cy) / (W + 0.45 * H)), jr = rand(i, j, seed);
                    list.Add(new Diamond
                    {
                        cx = cx,
                        cy = cy,
                        tin = IN0 + (IN1 - IN0) * clamp(u + (jr - 0.5) * 0.08),
                        tout = OUT0 + (OUT1 - OUT0) * clamp(u + (rand(i, j, seed + 1) - 0.5) * 0.08),
                        glint = jr < 0.3,
                        spin = rand(i, j, seed + 2) * 3,
                    });
                }
            cache[seed] = list;
            return list;
        }

        public override void draw(Painter p0, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            int ink = hex(o.str("color"));
            var p = TransitionsLib.clipTo(p0);
            var L = lattice(o.num("seed"));
            var glints = new List<(Diamond d, double u, double hd)>();
            int[][] FACE = {
                new[] { C[2], C[1], C[0] },
                new[] { C[1], C[0], C[0] },
                new[] { C[1], C[0], C[0] },
                new[] { C[0], C[0], ink },
            };
            foreach (var d in L)
            {
                double ki = (t - d.tin) / GROW, ko = (t - d.tout) / GROW;
                if (d.glint && ko > 0.7 && ko < 1.5) glints.Add((d, (ko - 0.7) / 0.8, 0));
                if (ki <= 0 || ko >= 1) continue;
                double hd = HD * (ko > 0 ? 1 - ease.inBack(ko, 2) : ease.outBack(Math.Min(1, ki), 2.2));
                double heat = ko > 0 ? smooth(0, 0.35, ko) : 1 - smooth(0.45, 1.25, ki);
                if (hd < 0.5) continue;
                bool settled = heat <= 0;
                int y0 = Math.Max(0, (int)Math.Floor(d.cy - hd)), y1 = Math.Min(H - 1, (int)Math.Ceiling(d.cy + hd));
                for (int y = y0; y <= y1; y++)
                {
                    double dy = y + 0.5 - d.cy, w = hd - Math.Abs(dy);
                    if (w <= 0) continue;
                    int x0 = Math.Max(0, (int)Math.Ceiling(d.cx - w - 0.5)), x1 = Math.Min(W - 1, (int)Math.Floor(d.cx + w - 0.5));
                    if (x1 < x0) continue;
                    if (settled)
                    {
                        TransitionsLib.rect(p0, x0, y, x1 - x0 + 1, 1, ink);
                        continue;
                    }
                    int st = heat > 0.66 ? 0 : heat > 0.33 ? 1 : 2;
                    for (int x = x0; x <= x1; x++)
                    {
                        double dx = x + 0.5 - d.cx, e = hd - Math.Abs(dx) - Math.Abs(dy);
                        int q = (dy < 0 ? 0 : 2) + (dx < 0 ? 0 : 1);
                        bool vr = dx > -1 && dx <= 0, hr = dy > -1 && dy <= 0;
                        int c;
                        if (e < 1)
                        {
                            int r = q == 0 ? (heat > 0.5 ? WHITE : C[6]) : q == 1 ? (heat > 0.5 ? C[6] : C[5]) : q == 2 ? (heat > 0.5 ? C[5] : C[4]) : (heat > 0.5 ? C[4] : C[3]);
                            c = heat > 0.15 ? r : ink;
                            if (heat > 0.15) p0.light(x, y, C[5], 0.4 * heat * (q == 0 ? 1 : 0.6));
                        }
                        else if (e < 2 && q == 0 && heat > 0.4) c = C[5];
                        else if ((vr || hr) && heat > 0.3)
                        {
                            bool tip = vr && dy < -hd + 4;
                            bool sheen = Math.Abs(((x + y - t * 260) % 90 + 90) % 90 - 45) < 3;
                            c = tip || (sheen && heat > 0.5) ? WHITE : vr && dy < 0 ? (heat > 0.6 ? C[6] : C[5]) : (heat > 0.6 ? C[3] : C[2]);
                        }
                        else c = heat > 0.15 ? FACE[q][st] : ink;
                        p0.px(x, y, c);
                    }
                }
                if (!settled) p.glow(d.cx, d.cy, hd + 6, C[4], 0.22 * heat);
                if (ki > 0.6 && ki < 1.8 && d.glint) glints.Add((d, (ki - 0.6) / 1.2, hd));
            }
            foreach (var (d, u, hd) in glints)
            {
                if (u <= 0 || u >= 1) continue;
                double y = hd != 0 ? d.cy - hd : d.cy;
                TransitionsLib.glint(p, d.cx, y, 9 * pow(sin(Math.PI * u), 0.7), d.spin + u * 1.5, C[6], C[5]);
            }
        }
    }
}
