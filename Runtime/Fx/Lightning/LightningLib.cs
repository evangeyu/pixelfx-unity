// The bolt shape and the way a bolt is inked (a deep halo, a pale body, a white core, light along it) are
// adapted from Sprite Fusion's open-source lightning (https://www.spritefusion.com/pixel-art-vfx/lightning),
// MIT License, Copyright (c) 2026 Hugo Duprez.
//
// Shared by the lightning effects: bolts that fork and thin as they split, inked at the 2x character scale,
// thin crackles, bowed arcs, heat scorch, and trajectories for pure loops. All of it is ported.
// port-of: src/fx/lightning/_lib.js@0d41c83b5f154235588d80143f2d4fd7537c4886
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    /// <summary>One path of a bolt: its points and its weight (1 the trunk, less for forks).</summary>
    public sealed class BoltPath
    {
        public List<double[]> pts;
        public double w;
    }

    /// <summary>A bolt: its paths, the trunk first.</summary>
    public sealed class Bolt
    {
        public List<BoltPath> paths = new List<BoltPath>();
    }

    /// <summary>stroke()'s options (JS { hero, light, a, upTo, core, minY }; null: left out).</summary>
    public sealed class StrokeOpts
    {
        public bool hero;
        public double? light, a, upTo, minY;
        public double core;
    }

    public static class LightningLib
    {
        /// <summary>Default palette, dark to bright: deep violet shadow, electric blue, icy white.</summary>
        public static readonly string[] VOLT = { "#120a33", "#2a1b78", "#4630c0", "#5a62f0", "#58a6ff", "#9ed8ff", "#e4f6ff", "#ffffff" };
        /// <summary>Plasma sparks, head to tail: cyan that reads apart from the violet bolt.</summary>
        public static readonly string[] PLASMA = { "#ffffff", "#c8f8ff", "#7ff3ff", "#1ab8e6" };
        public static readonly int SOOT = hex("#110c16"), SOOT2 = hex("#1c1522");

        /// <summary>
        /// A bolt from (x0, y0) to (x1, y1): midpoint displacement down to ~3 px segments (jag: how far the first
        /// midpoint may swing, as a share of the length), with forks that split off along the way, each thinner (w)
        /// and forking again up to two levels. Returns { paths: [{ pts: [[x, y], ...], w }] }, the trunk first.
        /// </summary>
        public static Bolt zigzag(Rng R, double x0, double y0, double x1, double y1, double jag = 0.32, double forks = 0.35, double w = 1, int depth = 0)
        {
            var output = new Bolt();
            var L = hypot(x1 - x0, y1 - y0);
            var pts = new List<double[]> { new[] { x0, y0 }, new[] { x1, y1 } };
            var off = L * jag;
            while (pts.Count < 2 + L / 3)
            {
                var nxt = new List<double[]> { pts[0] };
                for (var i = 0; i < pts.Count - 1; i++)
                {
                    double ax = pts[i][0], ay = pts[i][1], bx = pts[i + 1][0], by = pts[i + 1][1], l = orOne(hypot(bx - ax, by - ay)), o = R.range(-off, off);
                    nxt.Add(new[] { (ax + bx) / 2 + (-(by - ay) / l) * o, (ay + by) / 2 + ((bx - ax) / l) * o });
                    nxt.Add(new[] { bx, by });
                }
                pts = nxt;
                off *= 0.52;
            }
            output.paths.Add(new BoltPath { pts = pts, w = w });
            if (depth < 2)
                for (var i = 2; i < pts.Count - 3; i++)
                    if (R.chance(forks / (1 + depth) / Math.Max(4, pts.Count / 6.0)))
                    {
                        double ax = pts[i][0], ay = pts[i][1];
                        var bp = pts[Math.Min(pts.Count - 1, i + 3)];
                        double bx = bp[0], by = bp[1];
                        double a = Math.Atan2(by - ay, bx - ax) + R.sign() * R.range(0.35, 0.9), l = (L - ((double)i / pts.Count) * L) * R.range(0.25, 0.55);
                        output.paths.AddRange(zigzag(R, ax, ay, ax + cos(a) * l, ay + sin(a) * l, jag * 1.1, forks, w * 0.55, depth + 1).paths);
                    }
            return output;
        }

        /// <summary>A bolt bowed off the straight line by `bow` px at its middle (negative: up for a left-to-right arc).</summary>
        public static Bolt bowed(Rng R, double x0, double y0, double x1, double y1, double bow, double jag = 0.22, double forks = 0.4)
        {
            double L = orOne(hypot(x1 - x0, y1 - y0)), nx = -(y1 - y0) / L, ny = (x1 - x0) / L;
            double mx = (x0 + x1) / 2 + nx * bow + R.range(-2, 2), my = (y0 + y1) / 2 + ny * bow;
            Bolt a = zigzag(R, x0, y0, mx, my, jag, forks), b = zigzag(R, mx, my, x1, y1, jag, forks);
            var trunk = new List<double[]>(a.paths[0].pts);
            for (var i = 1; i < b.paths[0].pts.Count; i++) trunk.Add(b.paths[0].pts[i]);
            var output = new Bolt();
            output.paths.Add(new BoltPath { pts = trunk, w = 1 });
            for (var i = 1; i < a.paths.Count; i++) output.paths.Add(a.paths[i]);
            for (var i = 1; i < b.paths.Count; i++) output.paths.Add(b.paths[i]);
            return output;
        }

        /// <summary>Move every point of a bolt: fn(x, y) => [x, y].</summary>
        public static Bolt bend(Bolt b, Func<double, double, double[]> fn)
        {
            var output = new Bolt();
            foreach (var q in b.paths)
            {
                var pts = new List<double[]>(q.pts.Count);
                foreach (var pt in q.pts) pts.Add(fn(pt[0], pt[1]));
                output.paths.Add(new BoltPath { w = q.w, pts = pts });
            }
            return output;
        }

        // ---- inking. Pixels are gathered in a grid at a level (higher wins), then drawn once each, so a fork's
        // halo never covers the trunk's body and overlapping passes cost nothing extra.
        private const int N = 1024, HALF = 512;
        private sealed class StrokeBuffer
        {
            public readonly byte[] grid = new byte[N * N];
            public readonly List<int> hits = new List<int>();
        }

        [ThreadStatic] private static StrokeBuffer strokeBuffer;

        private static StrokeBuffer beginStroke()
        {
            var buffer = strokeBuffer ??= new StrokeBuffer();
            foreach (var i in buffer.hits) buffer.grid[i] = 0;
            buffer.hits.Clear();
            return buffer;
        }

        private static void mark(StrokeBuffer buffer, double x, double y, int lvl)
        {
            double X = Math.Floor(x) + HALF, Y = Math.Floor(y) + HALF;
            if (!(X >= 0 && Y >= 0 && X < N && Y < N)) return;
            var i = (int)Y * N + (int)X;
            var v = buffer.grid[i];
            if (v == 0) buffer.hits.Add(i);
            if (lvl > v) buffer.grid[i] = (byte)lvl;
        }

        private static void stamp(StrokeBuffer buffer, double x, double y, double r, int lvl)
        {
            if (r <= 0.5)
            {
                mark(buffer, round(x), round(y), lvl);
                return;
            }
            var r2 = r * r;
            for (var py = Math.Floor(y - r); py <= Math.Ceiling(y + r); py++)
            {
                var dy = py + 0.5 - y;
                for (var px = Math.Floor(x - r); px <= Math.Ceiling(x + r); px++)
                {
                    var dx = px + 0.5 - x;
                    if (dx * dx + dy * dy <= r2) mark(buffer, px, py, lvl);
                }
            }
        }

        // Draw what was gathered: level n in cols[n - 1] at alpha alphas[n - 1] (dithered below 1).
        private static void flush(StrokeBuffer buffer, Painter p, int[] cols, double[] alphas)
        {
            foreach (var i in buffer.hits)
            {
                var v = buffer.grid[i];
                buffer.grid[i] = 0;
                int x = (i % N) - HALF, y = (i / N) - HALF;
                var a = alphas != null ? alphas[v - 1] : 1;
                if (a >= 1) p.px(x, y, cols[v - 1]);
                else if (a > 0) p.dot(x, y, cols[v - 1], a);
            }
            buffer.hits.Clear();
        }

        private static void walk(List<double[]> pts, Action<double, double, int> fn)
        {
            for (var i = 0; i < pts.Count - 1; i++)
            {
                double ax = pts[i][0], ay = pts[i][1], bx = pts[i + 1][0], by = pts[i + 1][1], l = Math.Max(1, hypot(bx - ax, by - ay));
                for (double d = 0; d <= l; d += 0.5) fn(ax + ((bx - ax) * d) / l, ay + ((by - ay) * d) / l, i);
            }
        }

        private static readonly StrokeOpts NoStroke = new StrokeOpts();

        /// <summary>
        /// A bolt at full power: a deep halo, a pale body, a white core on the trunk, light every few points. k is the
        /// stroke's brightness (forks drop out below 0.5, the trunk thins below 0.6), s scales the thickness.
        /// o: { hero (a white frame: the body goes white), light (glow strength), a (alpha), upTo (draw the trunk only
        /// to this share of its length), core (radius of a thicker white core), minY (no glow above this y) }.
        /// </summary>
        public static void stroke(Painter p, Bolt b, double k, IReadOnlyList<int> C, double s = 1, StrokeOpts o = null)
        {
            o ??= NoStroke;
            if (k <= 0.02) return;
            var buffer = beginStroke();
            var lk = o.light ?? 0.5;
            foreach (var q in b.paths)
            {
                var trunk = q.w >= 1;
                if (!trunk && k < 0.5) continue;
                double rh = (trunk ? (k > 0.6 ? 2.1 : 1.6) : 1.1) * s, rb = (trunk ? (k > 0.6 ? 1.3 : 0.8) : 0.5) * s;
                var pts = o.upTo.HasValue && trunk ? q.pts.GetRange(0, (int)Math.Min(q.pts.Count, Math.Max(2, Math.Ceiling(q.pts.Count * o.upTo.Value)))) : q.pts;
                walk(pts, (x, y, _) =>
                {
                    stamp(buffer, x, y, rh, 1);
                    stamp(buffer, x, y, rb, trunk ? 3 : 2);
                    if (trunk && k > 0.3)
                    {
                        if (o.core != 0) stamp(buffer, x, y, o.core, 4);
                        else mark(buffer, x, y, 4);
                    }
                });
                for (var i = 0; i < pts.Count - 1; i += 3)
                    if (!o.minY.HasValue || pts[i][1] > o.minY.Value) p.glow(pts[i][0], pts[i][1], (trunk ? 14 : 7) * s, C[4], lk * k * q.w);
            }
            var a = o.a ?? 1;
            flush(buffer, p, o.hero ? new[] { C[3], C[6], C[7], C[7] } : new[] { C[2], C[4], C[5], C[7] }, new[] { a, a, a, a });
        }

        private static readonly double[][] CROSS = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, 1 }, new double[] { 0, -1 } };

        /// <summary>
        /// A thin crackle: a 1 px core (white on the trunk while bright), a 2 px pale body, a dithered halo while k is
        /// high, light along it. For short arcs that live a frame or two.
        /// </summary>
        public static void crackle(Painter p, Bolt b, double k, IReadOnlyList<int> C, double glowK = 0.5, double a = 1)
        {
            if (k <= 0.02) return;
            var buffer = beginStroke();
            foreach (var q in b.paths)
            {
                var thick = q.w >= 1;
                walk(q.pts, (x, y, _) =>
                {
                    if (k > 0.45 && thick)
                        foreach (var dd in CROSS) mark(buffer, x + dd[0] * 1.5, y + dd[1] * 1.5, 1);
                    if (k > 0.25 && (thick || q.w > 0.4))
                    {
                        mark(buffer, x + 1, y, 2);
                        mark(buffer, x, y + 1, 2);
                    }
                    mark(buffer, x, y, thick && k > 0.3 ? 4 : 3);
                });
                for (var i = 0; i < q.pts.Count - 1; i += 3) p.glow(q.pts[i][0], q.pts[i][1], (thick ? 9 : 5) * (0.5 + k * 0.5), C[4], glowK * k * q.w);
            }
            flush(buffer, p, new[] { C[3], C[5], C[5], C[7] }, new[] { Math.Min(1, (k - 0.45) * 1.6) * a, a, a, a });
        }

        /// <summary>A bolt's trunk as a 1 px line in one color (leaders, afterimages, cooling channels).</summary>
        public static void trace(Painter p, List<double[]> pts, int c, double a = 1, int from = 0, int? to = null)
        {
            var end = to ?? pts.Count - 1;
            for (var i = Math.Max(0, from); i < Math.Min(end, pts.Count - 1); i++) p.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], c, a);
        }

        /// <summary>
        /// Heat left on the floor: a flat ellipse, white-hot in the middle cooling through the fire ramp to soot.
        /// T0 is the heat (1 fresh, 0 cold), fade takes the soot away.
        /// </summary>
        public static void scorch(Painter p, double cx, double cy, double rx, double T0, double fade = 1, double? ryOpt = null)
        {
            var ry = ryOpt ?? Math.Max(2.5, rx * 0.12);
            if (fade <= 0) return;
            var F = FIRE_RAMP;
            for (var y = Math.Floor(cy); y <= cy + ry; y++)
                for (var x = (int)Math.Floor(cx - rx); x <= Math.Ceiling(cx + rx); x++)
                {
                    double dx = (x + 0.5 - cx) / rx, dy = (y + 0.5 - cy) / ry, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > 1) continue;
                    double n = rand(x, y, 41), T = T0 * (1.25 - d) - n * 0.35;
                    if (T > 0.06)
                    {
                        var c = F[(int)Math.Min(F.Length - 1, Math.Floor((1 - Math.Min(1, T)) * (F.Length - 1)))];
                        p.dot(x, y, c, fade);
                        if ((x & 3) == 0) p.glow(x + 0.5, y, 6, c, 0.18 * T * fade);
                    }
                    else p.dot(x, y, d < 0.5 ? SOOT : SOOT2, (d < 0.95 - n * 0.3 ? 1 : 1 - d) * fade);
                }
        }

        /// <summary>A heat-ramp color for T (1 white-hot .. 0 cold), or 0 when it's cold.</summary>
        public static int heat(double T)
        {
            var F = FIRE_RAMP;
            return T > 0.06 ? F[(int)Math.Min(F.Length - 1, Math.Floor((1 - Math.Min(1, T)) * (F.Length - 1)))] : 0;
        }

        /// <summary>
        /// Where a spark launched at (x, y, vx, vy) is after `age` seconds, stepped like the simulation's SPARK (gravity,
        /// drag, bouncing on a floor at `floor`), so pure loops get the same physics. Returns [x, y, vx, vy].
        /// </summary>
        public static (double x, double y, double vx, double vy) flight(double x, double y, double vx, double vy, double age, double floor = double.PositiveInfinity, double g = 0.45, double drag = 2.2, double bounce = 0.45)
        {
            const double dt = 1 / 120.0;
            for (double s = 0; s < age; s += dt)
            {
                var h = Math.Min(dt, age - s);
                vy += GRAVITY * g * h;
                vx -= vx * drag * h;
                vy -= vy * drag * h;
                var ny = y + vy * h;
                x += vx * h;
                if (vy > 0 && y <= floor && ny >= floor)
                {
                    vy = -vy * bounce;
                    vx *= 0.7;
                    y = floor - 0.25;
                }
                else y = ny;
            }
            return (x, y, vx, vy);
        }

        /// <summary>A spark drawn the way the simulation draws one (a streak stretched by speed, a hot head, light), for pure loops.</summary>
        public static void spark(Painter p, double x, double y, double vx, double vy, double k, IReadOnlyList<int> S)
        {
            double sp = orOne(hypot(vx, vy)), ux = vx / sp, uy = vy / sp, len = Math.Min(9, 1 + sp * 0.022);
            var head = k > 0.6 ? S[0] : k > 0.3 ? S[1] : S[2];
            p.line(x - ux * len, y - uy * len, x - ux * len * 0.4, y - uy * len * 0.4, k > 0.5 ? head : S[S.Count - 1]);
            p.line(x - ux * len * 0.45, y - uy * len * 0.45, x, y, head);
            p.glow(x, y, 3, head, 0.45 * k);
        }

        private static readonly int PUFF_WHITE = hex("#ffffff");

        /// <summary>A soft smoke puff at age u (0..1) of its life, drawn like the simulation's SMOKE, for pure loops.</summary>
        public static void puff(Painter p, double x, double y, double size, double u, int c)
        {
            double k = 1 - u, r = size * (0.65 + Math.Min(1, u * 2.5) * 0.45 + u * 0.4), a = Math.Min(1, u * 12) * Math.Min(1, k * 2.4) * 0.58;
            if (a <= 0.01) return;
            var SM = SMOKE_RAMP;
            var col = mix(c, SM[(int)Math.Min(SM.Length - 1, Math.Floor(u * SM.Length))], u);
            p.disc(x, y, r, col, a * 0.45);
            p.disc(x + r * 0.05, y + r * 0.06, r * 0.74, col, a * 0.62);
            if (u < 0.5) p.disc(x - r * 0.22, y - r * 0.3, r * 0.5, mix(col, PUFF_WHITE, 0.12), a * 0.4 * (1 - u * 2));
        }

        /// <summary>A seeded generator for frame f of a loop (new shapes every frame, the same shapes every time).</summary>
        public static Rng frameRng(double seed, double f, double salt = 0) => rng(seed, salt, f);
    }
}
