// A stock character to try effects on: status effects wrap its silhouette, hits land on it, auras sit
// behind it. Previews and the gallery draw it; effects only read its mask through o["actor"] (an Actor).
// port-of: src/core/actor.js@d6824aceada5fd8f696df4312f0ec4486f82b06b
using System;
using System.Collections.Generic;

namespace PixelFx
{
    /// <summary>
    /// The stock actor at scale k (1: 12 x 19 px, 2: 24 x 38 px), in local space with its feet at (0, 0): mask, pixels
    /// (its own colors, 0 where empty), x, y (top-left of the mask), w, h, k, head (top of the head), chest, eyes (k 2 only).
    /// </summary>
    public sealed class Actor
    {
        public Mask mask;
        public int[] pixels;
        public double x, y, w, h;
        public int k;
        public double[] head;
        public double[] chest;
        public double[][] eyes;
    }

    public static partial class Px
    {
        public static readonly string[] HERO =
        {
            "....kkkkk...",
            "..kkhhhhhk..",
            ".khhhhhhhhk.",
            ".khhhhhhhhhk",
            ".khhssssshhk",
            ".khsessesshk",
            ".khsessesshk",
            "..ksssssssk.",
            "...kkSSSkk..",
            "..kttttttk..",
            ".kttTttTttk.",
            ".ksttTTttsk.",
            ".kstttttttk.",
            "..kbbbbbbk..",
            "..kppkkppk..",
            "..kppk.kppk.",
            "..kppk.kppk.",
            "..koook.kook",
            "..kkkkk.kkkk",
        };

        public static readonly Dictionary<char, string> HERO_PAL = new Dictionary<char, string>
        {
            ['k'] = "#17121f", ['h'] = "#7a4128", ['s'] = "#f3c49d", ['S'] = "#c98b6c", ['e'] = "#17121f",
            ['t'] = "#5f6f94", ['T'] = "#46536f", ['b'] = "#8a5a32", ['p'] = "#38334a", ['o'] = "#6a4030",
            // the 2x character's extra detail
            ['H'] = "#a35d34", ['w'] = "#ffffff", ['m'] = "#a3564a", ['g'] = "#e8c060", ['L'] = "#7f90b6", ['O'] = "#8f5a3f", ['P'] = "#4b4560",
            // the scarf
            ['c'] = "#f53cd1", ['C'] = "#ff8fe6", ['D'] = "#a31f8a",
        };

        // the dummy: a neutral shell that lets any effect's colors do the talking, near and far limbs, dark bands at the joints, a small mark
        public static readonly Dictionary<char, string> DUMMY_PAL = new Dictionary<char, string>
        {
            ['k'] = "#0e0c14", ['A'] = "#e4e6ec", ['B'] = "#b6b9c3", ['C'] = "#868995", ['D'] = "#5c5e6a", ['E'] = "#6e707c", ['F'] = "#4b4d58", ['G'] = "#34353f", ['J'] = "#2a2b33", ['m'] = "#f53cd1",
        };

