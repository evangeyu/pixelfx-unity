// Shared by the melee effects: swings on a tilted circle (the smear, its dotted trace), floor cracks, rocks.
// The crescent and trace recipe is adapted from Sprite Fusion's open-source slash
// (https://www.spritefusion.com/pixel-art-vfx/slash), MIT License, Copyright (c) 2026 Hugo Duprez.
// All of it is ported.
// port-of: src/fx/melee/_lib.js@29f91783deeaf07635202ce2005fc3bee644cefb
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    /// <summary>
    /// A swing: a circle of radius R around (cx, cy), squashed to sy across its plane (1 stands up facing us, 0.16 lies on the
    /// floor) and turned by rot, swept from angle a0 in direction dir (+1 turns clockwise on screen). k lifts the band into a
    /// shallow cone. Positions along it are u, radians from a0 in the swing's direction.
    /// </summary>
    public sealed class Swing
    {
        public double cx, cy, R = 30, sy = 1, rot, a0, dir = 1, k, span;

        // a slash (slash()): when it starts, how long the head sweeps, holds and the tail follows, the band's width, its
        // colors dark to bright, how hot its inner edge runs (null: 0), lens: a thick lens-shaped band instead of a crescent
        public double t0, sweep, hold, trail, W;
        public double? hot;
        public bool lens;
        public int[] ramp;

        /// <summary>{ ...this } (then set what changes).</summary>
        public Swing copy() => (Swing)MemberwiseClone();
    }

    /// <summary>smear()'s shader: fn(u along the swing, r its plane radius, out, a the in-plane angle) returns a color or 0.</summary>
    public delegate int SmearFn(double u, double r, ShadeOut o, double a);

    public static class MeleeLib
    {
        /// <summary>The screen point at plane radius r, u radians along the swing.</summary>
        public static (double x, double y) onSwing(Swing s, double r, double u)
        {
            double a = s.a0 + s.dir * u, lx = cos(a) * r, ly = sin(a) * r * s.sy - s.k * (s.R - r), c = cos(s.rot), n = sin(s.rot);
            return (s.cx + lx * c - ly * n, s.cy + lx * n + ly * c);
        }

        /// <summary>
        /// A swing in the picture plane passing through (x, y) heading at angle th: radius R, turning dir, `span` long, with
        /// `at` of it done when it gets there. extra sets anything else on it (JS: { ..., ...extra }).
        /// </summary>
        public static Swing through(double x, double y, double th, double dir, double R, double span, double at = 0.55, Action<Swing> extra = null)
        {
            var a = th - (dir * Math.PI) / 2;
            var s = new Swing { cx = x - cos(a) * R, cy = y - sin(a) * R, R = R, sy = 1, rot = 0, a0 = a - dir * span * at, dir = dir, span = span };
            extra?.Invoke(s);
            return s;
        }

        /// <summary>Where the edge is u along the swing, which way it's moving (unit dx, dy) and its in-plane angle.</summary>
        public static (double x, double y, double dx, double dy, double a) travel(Swing s, double u)
        {
            var (x0, y0) = onSwing(s, s.R, u);
            var (x1, y1) = onSwing(s, s.R, u + 0.01);
            var l = orOne(hypot(x1 - x0, y1 - y0));
            return (x0, y0, (x1 - x0) / l, (y1 - y0) / l, s.a0 + s.dir * u);
        }

        /// <summary>The plane radius and angle under a screen point (inverts onSwing, cone included).</summary>
        public static (double r, double a) plane(Swing s, double x, double y)
        {
            double c = cos(s.rot), n = sin(s.rot), dx = x - s.cx, dy = y - s.cy, lx = dx * c + dy * n, ly = -dx * n + dy * c;
            if (!truthy(s.k)) return (hypot(lx, ly / s.sy), Math.Atan2(ly / s.sy, lx));
            double m = ly + s.k * s.R, A = s.sy * s.sy - s.k * s.k, B = 2 * m * s.k, Cc = lx * lx * s.sy * s.sy + m * m;
            var r = (-B + Math.Sqrt(B * B + 4 * A * Cc)) / (2 * A);
            return (r, Math.Atan2((m - s.k * r) / s.sy, lx));
        }

        /// <summary>
        /// Shade a swing's band from u0 to u1 (at most a full turn), plane radius R + pad down to R - wMax - 1. half: 0 the
        /// whole band, -1 only the far half (behind a character), 1 only the near half.
        /// </summary>
        public static void smear(Painter p, Swing s, double u0, double u1, double wMax, SmearFn fn, int half = 0, double pad = 1)
        {
            if (u1 - u0 < 0.005) return;
            double c = cos(s.rot), n = sin(s.rot), A = s.R + pad + 1, Bn = A * s.sy + s.k * (wMax + 2);
            double hx = hypot(A * c, Bn * n) + 1, hy = hypot(A * n, Bn * c) + 1, rIn = s.R - wMax - 1;
            // each half only needs its side of the centre (plus what the tilt and the cone lift can reach across)
            double over = Math.Abs(n) * A + s.k * (wMax + 2) + 2, y0 = half > 0 ? s.cy - over : s.cy - hy, y1 = half < 0 ? s.cy + over : s.cy + hy;
            p.shade(s.cx - hx, y0, s.cx + hx, y1, (x, y, out_) =>
            {
                var (r, a) = plane(s, x, y);
                if (r > s.R + pad || r < rIn) return 0;
                if (half != 0 && (sin(a) < 0 ? -1 : 1) != half) return 0;
                var u = (s.dir * (a - s.a0)) % TAU;
                if (u < 0) u += TAU;
                while (u < u0) u += TAU;
                if (u > u1) return 0;
                return fn(u, r, out_, a);
            });
        }

        /// <summary>Dots along a swing at plane radius r from u0 to u1, every `step` px, color c(u), alpha a(u) (a dotted trace).</summary>
        public static void trace(Painter p, Swing s, double r, double u0, double u1, Ink c, Amount a, int half = 0, double step = 0.6)
        {
            var du = step / Math.Max(4, r);
            for (var u = u0; u <= u1; u += du)
            {
                var g = s.a0 + s.dir * u;
                if (half != 0 && (sin(g) < 0 ? -1 : 1) != half) continue;
                var (x, y) = onSwing(s, r, u);
                var k = a.At(u);
                if (k > 0) p.dot(x, y, c.At(u), k);
            }
        }

        /// <summary>Glow riding a swing from u0 to u1 (light along the arc), k a number or a function of u.</summary>
        public static void glowAlong(Painter p, Swing s, double r, double u0, double u1, double rad, int c, Amount k, int half = 0, double step = 0.35)
        {
            for (var u = u0; u <= u1; u += step)
            {
                var g = s.a0 + s.dir * u;
                if (half != 0 && (sin(g) < 0 ? -1 : 1) != half) continue;
                var (x, y) = onSwing(s, r, u);
                var kk = k.At(u);
                if (kk > 0.004) p.glow(x, y, rad, c, kk);
            }
        }

        /// <summary>
        /// A slash at time t: its head races along the swing (ease out), holds, then its tail follows and the band thins,
        /// leaving a dotted trace. A crescent band (thick in the middle, pointed at both ends), its inner edge hot, cooling down
        /// s.ramp as it ages; s.lens makes it a lens (fat, blunt ends) for heavier blows. half as for smear().
        /// </summary>
        public static void slash(Painter p, Swing s, double t, int half = 0)
        {
            var u = t - s.t0;
            if (u < 0) return;
            var R = s.ramp;
            var n = R.Length;
            double life = s.sweep + s.hold + s.trail, hot = s.hot ?? 0;
            double head = ease.outExpo(clamp(u / s.sweep)), tail = smooth(s.sweep + s.hold, life, u), age = clamp(u / life);
            double U = s.span * head, T = s.span * tail, W = s.W * (1 - tail * 0.55);
            if (tail < 1 && U - T > 0.01)
            {
                smear(p, s, T, U, W, (uu, r, out_, a) =>
                {
                    double v = (uu - T) / (U - T), w = W * pow(sin(Math.PI * pow(v, s.lens ? 1 : 2.2)), s.lens ? 0.75 : 0.6);
                    if (w < 0.35) return 0;
                    var q = (s.R - r) / w;
                    if (q < 0 || q > 1) return 0;
                    var ci = (q < 0.22 && age < 0.5) || q < hot * 0.7 ? 0 : round(q * (n - 1) * 0.75 + age * 2.4 - v * 0.8 + 0.4 - hot * 3);
                    out_.c = R[n - 1 - (int)clamp(ci, 0, n - 1)];
                    out_.a = Math.Min(1, v / (s.lens ? 0.1 : 0.4));
                    return 0;
                }, half);
                glowAlong(p, s, s.R - W * 0.4, T, U, 5 + W, R[n - 3], alphaFn(uu => (0.22 + hot * 0.3) * (1 - age) * ((uu - T) / (U - T))), half, 0.3);
            }
            var th = 0.7 * (1 - clamp((u - s.sweep - s.hold) / (s.trail + 0.2)));
            if (tail > 0.02 && th > 0) trace(p, s, s.R - 0.5, 0, T, R[2], alphaFn(uu => th * (0.4 + 0.6 * uu / s.span)), half);
        }

        /// <summary>Where a slash's band ends: the tip of its inner part at the end of the swing.</summary>
        public static (double x, double y, double dx, double dy, double a) slashEnd(Swing s)
        {
            var c = s.copy();
            c.R = s.R - s.W * 0.3;
            return travel(c, s.span);
        }

        /// <summary>Glinting shavings thrown off a swing's edge (motes flung outward, falling), n of them from `from` of it on.</summary>
        public static void shavings(Particles ps, Rng R, Swing s, int n, IReadOnlyList<int> colors, double from = 0.3)
        {
            for (var i = 0; i < n; i++)
            {
                var (x, y) = onSwing(s, s.R, s.span * R.range(from, 1));
                double ox = x - s.cx, oy = y - s.cy, l = orOne(hypot(ox, oy)), sp = R.range(30, 100);
                ps.spawn(P.MOTE, x, y, (ox / l) * sp, Math.Min(25, (oy / l) * sp) - 10, R.range(0.25, 0.55), R.pick(colors), 0.6);
            }
        }

        /// <summary>Stone shades for rocks, grit and dust from one body color.</summary>
        public sealed class Stone
        {
            public int light, body, shade, dust, dark;
        }

        public static Stone stone(int c)
        {
            c = hex(c);
            return new Stone { light = mix(scale(c, 1.35), WHITE, 0.08), body = c, shade = scale(c, 0.64), dust = mix(scale(c, 1.2), rgb(150, 140, 150), 0.3), dark = scale(c, 0.42) };
        }

        private static readonly int OUTLINE = hex("#1a1422");

        /// <summary>A tumbling rock (a Bits CHUNK): a lit side, a shaded side, an outline, fading at the end of its life.</summary>
        public static void rock(Painter p, Bit b, Stone st)
        {
            double r = 0.6 + b.s * 0.75, fade = Math.Min(1, b.life / 0.5), lx = cos(b.a) * r * 0.4, ly = sin(b.a) * r * 0.4;
            p.shade(b.x - r - 1, b.y - r - 1, b.x + r + 1, b.y + r + 1, (x, y, out_) =>
            {
                double dx = x - b.x, dy = y - b.y, d = hypot(dx * 1.15, dy);
                if (d > r + 0.9) return 0;
                var lit = dx * lx + dy * ly;
                out_.c = d > r ? OUTLINE : lit < -0.4 ? st.light : lit > 0.6 ? st.shade : st.body;
                out_.a = fade;
                return 0;
            });
        }

        /// <summary>A crack: its points [x, y], how far out it starts (0..1), whether it's a fork.</summary>
        public sealed class Crack
        {
            public List<double[]> pts;
            public double at;
            public bool fork;
        }

        /// <summary>
        /// Jagged cracks splitting the floor from x0: each runs out along the floor's edge and zig-zags down into its face (y from
        /// 0 to about depth), with short forks. n cracks alternate sides (bias &gt; 0 sends more forward). Built once from an Rng.
        /// </summary>
        public static List<Crack> cracks(Rng R, double x0, int n, double reach, double depth = 7, double bias = 0.3)
        {
            var o = new List<Crack>();
            for (var i = 0; i < n; i++)
            {
                var side = R.chance(0.5 + bias * 0.5) ? 1 : -1;
                var L = reach * R.range(0.45, 1) * (i < 2 ? 1 : 0.7);
                var pts = new List<double[]> { new[] { x0 + side * R.range(0, 1.5), 0 } };
                double x = pts[0][0], y = 0;
                while (Math.Abs(x - x0) < L && y < depth)
                {
                    x += side * R.range(1.5, 3.5);
                    y = Math.Min(depth, Math.Max(0, y + R.range(-0.6, 1.6) * (Math.Abs(x - x0) > 3 ? 1 : 0.3)));
                    pts.Add(new[] { round(x), round(y) });
                    if (R.chance(0.18) && pts.Count > 3 && y < depth - 2)
                    {
                        var f = new List<double[]> { new[] { round(x), round(y) } };
                        double fx = x, fy = y;
                        for (var j = R.Int(1, 3); j > 0; j--)
                        {
                            fx += side * R.range(1, 3);
                            fy += R.range(0.8, 2);
                            f.Add(new[] { round(fx), round(Math.Min(depth + 1, fy)) });
                        }
                        o.Add(new Crack { pts = f, at = Math.Abs(x - x0) / reach, fork = true });
                    }
                }
                o.Add(new Crack { pts = pts, at = 0, fork = false });
            }
            return o;
        }

        /// <summary>An impact star: tapered spikes round (x, y) in three passes (rim, body, core), a hot disc in the middle.</summary>
        public static void star(Painter p, double x, double y, IReadOnlyList<Spike> spikes, double sc, double th, int core, int body, int inner, int rim)
        {
            for (var pass = 0; pass < 3; pass++)
                foreach (var s in spikes)
                {
                    double c = cos(s.a), sn = sin(s.a), L = s.len * sc;
                    for (double d = 0; d <= L; d += 0.5)
                    {
                        var hw0 = s.w * th * (1 - d / L) * Math.Min(1, 0.5 + d / 3);
                        var hw = pass == 0 ? hw0 + 0.8 : pass == 1 ? hw0 : hw0 * 0.45;
                        if (pass == 2 && d > L * 0.55) break;
                        for (var o = -hw; o <= hw; o += 0.5) p.px(x + c * d - sn * o, y + sn * d + c * o, pass == 0 ? rim : pass == 1 ? (d < L * 0.35 ? inner : body) : core);
                    }
                }
            var r = 2.4 * sc * Math.Sqrt(th);
            p.circle(x, y, r + 0.8, inner);
            p.circle(x, y, r, core);
        }

        /// <summary>A thin arc flying out from (x, y): a sliver at radius r around angle a, arc radians long, dithered by k.</summary>
        public static void sliver(Painter p, double x, double y, double a, double r, double arc, int c, double k)
        {
            var n = Math.Ceiling(r * arc * 2.2);
            for (double j = 0; j <= n; j++)
            {
                double u = j / n - 0.5, th = a + u * arc, w = 1.4 * (1 - Math.Abs(u) * 2);
                for (var o = -w * 0.5; o <= w * 0.5 + 0.01; o += 0.5) p.dot(x + cos(th) * (r + o), y + sin(th) * (r + o), c, k);
            }
        }

        /// <summary>Part of a polyline: the first `len` px of it. Calls fn(x0, y0, x1, y1, d) for each piece (d: distance along).</summary>
        public static void along(IReadOnlyList<double[]> pts, double len, Action<double, double, double, double, double> fn)
        {
            double d = 0;
            for (var i = 1; i < pts.Count && d < len; i++)
            {
                double x0 = pts[i - 1][0], y0 = pts[i - 1][1], x1 = pts[i][0], y1 = pts[i][1], l = hypot(x1 - x0, y1 - y0), f = Math.Min(1, (len - d) / l);
                fn(x0, y0, x0 + (x1 - x0) * f, y0 + (y1 - y0) * f, d);
                d += l;
            }
        }
    }
}
