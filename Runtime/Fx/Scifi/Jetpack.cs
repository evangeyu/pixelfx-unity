// The exhaust (flame puffs cooling down the fire ramp into smoke, a warm light over the smoke) follows Sprite
// Fusion's open-source fire (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License,
// Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/scifi/jetpack.js@922e0d1df966cbb7758a494d6c11cda60c9b4c7b
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Jetpack : Effect
    {
        public const string ID = "scifi/jetpack";

        private static readonly Meta META = new Meta
        {
            name = "Jetpack",
            desc = "Twin thrusters fire straight down: white-hot cores with shock diamonds inside ragged flames, puffs that cool into smoke billowing below, lit by the fire.",
            tags = new[] { "scifi", "jetpack", "thrust", "rocket", "fire", "smoke", "flight", "loop" },
            size = new double[] { 96, 116 },
            origin = new double[] { 48, 30 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#2a0e12", "#5c1818", "#a02818", "#e0501a", "#ff8a2a", "#ffc23d", "#fff3a6", "#ffffff" },
                ["metal"] = new[] { "#0e0d14", "#1e1c27", "#312e3e", "#4b4759", "#6f6a82", "#9d98b0" },
                ["length"] = 26.0,
                ["seed"] = 30.0,
            },
        };

        public override Meta meta => META;

        private const double D = 2, GAP = 8;
        private const int FR = 30;
        [ThreadStatic] private static Dictionary<string, Ghosts> _cache;
        private static Dictionary<string, Ghosts> cache => _cache ??= new Dictionary<string, Ghosts>();

        private static Ghosts ghosts(double seed, int[] F, double L)
        {
            string key = $"{seed}:{string.Join(",", F)}:{L}:{Rng.traceOn}";
            if (cache.TryGetValue(key, out var g)) return g;
            var rn = new Rng(seed);
            g = new Ghosts(D, sparks: new[] { WHITE, F[6], F[5], F[4] }, box: new double[] { -46, -28, 46, 84 });
            foreach (var s in new[] { -1, 1 })
            {
                for (var i = 0; i < 26; i++) g.add(rn.range(0, D), P.FIRE, s * GAP + rn.range(-1.5, 1.5), L * rn.range(0.55, 0.85), rn.range(-10, 10), rn.range(70, 130), rn.range(0.22, 0.4), 0, rn.range(2.2, 3.4), PF.SMOKES | (rn.chance(0.5) ? PF.BIG : 0));
                for (var i = 0; i < 10; i++) g.add(rn.range(0, D), P.SMOKE, s * GAP + rn.range(-3, 3), L + rn.range(2, 8), s * rn.range(0, 14), rn.range(40, 80), rn.range(1.1, 1.6), 0, rn.range(3, 5), PF.BIG);
                for (var i = 0; i < 10; i++) g.add(rn.range(0, D), P.SPARK, s * GAP + rn.range(-1, 1), L * rn.range(0.3, 0.7), s * rn.range(-40, 60), rn.range(80, 200), rn.range(0.2, 0.45));
                for (var i = 0; i < 5; i++) g.add(rn.range(0, D), P.EMBER, s * GAP + rn.range(-2, 2), L * rn.range(0.6, 1), s * rn.range(10, 40), rn.range(20, 60), rn.range(0.6, 1.1), F[4], rn.range(0.8, 1.6));
            }
            cache[key] = g;
            return g;
        }

        private static void pack(Painter p, int[] H, int[] F, int dy)
        {
            foreach (var s in new[] { -1, 1 })
            {
                double cx = s * GAP;
                p.shade(cx - 5, -24 + dy, cx + 5, -3 + dy, (x, y, @out) =>
                {
                    double u = (x - cx) / 4.5, top = -19 + dy, v = y < top ? (y - top) / 4.5 : 0;
                    if (u * u + v * v > 1) return 0;
                    double l = -u * 0.8 - v * 0.6;
                    @out.c = u * u + v * v > 0.78 ? H[0] : Math.Abs(y - (-12 + dy)) < 0.6 ? H[1] : l > 0.55 ? H[5] : l > 0.15 ? H[4] : l > -0.35 ? H[3] : H[2];
                    return 0;
                });
                for (var y = -3; y <= 0; y++)
                {
                    double w = 2 + (y + 3) * 0.7;
                    for (var x = (int)Math.Floor(cx - w); x <= Math.Ceiling(cx + w); x++)
                    {
                        bool inner = Math.Abs(x + 0.5 - cx) < w - 1.2 && y >= -1;
                        p.px(x, y + dy, inner ? (y == 0 ? F[6] : F[4]) : Math.Abs(x + 0.5 - cx) > w - 0.6 ? H[0] : x < cx ? H[3] : H[1]);
                    }
                }
            }
            for (var y = -20; y <= -6; y++) { p.px(-1, y + dy, H[1]); p.px(0, y + dy, H[2]); p.px(1, y + dy, H[0]); }
            p.px(0, -16 + dy, F[5]);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 8);
            var H = fit(o.colors("metal"), 6);
            double length = o.num("length", 26), S = o.num("seed", 30);
            double ph = t / D;
            int f = ((int)Math.Floor(t * FR)) % (int)round(D * FR);
            int dy = roundi(sin(TAU * 12 * ph) * 0.6);
            var g = ghosts(S, F, length).at(t);
            g.draw(p, "back");
            foreach (var s in new[] { -1, 1 })
            {
                double cx = s * GAP + (rand(S, f, s) < 0.15 ? s * 0.5 : 0);
                double L = length * (0.92 + 0.08 * sin(TAU * 7 * ph + s) + 0.06 * (rand(S, f, s, 1) - 0.5));
                p.shade(cx - 7, dy, cx + 7, dy + L + 4, (x, y, @out) =>
                {
                    double v = (y - dy) / L, w = lerp(3.4, 0.6, v) + 1.4 * sin(v * PI) * (v < 1 ? 1 : 0);
                    double n = tileFbm((x - cx) / 3 + s * 5, (y - dy) / 4 - ph * 20, 0, 10, S + (s > 0 ? 9 : 0), 2), q = Math.Abs(x - cx) / w + n * 0.45;
                    if (v > 1.15 || q > 1.2) return 0;
                    double heat = (1 - v) * 1.15 - q * 0.9 + n * 0.25;
                    if (q > 0.95)
                    {
                        @out.c = heat > 0.2 ? F[3] : F[2];
                        if (heat < -0.3) @out.a = 0.5;
                        return 0;
                    }
                    @out.c = heat > 0.82 ? WHITE : heat > 0.62 ? F[6] : heat > 0.42 ? F[5] : heat > 0.22 ? F[4] : heat > 0.02 ? F[3] : F[2];
                    return 0;
                });
                for (var i = 0; i < 3; i++)
                {
                    int y = roundi(dy + 5 + i * 6.5 + sin(TAU * 4 * ph + i) * 0.5), r = roundi(2.2 - i * 0.45 + 0.4 * sin(TAU * 8 * ph + i * 2));
                    if (y > dy + L * 0.75 || r < 1) break;
                    for (var yy = -r; yy <= r; yy++)
                        for (var xx = -r; xx <= r; xx++)
                        {
                            int d = Math.Abs(xx) + Math.Abs(yy);
                            if (d <= r) p.px(cx + xx, y + yy, d < r ? WHITE : i == 0 ? F[6] : F[5]);
                        }
                    p.glow(cx, y, 6, F[6], 0.35);
                }
                p.glow(cx, dy + 2, 9, WHITE, 0.45);
                p.glow(cx, dy + L * 0.45, L * 0.8, F[4], 0.35);
            }
            pack(p, H, F, dy);
            g.draw(p, "front");
            p.glow(0, length + 14, 34, F[4], 0.16);
            p.glow(0, length * 0.4, 30, F[5], 0.18);
        }
    }
}