        // The same character at twice the size (24 x 38), standing easy: the rest pose of rig.js, baked.
        public static readonly string[] HERO2 =
        {
            "...........kkk..........",
            "..........kAABk.........",
            ".........kAAABJk........",
            ".........kABBJJk........",
            ".........kBBBJCDk.......",
            ".........kBCJDDDk.......",
            ".........kkJJJDk........",
            ".......kkkkABBJCkk......",
            "......kAABCJBCCCkDk.....",
            "......kABBCJCCCmDkDk....",
            "......kBBCDDJCDDDkDk....",
            "......kABCDJDDDDDkk.....",
            ".....kAABDkDDDDJkk......",
            ".....kABCDkDDJJGkk......",
            ".....kABCkJJJGGGkk......",
            "....kJJCDkFFFGGGk.......",
            "....kAJJDkJJJGGGk.......",
            "....kJCJJkABBJGGk.......",
            ".....kJCCkBBCDJJJk......",
            ".....kCCCJBBCDJJDk......",
            ".....kCCCDJCCDkJDDk.....",
            "......kCDDJBCDkDDDk.....",
            ".......kDJJJCDkDDDkk....",
            ".......kJBCJCDkDDDkk....",
            ".......kBDJBCDkCDDkk....",
            "........kJJBCDkCDDk.....",
            "........kBBBCDkCCDDk....",
            "........kBBBCDkCCDDk....",
            ".........kBBCDkJDDDk....",
            "........kBJJJJkCJJJk....",
            "........kBBCCDkCCDDk....",
            "........kBBCDDkCDDk.....",
            "........kBBCDkCCDDk.....",
            "........kBCCDkCCDDk.....",
            "........kBCDDkCDDDk.....",
            ".......kJBCJkkkDJkkkk...",
            ".......kAJJAAAAkCCCCCk..",
            "........kkkkkkkkkkkkk...",
        };

        private static Mask maskOf(string[] rows, int k = 1)
        {
            int h = rows.Length * k, w = rows[0].Length * k;
            var data = new byte[w * h];
            for (var y = 0; y < rows.Length; y++)
                for (var x = 0; x < rows[y].Length; x++)
                {
                    if (rows[y][x] == '.') continue;
                    for (var j = 0; j < k * k; j++) data[(y * k + j / k) * w + x * k + j % k] = 1;
                }
            return new Mask { w = w, h = h, data = data };
        }

        // the character's own colors, row by row (0 where empty), for effects that recolor it: frozen, poisoned, stone
        private static int[] pixelsOf(string[] rows, Dictionary<char, string> pal)
        {
            var w = rows[0].Length;
            var data = new int[w * rows.Length];
            for (var y = 0; y < rows.Length; y++)
                for (var x = 0; x < rows[y].Length; x++)
                    data[y * w + x] = rows[y][x] == '.' ? 0 : hex(pal[rows[y][x]]);
            return data;
        }

        private static readonly Lazy<Mask> Mask1 = new Lazy<Mask>(() => maskOf(HERO));
        private static readonly Lazy<Mask> Mask2 = new Lazy<Mask>(() => maskOf(HERO2));
        private static readonly Lazy<int[]> Pixels1 = new Lazy<int[]>(() => pixelsOf(HERO, HERO_PAL));
        private static readonly Lazy<int[]> Pixels2 = new Lazy<int[]>(() => pixelsOf(HERO2, DUMMY_PAL));

        /// <summary>The stock actor at scale k (1: 12 x 19 px, 2: 24 x 38 px), feet at (0, 0).</summary>
        public static Actor stockActor(int k = 1)
        {
            k = k == 2 ? 2 : 1;
            var m = k == 2 ? Mask2.Value : Mask1.Value;
            var px = k == 2 ? Pixels2.Value : Pixels1.Value;
            double x = -Math.Floor(m.w / 2.0), y = -m.h;
            return new Actor
            {
                mask = m, pixels = px, x = x, y = y, w = m.w, h = m.h, k = k, head = new[] { 0, y }, chest = new[] { 0, k == 2 ? -26 : y + 11 },
                eyes = k == 2 ? new[] { new double[] { 13, 3 }, new double[] { 15, 3 } } : null,
            };
        }

        /// <summary>Draw the stock actor with its feet at the painter's origin, at alpha a (dithered).</summary>
        public static void drawActor(Painter p, Actor actor = null, double a = 1)
        {
            actor ??= stockActor();
            if (a > 0) p.sprite(actor.k == 2 ? HERO2 : HERO, actor.k == 2 ? DUMMY_PAL : HERO_PAL, actor.x, actor.y, new SpriteOpts { a = a });
        }

        /// <summary>How visible an effect wants the stand-in character at time t (effects may override actorAlpha).</summary>
        public static double actorAlphaOf(Effect mod, double t, Opts o) => mod.actorAlpha(t, o);
    }
}
