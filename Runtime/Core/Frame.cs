// A frame: w x h pixels whose top-left sits at (ox, oy) in world space. `color` holds opaque pixels,
// `light` additive glow; composite() puts them together. Same shape as Sprite Fusion's VFX frames.
// Buffers are int[] with the bits of the JS Uint32Arrays: RGBA bytes, R in the low byte (little-endian), so
// Buffer.BlockCopy into a byte[] gives RGBA32 texture data.
// port-of: src/core/fx.js@1acacba6e8cf7c7ded76c5cfc8b02c128f8f1fc7 (createFrame, clearFrame)
using System;

namespace PixelFx
{
    public sealed class Frame
    {
        public readonly int w;
        public readonly int h;
        public readonly int ox;
        public readonly int oy;
        public readonly int[] color;
        public readonly int[] light;
        internal Painter _painter;

        public Frame(int w, int h, int ox = 0, int oy = 0)
        {
            this.w = w;
            this.h = h;
            this.ox = ox;
            this.oy = oy;
            color = new int[w * h];
            light = new int[w * h];
        }

        public Frame clear()
        {
            Array.Clear(color, 0, color.Length);
            Array.Clear(light, 0, light.Length);
            return this;
        }
    }

    public static partial class Px
    {
        public static Frame createFrame(int w, int h, int ox = 0, int oy = 0) => new Frame(w, h, ox, oy);
        public static Frame clearFrame(Frame f) => f.clear();

        /// <summary>The painter for a frame (one per frame, reused).</summary>
        public static Painter painterFor(Frame frame) => (frame._painter ??= new Painter(frame)).reset();
    }
}
