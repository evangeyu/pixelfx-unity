// Bake a pixelfx effect into sprite sheets for hgame: the C# twin of hgame tools/pixelfx/bake.mjs, giving the same json
// and the same sheet pixels (PNG encoding is the caller's: see Editor/BakeWriter.cs).
//
// Each entry becomes <name>_color (the effect's pixels with straight alpha, normal blending), <name>_light (its glow, rgb
// = light, alpha 255 where lit, additive blending) and <name>.json. Both sheets share one layout. Frames are trimmed to
// their content and identical frames are stored once; json.timeline maps every frame to a sprite index (-1 = empty frame).
// port-of: hgame_proj_cli/tools/pixelfx/bake.mjs (format 1)
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using static PixelFx.Px;

namespace PixelFx
{
    /// <summary>One entry of bake_list.json (defaults already laid under it).</summary>
    public sealed class BakeEntry
    {
        /// <summary>The pixelfx id, e.g. "impacts/hit-spark".</summary>
        public string id;
        /// <summary>The output name: lowercase letters, digits and _.</summary>
        public string name;
        public string facing = "right";
        public double? fps;
        public double? seed;
        /// <summary>The effect's own knobs.</summary>
        public Opts options;
        /// <summary>A PAL ramp name, put in options.palette.</summary>
        public string palettePreset;
        /// <summary>Seconds: drop the tail of a one-shot.</summary>
        public double? end;
        /// <summary>Seconds faded before end (default 0.25 when end is set).</summary>
        public double? fadeOut;
        public double pixelsPerUnit = 32;
        public int maxSheet = 2048;
        public int padding = 1;
    }

    public sealed class BakeResult
    {
        public string name;
        /// <summary>The json file's text, newline included.</summary>
        public string json;
        public int sheetW, sheetH;
        /// <summary>RGBA bytes, top row first.</summary>
        public byte[] color, light;
        public bool hasLight;
        public int frames, sprites;
        public double fill;
        /// <summary>Set when the frames don't fit maxSheet x maxSheet.</summary>
        public string warning;
    }

    public static class Baker
    {
        public const int FORMAT = 1;

        private sealed class Sprite
        {
            public int x0, y0, w, h, px, py;
            public byte[] c, l;
        }

