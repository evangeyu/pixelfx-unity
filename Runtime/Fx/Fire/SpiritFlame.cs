// The layered tongue, its noise-torn edges and the shed puffs are adapted from Sprite Fusion's open-source fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/spirit-flame.js@1142e5c6e108414e8367ccf6433249bf2db22149
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class SpiritFlame : Effect
    {
        public const string ID = "fire/spirit-flame";

        private static readonly Meta META = new Meta
        {
            name = "Spirit flame",
            desc = "A cold blue-teal ghost fire floating in the air: a bright rim round a hollow dark heart, a wave climbing its wispy tail, curls breaking off, cold sparks rising.",
            tags = new[] { "fire", "spirit", "ghost", "magic", "cold", "ambient", "loop" },
            size = new double[] { 80, 124 },
            origin = new double[] { 40, 94 },
            duration = 3,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#040a16", "#08203a", "#0b3a52", "#0f5e6e", "#16908e", "#2cc4b4", "#7ef0dc", "#c8fff2", "#ffffff" },
                ["seed"] = 7.0,
            },
        };

        public override Meta meta => META;

        private static readonly double D = META.duration;
        private static readonly LoopNoise NL = noiseFor(D);
        // inverted layers: the rim burns brightest, a teal band inside it, a dark hollow heart, a pale core low down
        private static readonly double[][] GHOST = { new[] { 1, 1, 1.0 }, new[] { 0.8, 0.92, 3 }, new[] { 0.6, 0.78, 6 }, new[] { 0.3, 0.42, 2 }, new[] { 0.14, 0.22, 0 } };
        private static readonly double[] SIDES = { 0, 1 };
        private static readonly double[] ALONG = { 0.2, 0.45, 0.7 };

        // a tongue whose centre line carries a wave climbing it: drawn row by row in layers like a fire tongue
        private static void ghostTongue(Painter p, double x, double y, double h, double w, Func<double, double, double> centre, FrameNoise N, double n, IReadOnlyList<int> H, double[][] layers, double jit = 0.5)
        {
            foreach (var layer in layers)
            {
                double lw = layer[0], lh = layer[1];
                double L = h * lh;
                var c = H[(int)layer[2]];
                for (double r = 0; r <= L; r++)
                {
                    double u = r / Math.Max(1, L), v = r / h;
                    // a teardrop: round at the bottom, swelling, then drawn out thin
                    var half = w * lw * pow(1 - u, 0.75) * Math.Min(1, (r + 1.5) / 4) + N(6, n, r * 0.4) * jit * u;
                    if (half < 0.3) continue;
                    double cx = x + centre(v, r), Y = round(y - r);
                    for (double px = round(cx - half), x1 = round(cx + half); px <= x1; px++) p.px(px, Y, c);
                }
            }
        }

        private sealed class Curl : Looped
        {
            public double x, y, vx, vy, s, a, w;
        }

        private sealed class ColdSpark : Looped
        {
            public double x, y, vx, vy, a;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            var H = hotFirst(F);
            double S = o.num("seed"), ph = t / D;
            var N = noiseAt(NL, t);
            var COLD = mix(H[3], WHITE, 0.15);
            var bob = sin(ph * TAU) * 1.5;
            // the wave: it climbs the flame twice a loop, growing toward the tip, and the whole flame leans with a slow drift
            var lean = N(0.67, S + 2) * 3;
            double wave(double v, double r, double k = 0) => (sin(r * 0.24 - ph * TAU * 2 + k) * 2.2 + sin(r * 0.11 - ph * TAU + k * 0.5) * 3.2) * v * v + lean * v * v;
            double H0 = 44 * (0.92 + 0.08 * N(1.3, S + 3)), y0 = bob;

            // the glow it casts, cold and slow
            var br = 0.9 + 0.1 * N(2, S + 4);
            p.glow(0, y0 - 16, 60, COLD, 0.36 * br);
            p.glow(wave(0.5, 20) * 0.5, y0 - 20, 26, H[2], 0.2 * br);
            // curls breaking off the tips and drifting up, thinning out
            looped(t, D, 40, S + 300, (r, i) =>
            {
                var q = new Curl { x = r.range(-4, 4), y = -H0 * r.range(0.55, 0.95), vx = r.range(-7, 7), vy = -r.range(10, 22) };
                q.life = r.range(1, 1.9);
                q.s = r.range(1.4, 2.8);
                q.a = r.range(0, TAU);
                q.w = r.range(2, 3.5);
                return q;
            }, (q, age, i) =>
            {
                var (x, y, _, _) = drift(q.x + wave(0.9, 26, 0) * 0.5, q.y + y0, q.vx, q.vy, age, 0, -6, 1.2, 0.6);
                var k = 1 - age / q.life;
                double cx = x + sin(age * q.w + q.a) * 3 * (age + 0.2), a = Math.Min(1, age * 5) * k;
                soft(p, cx, y, q.s * (0.8 + age * 0.8), H[4], 0.35 * a);
                soft(p, cx - 0.4, y - 0.6, q.s * 0.5 * (0.8 + age * 0.5), H[2], 0.4 * a * k);
                p.glow(cx, y, 6, H[3], 0.15 * a);
            });
            // side wisps that flicker out and curl, now long, now gone, then the body
            double wl = Math.Max(0, 0.25 + 0.55 * N(1.7, S + 6)), wr = Math.Max(0, 0.25 + 0.55 * N(1.7, S + 7));
            if (wl > 0.12) ghostTongue(p, -4, y0 - 4, H0 * wl, 2.4, (v, r) => wave(v, r, 2.1) - 6 * v * v + 3 * sin(v * 5 - ph * TAU * 2) * v, N, S * 11 + 1, H, GHOST);
            if (wr > 0.12) ghostTongue(p, 4.2, y0 - 4, H0 * wr, 2.4, (v, r) => wave(v, r, -1.8) + 6 * v * v - 3 * sin(v * 5 - ph * TAU * 2 + 1) * v, N, S * 11 + 2, H, GHOST);
            ghostTongue(p, 0, y0, H0, 8.6, (v, r) => wave(v, r), N, S * 11, H, GHOST, 0.6);
            // bright strands drifting up through the hollow heart
            foreach (var k in SIDES)
                for (double r = 4; r < H0 * 0.72; r++)
                {
                    double v = r / H0, x = wave(v, r) + sin(r * 0.35 - ph * TAU * 3 + k * Math.PI) * 2.2 * (1 - v);
                    var on = sin(r * 0.2 - ph * TAU * 4 + k * 2) > 0.2;
                    if (on) p.px(x, y0 - r, k != 0 ? H[2] : H[1]);
                }
            // light along the body
            foreach (var v in ALONG) p.glow(wave(v, H0 * v), y0 - H0 * v, 12, H[2], 0.16 * br);
            // the pale heart breathing low in the flame
            p.glow(0, y0 - 4, 9, H[1], 0.22 + 0.06 * N(3, S + 5));
            // cold sparks rising off it, twinkling
            looped(t, D, 34, S + 400, (r, i) =>
            {
                var q = new ColdSpark { x = r.range(-7, 7), y = -r.range(4, 28), vx = r.range(-12, 12), vy = -r.range(14, 34) };
                q.life = r.range(0.9, 1.8);
                q.a = r.range(0, TAU);
                return q;
            }, (q, age, i) =>
            {
                var (x, y, _, _) = drift(q.x, q.y + y0, q.vx, q.vy, age, 0, -10, 1.2, 1.2);
                double k = 1 - age / q.life, tw = 0.5 + 0.5 * sin(age * 14 + q.a);
                var sx = x + sin(age * 3 + q.a) * 3;
                if (k * (0.4 + 0.6 * tw) < 0.2) return;
                p.px(sx, y, tw > 0.7 && k > 0.5 ? H[0] : k > 0.5 ? H[1] : H[3]);
                if (tw > 0.85 && k > 0.6)
                {
                    p.px(sx - 1, y, H[3]);
                    p.px(sx + 1, y, H[3]);
                    p.px(sx, y - 1, H[3]);
                    p.px(sx, y + 1, H[3]);
                }
                p.glow(sx, y, 4, H[2], 0.3 * k);
            });
        }
    }
}
