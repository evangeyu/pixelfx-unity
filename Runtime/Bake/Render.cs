// Frames of an effect, the way pixelfx's tools/lib/fxlib.mjs renderFrames() makes them for sprite sheets: the effect
// alone (`bare`), placed at its origin, stepped by 1 / fps from t = 0, its light eased out at the canvas edge. Like the
// JS, each frame is also drawn into a second frame (`shown`, back then front), so an effect that draws random numbers
// in draw() takes the same stream. With RenderOpts.shown, `shown` gets the backdrop and the stand-in actor too, as in JS.
// port-of: tools/lib/fxlib.mjs@5c6231641eb9baa04b0d9e354cebae3ae508d37c (renderFrames, edgeFade, isScreen)
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx
{
    public sealed class RenderedFrame
    {
        public double t;
        /// <summary>The frame's color buffer (JS `raw`).</summary>
        public int[] raw;
        public int[] light;
        /// <summary>With RenderOpts.shown: RGBA bytes over the backdrop, actor included (JS `color`).</summary>
        public byte[] color;
        /// <summary>With RenderOpts.shown: RGBA bytes of the effect alone on transparency (JS `clear`).</summary>
        public byte[] clear;
    }

    public sealed class RenderOpts
    {
        /// <summary>null: the effect's own.</summary>
        public double? fps;
        /// <summary>null: the effect's default.</summary>
        public double? seed;
        /// <summary>Laid over the effect's defaults.</summary>
        public Opts options;
        /// <summary>Also make color and clear (previews).</summary>
        public bool shown;
        /// <summary>A BACKDROPS name, "none", or null for meta.bg.</summary>
        public string bg;
        /// <summary>Draw the stand-in actor when the effect asks for one (meta.actor).</summary>
        public bool actor = true;
    }

    public sealed class Rendered
    {
        public int w, h, n;
        public double fps;
        public List<RenderedFrame> frames;
    }

    public static partial class Px
    {
        /// <summary>A full-screen effect (16:9, 320 px or wider): its light isn't faded at the edges.</summary>
        public static bool isScreen(Meta meta) => meta.size[0] >= 320 && Math.Abs(meta.size[0] / meta.size[1] - 16.0 / 9) < 0.05;

        /// <summary>
        /// A glow cut off by the canvas edge shows as a box once a frame sits in a game. Ease the light out over the last
        /// E pixels of the canvas, in place. Colour is left alone.
        /// </summary>
        public static void edgeFade(Frame f, int E = 8)
        {
            int w = f.w, h = f.h;
            var L = f.light;
            for (var y = 0; y < h; y++)
            {
                var ey = Math.Min(y, h - 1 - y);
                for (var x = 0; x < w; x++)
                {
                    var e = Math.Min(ey, Math.Min(x, w - 1 - x));
                    if (e >= E)
                    {
                        x = w - 1 - E;
                        continue;
                    }
                    var i = y * w + x;
                    var l = L[i];
                    if ((l & 0xffffff) == 0) continue;
                    double u = (e + 0.5) / E, k = u * u * (3 - 2 * u);
                    L[i] = unchecked((int)0xff000000 & l) | (int)round((l & 255) * k) | ((int)round(((l >> 8) & 255) * k) << 8) | ((int)round(((l >> 16) & 255) * k) << 16);
                }
            }
        }

        /// <summary>
        /// Every frame of an effect for a sprite sheet. fps: null for the effect's own; seed: null for its default;
        /// options laid over its defaults.
        /// </summary>
        public static Rendered renderFrames(Func<Effect> make, double? fps_ = null, double? seed = null, Opts options = null) =>
            renderFrames(make, new RenderOpts { fps = fps_, seed = seed, options = options });

        /// <summary>
        /// Every frame of an effect, as fxlib.mjs renderFrames(): raw and light (the effect alone) always; with o.shown, also
        /// color (RGBA over the backdrop o.bg, the stand-in actor drawn between the back and front layers) and clear (RGBA
        /// of the effect alone on transparency), for previews.
        /// </summary>
        public static Rendered renderFrames(Func<Effect> make, RenderOpts o)
        {
            var mod = make();
            var meta = mod.meta;
            int W = (int)meta.size[0], H = (int)meta.size[1];
            double OX = meta.origin[0], OY = meta.origin[1];
            var fps = o.fps ?? meta.fps;
            var n = (int)Math.Max(1, round(meta.duration * fps) + (meta.loop ? 0 : 1));
            Frame shown = createFrame(W, H), bare = createFrame(W, H);
            var opts = new Opts { ["x"] = OX, ["y"] = OY };
            if (o.seed.HasValue) opts["seed"] = o.seed.Value;
            if (o.options != null)
                foreach (var kv in o.options) opts[kv.Key] = kv.Value;
            var inst = createFx(mod, opts);
            var bgKind = o.bg ?? meta.bg;
            var bg = o.shown && bgKind != "none" ? backdrop(bgKind, W, H, OY) : null;
            var actor = o.shown && meta.actor != 0 && o.actor ? inst.options.get("actor") as Actor ?? stockActor() : null;
            var flip = o.options != null && o.options.flag("flip");
            var fade = !isScreen(meta);
            var frames = new List<RenderedFrame>();
            for (var i = 0; i < n; i++)
            {
                if (i > 0) inst.update(1 / fps);
                clearFrame(shown);
                clearFrame(bare);
                inst.draw(bare);
                inst.draw(shown, "back");
                if (actor != null) drawActor(painterFor(shown).place(OX, OY, flip), actor, actorAlphaOf(mod, meta.loop ? inst.t % meta.duration : Math.Min(inst.t, meta.duration), inst.options));
                inst.draw(shown, "front");
                if (fade)
                {
                    edgeFade(bare);
                    edgeFade(shown);
                }
                var f = new RenderedFrame { t = i / fps, raw = (int[])bare.color.Clone(), light = (int[])bare.light.Clone() };
                if (o.shown)
                {
                    f.color = bg != null ? composite(shown, null, bg) : composite(shown, null);
                    f.clear = composite(bare, null);
                }
                frames.Add(f);
            }
            return new Rendered { w = W, h = H, fps = fps, n = n, frames = frames };
        }
    }
}
