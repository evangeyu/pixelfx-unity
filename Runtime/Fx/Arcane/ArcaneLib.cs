// Shared by the arcane effects: a dithered light ramp, closed-form motes and streaks for loops, crackling
// arcs, floor rings and an original rune alphabet.
// The dithered ramp (tone) is adapted from Sprite Fusion's open-source black hole
// (https://www.spritefusion.com/pixel-art-vfx/black-hole), and the arc drawing from its energy
// (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/_lib.js@ce40f1a53c5ae66184faf4a38ea3409f8d455541
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public static class ArcaneLib
    {
        private static readonly double[] BAYER = { 0.5 / 16, 8.5 / 16, 2.5 / 16, 10.5 / 16, 12.5 / 16, 4.5 / 16, 14.5 / 16, 6.5 / 16, 3.5 / 16, 11.5 / 16, 1.5 / 16, 9.5 / 16, 15.5 / 16, 7.5 / 16, 13.5 / 16, 5.5 / 16 };
        private static readonly int[][] CROSS = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
        private static readonly Dictionary<char, int> EMPTY_PAL = new Dictionary<char, int>();

        /// <summary>The 4x4 ordered-dither threshold (0..1) of the pixel cell holding (x, y).</summary>
        public static double bayer(double x, double y) => BAYER[(((int)Math.Floor(y) & 3) << 2) | ((int)Math.Floor(x) & 3)];

        /// <summary>
        /// Light intensity I (0..1) to a step of ramp R (dark to bright), dithering between neighbouring steps so a
        /// gradient reads smooth at 1x; below lo it thins out through the dither and returns 0 (draw nothing).
        /// </summary>
        public static int tone(int[] R, double I, double x, double y, double lo = 0.06, double sharp = 0)
        {
            var b = bayer(x, y);
            if (I < lo && b > I / lo) return 0;
            int n = R.Length - 1;
            var f = clamp(I) * n;
            var i = (int)Math.Floor(f);
            // sharp (0..1) narrows the dithered zone between two steps, so broad areas stay clean and only edges dither
            var q = sharp > 0 ? clamp((f - i - 0.5) / (1 - sharp) + 0.5) : f - i;
            if (q > b) i = Math.Min(n, i + 1);
            return R[i];
        }

        /// <summary>A drifting mote at (x, y) moving (vx, vy) px/s, drawn like the sim's MOTE: bright head, darker tail, light.</summary>
        public static void mote(Painter p, double x, double y, double vx, double vy, int c, double size = 1, double k = 1, double glow = 0.4)
        {
            double sp = orOne(hypot(vx, vy)), ux = vx / sp, uy = vy / sp, len = Math.Min(16, 0.5 + sp * 0.026) * size, a = k < 0.35 ? k / 0.35 : 1;
            if (len > 1.2) p.line(x - ux * len, y - uy * len, x - ux * len * 0.35, y - uy * len * 0.35, scale(c, 0.55), a);
            p.line(x - ux * len * 0.4, y - uy * len * 0.4, x, y, c, a);
            if (glow > 0) p.glow(x, y, 2.5 + size, c, glow * k);
        }

        /// <summary>Energy rushing in, drawn like the sim's STREAK: a white tip, a colored body, a dim dotted tail.</summary>
        public static void streak(Painter p, double x, double y, double vx, double vy, int c, double a = 1, double maxLen = 7, double glow = 0.4)
        {
            double sp = orOne(hypot(vx, vy)), ux = vx / sp, uy = vy / sp, L = clamp(sp / 30, 1, maxLen);
            for (var d = L; d >= 0; d -= 0.5) p.dot(x - ux * d, y - uy * d, d < 1 ? WHITE : d < L * 0.5 ? c : scale(c, 0.6), (d < L * 0.5 ? 1 : 1.2 - d / L) * a);
            if (glow > 0) p.glow(x, y, 4, c, glow * a);
        }

        public sealed class ArcPath
        {
            public List<double[]> pts;
            public double w;
        }

        public sealed class ArcCols
        {
            public int core, body, halo, glow;
        }

        /// <summary>
        /// A crackling arc from (x0, y0) to (x1, y1): a jagged main path plus forks, as [{ pts, w }]. r is an Rng, so
        /// re-seed it every couple of frames for flicker.
        /// </summary>
        public static List<ArcPath> arc(Rng r, double x0, double y0, double x1, double y1, double jag = 0.3, int forks = 1, double forkLen = 0.5)
        {
            double L = hypot(x1 - x0, y1 - y0);
            int depth = Math.Max(1, (int)Math.Min(5, round(log2(L / 1.5))));
            var main = bolt(r, x0, y0, x1, y1, jag, depth);
            var output = new List<ArcPath> { new ArcPath { pts = main, w = 1 } };
            for (var k = 0; k < forks && main.Count > 3; k++)
            {
                if (r.next() > 0.7) continue;
                var i = 1 + (int)Math.Floor(r.next() * (main.Count - 2));
                double x = main[i][0], y = main[i][1], px = main[i - 1][0], py = main[i - 1][1];
                double a = Math.Atan2(y - py, x - px) + (r.next() < 0.5 ? -1 : 1) * (0.4 + r.next() * 0.6), l = L * forkLen * (0.4 + 0.6 * r.next()) * (1 - (double)i / main.Count);
                if (l > 1.5) output.Add(new ArcPath { pts = bolt(r, x, y, x + cos(a) * l, y + sin(a) * l, jag * 1.1, Math.Max(1, depth - 2)), w = 0.55 });
            }
            return output;
        }

        /// <summary>
        /// Draw arc paths the way Sprite Fusion draws its bolts: a dithered halo while it's fresh, a body beside the
        /// core, a white core, light along the path. cols: { core, body, halo, glow }; k: 1 fresh .. 0 gone.
        /// </summary>
        public static void drawArc(Painter p, List<ArcPath> paths, ArcCols cols, double k = 1, double glowK = 0.5)
        {
            void steps(Action<double, double, ArcPath, int, bool> fn)
            {
                foreach (var path in paths)
                    for (var i = 0; i < path.pts.Count - 1; i++)
                    {
                        double ax = path.pts[i][0], ay = path.pts[i][1], bx = path.pts[i + 1][0], by = path.pts[i + 1][1];
                        var l = Math.Max(1, hypot(bx - ax, by - ay));
                        for (double d = 0; d <= l; d += 0.5) fn(ax + ((bx - ax) * d) / l, ay + ((by - ay) * d) / l, path, i, d == 0);
                    }
            }
            if (k > 0.45) steps((x, y, path, _, __) => { if (path.w >= 1) foreach (var q in CROSS) p.dot(x + q[0] * 1.5, y + q[1] * 1.5, cols.halo, (k - 0.45) * 1.6); });
            if (k > 0.25) steps((x, y, path, _, __) => { if (path.w > 0.4) { p.dot(x + 1, y, cols.body); p.dot(x, y + 1, cols.body); } });
            steps((x, y, path, i, first) =>
            {
                p.px(x, y, path.w >= 1 && k > 0.3 ? cols.core : cols.body);
                if (first && i % 3 == 0) p.glow(x, y, (path.w >= 1 ? 9 : 5) * (0.5 + k * 0.5), cols.glow, glowK * k * path.w);
            });
        }

        /// <summary>
        /// A ring lying on the floor (or any tilted plane): centre (cx, cy), radius r, squashed by sy, 1 px thick at
        /// any size. c and a may be functions of the angle g around it (sin(g) > 0 is the near side, towards the viewer).
        /// keep(g) picks which part to draw: g => sin(g) &lt; 0 is the far half, for drawBack.
        /// </summary>
        public static void floorRing(Painter p, double cx, double cy, double r, double sy, Ink c, Amount a = default, Func<double, bool> keep = null)
        {
            if (r < 0.5) return;
            var ry = r * sy;
            p.shade(cx - r - 1, cy - ry - 1, cx + r + 1, cy + ry + 1, (x, y, o) =>
            {
                double nx = (x - cx) / r, ny = (y - cy) / Math.Max(0.3, ry), d = hypot(nx, ny);
                if (d < 1e-6) return 0;
                var g = hypot(nx / r, ny / Math.Max(0.3, ry)) / d;
                if (Math.Abs(d - 1) / g > 0.5) return 0;
                var ang = Math.Atan2(ny, nx);
                if (keep != null && !keep(ang)) return 0;
                o.c = c.At(ang);
                o.a = a.At(ang);
                return 0;
            });
        }

        // An original rune alphabet: angular 3 x 5 glyphs that stay readable standing upright at 1x.
        public static readonly string[][] GLYPHS =
        {
            new[] { ".#.", "#.#", ".#.", ".#.", "#.#" },
            new[] { "#.#", "#.#", ".#.", "#.#", "#.#" },
            new[] { "##.", "#.#", "##.", "#..", "#.." },
            new[] { "#..", "#.#", "###", "#.#", "..#" },
            new[] { ".##", "#..", ".#.", "..#", "##." },
            new[] { "###", ".#.", "###", ".#.", ".#." },
            new[] { "#.#", "###", "#.#", "..#", "..#" },
            new[] { ".#.", ".##", ".#.", "##.", ".#." },
        };

        /// <summary>
        /// Rune i standing on (x, y): its bottom row sits on y, centred on x. c body color, a alpha (dithered), under an
        /// optional darker color drawn a pixel lower so the glyph has a little thickness.
        /// </summary>
        public static void glyph(Painter p, int i, double x, double y, int c, double a = 1, int under = 0)
        {
            var g = GLYPHS[((i % GLYPHS.Length) + GLYPHS.Length) % GLYPHS.Length];
            double X = round(x) - 1, Y = round(y) - g.Length + 1;
            if (under != 0) p.sprite(g, EMPTY_PAL, X, Y + 1, new SpriteOpts { tint = under, a = a });
            p.sprite(g, EMPTY_PAL, X, Y, new SpriteOpts { tint = c, a = a });
        }

        // Larger original sigils, 5 x 7, for runes that fly or hover on their own.
        public static readonly string[][] SIGILS =
        {
            new[] { "..#..", ".#.#.", "#.#.#", "..#..", ".###.", "..#..", ".#.#." },
            new[] { "#...#", ".#.#.", "..#..", ".###.", "..#..", ".#.#.", "#...#" },
            new[] { "#....", "##...", "#.#..", "#..#.", "#.#..", "##...", "#...." },
            new[] { "..#..", "#.#.#", ".###.", "..#..", "..#..", ".#.#.", "#...#" },
            new[] { "#.#.#", "#.#.#", "#####", "..#..", "..#..", "..#..", ".###." },
            new[] { "#...#", "##.##", "#.#.#", "#...#", "#.#.#", "##.##", "#...#" },
            new[] { "..#..", ".#.#.", "#...#", ".#.#.", "..#..", "..#..", "..#.." },
            new[] { "#..#.", "#.#..", "##...", "#....", "##...", "#.#..", "#..#." },
        };

        /// <summary>Sigil i centred on (x, y) in color c, ringed by a 1 px edge in a darker color so it reads against anything.</summary>
        public static void sigil(Painter p, int i, double x, double y, int c, double a = 1, int edge = 0)
        {
            var g = SIGILS[((i % SIGILS.Length) + SIGILS.Length) % SIGILS.Length];
            double X = round(x) - 2, Y = round(y) - 3;
            if (edge != 0) foreach (var q in CROSS) p.sprite(g, EMPTY_PAL, X + q[0], Y + q[1], new SpriteOpts { tint = edge, a = a });
            p.sprite(g, EMPTY_PAL, X, Y, new SpriteOpts { tint = c, a = a });
        }

        /// <summary>A character's silhouette shaded by how light each pixel is: 1 its dark outline, 2 mid, 3 light (0 empty).</summary>
        public static byte[] shades(Actor A)
        {
            int w = (int)A.w, h = (int)A.h;
            var s = new byte[w * h];
            for (var i = 0; i < s.Length; i++)
                if (A.mask.data[i] != 0)
                    s[i] = A.pixels != null ? (byte)(luma(A.pixels[i]) < 0.24 ? 1 : luma(A.pixels[i]) < 0.62 ? 2 : 3) : (byte)2;
            return s;
        }

        /// <summary>
        /// Silhouette A (an actor) squeezed to sx of its width about its middle and shifted by dx: body color on its
        /// pixels, edge color on its dark outline pixels. sh is shades(A). The blink's squeeze, adapted from Sprite Fusion.
        /// </summary>
        public static void squeezed(Painter p, Actor A, byte[] sh, double sx, int body, int edge, double a = 1, double dx = 0)
        {
            if (sx <= 0.02) return;
            int aw = (int)A.w, ah = (int)A.h;
            double cx = A.x + A.w / 2, half = A.w / 2 + 1;
            for (var y = 0; y < ah; y++)
                for (var x = (int)Math.Floor(cx - half * sx); x <= Math.Ceiling(cx + half * sx); x++)
                {
                    var i = roundi(cx + (x + 0.5 - cx) / sx - 0.5) - (int)A.x;
                    var v = i < 0 || i >= aw ? (byte)0 : sh[y * aw + i];
                    if (v != 0) p.dot(x + dx, A.y + y, v == 1 ? edge : body, a);
                }
        }
    }
}
