// Shared by the fire effects: flame tongues, licks, flame puffs that cool into smoke, embers and sparks, with their
// motion in closed form so looping effects can draw them from t alone and stay seamless. The tongue, lick, puff, smoke,
// ember and spark recipes are adapted from Sprite Fusion's open-source fire (https://www.spritefusion.com/pixel-art-vfx/fire),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// Ported so far: pnoise, noiseFor, looped, flicker, hotFirst, LAYERS, BIG_LAYERS, BACK_LAYERS, flameTongue, flameBlade,
// solid, soft, firePuff, lick, smokePuff, ember, spark, drift. Not yet: sparkAt, floorLight, simDraw, burn.
// port-of: src/fx/fire/_lib.js@f39107f588c1e887b29e7e7c798bb53b89626531
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    /// <summary>The effect's noise at the current frame: N(rate, seed, off), about `rate` wobbles a second.</summary>
    public delegate double FrameNoise(double rate, double seed = 0, double off = 0);

    /// <summary>Noise for a loop: N(tt, rate, seed, off), the same at tt and tt + D.</summary>
    public delegate double LoopNoise(double tt, double rate, double seed = 0, double off = 0);

    /// <summary>A particle for looped(): it lives `life` seconds (which may be longer than the loop).</summary>
    public class Looped
    {
        public double life;
    }

    public static class FireLib
    {
        /// <summary>Smooth value noise in [-1, 1] that repeats every `period` cells (a whole number).</summary>
        public static double pnoise(double x, double period, double seed = 0)
        {
            double i = Math.Floor(x), f = x - i, u = f * f * (3 - 2 * f);
            double a = rand(wrap(i, period), seed), b = rand(wrap(i + 1, period), seed);
            return (a + (b - a) * u) * 2 - 1;
        }

        /// <summary>Noise for a loop D seconds long (D = 0: plain noise for one-shots, no repeat).</summary>
        public static LoopNoise noiseFor(double D)
        {
            if (!truthy(D)) return (tt, rate, seed, off) => noise(tt * rate + off, seed);
            return (tt, rate, seed, off) =>
            {
                var P_ = Math.Max(1, round(rate * D));
                return pnoise((tt / D) * P_ + off, P_, seed);
            };
        }

        /// <summary>LoopNoise at time t, as JS's `N = (rate, seed = 0, off = 0) => NL(t, rate, seed, off)`.</summary>
        public static FrameNoise noiseAt(LoopNoise NL, double t) => (rate, seed, off) => NL(t, rate, seed, off);

        /// <summary>
        /// Seamless particles for a loop D seconds long: count particles, each born at its own phase and reborn every D.
        /// make(r, i) builds particle i from its own rng (the same every frame); draw(q, age, i) is called for every live copy.
        /// </summary>
        public static void looped<T>(double t, double D, int count, double seed, Func<Rng, int, T> make, Action<T, double, int> draw) where T : Looped
        {
            for (var i = 0; i < count; i++)
            {
                var r = rng(seed, i);
                var born = r.next() * D;
                var q = make(r, i);
                for (var age = wrap(t - born, D); age < q.life; age += D) draw(q, age, i);
            }
        }

        /// <summary>Hugo's flicker, 0.74 to 1: a slow breath and a fast crackle.</summary>
        public static double flicker(FrameNoise N, double s = 0) => 0.74 + 0.16 * N(7.3, 1 + s) + 0.1 * N(19, 2 + s);

        /// <summary>A fire ramp hot-first (H[0] white .. H[^1] smouldering) from a palette dark to bright, any length.</summary>
        public static int[] hotFirst(IReadOnlyList<int> F)
        {
            var o = new int[F.Count];
            for (var i = 0; i < o.Length; i++) o[i] = F[F.Count - 1 - i];
            return o;
        }

        /// <summary>Tongue layers [width share, height share, step of the hot-first ramp]: red rim, orange, yellow, white heart.</summary>
        public static readonly double[][] LAYERS = { new[] { 1, 1, 6.0 }, new[] { 0.76, 0.86, 4 }, new[] { 0.54, 0.68, 2 }, new[] { 0.3, 0.42, 0 } };

        /// <summary>Layers for big tongues: more orange and a smaller white heart.</summary>
        public static readonly double[][] BIG_LAYERS = { new[] { 1, 1, 6.0 }, new[] { 0.8, 0.9, 5 }, new[] { 0.62, 0.78, 4 }, new[] { 0.44, 0.6, 3 }, new[] { 0.26, 0.4, 1 }, new[] { 0.12, 0.22, 0 } };

        /// <summary>The same layers a step cooler, for flames further back.</summary>
        public static readonly double[][] BACK_LAYERS = { new[] { 1, 1, 7.0 }, new[] { 0.76, 0.86, 5 }, new[] { 0.54, 0.68, 3 }, new[] { 0.3, 0.42, 2 } };

        /// <summary>
        /// A flame tongue standing at (x, y), h tall, w its half-width at the base, its tip swept sx px sideways. N is the
        /// effect's noise at this frame, n seeds this tongue, H the hot-first ramp; jit: edge crackle (px), wob: tip wander (px).
        /// </summary>
        public static void flameTongue(Painter p, double x, double y, double h, double w, double sx, FrameNoise N, double n, IReadOnlyList<int> H, double[][] layers = null, double jit = 0.5, double wob = 1.1)
        {
            if (h < 1) return;
            foreach (var l in layers ?? LAYERS)
            {
                double lw = l[0], lh = l[1], L = h * lh;
                var c = H[(int)l[2]];
                for (double r = 0; r <= L; r++)
                {
                    var u = r / Math.Max(1, L);
                    var half = w * lw * Math.Pow(1 - u, 0.85) * Math.Min(1, (r + 1.5) / 3.5) + N(9, n, r * 0.45) * jit;
                    if (half < 0.3) continue;
                    double cx = x + sx * u * u * lh + N(4, n + 7, r * 0.2) * u * wob, Y = round(y - r);
                    for (double px = round(cx - half), x1 = round(cx + half); px <= x1; px++) p.px(px, Y, c);
                }
            }
        }

        /// <summary>
        /// The same tongue lying along any direction (ux, uy) from its root (x, y): jets, breath and comet tails. len long,
        /// w half-width at the root, bend: px the tip is swept sideways (to the left of the direction).
        /// </summary>
        public static void flameBlade(Painter p, double x, double y, double ux, double uy, double len, double w, double bend, FrameNoise N, double n, IReadOnlyList<int> H, double[][] layers = null, double jit = 0.5, double wob = 1.1)
        {
            if (len < 1) return;
            double nx = -uy, ny = ux;
            foreach (var l in layers ?? LAYERS)
            {
                double lw = l[0], lh = l[1], L = len * lh;
                var c = H[(int)l[2]];
                for (double r = 0; r <= L; r += 0.5)
                {
                    var u = r / Math.Max(1, L);
                    var half = w * lw * Math.Pow(1 - u, 0.85) * Math.Min(1, (r + 1.5) / 3.5) + N(9, n, r * 0.45) * jit;
                    if (half < 0.3) continue;
                    double off = bend * u * u * lh + N(4, n + 7, r * 0.2) * u * wob, cx = x + ux * r + nx * off, cy = y + uy * r + ny * off;
                    for (var q = -half; q <= half; q += 0.5) p.px(cx + nx * q, cy + ny * q, c);
                }
            }
        }

        /// <summary>A solid disc drawn straight in screen space (fast; a disc looks the same mirrored or turned).</summary>
        public static void solid(Painter p, double x, double y, double r, int c)
        {
            if (r < 0.6)
            {
                p.px(x, y, c);
                return;
            }
            double cx = p.toX(x, y), cy = p.toY(x, y), r2 = r * r;
            for (var sy = Math.Floor(cy - r); sy <= Math.Ceiling(cy + r); sy++)
            {
                double dy = sy + 0.5 - cy, s2 = r2 - dy * dy;
                if (s2 < 0) continue;
                var s = Math.Sqrt(s2);
                for (var sx = Math.Ceiling(cx - s - 0.5); sx <= Math.Floor(cx + s - 0.5); sx++) p.put((int)sx, (int)sy, c, 1);
            }
        }

        /// <summary>A translucent disc in screen space: smoke and haze.</summary>
        public static void soft(Painter p, double x, double y, double r, int c, double a)
        {
            if (a <= 0.004) return;
            if (r < 0.5)
            {
                p.blend(x, y, c, a);
                return;
            }
            double cx = p.toX(x, y), cy = p.toY(x, y), r2 = r * r;
            for (var sy = Math.Floor(cy - r); sy <= Math.Ceiling(cy + r); sy++)
            {
                double dy = sy + 0.5 - cy, s2 = r2 - dy * dy;
                if (s2 < 0) continue;
                var s = Math.Sqrt(s2);
                for (var sx = Math.Ceiling(cx - s - 0.5); sx <= Math.Floor(cx + s - 0.5); sx++) p.blendPx((int)sx, (int)sy, c, a);
            }
        }

        /// <summary>
        /// A ball of flame with life left k (1 new, 0 gone) cooling down the hot-first ramp H as it ages. frac (0..1) nudges
        /// how hot it starts; (tx, ty): which way its tongue points.
        /// </summary>
        public static void firePuff(Painter p, double x, double y, double k, double size, double frac, IReadOnlyList<int> H, double glowK = 0.18, double tx = 0, double ty = -1)
        {
            var age = 1 - k;
            var n = H.Count;
            var heat = Math.Min(0.999, Math.Pow(age, 0.62) + frac * 0.1);
            var idx = (int)Math.Min(n - 2, Math.Floor(heat * (n - 1)));
            var r = size * (0.55 + 0.45 * Math.Min(1, age * 7)) * (1 - age * 0.55);
            var c = H[idx];
            if (idx >= n - 2)
            {
                soft(p, x, y, r, c, Math.Min(1, k * 3) * 0.85);
                return;
            }
            solid(p, x, y, r, H[Math.Min(n - 1, idx + 2)]);
            if (r > 1.6 && ty > -0.99) solid(p, x + tx * r * 1.5, y + ty * r * 1.5, r * 0.3, H[Math.Min(n - 1, idx + 1)]);
            solid(p, x - r * 0.16, y - r * 0.22, r * 0.78, c);
            if (r > 1.6) solid(p, x + tx * r * 0.9, y + ty * r * 0.9, r * 0.42, c);
            if (idx <= 3 && r > 1.8) solid(p, x - r * 0.28, y - r * 0.34, r * 0.36, H[Math.Max(0, idx - 1)]);
            if (idx < 6) p.glow(x, y, r * 2.4 + 2, c, glowK * k);
        }

        /// <summary>A lick: a blob of flame torn off a tongue's tip, shrinking as it rises.</summary>
        public static void lick(Painter p, double x, double y, double k, double s, IReadOnlyList<int> H)
        {
            var r = s * (0.4 + 0.6 * k);
            solid(p, x, y, r + 0.6, k > 0.5 ? H[5] : H[6]);
            if (k > 0.35) solid(p, x, y - 0.3, r * 0.6, k > 0.7 ? H[2] : H[4]);
        }

        private static int rampAt(IReadOnlyList<int> r, double t) => r[(int)Math.Min(r.Count - 1, Math.Max(0, Math.Floor(t * r.Count)))];

        /// <summary>A puff of smoke with life left k: three soft discs, swelling and thinning. col tints it (0 for plain smoke).</summary>
        public static void smokePuff(Painter p, double x, double y, double k, double size, int col = 0, bool big = false, double aMul = 1)
        {
            var age = 1 - k;
            var r = size * (0.65 + Math.Min(1, age * 2.5) * 0.45 + age * (big ? 0.5 : 0.4));
            var a = Math.Min(1, age * 12) * Math.Min(1, k * 2.4) * (big ? 0.7 : 0.58) * aMul;
            var c = col != 0 ? mix(col, rampAt(SMOKE_RAMP, age), age) : rampAt(SMOKE_RAMP, age * 1.05);
            soft(p, x, y, r, c, a * 0.45);
            soft(p, x + r * 0.05, y + r * 0.06, r * 0.74, c, a * 0.62);
            if (age < 0.5) soft(p, x - r * 0.22, y - r * 0.3, r * 0.5, mix(c, WHITE, 0.12), a * 0.4 * (1 - age * 2));
        }

        /// <summary>An ember with life left k cooling through cols [hot, warm, cool, rim], flickering out near the end.</summary>
        public static void ember(Painter p, double x, double y, double k, double size, IReadOnlyList<int> cols, double ph)
        {
            if (k < 0.25 && Math.Sin(ph) < 0) return;
            var c = k > 0.6 ? cols[0] : k > 0.3 ? cols[1] : cols[2];
            if (size >= 2)
            {
                var rim = k > 0.45 ? cols[2] : cols[3];
                p.px(x - 1, y, rim);
                p.px(x + 1, y, rim);
                p.px(x, y - 1, rim);
                p.px(x, y + 1, rim);
                p.px(x, y, c);
                p.glow(x, y, 8, c, 0.4 * k);
                return;
            }
            p.px(x, y, c);
            if (size > 1.4) p.px(x, y + 1, cols[3]);
            p.glow(x, y, 3 + size, c, 0.35 * k);
        }

        /// <summary>A spark: a streak stretched along its velocity, a hot head and a cooler tail, and a point of light.</summary>
        public static void spark(Painter p, double x, double y, double vx, double vy, double k, IReadOnlyList<int> cols)
        {
            double sp = orOne(hypot(vx, vy)), ux = vx / sp, uy = vy / sp, len = Math.Min(9, 1 + sp * 0.022);
            var head = k > 0.6 ? cols[0] : k > 0.3 ? cols[1] : cols[2];
            p.line(x - ux * len, y - uy * len, x - ux * len * 0.4, y - uy * len * 0.4, k > 0.5 ? head : cols[cols.Count - 1]);
            p.line(x - ux * len * 0.45, y - uy * len * 0.45, x, y, head);
            p.glow(x, y, 3, head, 0.45 * k);
        }

        private static (double, double) along(double x, double v, double a, double k, double t)
        {
            if (k <= 0) return (x + v * t + 0.5 * a * t * t, v + a * t);
            double e = exp(-k * t), vt = a / k;
            return (x + vt * t + ((v - vt) * (1 - e)) / k, vt + (v - vt) * e);
        }

        /// <summary>
        /// Where a body is t seconds after launch from (x, y) at (vx, vy), under acceleration (ax, ay) px/s² and linear drag
        /// kx, ky (1/s): (x, y, vx, vy).
        /// </summary>
        public static (double x, double y, double vx, double vy) drift(double x, double y, double vx, double vy, double t, double ax, double ay, double kx, double ky)
        {
            var (X0, X1) = along(x, vx, ax, kx, t);
            var (Y0, Y1) = along(y, vy, ay, ky, t);
            return (X0, Y0, X1, Y1);
        }
    }
}
