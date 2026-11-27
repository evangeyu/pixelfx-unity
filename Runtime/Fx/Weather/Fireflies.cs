// The firefly (a wandering point that glows up and fades on its own rhythm, close ones drawn with a dark body,
// beating wings and a lantern that throws a big soft light, grass blades swaying underneath) is adapted from
// Sprite Fusion's open-source fireflies (https://www.spritefusion.com/pixel-art-vfx/fireflies), MIT License,
// Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/fireflies.js@25511900cc17f40531342253430ea82206f2db98
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class Fireflies : Effect
    {
        public const string ID = "weather/fireflies";

        private static readonly Meta META = new Meta
        {
            name = "Fireflies",
            desc = "Fireflies wander over a meadow at night, each glowing up and fading on its own rhythm, trailing light and lighting the grass tips beneath them.",
            tags = new[] { "weather", "fireflies", "night", "glow", "meadow", "nature", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 170 },
            duration = 12,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#2a3a10", "#5a7a1a", "#9ad02a", "#d6ff5a", "#f4ffb8", "#ffffff" },
                ["grass"] = new[] { "#070f0b", "#0c1a12", "#13281a", "#1d3a24", "#2b5232", "#3f6e40" },
                ["seed"] = 2.0,
            },
        };

        public override Meta meta => META;

        private const double D = 12;
        private static readonly double[] DEPTH_K = { 0.5, 0.8, 1 };
        private static readonly double[][] CROSS2 = { new double[] { 0, -2 }, new double[] { 0, 2 }, new double[] { -2, 0 }, new double[] { 2, 0 } };

        private static double cyc(double t, double n, double ph = 0) => (TAU * n * t) / D + ph;

        private sealed class Fly
        {
            public Func<double, (double x, double y)> pos;
            public int depth;
            public double glow;
        }

        // a firefly's path and glow, both whole cycles a loop. depth 0 far .. 2 near
        private static Fly fly(double S, int i, double t)
        {
            double R(double n) => rand(S, i, n);
            var depth = i < 14 ? 0 : i < 26 ? 1 : 2;
            var k = DEPTH_K[depth];
            double cx = -150 + R(1) * 300, cy = -16 - R(2) * (depth == 2 ? 70 : 130);
            double ax = (14 + R(3) * 26) * k, ay = (8 + R(4) * 14) * k, n1 = 1 + Math.Floor(R(5) * 2), n2 = 1 + Math.Floor(R(6) * 3);
            (double, double) pos(double tt) => (
                cx + ax * sin(cyc(tt, n1, R(7) * TAU)) + 10 * k * loopNoise(tt / D, 1.5, i * 3),
                cy + ay * sin(cyc(tt, n2, R(8) * TAU)) + 6 * k * loopNoise(tt / D, 1.5, i * 3 + 1));
            // its rhythm: a quick rise, a hold, a slow fade, dark; some flash twice
            double per = D / (3 + Math.Floor(R(9) * 4)), u = (((t / per + R(10)) % 1) + 1) % 1;
            var two = R(11) < 0.35;
            double pulse(double v) => v < 0.06 ? v / 0.06 : v < 0.14 ? 1 : v < 0.4 ? 1 - (v - 0.14) / 0.26 : 0;
            var glow = Math.Max(pulse(u), two ? pulse(u - 0.22) * 0.8 : 0);
            return new Fly { pos = tt => pos(tt), depth = depth, glow = glow };
        }

        private static List<Fly> flies(double S, double t)
        {
            var output = new List<Fly>(32);
            for (var i = 0; i < 32; i++) output.Add(fly(S, i, t));
            return output;
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            int[] C = fit(o.colors("palette"), 6), G = fit(o.colors("grass"), 6);
            // a cool night haze, so the sky's stars don't read as fireflies
            rows(p, META, -170, 9, (y, R) =>
            {
                var k = (y + 170) / 180;
                var c = mix(G[0], G[1], k);
                var a = (float)(0.48 + 0.14 * k);
                for (var i = 0; i < R.w; i++)
                {
                    R.c[i] = c;
                    R.a[i] = a;
                    R.b[i] = 1;
                }
            });
            var fl = flies(S, t);
            grass(q, t, S, G, C, fl, false);
            foreach (var f in fl)
                if (f.depth < 2) firefly(q, t, f, C);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            int[] C = fit(o.colors("palette"), 6), G = fit(o.colors("grass"), 6);
            var fl = flies(S, t);
            grass(q, t, S, G, C, fl, true);
            foreach (var f in fl)
                if (f.depth == 2) firefly(q, t, f, C);
        }

        private static void firefly(Painter q, double t, Fly f, int[] C)
        {
            var (x, y) = f.pos(t);
            double g = f.glow, X = round(x), Y = round(y);
            if (f.depth == 0)
            {
                if (g < 0.08) return;
                q.dot(X, Y, g > 0.6 ? C[4] : C[3], Math.Min(1, g * 1.6));
                q.glow(x, y, 6, C[2], 0.45 * g);
                return;
            }
            // a short trail of light where it has just been, while it's lit
            if (g > 0.3)
                for (var j = 1; j <= 4; j++)
                {
                    var (tx, ty) = f.pos(t - j * 0.05);
                    q.dot(tx, ty, C[2], (g - 0.3) * (1 - j / 5.0) * 1.3);
                }
            if (f.depth == 1)
            {
                q.px(X, Y, g > 0.5 ? C[5] : g > 0.15 ? C[3] : C[1]);
                if (g > 0.4) q.px(X, Y + 1, C[2]);
                q.glow(x, y, 9, C[2], 0.5 * g);
                q.glow(x, y, 3, C[4], 0.5 * g);
                return;
            }
            // a close one: a dark body, wings a blur above it, a lantern at its tail; a glint at the peak
            var nx = f.pos(t + 0.05).x;
            double dir = nx >= x ? 1 : -1, beat = Math.Floor(t * 30) % 2;
            q.px(X + dir, Y, C[0]);
            q.px(X + dir * 2, Y, C[0]);
            q.dot(X, Y - 1 - beat, mix(C[1], WHITE, 0.4), 0.7);
            q.dot(X + dir, Y - 1 - beat, mix(C[1], WHITE, 0.4), 0.7);
            q.px(X, Y, g > 0.3 ? C[5] : C[1]);
            q.px(X - dir, Y, g > 0.5 ? C[4] : g > 0.15 ? C[3] : C[1]);
            if (g > 0.6) q.px(X - dir, Y + 1, C[3]);
            if (g > 0.7)
                foreach (var dd in CROSS2) q.dot(X - dir + dd[0], Y + dd[1], C[3], (g - 0.7) * 3);
            q.glow(x, y, 28, C[2], 0.45 * g);
            q.glow(x, y, 10, C[4], 0.5 * g);
            q.glow(x, y, 4, C[5], 0.5 * g);
        }

        // the meadow: blades in two rows (the front row drawn over the low fireflies), swaying as the breeze rolls
        // across, a few seed heads; blade tips near a lit firefly catch its light
        private static void grass(Painter q, double t, double S, int[] G, int[] C, List<Fly> flies, bool front)
        {
            var lit = new List<double[]>();
            foreach (var f in flies)
                if (f.glow > 0.25 && f.depth > 0)
                {
                    var (fx, fy) = f.pos(t);
                    lit.Add(new[] { fx, fy, f.glow });
                }
            var n = front ? 150 : 230;
            for (var i = 0; i < n; i++)
            {
                double R(double k) => rand(S * 3 + (front ? 1 : 0), i, k);
                double x = -162 + (i + R(1)) * (324.0 / n), h = (front ? 4 : 5) + R(2) * (front ? 8 : 11) + (R(3) < 0.1 ? 6 : 0);
                double bse = (front ? 9 : 2) - R(4) * 3, sway = (1.2 + R(5)) * sin(cyc(t, 2, -x * 0.03) + R(6)) + 0.6 * sin(cyc(t, 5, x * 0.07));
                var tone = front ? 1 + (int)Math.Floor(R(7) * 3) : 1 + (int)Math.Floor(R(7) * 2);
                double tipLight = 0;
                foreach (var lt in lit)
                {
                    double fx = lt[0], fy = lt[1], g = lt[2], d = hypot(fx - (x + sway), fy - (bse - h));
                    if (d < 28) tipLight = Math.Max(tipLight, g * (1 - d / 28));
                }
                for (var r = 0; r < h; r++)
                {
                    var u = r / h;
                    var c = u > 0.8 && tipLight > 0.2 ? (tipLight > 0.55 && u > 0.9 ? C[3] : C[2]) : u > 0.7 ? G[Math.Min(5, tone + 1)] : G[tone];
                    q.px(x + sway * u * u, bse - r, c);
                }
                if (R(8) < 0.07)
                {
                    double sx = x + sway, sy = bse - h;
                    q.px(sx, sy - 1, tipLight > 0.2 ? C[3] : G[5]);
                    q.px(sx - 1, sy, G[4]);
                    q.px(sx + 1, sy, G[4]);
                }
            }
        }
    }
}
