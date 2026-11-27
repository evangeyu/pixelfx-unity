// Helpers for the ui effects (not an effect: the file name starts with _). Big pixel words with a hand-made
// finish, a character lit or flashed by the effect, HUD plates and a whole-pixel shake.
// tintActor adapts the body flash of Sprite Fusion's open-source power-up
// (https://www.spritefusion.com/pixel-art-vfx/power-up), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ui/_lib.js@86cbc0d222a52738e693aa14d750eb34182403f2
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Letter
    {
        public string ch;
        public Glyph g;
        public int x, w, h;
    }

    public sealed class SpellResult
    {
        public List<Letter> letters;
        public int w, h;
    }

    public sealed class WordItem
    {
        public Glyph g;
        public double x, y, sx, sy, a = 1, flash, slant;
    }

    public sealed class WordStyle
    {
        public int[] fill;
        public int? edge, under, glint;
        public int outline, ow = 1, shadow;
        public double? shine, shineY;
    }

    public sealed class PanelColors
    {
        public int outline, rim, top, body, low;
    }

    public static class UiLib
    {
        [ThreadStatic] private static short[] wordIds;
        [ThreadStatic] private static byte[] wordEdges;

        public static SpellResult spell(string str, string font = "big")
        {
            var F = FONTS[font];
            var letters = new List<Letter>();
            int x = 0;
            for (int i = 0; i < str.Length;)
            {
                string ch;
                if (char.IsHighSurrogate(str[i]) && i + 1 < str.Length && char.IsLowSurrogate(str[i + 1]))
                {
                    ch = str.Substring(i, 2);
                    i += 2;
                }
                else
                {
                    ch = str[i++].ToString();
                }
                if (!F.glyphs.TryGetValue(ch, out var g))
                    F.glyphs.TryGetValue(ch.ToUpperInvariant(), out g);
                int w = g != null ? g.w : F.space;
                letters.Add(new Letter { ch = ch, g = g, x = x, w = w, h = F.h });
                x += w + F.gap;
            }
            return new SpellResult { letters = letters, w = Math.Max(0, x - F.gap), h = F.h };
        }

        public static void drawWord(Painter p, IReadOnlyList<WordItem> items, WordStyle st)
        {
            if (items.Count == 0) return;
            double minX = double.PositiveInfinity, minY = double.PositiveInfinity, maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
            foreach (var it in items)
            {
                double h = it.g.rows.Length * it.sy, w = it.g.w * it.sx, sl = Math.Abs(it.slant) * it.g.rows.Length;
                if (it.x - sl < minX) minX = it.x - sl;
                if (it.x + w + sl > maxX) maxX = it.x + w + sl;
                if (it.y < minY) minY = it.y;
                if (it.y + h > maxY) maxY = it.y + h;
            }
            int ow = st.ow;
            int x0 = (int)Math.Floor(minX) - 1 - ow, y0 = (int)Math.Floor(minY) - 1 - ow;
            int x1 = (int)Math.Ceiling(maxX) + 2 + ow, y1 = (int)Math.Ceiling(maxY) + 3 + ow;
            int W = x1 - x0, H = y1 - y0;
            if (wordIds == null || W * H > wordIds.Length)
            {
                int size = Math.Max(4096, W * H * 2);
                wordIds = new short[size];
                wordEdges = new byte[size];
            }
            var ids = wordIds;
            var edges = wordEdges;
            Array.Clear(ids, 0, W * H);
            bool bit(bool[] r, int col) => col >= 0 && col < r.Length && r[col];
            for (int k = 0; k < items.Count; k++)
            {
                var it = items[k];
                var g = it.g;
                int gh = g.rows.Length;
                double h = gh * it.sy, bot = it.y + h, sl = it.slant;
                int py0 = (int)Math.Floor(it.y), py1 = (int)Math.Ceiling(bot);
                for (int py = py0; py < py1; py++)
                {
                    int gy = (int)Math.Floor((py + 0.5 - it.y) / it.sy);
                    if (gy < 0 || gy >= gh) continue;
                    int sh = (int)round(((bot - py - 0.5) / it.sy) * sl);
                    double ry = py + 0.5 - it.y - gy * it.sy;
                    var row = g.rows[gy];
                    int px0 = (int)Math.Floor(it.x + sh) - 1, px1 = (int)Math.Ceiling(it.x + sh + g.w * it.sx);
                    for (int px = px0; px <= px1; px++)
                    {
                        double fx = px + 0.5 - it.x - sh;
                        int gx = (int)Math.Floor(fx / it.sx);
                        if (gx < 0 || gx >= g.w || !row[gx]) continue;
                        int i = (py - y0) * W + (px - x0);
                        if (i < 0 || i >= W * H) continue;
                        ids[i] = (short)(k + 1);
                        double rx = fx - gx * it.sx;
                        var up = gy > 0 ? g.rows[gy - 1] : null;
                        var dn = gy < gh - 1 ? g.rows[gy + 1] : null;
                        bool open(bool[] r) => r == null || (!bit(r, gx) && !bit(r, gx - 1) && !bit(r, gx + 1));
                        edges[i] = (byte)((ry < 1 && open(up) ? 1 : 0) | (ry >= it.sy - 1 && open(dn) ? 2 : 0) | (rx < 1 && !(gx > 0 && row[gx - 1]) ? 4 : 0));
                    }
                }
            }
            int at(int x, int y) => x < x0 || y < y0 || x >= x1 || y >= y1 ? 0 : ids[(y - y0) * W + (x - x0)];
            var F = st.fill;
            int nF = F.Length, glint = st.glint ?? WHITE;
            double? shine = st.shine;
            double sy0 = st.shineY ?? y0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int id = at(x, y);
                    if (id != 0)
                    {
                        var it = items[id - 1];
                        double v = (y + 0.5 - it.y) / (it.g.rows.Length * it.sy);
                        int i = Math.Min(nF - 1, Math.Max(0, (int)Math.Floor((1 - v) * nF)));
                        int c = F[i];
                        byte e = edges[(y - y0) * W + (x - x0)];
                        if ((e & 1) != 0) c = st.edge ?? F[nF - 1];
                        else if ((e & 2) != 0) c = st.under ?? F[0];
                        else if ((e & 4) != 0 && i < nF - 1) c = F[i + 1];
                        if (shine.HasValue)
                        {
                            double d = Math.Abs(x + 0.5 - (y + 0.5 - sy0) * 0.6 - shine.Value);
                            if (d < 1.1) c = WHITE;
                            else if (d < 2.4) c = glint;
                        }
                        if (it.flash > 0.6 || (it.flash > 0.25 && v < 0.5)) c = WHITE;
                        p.dot(x, y, c, it.a);
                        continue;
                    }
                    int n = 0;
                    for (int dy = -ow; dy <= ow && n == 0; dy++)
                        for (int dx = -ow; dx <= ow && n == 0; dx++)
                            if (ow < 2 || Math.Abs(dx) + Math.Abs(dy) < 4) n = at(x + dx, y + dy);
                    if (n != 0)
                    {
                        p.dot(x, y, st.outline, items[n - 1].a);
                        continue;
                    }
                    int s = at(x - ow, y - 1 - ow);
                    if (s == 0) s = at(x + 1 - ow, y - 1 - ow);
                    if (s == 0) s = at(x - ow, y - ow);
                    if (s != 0 && st.shadow != 0) p.dot(x, y, st.shadow, items[s - 1].a * 0.9);
                }
        }

        public static void tintActor(Painter p, Actor A, double k, int[] ramp)
        {
            if (A == null || k <= 0.12) return;
            var m = A.mask;
            var pix = A.pixels;
            double cut = k > 0.6 ? 0 : k > 0.3 ? 0.22 : 0.5;
            for (int j = 0; j < m.h; j++)
                for (int i = 0; i < m.w; i++)
                {
                    int q = j * m.w + i;
                    if (m.data[q] == 0) continue;
                    double l = pix != null ? luma(pix[q]) : 0.6;
                    if (l < cut) continue;
                    p.px(A.x + i, A.y + j, l > 0.5 ? (k > 0.8 ? WHITE : ramp[2]) : l > 0.22 ? ramp[1] : ramp[0]);
                }
        }

        public static void lightActor(Painter p, Actor A, int c, double k, double rim = 0, double t = 0)
        {
            if (A == null || (k <= 0.01 && rim <= 0.01)) return;
            var m = A.mask;
            var pix = A.pixels;
            bool has(int i, int j) => i >= 0 && j >= 0 && i < m.w && j < m.h && m.data[j * m.w + i] != 0;
            for (int j = 0; j < m.h; j++)
                for (int i = 0; i < m.w; i++)
                {
                    if (m.data[j * m.w + i] == 0) continue;
                    if (k > 0.01) p.light(A.x + i, A.y + j, c, k * (1.1 - (0.5 * j) / m.h));
                    if (rim <= 0.01 || !has(i - 1, j) || !has(i + 1, j) || !has(i, j - 1)) continue;
                    if (has(i - 2, j) && has(i + 2, j) && has(i, j - 2)) continue;
                    double f = rim * (0.75 + 0.35 * noise(j * 0.6 - t * 8, i * 3));
                    if (f > 0.25)
                    {
                        int baseC = pix != null && pix[j * m.w + i] != 0 ? pix[j * m.w + i] : c;
                        p.px(A.x + i, A.y + j, mix(baseC, c, Math.Min(0.85, f)));
                    }
                }
        }

        public static void haloActor(Painter p, Actor A, int c, double k, double t = 0)
        {
            if (A == null || k <= 0.02) return;
            p.outline(A.mask, A.x, A.y, c, alphaFn((double mx, double my) => k * (0.75 + 0.45 * noise(my * 0.45 - t * 7, mx * 3))));
        }

        public static void panel(Painter p, double x, double y, double w, double h, PanelColors col, double r = 3, double a = 1, double? shine = null)
        {
            if (w < 2 || h < 2) return;
            double X1 = x + w, Y1 = y + h;
            p.shade(x, y, X1, Y1, (px, py, @out) =>
            {
                double cx = Math.Max(x + r - px, Math.Max(0, px - (X1 - r)));
                double cy = Math.Max(y + r - py, Math.Max(0, py - (Y1 - r)));
                double e = cx > 0 && cy > 0 ? r - hypot(cx, cy) : Math.Min(Math.Min(px - x, X1 - px), Math.Min(py - y, Y1 - py));
                if (e < 0) return 0;
                @out.a = a;
                if (e < 1) return col.outline;
                if (py - y < 2) return col.rim;
                if (Y1 - py < 2) return col.low;
                if (shine.HasValue)
                {
                    double d = Math.Abs(px - (py - y) * 0.6 - shine.Value);
                    if (d < 1.3) return WHITE;
                    if (d < 3) return col.rim;
                }
                return py - y < h * 0.45 ? col.top : col.body;
            });
        }

        public static readonly string[] HEART =
        {
            "..kkk...kkk..",
            ".khhok.khook.",
            "khwhookoooomk",
            "khwoooooooomk",
            "khoooooooommk",
            "kooooooooomdk",
            ".kooooooomdk.",
            "..kooooomdk..",
            "...kooomdk...",
            "....komdk....",
            ".....kdk.....",
            "......k......",
        };

        public static Dictionary<char, int> heartPal(int[] C) => new Dictionary<char, int>
        {
            ['k'] = C[0], ['w'] = WHITE, ['h'] = C[5], ['o'] = C[4], ['m'] = C[3], ['d'] = C[2],
        };

        public static (int dx, int dy) shake(double t, double amp, double t0 = 0, double len = 0.3, double seed = 1, double hz = 32)
        {
            if (t < t0 || t > t0 + len) return (0, 0);
            double k = 1 - (t - t0) / len;
            return ((int)round(noise(t * hz, seed) * amp * k * 1.7), (int)round(noise(t * hz, seed + 7) * amp * k * 1.3));
        }
    }
}
