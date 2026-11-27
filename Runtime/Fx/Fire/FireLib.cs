// Shared by the fire effects: flame tongues, licks, flame puffs that cool into smoke, embers and sparks, with their
// motion in closed form so looping effects can draw them from t alone and stay seamless. The tongue, lick, puff, smoke,
// ember and spark recipes are adapted from Sprite Fusion's open-source fire (https://www.spritefusion.com/pixel-art-vfx/fire),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// All of it is ported.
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

    /// <summary>
    /// burn()'s options: H (hot-first ramp), D (loop length), NL (noiseFor(D)), S (seed), height, x, y (the base), lean,
    /// rates per second (puffs and licks per tongue, smoke, embers), spread (how wide embers and smoke leave), glow (light
    /// strength), glowR, wind, smokeSize, smokeLife [min, max], mid(fl) (called after the tongues, before what flies off them).
    /// null means the JS default.
    /// </summary>
    public sealed class BurnOpts
    {
        public int[] H;
        public double D;
        public LoopNoise NL;
        public double S;
        public double height;
        public double? x, y, spread, glow, lean, smoke, puffs, licks, embers, glowR, wind, smokeSize;
        public double[] smokeLife;
        public Action<double> mid;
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
                    var half = w * lw * pow(1 - u, 0.85) * Math.Min(1, (r + 1.5) / 3.5) + N(9, n, r * 0.45) * jit;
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
                    var half = w * lw * pow(1 - u, 0.85) * Math.Min(1, (r + 1.5) / 3.5) + N(9, n, r * 0.45) * jit;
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
            var heat = Math.Min(0.999, pow(age, 0.62) + frac * 0.1);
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
            if (k < 0.25 && sin(ph) < 0) return;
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

        /// <summary>A spark's flight: falls, drags, and bounces off the floor at y = floor, losing speed each time.</summary>
        public static (double x, double y, double vx, double vy) sparkAt(double x, double y, double vx, double vy, double t, double floor = 0, double g = 427, double k = 2.2)
        {
            var s = (x, y, vx, vy);
            var left = t;
            for (var b = 0; b < 3; b++)
            {
                var e = drift(s.x, s.y, s.vx, s.vy, left, 0, g, k, k);
                if (e.y < floor || s.y >= floor) return e;
                double lo = 0, hi = left;
                for (var i = 0; i < 16; i++)
                {
                    var m = (lo + hi) / 2;
                    if (drift(s.x, s.y, s.vx, s.vy, m, 0, g, k, k).y < floor) lo = m;
                    else hi = m;
                }
                var c = drift(s.x, s.y, s.vx, s.vy, hi, 0, g, k, k);
                s = (c.x, floor - 0.25, c.vx * 0.7, -Math.Abs(c.vy) * 0.45);
                left -= hi;
            }
            var ee = drift(s.x, s.y, s.vx, s.vy, left, 0, g, k, k);
            return ee.y < floor ? ee : (ee.x, floor - 0.25, ee.vx, 0);
        }

        /// <summary>A pool of light on the floor: an ellipse of glow, k at its middle falling to 0 at its rim.</summary>
        public static void floorLight(Painter p, double x, double y, double rx, double ry, int c, double k)
        {
            if (k <= 0.004 || rx < 1 || ry < 0.5) return;
            p.shade(x - rx, y - ry, x + rx, y + ry, (px, py, out_) =>
            {
                double dx = (px - x) / rx, dy = (py - y) / ry, d = dx * dx + dy * dy;
                if (d >= 1) return 0;
                var f = 1 - Math.Sqrt(d);
                out_.l = c;
                out_.k = f * f * k;
                return 0;
            });
        }

        /// <summary>
        /// A core Particles system drawn with its flame puffs recoloured down the hot-first ramp H (the core draws them in its
        /// own fire colours): smoke and back particles, then the flames, then sparks and the rest on top. layer: "back",
        /// "front" or null for both.
        /// </summary>
        public static void simDraw(Painter p, Particles ps, IReadOnlyList<int> H, string layer = null)
        {
            var all = new List<Particle>(ps.list);
            var rest = new List<Particle>();
            var fire = new List<Particle>();
            foreach (var q in all) (q.k == P.FIRE ? fire : rest).Add(q);
            void puffs(bool back)
            {
                foreach (var q in fire)
                    if (q.delay <= 0 && ((q.flag & PF.BACK) != 0) == back) firePuff(p, q.x, q.y, q.life / q.max, q.size, q.seed % 1, H);
            }
            ps.list.Clear();
            ps.list.AddRange(rest);
            if (layer != "front")
            {
                ps.draw(p, "back");
                puffs(true);
            }
            if (layer != "back")
            {
                puffs(false);
                ps.draw(p, "front");
            }
            ps.list.Clear();
            ps.list.AddRange(all);
        }

        private static readonly int SMOKE1 = hex("#5b5566");

        private sealed class Tongue
        {
            public double dx, y, h, w, env, n;
            public bool back;
        }

        private sealed class PlumePuff : Looped
        {
            public double x, y, vx, vy, s;
        }

        private sealed class TipPuff : Looped
        {
            public int i;
            public double fire, sl, ox, oy, vx, vy, s, f;
            public bool smokes;
        }

        private sealed class Lick : Looped
        {
            public int i;
            public double vx, vy, s;
        }

        private sealed class Ember : Looped
        {
            public double x, y, vx, vy, s, a, b;
        }

        /// <summary>
        /// A fire for loops, drawn from t alone. Tongues T: [dx, dy, height share, half-width, back row (1/0)] from the base
        /// (o.x, o.y), back row first then outer to inner; licks torn off their tips, flame puffs that burn out into smoke, a
        /// smoke plume curling off with the draught, embers, and the fire's light. Wide tongues get BIG_LAYERS. Returns
        /// tip(i, tt) (x, y, height of tongue i at tt) and fl (this frame's flicker).
        /// </summary>
        public static (Func<int, double, (double x, double y, double h)> tip, double fl) burn(Painter p, double t, IReadOnlyList<double[]> T, BurnOpts o)
        {
            var H = o.H;
            double D = o.D, S = o.S, HC = o.height, X = o.x ?? 0, Y = o.y ?? 0, W = o.spread ?? 6, G = o.glow ?? 1;
            var NL = o.NL;
            var N = noiseAt(NL, t);
            double fla(double tt) => 0.74 + 0.16 * NL(tt, 7.3, S + 1) + 0.1 * NL(tt, 19, S + 2);
            var fl = fla(t);
            int SMOKE = mix(SMOKE1, H[6], 0.25), GLOW = mix(mix(H[3], H[4], 0.5), WHITE, 0.25);
            int[] EMB = { H[1], H[2], H[4], H[6] };
            var R = rng(S, 77);
            int count(double rate) => (int)round(rate * D);
            var TT = new Tongue[T.Count];
            for (var i = 0; i < T.Count; i++)
            {
                var row = T[i];
                var dx = row[0] + R.range(-0.3, 0.3);
                var h = 2 + HC * row[2] * R.range(0.92, 1.08);
                TT[i] = new Tongue { dx = dx, y = row[1], h = h, w = row[3] * R.range(0.92, 1.08), back = truthy(row[4]), env = row[2], n = (S * 7 + i) * 13 };
            }
            double lean(double tt) => NL(tt, 0.67, S + 90) * (o.lean ?? 0.1);
            double height(int i, double tt)
            {
                double h = TT[i].h, n = TT[i].n, leap = Math.Max(0, NL(tt, 2.6, n + 70) - 0.55) * 1.4;
                return (h + 0.25 * h * NL(tt, 3.3, n) + h * leap) * (0.9 + 0.1 * fla(tt));
            }
            double sweep(int i, double tt, double h) => NL(tt, 2.2, TT[i].n + 40) * (1 + h * 0.08) + lean(tt) * h * 0.9 - clamp(TT[i].dx * 0.3, -2.5, 2.5);
            (double x, double y, double h) tip(int i, double tt)
            {
                var h = height(i, tt);
                return (X + TT[i].dx + sweep(i, tt, h) * 0.85, Y + TT[i].y - h * 0.88 + 3, h);
            }
            void tongueAt(int i)
            {
                var q = TT[i];
                var h = height(i, t);
                flameTongue(p, X + q.dx, Y + q.y, h, q.w, sweep(i, t, h), N, q.n, H, q.back ? BACK_LAYERS : q.w > 2.2 ? BIG_LAYERS : LAYERS, 0.5, 1.1 + h * 0.04);
            }

            // the plume: each puff keeps the sway the plume had when it left, so the wiggle climbs it
            var sl0 = o.smokeLife != null ? o.smokeLife[0] : 1.6;
            var sl1 = o.smokeLife != null ? o.smokeLife[1] : 2.6;
            looped(t, D, count(o.smoke ?? 12), S + 300, (r, j) =>
            {
                var q = new PlumePuff { x = r.range(-W, W) * 0.7, y = -HC * 0.8 - r.range(0, 6), vx = r.range(-2, 2), vy = -r.range(10, 17) };
                q.life = r.range(sl0, sl1);
                q.s = r.range(0.7, 1.1) * (o.smokeSize ?? 3);
                return q;
            }, (q, age, j) =>
            {
                var (x, y, _, _) = drift(q.x, q.y, q.vx, q.vy, age, o.wind ?? 3, -20, 1.6, 1);
                smokePuff(p, X + x + NL(t - age, 0.8, S + 60) * (1.5 + 2.5 * age), Y + y, 1 - age / q.life, q.s, SMOKE);
            });
            // flame puffs shed from the tips
            var puffs = new List<(double x, double y, double k, double s, double f)>();
            looped(t, D, TT.Length * count(o.puffs ?? 8), S + 200, (r, j) =>
            {
                var i = j % TT.Length;
                var fire = r.range(0.14, 0.3);
                var smokes = r.chance(0.45);
                var q = new TipPuff { i = i, fire = fire, smokes = smokes, sl = r.range(0.8, 1.4), ox = r.range(-1, 1), oy = r.range(0, 4), vx = r.range(-4, 4), vy = -r.range(15, 30) };
                q.s = r.range(0.8, 1.6) * (0.8 + 0.6 * TT[i].env);
                q.f = r.next();
                q.life = fire + (smokes ? 1.4 : 0);
                return q;
            }, (q, age, j) =>
            {
                var (tx, ty, _) = tip(q.i, t - age);
                var (x, y, vx, vy) = drift(tx + q.ox, ty + q.oy, q.vx, q.vy, Math.Min(age, q.fire), 0, -95, 5, 3.2);
                if (age < q.fire)
                {
                    puffs.Add((x, y, 1 - age / q.fire, q.s, q.f));
                    return;
                }
                if (age - q.fire > q.sl) return;
                var (sx, sy, _, _) = drift(x, y, vx * 0.6, vy * 0.6 - 6, age - q.fire, o.wind ?? 3, -16, 1.6, 1.2);
                smokePuff(p, sx, sy, 1 - (age - q.fire) / q.sl, q.s * 0.7, 0);
            });
            for (var i = 0; i < TT.Length; i++)
                if (TT[i].back) tongueAt(i);
            for (var i = 0; i < TT.Length; i++)
                if (!TT[i].back) tongueAt(i);
            o.mid?.Invoke(fl);
            // licks torn off the tips, rising and shrinking
            looped(t, D, TT.Length * count(o.licks ?? 4), S + 220, (r, j) =>
            {
                var q = new Lick { i = j % TT.Length, vx = r.range(-3, 3), vy = -r.range(12, 22) };
                q.s = r.range(0.9, 1.6) * (0.8 + 0.5 * TT[j % TT.Length].env);
                q.life = 0.26;
                return q;
            }, (q, age, j) =>
            {
                var (tx, ty, _) = tip(q.i, t - age);
                lick(p, tx + q.vx * age, ty - 2 + q.vy * age, 1 - age / q.life, q.s, H);
            });
            foreach (var (x, y, k, s, f) in puffs) firePuff(p, x, y, k, s, f, H);
            // embers carried up by the heat, wandering and cooling
            looped(t, D, count(o.embers ?? 8), S + 500, (r, j) =>
            {
                var q = new Ember { x = r.range(-W, W), y = -r.range(HC * 0.3, HC * 0.8), vx = r.range(-15, 15), vy = -r.range(25, 60) };
                q.life = r.range(1.1, 2.4);
                q.s = r.chance(0.15) ? 2 : r.range(1, 1.6);
                q.a = r.range(0, 6.3);
                q.b = r.range(0, 6.3);
                return q;
            }, (q, age, j) =>
            {
                var (x, y, _, _) = drift(q.x, q.y, q.vx, q.vy, age, 0, -30, 1.6, 1.6);
                ember(p, X + x + 7 * (sin(age * 2.3 + q.a) - sin(q.a)), Y + y + 2 * (sin(age * 3 + q.b) - sin(q.b)), 1 - age / q.life, q.s, EMB, age * 40 + q.a);
            });
            // light: a broad warm wash, lights on the flames, a hot heart at the base
            if (G > 0)
            {
                double R1 = o.glowR ?? 46, lx = X + lean(t) * 12;
                p.glow(lx, Y - HC * 0.35, R1 * 1.5, GLOW, 0.22 * fl * G);
                p.glow(lx, Y - HC * 0.75, R1, GLOW, 0.34 * fl * G);
                p.glow(X, Y - HC * 0.2, R1 * 0.32, H[2], 0.2 * fl * G);
                p.glow(X, Y - 2, 8, H[0], 0.14 * fl * G);
            }
            return (tip, fl);
        }
    }
}
