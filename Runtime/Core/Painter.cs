// The painter draws into a frame's two buffers: `color` (opaque pixels, faded with ordered dither, never
// blended) and `light` (additive glow, composited on top). Effects draw in local coordinates around their
// origin; the painter places, mirrors and rotates them, so an effect never needs to know where it is.
//
// Member names are the JS ones (C, L, tx, ty, fx, cs, sn, ox, oy, put, add, blendPx, each ...): some effects use
// them directly. Every shape goes through put/add/blendPx, which a subclass may override (clipping painters).
// Colors and alphas that JS takes as "a number or a function" are Ink / Amount here (see Ink.cs).
// JS p.get() reads a Uint32Array: get() returns uint.
// port-of: src/core/painter.js@4f397dbf558e29ad04fcba9e45488b4ee588bb39
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx
{
    /// <summary>What a shade() callback writes: c (color), a (alpha), l (light color, defaults to c), k (light amount).</summary>
    public sealed class ShadeOut
    {
        public int c;
        public double a = 1;
        public int l;
        public double k;
    }

    /// <summary>A shade() callback: return a color, or 0 and set o.c / o.a / o.l / o.k. Return 0 with o.c 0 to leave the pixel.</summary>
    public delegate int Shader(double x, double y, ShadeOut o);

    /// <summary>A mask: w x h cells, nonzero where set.</summary>
    public sealed class Mask
    {
        public int w;
        public int h;
        public byte[] data;
        public string id;
    }

    public sealed class SpriteOpts
    {
        public double scale = 1;
        public double a = 1;
        public bool flip;
        public bool flipY;
        public int? tint;
    }

    public sealed class TextOpts
    {
        public string font = "mini";
        public double scale = 1;
        public string align = "left";
        public int? outline;
        public int? shadow;
        public double a = 1;
    }

    public class Painter
    {
        // 4x4 ordered (Bayer) thresholds: a pixel at alpha a is drawn when a is above its cell's threshold.
        public static readonly double[] BAYER = MakeBayer();
        private static readonly ShadeOut OUT = new ShadeOut();
        private static readonly SpriteOpts NoSpriteOpts = new SpriteOpts();
        private static readonly TextOpts NoTextOpts = new TextOpts();

        private static double[] MakeBayer()
        {
            var v = new[] { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            var o = new double[16];
            for (var i = 0; i < 16; i++) o[i] = (v[i] + 0.5) / 16;
            return o;
        }

        public readonly Frame frame;
        public int w, h, ox, oy;
        public int[] C, L;
        public double tx, ty, fx = 1, cs = 1, sn;
        public double fade = 1, lightK = 1;
        public string layer = "front";

        public Painter(Frame frame)
        {
            this.frame = frame;
            reset();
        }

        /// <summary>Re-read the frame and clear placement, fade and light strength.</summary>
        public Painter reset()
        {
            var f = frame;
            w = f.w; h = f.h; ox = f.ox; oy = f.oy; C = f.color; L = f.light;
            tx = 0; ty = 0; fx = 1; cs = 1; sn = 0;
            fade = 1; lightK = 1; layer = "front";
            return this;
        }

        /// <summary>Put the effect's origin at (x, y) in frame space, mirrored if flip, rotated by angle (radians).</summary>
        public Painter place(double x, double y, bool flip = false, double angle = 0)
        {
            tx = x; ty = y; fx = flip ? -1 : 1; cs = cos(angle); sn = sin(angle);
            return this;
        }

        // ---- transforms: local (effect) space <-> screen (frame) space
        public double toX(double x, double y) => tx + x * fx * cs - y * sn;
        public double toY(double x, double y) => ty + x * fx * sn + y * cs;
        public double fromX(double sx, double sy) { double dx = sx - tx, dy = sy - ty; return (dx * cs + dy * sn) * fx; }
        public double fromY(double sx, double sy) { double dx = sx - tx, dy = sy - ty; return -dx * sn + dy * cs; }
        // the screen pixel of the local pixel cell holding (x, y): mirrors and rotations land on whole cells
        public int cellX(double x, double y) => (int)Math.Floor(toX(Math.Floor(x) + 0.5, Math.Floor(y) + 0.5));
        public int cellY(double x, double y) => (int)Math.Floor(toY(Math.Floor(x) + 0.5, Math.Floor(y) + 0.5));

        // ---- raw writes, screen space, whole pixels. Color 0 means "nothing": it never erases what's there.
        public virtual void put(int sx, int sy, int c, double a = 1)
        {
            if (c == 0) return;
            a *= fade;
            if (a < 1 && a <= BAYER[((sy & 3) << 2) | (sx & 3)]) return;
            int x = sx - ox, y = sy - oy;
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            C[y * w + x] = c;
        }

        public virtual void add(int sx, int sy, int c, double k = 1)
        {
            k *= fade * lightK;
            if (k <= 0.004) return;
            int x = sx - ox, y = sy - oy;
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            int i = y * w + x, d = L[i];
            var r = i32(Math.Min(255, (d & 255) + (c & 255) * k));
            var g = i32(Math.Min(255, ((d >> 8) & 255) + ((c >> 8) & 255) * k));
            var b = i32(Math.Min(255, ((d >> 16) & 255) + ((c >> 16) & 255) * k));
            L[i] = unchecked((255 << 24) | (b << 16) | (g << 8) | r);
        }

        /// <summary>
        /// Blend a color over what's there at alpha a (0..1), keeping the result's own alpha: soft smoke, vapour and
        /// mist. Use dithered dot() for hard pixel fades and blend() for translucent volumes.
        /// </summary>
        public virtual void blendPx(int sx, int sy, int c, double a)
        {
            a *= fade;
            if (c == 0 || a <= 0.004) return;
            int x = sx - ox, y = sy - oy;
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            int i = y * w + x, d = C[i];
            double da = (double)((uint)d >> 24) / 255, oa = a + da * (1 - a), k = a / oa;
            var r = i32((c & 255) * k + (d & 255) * (1 - k)) & 255;
            var g = i32(((c >> 8) & 255) * k + ((d >> 8) & 255) * (1 - k)) & 255;
            var b = i32(((c >> 16) & 255) * k + ((d >> 16) & 255) * (1 - k)) & 255;
            C[i] = ((i32(oa * 255) & 255) << 24) | (b << 16) | (g << 8) | r;
        }

        /// <summary>Translucent pixel at a local point.</summary>
        public void blend(double x, double y, int c, double a) => blendPx(cellX(x, y), cellY(x, y), c, a);

        /// <summary>A translucent disc: puffs of smoke, vapour, dust. c and a may be functions of (d: 0 center..1 rim, angle).</summary>
        public void disc(double cx, double cy, double r, Ink c, Amount a)
        {
            if (r < 0.5)
            {
                blend(cx, cy, c.At(0, 0), a.At(0, 0));
                return;
            }
            if (!box(cx - r, cy - r, cx + r, cy + r, out var sx0, out var sx1, out var sy0, out var sy1)) return;
            for (var sy = sy0; sy <= sy1; sy++)
                for (var sx = sx0; sx <= sx1; sx++)
                {
                    double pcx = sx + 0.5, pcy = sy + 0.5, x = fromX(pcx, pcy), y = fromY(pcx, pcy);
                    double dx = x - cx, dy = y - cy, d2 = dx * dx + dy * dy;
                    if (d2 > r * r) continue;
                    double d = Math.Sqrt(d2) / r, ang = Math.Atan2(dy, dx);
                    blendPx(sx, sy, c.At(d, ang), a.At(d, ang));
                }
        }

        /// <summary>Read back the color under a local point (0 if empty), unsigned like a JS Uint32Array read.</summary>
        public uint get(double x, double y)
        {
            int sx = cellX(x, y) - ox, sy = cellY(x, y) - oy;
            return sx < 0 || sy < 0 || sx >= w || sy >= h ? 0 : (uint)C[sy * w + sx];
        }

        // ---- pixels
        /// <summary>One opaque pixel.</summary>
        public void px(double x, double y, int c) => put(cellX(x, y), cellY(x, y), c, 1);

        /// <summary>One pixel at alpha a (0..1), faded by ordered dither.</summary>
        public void dot(double x, double y, int c, double a = 1)
        {
            if (a > 0) put(cellX(x, y), cellY(x, y), c, a);
        }

        /// <summary>Add light to one pixel.</summary>
        public void light(double x, double y, int c, double k = 1) => add(cellX(x, y), cellY(x, y), c, k);

        /// <summary>
        /// The screen box of pixels whose centers fall in the local box [x0, x1] x [y0, y1], clipped to the frame.
        /// False when it is empty (JS's loops then run zero times, NaN and infinite boxes included).
        /// </summary>
        public bool box(double x0, double y0, double x1, double y1, out int sx0, out int sx1, out int sy0, out int sy1)
        {
            double ax = double.PositiveInfinity, bx = double.NegativeInfinity, ay = double.PositiveInfinity, by = double.NegativeInfinity;
            for (var k = 0; k < 4; k++)
            {
                double x = (k & 1) != 0 ? x1 : x0, y = (k & 2) != 0 ? y1 : y0, sx = toX(x, y), sy = toY(x, y);
                if (sx < ax) ax = sx;
                if (sx > bx) bx = sx;
                if (sy < ay) ay = sy;
                if (sy > by) by = sy;
            }
            double fx0 = Math.Max(Math.Floor(ax), ox), fx1 = Math.Min(Math.Ceiling(bx), ox + w - 1);
            double fy0 = Math.Max(Math.Floor(ay), oy), fy1 = Math.Min(Math.Ceiling(by), oy + h - 1);
            if (!(fx0 <= fx1) || !(fy0 <= fy1))
            {
                sx0 = sx1 = sy0 = sy1 = 0;
                return false;
            }
            sx0 = (int)fx0; sx1 = (int)fx1; sy0 = (int)fy0; sy1 = (int)fy1;
            return true;
        }

        /// <summary>
        /// Visit every screen pixel whose center falls in the local box [x0, x1] x [y0, y1], with that center in
        /// local space: fn(lx, ly, sx, sy). The basis of every filled shape, so shapes mirror and rotate exactly.
        /// </summary>
        public void each(double x0, double y0, double x1, double y1, Action<double, double, int, int> fn)
        {
            if (!box(x0, y0, x1, y1, out var sx0, out var sx1, out var sy0, out var sy1)) return;
            for (var sy = sy0; sy <= sy1; sy++)
                for (var sx = sx0; sx <= sx1; sx++)
                {
                    double cx = sx + 0.5, cy = sy + 0.5;
                    fn(fromX(cx, cy), fromY(cx, cy), sx, sy);
                }
        }

        /// <summary>
        /// A pixel shader over a local box. fn(x, y, out) returns a color, or sets out.c (color), out.a (alpha),
        /// out.l (light color, defaults to out.c) and out.k (light amount). Return 0 to leave the pixel alone.
        /// </summary>
        public void shade(double x0, double y0, double x1, double y1, Shader fn)
        {
            if (!box(x0, y0, x1, y1, out var sx0, out var sx1, out var sy0, out var sy1)) return;
            var o = OUT;
            for (var sy = sy0; sy <= sy1; sy++)
                for (var sx = sx0; sx <= sx1; sx++)
                {
                    double pcx = sx + 0.5, pcy = sy + 0.5;
                    double lx = fromX(pcx, pcy), ly = fromY(pcx, pcy);
                    o.c = 0; o.a = 1; o.l = 0; o.k = 0;
                    var ret = fn(lx, ly, o);
                    var c = ret != 0 ? ret : o.c;
                    if (c != 0) put(sx, sy, c, o.a);
                    if (o.k > 0) add(sx, sy, o.l != 0 ? o.l : c, o.k);
                }
        }

        // ---- shapes. Colors (c) and alphas (a) can be numbers or functions of the shape's own coordinates.
        /// <summary>1 px line. c and a may be functions of u (0 at the start, 1 at the end).</summary>
        public void line(double x0, double y0, double x1, double y1, Ink c, Amount a = default)
        {
            int sx = cellX(x0, y0), sy = cellY(x0, y0);
            int ex = cellX(x1, y1), ey = cellY(x1, y1);
            int dx = Math.Abs(ex - sx), dy = -Math.Abs(ey - sy), stepx = sx < ex ? 1 : -1, stepy = sy < ey ? 1 : -1;
            var n = Math.Max(dx, -dy);
            if (n == 0) n = 1;
            int err = dx + dy, i = 0;
            for (;;)
            {
                var u = (double)i++ / n;
                put(sx, sy, c.At(u), a.At(u));
                if (sx == ex && sy == ey) break;
                var e2 = 2 * err;
                if (e2 >= dy) { err += dy; sx += stepx; }
                if (e2 <= dx) { err += dx; sy += stepy; }
            }
        }

        /// <summary>Lines through a list of points [[x, y], ...].</summary>
        public void polyline(IReadOnlyList<double[]> pts, Ink c, Amount a = default)
        {
            for (var i = 1; i < pts.Count; i++) line(pts[i - 1][0], pts[i - 1][1], pts[i][0], pts[i][1], c, a);
        }

        /// <summary>Thick segment with round ends. c and a may be functions of (u along, v across: 0 center, 1 edge).</summary>
        public void beam(double x0, double y0, double x1, double y1, double width, Ink c, Amount a = default)
        {
            double r = width / 2, dx = x1 - x0, dy = y1 - y0, L2 = dx * dx + dy * dy;
            if (!truthy(L2)) L2 = 1e-9;
            if (!box(Math.Min(x0, x1) - r, Math.Min(y0, y1) - r, Math.Max(x0, x1) + r, Math.Max(y0, y1) + r, out var sx0, out var sx1, out var sy0, out var sy1)) return;
            for (var sy = sy0; sy <= sy1; sy++)
                for (var sx = sx0; sx <= sx1; sx++)
                {
                    double pcx = sx + 0.5, pcy = sy + 0.5, x = fromX(pcx, pcy), y = fromY(pcx, pcy);
                    double u = clamp(((x - x0) * dx + (y - y0) * dy) / L2), px = x0 + dx * u - x, py = y0 + dy * u - y;
                    var d2 = px * px + py * py;
                    if (d2 > r * r) continue;
                    var v = Math.Sqrt(d2) / r;
                    var cc = c.At(u, v);
                    var aa = a.At(u, v);
                    if (cc != 0) put(sx, sy, cc, aa);
                }
        }

        /// <summary>Filled disc. c and a may be functions of (d: 0 center to 1 rim, angle).</summary>
        public void circle(double cx, double cy, double r, Ink c, Amount a = default)
        {
            if (r < 0.6)
            {
                dot(cx, cy, c.At(0, 0), a.At(0, 0));
                return;
            }
            if (!box(cx - r, cy - r, cx + r, cy + r, out var sx0, out var sx1, out var sy0, out var sy1)) return;
            for (var sy = sy0; sy <= sy1; sy++)
                for (var sx = sx0; sx <= sx1; sx++)
                {
                    double pcx = sx + 0.5, pcy = sy + 0.5, x = fromX(pcx, pcy), y = fromY(pcx, pcy);
                    double dx = x - cx, dy = y - cy, d2 = dx * dx + dy * dy;
                    if (d2 > r * r) continue;
                    double d = Math.Sqrt(d2) / r, ang = Math.Atan2(dy, dx);
                    var cc = c.At(d, ang);
                    var aa = a.At(d, ang);
                    if (cc != 0) put(sx, sy, cc, aa);
                }
        }

        /// <summary>Ellipse. c and a may be functions of (d: 0 center to 1 rim, angle).</summary>
        public void ellipse(double cx, double cy, double rx, double ry, Ink c, Amount a = default)
        {
            if (rx <= 0 || ry <= 0) return;
            if (!box(cx - rx, cy - ry, cx + rx, cy + ry, out var sx0, out var sx1, out var sy0, out var sy1)) return;
            for (var sy = sy0; sy <= sy1; sy++)
                for (var sx = sx0; sx <= sx1; sx++)
                {
                    double pcx = sx + 0.5, pcy = sy + 0.5, x = fromX(pcx, pcy), y = fromY(pcx, pcy);
                    double dx = (x - cx) / rx, dy = (y - cy) / ry, d2 = dx * dx + dy * dy;
                    if (d2 > 1) continue;
                    double d = Math.Sqrt(d2), ang = Math.Atan2(dy, dx);
                    var cc = c.At(d, ang);
                    var aa = a.At(d, ang);
                    if (cc != 0) put(sx, sy, cc, aa);
                }
        }

        /// <summary>Ring from radius r - w to r. c and a may be functions of (v: 0 inner to 1 outer, angle).</summary>
        public void ring(double cx, double cy, double r, double w, Ink c, Amount a = default)
        {
            var r0 = Math.Max(0, r - w);
            if (!box(cx - r, cy - r, cx + r, cy + r, out var sx0, out var sx1, out var sy0, out var sy1)) return;
            for (var sy = sy0; sy <= sy1; sy++)
                for (var sx = sx0; sx <= sx1; sx++)
                {
                    double pcx = sx + 0.5, pcy = sy + 0.5, x = fromX(pcx, pcy), y = fromY(pcx, pcy);
                    double dx = x - cx, dy = y - cy, d2 = dx * dx + dy * dy;
                    if (d2 > r * r || d2 < r0 * r0) continue;
                    double v = w > 0 ? (Math.Sqrt(d2) - r0) / orOne(r - r0) : 1, ang = Math.Atan2(dy, dx);
                    var cc = c.At(v, ang);
                    var aa = a.At(v, ang);
                    if (cc != 0) put(sx, sy, cc, aa);
                }
        }

        /// <summary>
        /// Band of a ring from angle a0 to a1 (radians, a1 > a0), radius r - w to r: the slash and smear shape.
        /// c and a may be functions of (u: 0 at a0 to 1 at a1, v: 0 inner to 1 outer). w can be a function of u
        /// for a crescent that tapers at both ends.
        /// </summary>
        public void arc(double cx, double cy, double r, Amount w, double a0, double a1, Ink c, Amount a = default)
        {
            var span = a1 - a0;
            if (!box(cx - r, cy - r, cx + r, cy + r, out var sx0, out var sx1, out var sy0, out var sy1)) return;
            for (var sy = sy0; sy <= sy1; sy++)
                for (var sx = sx0; sx <= sx1; sx++)
                {
                    double pcx = sx + 0.5, pcy = sy + 0.5, x = fromX(pcx, pcy), y = fromY(pcx, pcy);
                    double dx = x - cx, dy = y - cy, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > r) continue;
                    var ang = Math.Atan2(dy, dx) - a0;
                    ang -= Math.Floor(ang / (Math.PI * 2)) * Math.PI * 2;
                    if (ang > span) continue;
                    double u = ang / span, ww = w.At(u);
                    if (ww <= 0 || d < r - ww) continue;
                    var v = (d - (r - ww)) / ww;
                    var cc = c.At(u, v);
                    var aa = a.At(u, v);
                    if (cc != 0) put(sx, sy, cc, aa);
                }
        }

        /// <summary>Filled rectangle.</summary>
        public void rect(double x, double y, double w, double h, int c, double a = 1)
        {
            if (sn == 0)
            {
                double X0 = round(x), Y0 = round(y), X1 = round(x + w), Y1 = round(y + h);
                for (var yy = Y0; yy < Y1; yy++)
                    for (var xx = X0; xx < X1; xx++) put(cellX(xx, yy), cellY(xx, yy), c, a);
                return;
            }
            if (!box(x, y, x + w, y + h, out var sx0, out var sx1, out var sy0, out var sy1)) return;
            for (var sy = sy0; sy <= sy1; sy++)
                for (var sx = sx0; sx <= sx1; sx++)
                {
                    double pcx = sx + 0.5, pcy = sy + 0.5, lx = fromX(pcx, pcy), ly = fromY(pcx, pcy);
                    if (lx < x || ly < y || lx >= x + w || ly >= y + h) continue;
                    if (c != 0) put(sx, sy, c, a);
                }
        }

        /// <summary>Filled polygon from points [[x, y], ...] (even-odd rule). c and a may be functions of (x, y).</summary>
        public void poly(IReadOnlyList<double[]> pts, Ink c, Amount a = default)
        {
            double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
            foreach (var q in pts)
            {
                double x = q[0], y = q[1];
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
            }
            var n = pts.Count;
            if (!box(x0, y0, x1, y1, out var sx0, out var sx1, out var sy0, out var sy1)) return;
            for (var sy = sy0; sy <= sy1; sy++)
                for (var sx = sx0; sx <= sx1; sx++)
                {
                    double pcx = sx + 0.5, pcy = sy + 0.5, x = fromX(pcx, pcy), y = fromY(pcx, pcy);
                    var inside = false;
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        double xi = pts[i][0], yi = pts[i][1], xj = pts[j][0], yj = pts[j][1];
                        if (yi > y != yj > y && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) inside = !inside;
                    }
                    if (!inside) continue;
                    var cc = c.At(x, y);
                    var aa = a.At(x, y);
                    if (cc != 0) put(sx, sy, cc, aa);
                }
        }

        public void tri(double x0, double y0, double x1, double y1, double x2, double y2, Ink c, Amount a = default) =>
            poly(new[] { new[] { x0, y0 }, new[] { x1, y1 }, new[] { x2, y2 } }, c, a);

        // ---- light
        /// <summary>Radial glow into the light buffer: k at the center, falling to 0 at radius r. Virtual because weather's
        /// clipped painter replaces it (JS swaps the method on the painter it hands to helpers like sparkle).</summary>
        public virtual void glow(double x, double y, double r, int c, double k = 0.5)
        {
            if (r < 1 || k <= 0.004) return;
            double cx = toX(x, y), cy = toY(x, y);
            double x0 = Math.Floor(cx - r), x1 = Math.Ceiling(cx + r), y0 = Math.Floor(cy - r), y1 = Math.Ceiling(cy + r);
            for (var sy = y0; sy <= y1; sy++)
            {
                var dy = (sy + 0.5 - cy) / r;
                for (var sx = x0; sx <= x1; sx++)
                {
                    double dx = (sx + 0.5 - cx) / r, d = dx * dx + dy * dy;
                    if (d >= 1) continue;
                    var f = 1 - Math.Sqrt(d);
                    add((int)sx, (int)sy, c, f * f * k);
                }
            }
        }

        /// <summary>Glow around a segment (a soft beam of light).</summary>
        public void glowLine(double x0, double y0, double x1, double y1, double r, int c, double k = 0.5)
        {
            if (r < 1 || k <= 0.004) return;
            double ax = toX(x0, y0), ay = toY(x0, y0), bx = toX(x1, y1), by = toY(x1, y1);
            double dx = bx - ax, dy = by - ay, L2 = dx * dx + dy * dy;
            if (!truthy(L2)) L2 = 1e-9;
            double X0 = Math.Floor(Math.Min(ax, bx) - r), X1 = Math.Ceiling(Math.Max(ax, bx) + r);
            double Y0 = Math.Floor(Math.Min(ay, by) - r), Y1 = Math.Ceiling(Math.Max(ay, by) + r);
            for (var sy = Y0; sy <= Y1; sy++)
                for (var sx = X0; sx <= X1; sx++)
                {
                    double px = sx + 0.5, py = sy + 0.5, u = clamp(((px - ax) * dx + (py - ay) * dy) / L2);
                    double ex = ax + dx * u - px, ey = ay + dy * u - py, d = Math.Sqrt(ex * ex + ey * ey) / r;
                    if (d >= 1) continue;
                    var f = 1 - d;
                    add((int)sx, (int)sy, c, f * f * k);
                }
        }

        /// <summary>Glow hugging a circle of radius R (a shockwave's light), falling off over width r.</summary>
        public void glowRing(double x, double y, double R, double r, int c, double k = 0.5)
        {
            if (r < 1 || k <= 0.004) return;
            double cx = toX(x, y), cy = toY(x, y), E = R + r;
            for (var sy = Math.Floor(cy - E); sy <= Math.Ceiling(cy + E); sy++)
                for (var sx = Math.Floor(cx - E); sx <= Math.Ceiling(cx + E); sx++)
                {
                    var d = Math.Abs(hypot(sx + 0.5 - cx, sy + 0.5 - cy) - R) / r;
                    if (d >= 1) continue;
                    var f = 1 - d;
                    add((int)sx, (int)sy, c, f * f * k);
                }
        }

        // ---- sprites, text, masks
        /// <summary>
        /// A little sprite from strings: rows like ["..##..", ".#oo#."], pal maps characters to colors
        /// ({ '#': "#222034", 'o': ... }); "." and " " are empty. Top-left at (x, y).
        /// opts: { scale, a, flip (mirror left-right), flipY (upside down), tint (draw every pixel in one color) }.
        /// </summary>
        public void sprite(IReadOnlyList<string> rows, IReadOnlyDictionary<char, string> pal, double x, double y, SpriteOpts opts = null) =>
            spriteOf(rows, ch => pal.TryGetValue(ch, out var v) ? hex(v) : 0, x, y, opts);

        public void sprite(IReadOnlyList<string> rows, IReadOnlyDictionary<char, int> pal, double x, double y, SpriteOpts opts = null) =>
            spriteOf(rows, ch => pal.TryGetValue(ch, out var v) ? v : 0, x, y, opts);

        private void spriteOf(IReadOnlyList<string> s, Func<char, int> pal, double x, double y, SpriteOpts opts)
        {
            opts ??= NoSpriteOpts;
            double k = opts.scale, a = opts.a;
            var W = s.Count > 0 ? s[0].Length : 0;
            for (var r = 0; r < s.Count; r++)
                for (var q = 0; q < s[r].Length; q++)
                {
                    var ch = s[r][q];
                    if (ch == '.' || ch == ' ') continue;
                    var c = opts.tint ?? pal(ch);
                    if (c == 0) continue;
                    int col = opts.flip ? W - 1 - q : q, row = opts.flipY ? s.Count - 1 - r : r;
                    if (k == 1) dot(x + col, y + row, c, a);
                    else rect(x + col * k, y + row * k, k, k, c, a);
                }
        }

        /// <summary>
        /// Pixel text. opts: { font: "mini" (3x5) | "big" (5x7), scale, align: "left" | "center" | "right",
        /// outline: color, shadow: color, a }. (x, y) is the top of the text, at the left, center or right.
        /// c may be a function of the font pixel (gx, gy).
        /// </summary>
        public void text(string str, double x, double y, Ink c, TextOpts opts = null)
        {
            opts ??= NoTextOpts;
            var font = opts.font ?? "mini";
            double k = opts.scale, a = opts.a, w = textWidth(str, font) * k;
            double left = round(opts.align == "center" ? x - w / 2 : opts.align == "right" ? x - w : x), top = round(y);
            var ol = opts.outline;
            var sh = opts.shadow;
            if (ol.HasValue) rasterText(str, font, (gx, gy) => rect(left + gx * k - 1, top + gy * k - 1, k + 2, k + 2, ol.Value, a));
            if (sh.HasValue) rasterText(str, font, (gx, gy) => rect(left + gx * k + 1, top + gy * k + 1, k, k, sh.Value, a));
            rasterText(str, font, (gx, gy) => rect(left + gx * k, top + gy * k, k, k, c.At(gx, gy), a));
        }

        /// <summary>Size of text in pixels: [w, h].</summary>
        public double[] measure(string str, TextOpts opts = null)
        {
            opts ??= NoTextOpts;
            var k = opts.scale;
            var font = opts.font ?? "mini";
            return new[] { textWidth(str, font) * k, FONTS[font].h * k };
        }

        /// <summary>Fill a mask ({ w, h, data }) with its top-left at (x, y). c and a may be functions of (mx, my).</summary>
        public void mask(Mask m, double x, double y, Ink c, Amount a = default)
        {
            for (var my = 0; my < m.h; my++)
                for (var mx = 0; mx < m.w; mx++)
                    if (m.data[my * m.w + mx] != 0) dot(x + mx, y + my, c.At(mx, my), a.At(mx, my));
        }

        /// <summary>The 1 px outline just outside a mask.</summary>
        public void outline(Mask m, double x, double y, Ink c, Amount a = default)
        {
            bool at(int mx, int my) => mx >= 0 && my >= 0 && mx < m.w && my < m.h && m.data[my * m.w + mx] != 0;
            for (var my = -1; my <= m.h; my++)
                for (var mx = -1; mx <= m.w; mx++)
                    if (!at(mx, my) && (at(mx - 1, my) || at(mx + 1, my) || at(mx, my - 1) || at(mx, my + 1)))
                        dot(x + mx, y + my, c.At(mx, my), a.At(mx, my));
        }
    }
}
