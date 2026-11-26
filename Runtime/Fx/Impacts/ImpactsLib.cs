// Shared by the impacts: the hit star, floor cracks that glow and cool, standing shock fronts, faceted tumbling rocks, and
// the stone colors they share. The star recipe is adapted from Sprite Fusion's open-source impact
// (https://www.spritefusion.com/pixel-art-vfx/impact), and the stone colors from its explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// Ported so far: SOOT, OUTLINE, stone, star, makeCracks, drawCracks, frontCrescent, rockShape, rock.
// Not yet: spikes, brokenRing, dustRing.
// port-of: src/fx/impacts/_lib.js@3f042cb27f2e07a149d6f4fbf19615f7ec5f0a93
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    /// <summary>One spike of a hit star: angle, length, root half-width.</summary>
    public sealed class Spike
    {
        public double a, len, w;
    }

    public static class ImpactsLib
    {
        public static readonly int SOOT = hex("#0d0a12");
        public static readonly int OUTLINE = hex("#1a1422");
        private static readonly double LIGHT = Math.Atan2(-1, -1); // light comes from the top left

        /// <summary>Stone colors from one body color.</summary>
        public sealed class Stone
        {
            public int light, body, shade, dust, lip;
        }

        /// <summary>Stone colors: light, body, shade, dust (lighter and greyer), lip (a lit broken edge).</summary>
        public static Stone stone(int c)
        {
            c = hex(c);
            return new Stone { light = mix(scale(c, 1.35), WHITE, 0.08), body = c, shade = scale(c, 0.64), dust = mix(scale(c, 1.2), rgb(150, 140, 150), 0.3), lip = mix(scale(c, 1.55), WHITE, 0.12) };
        }

        /// <summary>
        /// A hit star: tapered spikes in three passes (a rim, a body paler near the root, a hot core) round a hot heart. sc
        /// stretches the spikes, th thins them, cols [rim, body, inner, core], a dithers it out.
        /// </summary>
        public static void star(Painter p, double x, double y, IReadOnlyList<Spike> list, double sc, double th, IReadOnlyList<int> cols, double a = 1, double heart = 2.4)
        {
            int rim = cols[0], body = cols[1], inner = cols[2], core = cols[3];
            for (var pass = 0; pass < 3; pass++)
                foreach (var s in list)
                {
                    double c = Math.Cos(s.a), sn = Math.Sin(s.a), L = s.len * sc;
                    for (double d = 0; d <= L; d += 0.5)
                    {
                        if (pass == 2 && d > L * 0.55) break;
                        var hw0 = s.w * th * (1 - d / L) * Math.Min(1, 0.5 + d / 3);
                        var hw = pass == 0 ? hw0 + 0.8 : pass == 1 ? hw0 : hw0 * 0.45;
                        var col = pass == 0 ? rim : pass == 1 ? (d < L * 0.35 ? inner : body) : core;
                        for (var o = -hw; o <= hw; o += 0.5) p.dot(x + c * d - sn * o, y + sn * d + c * o, col, a);
                    }
                }
            var r = heart * sc * Math.Sqrt(th);
            p.circle(x, y, r + 0.8, inner, a);
            p.circle(x, y, r, core, a);
        }

        /// <summary>A crack: its points [x, y, distance along], how long it is, when it starts growing, its forks.</summary>
        public sealed class Crack
        {
            public List<double[]> pts;
            public double len, t0;
            public List<List<double[]>> kids = new List<List<double[]>>();
        }

        // a jagged walk from (x, y) heading a for L px; each point is [x, y, distance along]
        private static List<double[]> walk(Rng R, double x, double y, double a, double L, double jit = 0.55, double steer = 0.45, double step0 = 2, double step1 = 4, double maxY = double.PositiveInfinity, double d0 = 0)
        {
            var pts = new List<double[]> { new[] { x, y, d0 } };
            double d = 0, cur = a;
            while (d < L - 0.01)
            {
                var s = Math.Min(L - d, R.range(step0, step1));
                cur += R.range(-jit, jit) + (a - cur) * steer;
                x += Math.Cos(cur) * s;
                y = clamp(y + Math.Sin(cur) * s, 0.5, maxY);
                d += s;
                pts.Add(new[] { x, y, d0 + d });
            }
            return pts;
        }

        /// <summary>
        /// Cracks in the floor face below (0, 0): n jagged lines, alternately left and right, mostly shallow, a few diving
        /// steeply, some forked. len [min, max], maxY how deep they may go, forks 0..1, x0 [min, max] where they start.
        /// </summary>
        public static List<Crack> makeCracks(Rng R, int n, double len0 = 14, double len1 = 40, double dive = 0.85, double maxY = 22, double forks = 0.5, double x00 = 1, double x01 = 5)
        {
            var o = new List<Crack>();
            for (var i = 0; i < n; i++)
            {
                var side = i % 2 != 0 ? 1 : -1;
                var dip = 0.06 + Math.Pow(R.next(), 1.7) * dive;
                var L = R.range(len0, len1) * (1 - (0.5 * dip) / (dive + 0.06));
                var a = side > 0 ? dip : Math.PI - dip;
                var pts = walk(R, side * R.range(x00, x01), R.range(0.5, 1.5), a, L, maxY: maxY);
                var c = new Crack { pts = pts, len = L, t0 = R.range(0, 0.035) };
                for (var j = 2; j < pts.Count - 1; j++)
                    if (R.chance(forks * 0.4))
                    {
                        double fx = pts[j][0], fy = pts[j][1], fd = pts[j][2];
                        c.kids.Add(walk(R, fx, fy, a + R.sign() * R.range(0.45, 1), R.range(3, 9) * (1 - (0.5 * j) / pts.Count), maxY: maxY, d0: fd, jit: 0.7, step0: 1.5, step1: 3));
                    }
                o.Add(c);
            }
            return o;
        }

        /// <summary>
        /// Draw cracks grown to g(c) px of their length. heat(d) 0..1 at distance d along a crack lights it from the hot ramp
        /// (bright to dark) before it cools to dark; lip is the lit lower edge; k dithers them out. Adds a glow along the hot parts.
        /// </summary>
        public static void drawCracks(Painter p, IReadOnlyList<Crack> cracks, Func<Crack, double> g, Func<double, double> heat, IReadOnlyList<int> hot, int dark, int lip, double k = 1)
        {
            if (k <= 0) return;
            int col(double d)
            {
                var h = heat(d);
                return h > 0.75 ? hot[0] : h > 0.5 ? hot[1] : h > 0.3 ? hot[2] : h > 0.12 ? hot[3] : dark;
            }
            foreach (var c in cracks)
            {
                var G = g(c);
                if (G <= 0) continue;
                var paths = new List<List<double[]>> { c.pts };
                paths.AddRange(c.kids);
                foreach (var path in paths)
                    for (var i = 1; i < path.Count; i++)
                    {
                        double x0 = path[i - 1][0], y0 = path[i - 1][1], d0 = path[i - 1][2], x1 = path[i][0], y1 = path[i][1], d1 = path[i][2];
                        if (d0 >= G) break;
                        double f = d1 > G ? (G - d0) / (d1 - d0) : 1, ex = x0 + (x1 - x0) * f, ey = y0 + (y1 - y0) * f;
                        p.line(x0, y0 + 1, ex, ey + 1, lip, alphaFn(u => rand(round(x0 + (ex - x0) * u), round(y0 + (ey - y0) * u), 5) < 0.3 ? k * 0.8 : 0));
                        p.line(x0, y0, ex, ey, colorFn(u => col(d0 + (d1 - d0) * f * u)), k);
                        var h = heat(d0);
                        if (h > 0.12) p.glow((x0 + ex) / 2, (y0 + ey) / 2, 4 + h * 4, hot[2], 0.22 * h * k);
                    }
            }
        }

        /// <summary>
        /// A standing crescent shock front on the floor (y = 0), leaning back from a leading edge low at x: dir 1 racing right,
        /// -1 left. h tall, w thick at its widest; cols [edge, body, back] bright to dark; k dithers it out.
        /// </summary>
        public static void frontCrescent(Painter p, double x, double dir, double h, double w, IReadOnlyList<int> cols, double k = 1)
        {
            if (h < 1 || w < 0.3 || k <= 0) return;
            double ry = h * 0.8, cy = -h * 0.2, rx = Math.Max(2, h * 0.55);
            double x0 = dir > 0 ? x - rx - w - 1 : x - 1, x1 = dir > 0 ? x + 1 : x + rx + w + 1;
            p.shade(x0, -h - 1, x1, 0, (px, py, out_) =>
            {
                if (py > 0) return 0;
                var ey = (py - cy) / ry;
                if (ey <= -1 || ey >= 1) return 0;
                double e2 = 1 - ey * ey, edge = rx * Math.Sqrt(e2) - rx, wt = w * Math.Pow(e2, 0.45), q = (edge - (px - x) * dir) / Math.Max(0.5, wt);
                if (q < 0 || q > 1) return 0;
                out_.c = q < 0.28 ? cols[0] : q < 0.62 ? cols[1] : cols[2];
                out_.a = k * (ey < -0.8 ? 0.7 : 1) * (q > 0.7 ? 1.25 - q * 0.8 : 1);
                return 0;
            });
        }

        /// <summary>A rock's outline: n vertex radii round its centre.</summary>
        public static double[] rockShape(Rng R, int n = 6)
        {
            var o = new double[n];
            for (var i = 0; i < n; i++) o[i] = R.range(0.7, 1.12);
            return o;
        }

        /// <summary>
        /// A faceted rock tumbling at angle b.a: every facet shaded by how it faces the light, a lit top face, a dark outline,
        /// dithering out over its last half second. b.data holds its rockShape().
        /// </summary>
        public static void rock(Painter p, Bit b, Stone st)
        {
            var pts = (double[])b.data;
            double r = 0.75 + b.s * 0.8, fade = Math.Min(1, b.life / 0.5), ca = Math.Cos(b.a), sa = Math.Sin(b.a);
            var n = pts.Length;
            p.shade(b.x - r - 2, b.y - r - 2, b.x + r + 2, b.y + r + 2, (x, y, out_) =>
            {
                double dx = x - b.x, dy = y - b.y, u = dx * ca + dy * sa, v = -dx * sa + dy * ca, d = hypot(u, v);
                var ang = Math.Atan2(v, u);
                if (ang < 0) ang += TAU;
                var f = (ang / TAU) * n;
                var i = (int)(Math.Floor(f) % n);
                var w = f - Math.Floor(f);
                var edge = r * (pts[i] * (1 - w) + pts[(i + 1) % n] * w);
                if (d > edge + 0.85) return 0;
                out_.a = fade;
                if (d > edge) return OUTLINE;
                var lit = Math.Cos(((i + 0.5) / n) * TAU + b.a - LIGHT);
                if (d < edge * 0.42) return lit > 0.55 ? st.light : st.body;
                return lit > 0.35 ? st.light : lit < -0.4 ? st.shade : st.body;
            });
        }
    }
}
