// The plus sign's lit and shaded bevel is adapted from Sprite Fusion's open-source heal (https://www.spritefusion.com/pixel-art-vfx/heal),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// Shared by the holy effects: gold, green and ash ramps, the character's silhouette and recolors, floor ovals,
// feathers of light (drawn, and simulated as they rock and sink) and plus signs.
// port-of: src/fx/holy/_lib.js@fbf39afb15e8ca554c0ea472cf92bbb476b33cee
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public static class HolyLib
    {
        /// <summary>Holy gold, dark to bright: a plum shadow, rust, amber, gold, pale gold, cream, white.</summary>
        public static readonly string[] GOLD = { "#3b1d2a", "#7a3a2c", "#c4652e", "#f0a040", "#ffd25e", "#fff0a0", "#fffbe0", "#ffffff" };
        /// <summary>Healing green, warm: deep pine, leaf, spring green, a yellow-green highlight, cream.</summary>
        public static readonly string[] GREEN = { "#0e2a24", "#14472f", "#1d6e3a", "#2f9a45", "#5cc654", "#a0e46c", "#dcffb4", "#ffffff" };
        /// <summary>Ash: the colour of the fallen, a cool grey-violet, dark to light.</summary>
        public static readonly string[] ASH = { "#16131c", "#26222f", "#3a3546", "#524c5e", "#6e6878", "#8c8796" };

        // ---- the character

        public sealed class Shape
        {
            public double x, y, top, bottom;
            public readonly List<(int x, int y)> edge = new List<(int, int)>();
            public readonly List<(int x, int y)> out_ = new List<(int, int)>();
            private Mask m;

            internal Shape(Actor A)
            {
                m = A.mask;
                x = A.x;
                y = A.y;
                top = A.y;
                bottom = A.y + m.h;
                for (var j = -1; j <= m.h; j++)
                    for (var i = -1; i <= m.w; i++)
                    {
                        var nb = (inside(i - 1, j) ? 1 : 0) + (inside(i + 1, j) ? 1 : 0) + (inside(i, j - 1) ? 1 : 0) + (inside(i, j + 1) ? 1 : 0);
                        if (inside(i, j))
                        {
                            if (nb < 4) edge.Add(((int)A.x + i, (int)A.y + j));
                        }
                        else if (nb != 0) out_.Add(((int)A.x + i, (int)A.y + j));
                    }
            }

            private bool inside(int i, int j) => i >= 0 && j >= 0 && i < m.w && j < m.h && m.data[j * m.w + i] > 0;

            public bool at(double px, double py) => inside((int)(Math.Floor(px) - x), (int)(Math.Floor(py) - y));
        }

        [ThreadStatic] private static ConditionalWeakTable<Mask, Shape> _SHAPES;
        private static ConditionalWeakTable<Mask, Shape> SHAPES => _SHAPES ??= new ConditionalWeakTable<Mask, Shape>();

        /// <summary>
        /// The actor's silhouette as local points, cached per mask: edge (its own rim pixels), out_ (the 1 px ring just
        /// outside it), at(x, y) (inside?), top and bottom (y of the first row and one past the last).
        /// </summary>
        public static Shape shapeOf(Actor A)
        {
            if (SHAPES.TryGetValue(A.mask, out var s) && s.x == A.x && s.y == A.y) return s;
            s = new Shape(A);
            SHAPES.Remove(A.mask);
            SHAPES.Add(A.mask, s);
            return s;
        }

        /// <summary>
        /// Draw the actor's own pixels recolored: fn(c, x, y) gives the new color for its pixel c at (x, y), or 0 to
        /// leave that pixel alone (the character shows through). a: alpha, or a function of (x, y).
        /// </summary>
        public static void recolor(Painter p, Actor A, Func<int, double, double, int> fn, Amount a = default)
        {
            var m = A.mask;
            var P = A.pixels;
            if (P == null) return;
            for (var j = 0; j < m.h; j++)
                for (var i = 0; i < m.w; i++)
                {
                    var c = P[j * m.w + i];
                    if (c == 0) continue;
                    double x = A.x + i, y = A.y + j;
                    var n = fn(c, x, y);
                    if (n != 0) p.dot(x, y, n, a.At(x, y));
                }
        }

        /// <summary>A color mapped onto a ramp by its brightness (a tint that keeps the character's shading).</summary>
        public static int toneOf(int[] R, int c, double lift = 0) => R[(int)clamp(Math.Floor((luma(c) * 1.1 + lift) * R.Length), 0, R.Length - 1)];

        // ---- floor and ovals

        /// <summary>
        /// A 1 px oval (a ring on a tilted plane): centre (cx, cy), radii rx, ry. c and a may be functions of the angle
        /// g round it (sin(g) > 0 is the near side). keep(g) picks the part to draw.
        /// </summary>
        public static void oval(Painter p, double cx, double cy, double rx, double ry, Ink c, Amount a = default, Func<double, bool> keep = null)
        {
            if (rx < 0.5) return;
            var n = (int)Math.Ceiling(Math.Max(rx, ry) * TAU * 1.5) + 6;
            for (var j = 0; j < n; j++)
            {
                var g = ((double)j / n) * TAU;
                if (keep != null && !keep(g)) continue;
                p.dot(cx + cos(g) * rx, cy + sin(g) * ry, c.At(g), a.At(g));
            }
        }

        public static readonly Func<double, bool> FAR = g => sin(g) < 0;
        public static readonly Func<double, bool> NEAR = g => sin(g) >= 0;

        // ---- feathers

        /// <summary>
        /// A feather of light from its quill at (x, y) pointing along ang, len px long, with a rounded tip; the
        /// trailing vane, wid px wide, falls on side (1: clockwise of the shaft, -1: the other way), the leading vane
        /// is under half that. R: a ramp, dark to bright (6+ steps). a: alpha. hot 0..1 whitens it (a flash). A white
        /// shaft, a lit leading rim, a warm dark trailing edge that parts it from the next feather, a body that cools
        /// from cream at the quill to gold, and a tip that thins into light.
        /// </summary>
        public static void feather(Painter p, double x, double y, double ang, double len, double wid, int[] R, double a = 1, int side = 1, double hot = 0, double quill = 0.02)
        {
            if (len < 1.5 || a <= 0.02) return;
            int n = R.Length;
            double ca = cos(ang), sa = sin(ang), x1 = x + ca * len, y1 = y + sa * len, pad = wid + 1.2;
            var h = hot > 0.5;
            int edge = h ? R[n - 3] : R[n - 5], lead = h ? WHITE : R[n - 2];
            int b0 = h ? WHITE : R[n - 2], b1 = h ? WHITE : R[n - 3], b2 = h ? R[n - 2] : R[n - 4];
            p.each(Math.Min(x, x1) - pad, Math.Min(y, y1) - pad, Math.Max(x, x1) + pad, Math.Max(y, y1) + pad, (px, py, sx, sy) =>
            {
                double dx = px - x, dy = py - y, u = (dx * ca + dy * sa) / len;
                if (u < 0 || u > 1.05) return;
                double v = (-dx * sa + dy * ca) * side, av = Math.Abs(v);
                double w = wid * Math.Sqrt(clamp((u - quill) / 0.22)) * Math.Sqrt(Math.Max(0, 1 - pow(Math.Max(0, (u - 0.55) / 0.47), 2)));
                double lim = v < 0 ? w * 0.42 : w, fade = u < 0.72 ? 1 : 1 - (u - 0.72) * 1.6;
                if (av < 0.5 && u < 0.9) { p.put(sx, sy, u < 0.5 ? WHITE : b0, a); return; }
                if (av > lim + 0.05 || w < 0.5) return;
                if (lim - av < 1) { if (v > 0) p.put(sx, sy, u > 0.85 ? b2 : edge, a * fade); else p.put(sx, sy, lead, a); return; }
                if (u < 0.72) { p.put(sx, sy, u < 0.38 ? b0 : b1, a); return; }
                p.blendPx(sx, sy, b2, a * fade);
            });
        }

        public sealed class Feather
        {
            public double x, y, vx, vy, a, len = 7, wid = 2, life, delay;
            public bool back, landed;
            public int side;
            public double ph, w, va, tilt, max, age;
            public double amp = double.NaN, sink = double.NaN;
        }

        /// <summary>
        /// Loose feathers that are thrown, brake hard, then rock like a pendulum as they sink, tilting with each swing
        /// and sinking fastest through the bottom of it; on the floor they lie flat and fade.
        /// add(Feather); update(dt); draw(p, R, layer).
        /// </summary>
        public sealed class Feathers
        {
            public readonly Rng R;
            public readonly double floor;
            public readonly List<Feather> list = new List<Feather>();

            public Feathers(Rng rng, double floor = 0)
            {
                R = rng;
                this.floor = floor;
            }

            public void add(Feather f)
            {
                var side = R.sign();
                f.ph = R.range(0, TAU);
                f.w = R.range(3.2, 4.6);
                var amp = R.range(6, 11);
                var sink = R.range(14, 24);
                f.va = R.range(-9, 9);
                f.tilt = R.range(-0.35, 0.35);
                if (f.side == 0) f.side = side;
                if (double.IsNaN(f.amp)) f.amp = amp;
                if (double.IsNaN(f.sink)) f.sink = sink;
                f.max = f.life;
                f.age = 0;
                f.landed = false;
                list.Add(f);
            }

            public int count => list.Count;

            public void update(double dt)
            {
                for (var i = list.Count - 1; i >= 0; i--)
                {
                    var f = list[i];
                    if (f.delay > 0)
                    {
                        f.delay -= dt;
                        continue;
                    }
                    if ((f.life -= dt) <= 0)
                    {
                        list.RemoveAt(i);
                        continue;
                    }
                    f.age += dt;
                    if (f.landed)
                    {
                        f.a += (round(f.a / Math.PI) * Math.PI - f.a) * Math.Min(1, dt * 10);
                        continue;
                    }
                    // the throw: drag kills it fast while it spins
                    f.vx -= f.vx * 3.4 * dt;
                    f.vy -= f.vy * 3.4 * dt;
                    double s = smooth(0.1, 0.6, f.age), ph = f.age * f.w + f.ph, c = cos(ph);
                    // the flutter: a swing across, a sink that's fastest through the bottom of each swing
                    f.x += (f.vx + sin(ph) * f.amp * s * 0.9) * dt;
                    f.y += (f.vy + f.sink * s * (c * c * 1.5 - 0.2)) * dt;
                    // it lies along its swing, tipping up at each end
                    var rest = round(f.a / Math.PI) * Math.PI + f.tilt + sin(ph) * 0.6;
                    f.a += f.va * dt * (1 - s) + (rest - f.a) * Math.Min(1, dt * 5 * s);
                    if (f.y >= floor - 0.5)
                    {
                        f.y = floor - 0.5;
                        f.landed = true;
                        f.life = Math.Min(f.life, 0.6);
                    }
                }
            }

            public void draw(Painter p, int[] R, string layer = null)
            {
                foreach (var f in list)
                {
                    if (f.delay > 0 || (layer != null && (f.back ? "back" : "front") != layer)) continue;
                    double k = f.life / f.max, a = Math.Min(1, Math.Min(f.life / 0.45, f.age / 0.06)), ca = cos(f.a), sa = sin(f.a);
                    feather(p, f.x - (ca * f.len) / 2, f.y - (sa * f.len) / 2, f.a, f.len, f.wid, R, a, f.side, f.age < 0.06 ? 1 : 0, 0.2);
                    p.glow(f.x, f.y, 4 + f.len * 0.5, R[R.Length - 3], 0.22 * a * (0.4 + 0.6 * k));
                }
            }
        }

        // ---- plus signs

        /// <summary>
        /// A plus sign of light centred on (x, y): arm length L (1..4) and thickness th (1 or 3): a white heart and
        /// spine, colored arms lit on the top and left, shaded on the bottom and right. R: a ramp, dark to bright.
        /// </summary>
        public static void plus(Painter p, double x, double y, int L, int th, IReadOnlyList<int> R, double a = 1, bool glint = false)
        {
            int n = R.Count, X = roundi(x), Y = roundi(y), w = th > 1 ? 1 : 0;
            bool ins(int i, int j) => (Math.Abs(i) <= w && Math.Abs(j) <= L) || (Math.Abs(j) <= w && Math.Abs(i) <= L);
            for (var j = -L - 1; j <= L + 1; j++)
                for (var i = -L - 1; i <= L + 1; i++)
                {
                    if (!ins(i, j))
                    {
                        if (w != 0 && (ins(i - 1, j) || ins(i + 1, j) || ins(i, j - 1) || ins(i, j + 1))) p.dot(X + i, Y + j, R[Math.Max(0, n - 6)], a * 0.9);
                        continue;
                    }
                    int c;
                    if (w == 0) c = i == 0 && j == 0 ? WHITE : Math.Abs(i) + Math.Abs(j) >= L ? R[n - 3] : R[n - 2];
                    else if (i == 0 && j == 0) c = WHITE;
                    else if (i == 0 || j == 0) c = Math.Abs(i) + Math.Abs(j) < L ? R[n - 2] : R[n - 3];
                    else c = i < 0 || j < 0 ? R[n - 3] : R[n - 5];
                    if (glint && ((i == 0 && j == -L) || (i == -L && j == 0))) c = WHITE;
                    p.dot(X + i, Y + j, c, a);
                }
        }
    }
}
