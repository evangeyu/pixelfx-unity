// Preview backdrops: what the tools and the gallery draw behind an effect. Sprite sheets stay transparent.
// port-of: src/core/scene.js@04b61a341eaf062c46ad5dfe028428ec909db33f
using System;

namespace PixelFx
{
    public static partial class Px
    {
        private static readonly int SKY = hex("#15131d"), SKY_TOP = hex("#0d0b14"), SKY_LOW = hex("#221d33");
        private static readonly int FLOOR_EDGE = hex("#4a4263"), FLOOR = hex("#2b2639"), FLOOR_DARK = hex("#211d2d"), MORTAR = hex("#1a1724");
        private static readonly int[] SCENE_BAYER = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        public static readonly string[] BACKDROPS = { "dark", "ground", "sky", "light", "black" };

        /// <summary>
        /// A backdrop as an int[] of w x h colors. kind: "dark" | "ground" (a stone floor from groundY down)
        /// | "sky" (night gradient with stars) | "light" | "black".
        /// </summary>
        public static int[] backdrop(string kind, int w, int h, double? groundY = null)
        {
            var gY = groundY ?? h;
            var o = new int[w * h];
            if (kind == "light")
            {
                Array.Fill(o, hex("#ebe8f0"));
                return o;
            }
            if (kind == "black")
            {
                Array.Fill(o, hex("#000000"));
                return o;
            }
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var c = SKY;
                    if (kind == "sky")
                    {
                        double t = y / (double)Math.Max(1, h - 1), step = i32(t * 5 + SCENE_BAYER[((y & 3) << 2) | (x & 3)] / 16.0);
                        c = mix(SKY_TOP, SKY_LOW, Math.Min(1, step / 4));
                        var r = rand(x, y, 77);
                        if (r > 0.994) c = mix(c, hex("#cfc8ff"), 0.35 + (r - 0.994) * 90);
                    }
                    if (kind == "ground" && y >= gY)
                    {
                        var gy = y - gY;
                        if (gy == 0) c = FLOOR_EDGE;
                        else
                        {
                            double row = Math.Floor((gy - 1) / 5), off = row % 2 != 0 ? 6 : 0;
                            var mortar = (gy - 1) % 5 == 4 || (x + off) % 12 == 0;
                            c = mortar ? MORTAR : gy < 3 ? FLOOR : FLOOR_DARK;
                        }
                    }
                    o[y * w + x] = c;
                }
            return o;
        }
    }
}
