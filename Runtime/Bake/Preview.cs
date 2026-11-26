// Contact sheets: an effect's frames in a labelled grid, over its backdrop with the stand-in actor, scaled to stay
// readable. The C# twin of pixelfx's `node tools/render.mjs <id>` (records/<id>/contact.png); the layout follows
// tools/lib/fxlib.mjs contactSheet(), the pixels needn't match it. Encode the result with PixelFx.Editor.BakeWriter.png.
using System;
using System.Collections.Generic;
using System.Globalization;
using static PixelFx.Px;

namespace PixelFx
{
    /// <summary>An RGBA image, top row first.</summary>
    public sealed class RgbaImage
    {
        public readonly int w, h;
        public readonly byte[] data;

        public RgbaImage(int w, int h, byte r = 21, byte g = 19, byte b = 29, byte a = 255)
        {
            this.w = w;
            this.h = h;
            data = new byte[w * h * 4];
            for (var i = 0; i < data.Length; i += 4)
            {
                data[i] = r; data[i + 1] = g; data[i + 2] = b; data[i + 3] = a;
            }
        }

        public void set(int x, int y, byte r, byte g, byte b, byte a = 255)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            var i = (y * w + x) * 4;
            data[i] = r; data[i + 1] = g; data[i + 2] = b; data[i + 3] = a;
        }

        /// <summary>Pixel text in the "mini" font, k times its size, top-left at (x, y).</summary>
        public void text(string s, int x, int y, int k, byte r = 230, byte g = 226, byte b = 240)
        {
            rasterText(s, "mini", (gx, gy) =>
            {
                for (var yy = 0; yy < k; yy++)
                    for (var xx = 0; xx < k; xx++) set(x + gx * k + xx, y + gy * k + yy, r, g, b);
            });
        }

        /// <summary>Paste RGBA bytes sw x sh, scaled k times (nearest), with their top-left at (x, y); alpha is blended over.</summary>
        public void paste(byte[] src, int sw, int sh, int x, int y, int k = 1)
        {
            for (var sy = 0; sy < sh; sy++)
                for (var sx = 0; sx < sw; sx++)
                {
                    var j = (sy * sw + sx) * 4;
                    int a = src[j + 3];
                    if (a == 0) continue;
                    for (var yy = 0; yy < k; yy++)
                        for (var xx = 0; xx < k; xx++)
                        {
                            int tx = x + sx * k + xx, ty = y + sy * k + yy;
                            if (tx < 0 || ty < 0 || tx >= w || ty >= h) continue;
                            var i = (ty * w + tx) * 4;
                            for (var c = 0; c < 3; c++) data[i + c] = (byte)((src[j + c] * a + data[i + c] * (255 - a) + 127) / 255);
                            data[i + 3] = 255;
                        }
                }
        }
    }

    public static class Preview
    {
        /// <summary>Which frames a contact sheet shows: all of them up to max, else evenly spaced.</summary>
        public static int[] pickFrames(int n, int max = 16)
        {
            if (n <= max)
            {
                var all = new int[n];
                for (var i = 0; i < n; i++) all[i] = i;
                return all;
            }
            var o = new int[max];
            for (var i = 0; i < max; i++) o[i] = (int)round((double)(i * (n - 1)) / (max - 1));
            return o;
        }

        /// <summary>
        /// A contact sheet of frames rendered with RenderOpts.shown: a title line, then the frames in a grid, each labelled with
        /// its index and time. max frames (evenly spaced), width the sheet's target width, zoom a fixed scale (null: fit width).
        /// </summary>
        public static RgbaImage contactSheet(string id, Meta m, Rendered r, int max = 16, int width = 1600, int? zoom = null, string title = null)
        {
            int w = r.w, h = r.h;
            var idx = pickFrames(r.frames.Count, max);
            var k = zoom ?? Math.Max(1, Math.Min(6, (width - 16) / Math.Min(idx.Length, 6) / (w + 6)));
            int cw = w * k, ch = h * k, pad = 8, label = 16;
            var cols = Math.Max(1, Math.Min(idx.Length, (Math.Max(width, cw + pad * 2) - pad) / (cw + pad)));
            int rows = (idx.Length + cols - 1) / cols, head = 30;
            var img = new RgbaImage(pad + cols * (cw + pad), head + rows * (ch + label + pad) + pad);
            var inv = CultureInfo.InvariantCulture;
            img.text(title ?? $"{id}  {m.size[0]}x{m.size[1]}  {m.duration.ToString(inv)}S  {r.frames.Count}F @{r.fps.ToString(inv)}  {(m.loop ? "LOOP" : "ONE-SHOT")}", pad, 8, 3);
            for (var j = 0; j < idx.Length; j++)
            {
                var fi = idx[j];
                int x = pad + (j % cols) * (cw + pad), y = head + (j / cols) * (ch + label + pad);
                img.text($"{fi}  {r.frames[fi].t.ToString("0.00", inv)}", x, y, 2, 140, 134, 160);
                var f = r.frames[fi];
                if (f.color == null) throw new ArgumentException("contactSheet needs frames rendered with RenderOpts.shown");
                img.paste(f.color, w, h, x, y + label, k);
            }
            return img;
        }

        /// <summary>Render an effect and make its contact sheet (all frames when all is set).</summary>
        public static RgbaImage contactSheet(string id, Func<Effect> make, RenderOpts o = null, bool all = false, int max = 16, int? zoom = null)
        {
            o ??= new RenderOpts();
            o.shown = true;
            var r = renderFrames(make, o);
            return contactSheet(id, make().meta, r, all ? 400 : max, 1600, zoom);
        }
    }
}
