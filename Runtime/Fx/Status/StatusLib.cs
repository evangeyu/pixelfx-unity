// Shared by the status effects: the character's shape, noise that loops, and the toolkit's flame, smoke
// and ember particles drawn from their age alone, so loops stay seamless.
// The flame tongue, flame puff, smoke and ember recipes are adapted from Sprite Fusion's open-source fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// The shaded, outlined icons are adapted from Sprite Fusion's open-source heal
// (https://www.spritefusion.com/pixel-art-vfx/heal), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/_lib.js@107093a6662c32009aed9882956163caf35a185d
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class ActorShape
    {
        public int w, h;
        public byte[] data;
        public List<(int x, int y)> body;
        public List<(int x, int y)> up;
        public List<(int x, int y, int dir)> side;
        public List<(int x, int y, double nx, double ny)> outline;
        public int[] top;
        public (int l, int r)[] rows;

        public bool on(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && data[y * w + x] > 0;
    }

    public sealed class EyeInfo
    {
        public int x0, x1, y0, y1, skin;
        public List<(int x, int y)> px;
    }

    public static class StatusLib
    {
        [ThreadStatic] private static ConditionalWeakTable<Mask, ActorShape> _SHAPES;
        private static ConditionalWeakTable<Mask, ActorShape> SHAPES => _SHAPES ??= new ConditionalWeakTable<Mask, ActorShape>();
        [ThreadStatic] private static ConditionalWeakTable<Mask, List<EyeInfo>> _EYES;
        private static ConditionalWeakTable<Mask, List<EyeInfo>> EYES => _EYES ??= new ConditionalWeakTable<Mask, List<EyeInfo>>();

        public static ActorShape shape(Actor a)
        {
            var m = a.mask;
            if (SHAPES.TryGetValue(m, out var cached)) return cached;
            int w = m.w, h = m.h;
            var data = m.data;
            bool on(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && data[y * w + x] > 0;
            var body = new List<(int, int)>();
            var up = new List<(int, int)>();
            var side = new List<(int, int, int)>();
            var outline = new List<(int, int, double, double)>();
            var top = new int[w];
            var rows = new (int, int)[h];
            for (var x = 0; x < w; x++)
            {
                var y = 0;
                while (y < h && !on(x, y)) y++;
                top[x] = y < h ? y : -1;
            }
            for (var y = 0; y < h; y++)
            {
                int l = -1, r = -1;
                for (var x = 0; x < w; x++)
                {
                    if (!on(x, y)) continue;
                    if (l < 0) l = x;
                    r = x;
                    body.Add((x, y));
                    if (!on(x, y - 1)) up.Add((x, y));
                    if (!on(x - 1, y)) side.Add((x, y, -1));
                    if (!on(x + 1, y)) side.Add((x, y, 1));
                }
                rows[y] = (l, r);
            }
            for (var y = -1; y <= h; y++)
                for (var x = -1; x <= w; x++)
                {
                    if (on(x, y)) continue;
                    double nx = 0, ny = 0;
                    for (var dy = -1; dy <= 1; dy++)
                        for (var dx = -1; dx <= 1; dx++)
                            if (on(x + dx, y + dy))
                            {
                                nx -= dx;
                                ny -= dy;
                            }
                    if (on(x - 1, y) || on(x + 1, y) || on(x, y - 1) || on(x, y + 1))
                    {
                        double l = hypot(nx, ny);
                        if (l == 0) l = 1;
                        outline.Add((x, y, nx / l, ny / l));
                    }
                }
            var s = new ActorShape { w = w, h = h, data = data, body = body, up = up, side = side, outline = outline, top = top, rows = rows };
            SHAPES.Add(m, s);
            return s;
        }

        public static int colorAt(Actor a, int x, int y) =>
            a.pixels != null ? a.pixels[y * a.mask.w + x] : (a.mask.data[y * a.mask.w + x] != 0 ? unchecked((int)0xff6b6b6b) : 0);

        public static double wnoise(double x, double P, double seed = 0)
        {
            double i = Math.Floor(x), f = x - i, u = f * f * (3 - 2 * f);
            double a = rand(wrap(i, P), seed), b = rand(wrap(i + 1, P), seed);
            return (a + (b - a) * u) * 2 - 1;
        }

        public static double tnoise(double t, double D, double f, double seed = 0, double off = 0)
        {
            double P = Math.Max(2, round(f * D));
            return wnoise((t / D) * P + off, P, seed);
        }

        public static double travel(double v, double g, double d, double a) =>
            d > 0 ? (g / d) * a + ((v - g / d) * (1 - exp(-d * a))) / d : v * a + 0.5 * g * a * a;

        public static readonly (double lw, double lh, int ri)[] LAYERS = { (1, 1, 6), (0.76, 0.86, 4), (0.54, 0.68, 2), (0.3, 0.42, 0) };

        public static void tongue(Painter p, double x, double y, double h, double w, double sx, int[] F, double t, double D, double n, (double lw, double lh, int ri)[] layers = null)
        {
            if (h < 1) return;
            layers ??= LAYERS;
            foreach (var (lw, lh, ri) in layers)
            {
                if (ri == 0 && h < 4) continue;
                double H = h * lh;
                int col = F[ri];
                for (var r = 0; r <= H; r++)
                {
                    double u = r / Math.Max(1, H);
                    double half = w * lw * pow(1 - u, 0.85) * Math.Min(1, (r + 1.5) / 3.5) + tnoise(t, D, 9, n, r * 0.45) * 0.5;
                    if (half < 0.3) continue;
                    double cx = x + sx * u * u * lh + tnoise(t, D, 4, n + 7, r * 0.2) * u * 1.1;
                    int x0 = roundi(cx - half), x1 = roundi(cx + half), py = roundi(y - r);
                    for (var px = x0; px <= x1; px++) p.px(px, py, col);
                }
            }
        }

        public static void flame(Painter p, double x, double y, double size, double u, int[] F, double heatSeed = 0)
        {
            int n = F.Length;
            double k = 1 - u;
            double heat = Math.Min(0.999, pow(u, 0.62) + heatSeed * 0.1);
            int idx = Math.Min(n - 2, (int)Math.Floor(heat * (n - 1)));
            double r = size * (0.55 + 0.45 * Math.Min(1, u * 7)) * (1 - u * 0.55);
            int c = F[idx];
            if (idx >= n - 2)
            {
                p.disc(x, y, r, c, Math.Min(1, k * 3) * 0.85);
                return;
            }
            p.circle(x, y, r, F[Math.Min(n - 1, idx + 2)]);
            p.circle(x - r * 0.16, y - r * 0.22, r * 0.78, c);
            if (r > 1.6) p.circle(x, y - r * 0.9, r * 0.42, c);
            if (idx <= 3 && r > 1.8) p.circle(x - r * 0.28, y - r * 0.34, r * 0.36, F[Math.Max(0, idx - 1)]);
            if (idx < 6) p.glow(x, y, r * 2.4 + 2, c, 0.18 * k);
        }

        private static int rampAt(int[] r, double t) => r[Math.Min(r.Length - 1, Math.Max(0, (int)Math.Floor(t * r.Length)))];

        public static void smoke(Painter p, double x, double y, double size, double u, int col, double k = 1, int warm = 0)
        {
            double r = size * (0.65 + Math.Min(1, u * 2.5) * 0.45 + u * 0.4);
            double a = Math.Min(1, u * 12) * Math.Min(1, (1 - u) * 2.4) * 0.58 * k;
            if (a <= 0.01) return;
            int c = col != 0 ? mix(col, rampAt(SMOKE_RAMP, u), u) : rampAt(SMOKE_RAMP, u * 1.05);
            p.disc(x, y, r, c, a * 0.45);
            p.disc(x + r * 0.05, y + r * 0.06, r * 0.74, c, a * 0.62);
            if (warm != 0 && u < 0.6) p.disc(x + r * 0.1, y + r * 0.3, r * 0.56, mix(c, warm, 0.5), a * 0.7 * (1 - u / 0.6));
            if (u < 0.5) p.disc(x - r * 0.22, y - r * 0.3, r * 0.5, mix(c, WHITE, 0.12), a * 0.4 * (1 - u * 2));
        }

        public static void ember(Painter p, double x, double y, double u, int[] E, double ph, double k = 1)
        {
            double left = 1 - u;
            if (left < 0.22 && sin(ph * 40) < 0) return;
            int c = left > 0.5 ? (sin(ph * 22) > -0.2 ? E[0] : E[1]) : left > 0.22 ? E[1] : E[2];
            p.px(x, y, c);
            p.glow(x, y, 3, c, 0.32 * left * k);
        }

        public static void haze(Painter p, double x, double y, double rx, double ry, int col, double a)
        {
            if (a <= 0.01 || rx < 0.5 || ry < 0.5) return;
            int py0 = (int)Math.Floor(y - ry), py1 = (int)Math.Ceiling(y + ry);
            int px0 = (int)Math.Floor(x - rx), px1 = (int)Math.Ceiling(x + rx);
            for (var py = py0; py <= py1; py++)
                for (var px = px0; px <= px1; px++)
                {
                    double dx = (px + 0.5 - x) / rx, dy = (py + 0.5 - y) / ry, d = dx * dx + dy * dy;
                    if (d < 1) p.blend(px, py, col, a * (1 - d));
                }
        }

        public static Func<int, int, char> bitmap(string[] rows, int k = 1, bool flip = false)
        {
            int h = rows.Length, w = rows[0].Length, ox = (w * k) / 2, oy = (h * k) / 2;
            return (dx, dy) =>
            {
                int bx = (int)Math.Floor((double)(dx + ox) / k);
                int by = (int)Math.Floor((double)(dy + oy) / k);
                if (bx < 0 || by < 0 || bx >= w || by >= h) return '\0';
                if (flip) bx = w - 1 - bx;
                char c = rows[by][bx];
                return c == '.' ? '\0' : c;
            };
        }

        public static void icon(Painter p, double x, double y, int ext, Func<int, int, char> inside, int[] R, double a = 1, Dictionary<char, int> paint = null)
        {
            double X = round(x), Y = round(y);
            bool at(int dx, int dy) => inside(dx, dy) != '\0';
            for (var dy = -ext - 1; dy <= ext + 1; dy++)
                for (var dx = -ext - 1; dx <= ext + 1; dx++)
                {
                    char ch = inside(dx, dy);
                    int c;
                    if (ch != '\0')
                    {
                        if (paint != null && paint.TryGetValue(ch, out var pc)) c = pc;
                        else
                        {
                            bool top = !at(dx, dy - 1), left = !at(dx - 1, dy), bottom = !at(dx, dy + 1), right = !at(dx + 1, dy);
                            c = top || left ? R[3] : bottom || right ? R[1] : R[2];
                        }
                    }
                    else if (R[0] != 0 && (at(dx - 1, dy) || at(dx + 1, dy) || at(dx, dy - 1) || at(dx, dy + 1))) c = R[0];
                    else continue;
                    p.dot(X + dx, Y + dy, c, a);
                }
        }

        public static Func<int, int, char> shaped(Func<double, double, bool> f, double s, double ang = 0)
        {
            double c = cos(ang), n = sin(ang);
            return (dx, dy) =>
            {
                double x = dx + 0.5, y = dy + 0.5;
                return f((x * c + y * n) / s, (-x * n + y * c) / s) ? '#' : '\0';
            };
        }

        public static Func<double, double, bool> starShape(double r0 = 0.45)
        {
            return (u, v) =>
            {
                double a = Math.Atan2(v, u) + PI / 2, d = hypot(u, v), seg = (2 * PI) / 5;
                double k = 1 - Math.Abs((((a % seg) + seg) % seg) - seg / 2) / (seg / 2);
                return d <= 1 - (1 - r0) * pow(k, 0.8);
            };
        }

        public static bool heartShape(double u, double v) =>
            (u + 0.5) * (u + 0.5) + (v + 0.32) * (v + 0.32) <= 0.55 * 0.55
            || (u - 0.5) * (u - 0.5) + (v + 0.32) * (v + 0.32) <= 0.55 * 0.55
            || (v >= -0.32 && v <= 1 && Math.Abs(u) <= 1.04 * pow(1 - (v + 0.32) / 1.32, 0.75));

        public static List<EyeInfo> eyes(Actor a)
        {
            if (EYES.TryGetValue(a.mask, out var cached)) return cached;
            List<EyeInfo> list;
            if (a.eyes != null)
            {
                list = new List<EyeInfo>(a.eyes.Length);
                foreach (var pt in a.eyes)
                {
                    int x = (int)pt[0], y = (int)pt[1];
                    list.Add(new EyeInfo
                    {
                        x0 = x,
                        x1 = x,
                        y0 = y,
                        y1 = y + 1,
                        px = new List<(int, int)> { (x, y), (x, y + 1) },
                        skin = colorAt(a, x, y),
                    });
                }
                EYES.Add(a.mask, list);
                return list;
            }
            var S = shape(a);
            int W = S.w;
            int col(int x, int y) => S.on(x, y) ? colorAt(a, x, y) : 0;
            bool dark(int x, int y) => S.on(x, y) && y < S.h * 0.4 && luma(col(x, y)) < 0.15 && S.on(x - 1, y) && S.on(x + 1, y) && S.on(x, y - 1) && S.on(x, y + 1);
            var seen = new HashSet<int>();
            list = new List<EyeInfo>();
            int[] dxs = { 1, -1, 0, 0 }, dys = { 0, 0, 1, -1 };
            int[] ndxs = { 1, -1, 0, 0, 2, -2 }, ndys = { 0, 0, 1, -1, 0, 0 };
            foreach (var (x0, y0) in S.body)
            {
                if (seen.Contains(y0 * W + x0) || !dark(x0, y0)) continue;
                var px = new List<(int x, int y)>();
                var q = new Stack<(int x, int y)>();
                q.Push((x0, y0));
                seen.Add(y0 * W + x0);
                while (q.Count > 0)
                {
                    var (x, y) = q.Pop();
                    px.Add((x, y));
                    for (var d = 0; d < 4; d++)
                    {
                        int nx = x + dxs[d], ny = y + dys[d], k = ny * W + nx;
                        if (seen.Contains(k) || !(dark(nx, ny) || (S.on(nx, ny) && luma(col(nx, ny)) > 0.95))) continue;
                        seen.Add(k);
                        q.Push((nx, ny));
                    }
                }
                if (px.Count < 2 || px.Count > 14) continue;
                int ex0 = px[0].x, ex1 = px[0].x, ey0 = px[0].y, ey1 = px[0].y;
                foreach (var pt in px)
                {
                    if (pt.x < ex0) ex0 = pt.x;
                    if (pt.x > ex1) ex1 = pt.x;
                    if (pt.y < ey0) ey0 = pt.y;
                    if (pt.y > ey1) ey1 = pt.y;
                }
                var counts = new Dictionary<int, int>();
                foreach (var (x, y) in px)
                    for (var d = 0; d < 6; d++)
                    {
                        int nx = x + ndxs[d], ny = y + ndys[d];
                        int c = col(nx, ny);
                        double l = luma(c);
                        if (c != 0 && l > 0.5 && l < 0.95 && !px.Exists(p => p.x == nx && p.y == ny))
                            counts[c] = counts.TryGetValue(c, out var cnt) ? cnt + 1 : 1;
                    }
                var pairs = new List<(int c, int cnt)>(counts.Count);
                foreach (var kv in counts) pairs.Add((kv.Key, kv.Value));
                sort(pairs, (p1, p2) => p2.cnt - p1.cnt);
                int skin = pairs.Count > 0 ? pairs[0].c : 0;
                if (skin != 0 && ex1 - ex0 <= 4 && ey1 - ey0 <= 5)
                    list.Add(new EyeInfo { x0 = ex0, x1 = ex1, y0 = ey0, y1 = ey1, px = px, skin = skin });
            }
            sort(list, (p1, p2) => p1.x0 - p2.x0);
            if (list.Count > 2) list.Clear();
            EYES.Add(a.mask, list);
            return list;
        }
    }
}