        public static bool validName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (var ch in name)
                if (!((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_')) return false;
            return true;
        }

        /// <summary>Bake one entry. make: a fresh effect for the entry's id (FxRegistry.all[id]).</summary>
        public static BakeResult bake(BakeEntry o, Func<Effect> make, string pixelfxVersion = PIXELFX_VERSION)
        {
            var mod = make();
            var meta = mod.meta;
            var options = o.options != null ? o.options.clone() : new Opts();
            if (o.palettePreset != null)
            {
                if (!PAL.byName.TryGetValue(o.palettePreset, out var pal)) throw new ArgumentException($"unknown palettePreset \"{o.palettePreset}\" (see src/core/color.js PAL)");
                options["palette"] = pal;
            }
            if (o.facing != "left" && o.facing != "right") throw new ArgumentException($"facing must be \"left\" or \"right\", got \"{o.facing}\"");
            var mirror = o.facing == "left";

            var r = renderFrames(make, o.fps, o.seed, options);
            int w = r.w, h = r.h;
            var fps = r.fps;
            if (mirror)
                foreach (var f in r.frames)
                {
                    mirrorRows(f.raw, w, h);
                    mirrorRows(f.light, w, h);
                }
            if (o.end.HasValue)
            {
                if (meta.loop) throw new ArgumentException($"\"end\" is for one-shots; {o.id} loops");
                var keep = (int)Math.Min(r.frames.Count, round(o.end.Value * fps) + 1);
                var fade = o.fadeOut ?? 0.25;
                var fadeFrames = (int)Math.Max(1, round(fade * fps));
                r.frames = r.frames.GetRange(0, keep);
                for (var i = Math.Max(0, keep - fadeFrames); i < keep; i++) dim(r.frames[i], (double)(keep - i) / (fadeFrames + 1));
                r.frames.Add(new RenderedFrame { t = keep / fps, raw = new int[w * h], light = new int[w * h] });
                r.n = r.frames.Count;
            }
            var n = r.frames.Count;
            var duration = o.end.HasValue ? (n - 1) / fps : meta.duration;
            double originX = mirror ? w - meta.origin[0] : meta.origin[0], originY = meta.origin[1];

            var sprites = new List<Sprite>();
            var byHash = new Dictionary<string, int>();
            var timeline = new List<int>();
            var hasLight = false;
            using (var sha = SHA1.Create())
            {
                foreach (var f in r.frames)
                {
                    int[] color = f.raw, light = f.light;
                    int x0 = w, y0 = h, x1 = -1, y1 = -1;
                    for (var y = 0; y < h; y++)
                        for (var x = 0; x < w; x++)
                        {
                            var i = y * w + x;
                            if (((uint)color[i] >> 24) != 0 || (light[i] & 0xffffff) != 0)
                            {
                                if (x < x0) x0 = x;
                                if (x > x1) x1 = x;
                                if (y < y0) y0 = y;
                                if (y > y1) y1 = y;
                            }
                        }
                    if (x1 < 0)
                    {
                        timeline.Add(-1);
                        continue;
                    }
                    int sw = x1 - x0 + 1, sh = y1 - y0 + 1;
                    byte[] c = new byte[sw * sh * 4], l = new byte[sw * sh * 4];
                    for (var y = 0; y < sh; y++)
                        for (var x = 0; x < sw; x++)
                        {
                            int s = (y0 + y) * w + (x0 + x), d = (y * sw + x) * 4;
                            int cv = color[s], lv = light[s] & 0xffffff;
                            var ca = (int)((uint)cv >> 24);
                            if (ca != 0)
                            {
                                c[d] = (byte)(cv & 255); c[d + 1] = (byte)((cv >> 8) & 255); c[d + 2] = (byte)((cv >> 16) & 255); c[d + 3] = (byte)ca;
                            }
                            if (lv != 0)
                            {
                                hasLight = true;
                                l[d] = (byte)(lv & 255); l[d + 1] = (byte)((lv >> 8) & 255); l[d + 2] = (byte)((lv >> 16) & 255); l[d + 3] = 255;
                            }
                        }
                    // the same key as bake.mjs: sha1 of "x0,y0,w,h", then the color and light bytes
                    var head = Encoding.UTF8.GetBytes($"{x0},{y0},{sw},{sh}");
                    var all = new byte[head.Length + c.Length + l.Length];
                    Buffer.BlockCopy(head, 0, all, 0, head.Length);
                    Buffer.BlockCopy(c, 0, all, head.Length, c.Length);
                    Buffer.BlockCopy(l, 0, all, head.Length + c.Length, l.Length);
                    var key = Convert.ToBase64String(sha.ComputeHash(all));
                    if (!byHash.TryGetValue(key, out var idx))
                    {
                        idx = sprites.Count;
                        byHash[key] = idx;
                        sprites.Add(new Sprite { x0 = x0, y0 = y0, w = sw, h = sh, c = c, l = l });
                    }
                    timeline.Add(idx);
                }
            }

            var (sheetW, sheetH, warning) = pack(sprites, o.padding, o.maxSheet, o.name);
            byte[] colorSheet = new byte[sheetW * sheetH * 4], lightSheet = new byte[sheetW * sheetH * 4];
            foreach (var s in sprites)
                for (var y = 0; y < s.h; y++)
                {
                    int d = ((s.py + y) * sheetW + s.px) * 4, row = y * s.w * 4;
                    Buffer.BlockCopy(s.c, row, colorSheet, d, s.w * 4);
                    Buffer.BlockCopy(s.l, row, lightSheet, d, s.w * 4);
                }

            var timing = actTiming(mod);
            var json = new JsonObj
            {
                { "format", FORMAT },
                { "id", o.id },
                { "name", o.name },
                { "source", new JsonObj { { "pixelfx", pixelfxVersion }, { "seed", o.seed.HasValue ? (object)o.seed.Value : null }, { "options", options } } },
                { "fps", fps },
                { "loop", meta.loop },
                { "duration", duration },
                { "frameCount", n },
                { "canvas", new[] { w, h } },
                { "origin", new[] { originX, originY } },
                { "facing", o.facing },
                { "pixelsPerUnit", o.pixelsPerUnit },
                { "hasLight", hasLight },
                { "sheet", new[] { sheetW, sheetH } },
                { "hitAt", timing != null && timing.hits.Count > 0 ? timing.hits[0].t : 0.0 },
                { "act", timing != null ? actJson(timing) : null },
                { "sprites", spritesJson(sprites, sheetH, originX, originY) },
                { "timeline", timeline },
            };
            var used = 0;
            foreach (var s in sprites) used += s.w * s.h;
            return new BakeResult
            {
                name = o.name,
                json = Json.stringify(json, 1) + "\n",
                sheetW = sheetW,
                sheetH = sheetH,
                color = colorSheet,
                light = hasLight ? lightSheet : null,
                hasLight = hasLight,
                frames = n,
                sprites = sprites.Count,
                fill = (double)used / ((double)sheetW * sheetH),
                warning = warning,
            };
        }

        private static JsonObj actJson(ActTiming timing)
        {
            var hits = new List<object>();
            foreach (var h in timing.hits) hits.Add(new JsonObj { { "t", h.t }, { "freeze", h.freeze }, { "shake", h.shake }, { "amp", h.amp }, { "push", h.push } });
            return new JsonObj { { "windup", timing.windup }, { "recovery", timing.recovery }, { "onBody", timing.onBody }, { "hits", hits } };
        }

        private static List<object> spritesJson(List<Sprite> sprites, int sheetH, double originX, double originY)
        {
            var o = new List<object>();
            foreach (var s in sprites)
                o.Add(new JsonObj
                {
                    { "rect", new[] { s.px, sheetH - s.py - s.h, s.w, s.h } },
                    { "pivot", new[] { round6((originX - s.x0) / s.w), round6((s.y0 + s.h - originY) / s.h) } },
                });
            return o;
        }

        private static (int, int, string) pack(List<Sprite> sprites, int pad, int max, string name)
        {
            if (sprites.Count == 0) return (4, 4, null);
            var order = new int[sprites.Count];
            for (var i = 0; i < order.Length; i++) order[i] = i;
            sort(order, (a, b) => sprites[b].h - sprites[a].h != 0 ? sprites[b].h - sprites[a].h : sprites[b].w - sprites[a].w);
            var widest = 0;
            foreach (var s in sprites) widest = Math.Max(widest, s.w);
            int shelve(int W, bool place)
            {
                int x = 0, y = 0, shelf = 0;
                foreach (var i in order)
                {
                    var s = sprites[i];
                    if (x + s.w > W)
                    {
                        x = 0;
                        y += shelf + pad;
                        shelf = 0;
                    }
                    if (place)
                    {
                        s.px = x;
                        s.py = y;
                    }
                    x += s.w + pad;
                    shelf = Math.Max(shelf, s.h);
                }
                return y + shelf;
            }
            var found = false;
            int bestW = 0, bestH = 0;
            long bestCost = 0;
            for (var W = (widest + 3) / 4 * 4; W <= max; W += 4)
            {
                var H = (shelve(W, false) + 3) / 4 * 4;
                var cost = (long)W * H + Math.Abs(W - H) * 8L;
                if (H <= max && (!found || cost < bestCost))
                {
                    found = true;
                    bestW = W;
                    bestH = H;
                    bestCost = cost;
                }
            }
            if (!found)
            {
                var H = shelve(max, true);
                return (max, (H + 3) / 4 * 4, $"{name}: frames don't fit a {max}x{max} sheet (needs {max}x{H}); lower fps, set \"end\", or split the effect");
            }
            shelve(bestW, true);
            return (bestW, bestH, null);
        }

        private static void mirrorRows(int[] buf, int w, int h)
        {
            for (var y = 0; y < h; y++) Array.Reverse(buf, y * w, w);
        }

        private static void dim(RenderedFrame f, double k)
        {
            int[] C = f.raw, L = f.light;
            for (var i = 0; i < C.Length; i++)
            {
                var c = C[i];
                if (((uint)c >> 24) != 0) C[i] = (((int)round(((uint)c >> 24) * k) & 255) << 24) | (c & 0xffffff);
                var l = L[i];
                if ((l & 0xffffff) != 0) L[i] = unchecked((int)0xff000000 & l) | (int)round((l & 255) * k) | ((int)round(((l >> 8) & 255) * k) << 8) | ((int)round(((l >> 16) & 255) * k) << 16);
            }
        }

        private static double round6(double v) => round(v * 1e6) / 1e6;
    }
}
