// Colors are 32-bit integers laid out like ImageData bytes (R, G, B, A in memory). Like JS, rgb() and hex() give
// *signed* ints (opaque colors are negative); frame buffers hold the same bits. Compare a value read from a buffer
// as uint (or mask it) where JS compares against a Uint32Array value.
// port-of: src/core/color.js@60cdedd3352b3a682ef0391f4b3957918b5756d3
using System;
using System.Collections.Generic;

namespace PixelFx
{
    public static partial class Px
    {
        public static int rgb(double r, double g, double b) => unchecked((int)0xFF000000) | ((i32(b) & 255) << 16) | ((i32(g) & 255) << 8) | (i32(r) & 255);
        public static int red(int c) => c & 255;
        public static int green(int c) => (c >> 8) & 255;
        public static int blue(int c) => (c >> 16) & 255;
        public static int alpha(int c) => (c >> 24) & 255;

        /// <summary>"#rgb" or "#rrggbb" to a color number.</summary>
        public static int hex(string h)
        {
            var i = h.IndexOf('#');
            var s = i >= 0 ? h.Remove(i, 1) : h;
            if (s.Length == 3) s = new string(new[] { s[0], s[0], s[1], s[1], s[2], s[2] });
            var v = parseHexPrefix(s.Length > 6 ? s[..6] : s);
            return rgb((v >> 16) & 255, (v >> 8) & 255, v & 255);
        }

        /// <summary>A color number passes through, like JS hex(number).</summary>
        public static int hex(int c) => c;

        /// <summary>JS parseInt(s, 16): the leading hex digits; none gives NaN, which every use here turns into 0.</summary>
        private static int parseHexPrefix(string s)
        {
            var v = 0;
            foreach (var ch in s)
            {
                int d;
                if (ch >= '0' && ch <= '9') d = ch - '0';
                else if (ch >= 'a' && ch <= 'f') d = ch - 'a' + 10;
                else if (ch >= 'A' && ch <= 'F') d = ch - 'A' + 10;
                else break;
                v = v * 16 + d;
            }
            return v;
        }

        public static string toHex(int c) => "#" + red(c).ToString("x2") + green(c).ToString("x2") + blue(c).ToString("x2");

        /// <summary>Linear mix of two colors.</summary>
        public static int mix(int a, int b, double t)
        {
            t = clamp(t);
            return rgb(red(a) + (red(b) - red(a)) * t, green(a) + (green(b) - green(a)) * t, blue(a) + (blue(b) - blue(a)) * t);
        }

        /// <summary>Multiply a color's brightness by k.</summary>
        public static int scale(int c, double k) => rgb(Math.Min(255, red(c) * k), Math.Min(255, green(c) * k), Math.Min(255, blue(c) * k));

        /// <summary>Perceived brightness 0..1.</summary>
        public static double luma(int c) => (0.299 * red(c) + 0.587 * green(c) + 0.114 * blue(c)) / 255;

        /// <summary>A list of hex strings (dark to bright) to color numbers.</summary>
        public static int[] ramp(IReadOnlyList<string> list)
        {
            var out_ = new int[list.Count];
            for (var i = 0; i < out_.Length; i++) out_[i] = hex(list[i]);
            return out_;
        }

        /// <summary>A copy of a ramp that is already color numbers.</summary>
        public static int[] ramp(IReadOnlyList<int> list)
        {
            var out_ = new int[list.Count];
            for (var i = 0; i < out_.Length; i++) out_[i] = list[i];
            return out_;
        }

        /// <summary>
        /// Resample a ramp to exactly n steps, keeping its ends (the darkest and brightest stay put). Lets an effect
        /// index steps by number (C[5]) whatever length of palette a caller passes.
        /// </summary>
        public static int[] fit(IReadOnlyList<string> r, int n) => fit(ramp(r), n);

        public static int[] fit(IReadOnlyList<int> r, int n)
        {
            var m = ramp(r);
            if (m.Length == n) return m;
            var out_ = new int[n];
            for (var i = 0; i < n; i++) out_[i] = m[(int)round((double)(i * (m.Length - 1)) / Math.Max(1, n - 1))];
            return out_;
        }

        /// <summary>The ramp step for t in 0..1, no blending: pixel art picks a color, it doesn't fade between two.</summary>
        public static int at(IReadOnlyList<int> r, double t) => r[(int)clamp(Math.Floor(t * r.Count), 0, r.Count - 1)];

        /// <summary>Blended color along a ramp (for light, where smooth is right).</summary>
        public static int blend(IReadOnlyList<int> r, double t)
        {
            var x = clamp(t) * (r.Count - 1);
            var i = (int)Math.Min(r.Count - 2, Math.Floor(x));
            return mix(r[i], r[i + 1], x - i);
        }

        public static readonly int WHITE = hex("#ffffff");
        public static readonly int BLACK = hex("#000000");
        public static readonly int INK = hex("#0b0a10");
        public static readonly int PATCH = hex("#f53cd1");

        /// <summary>Hue-shifted ramps, dark to bright: shadows lean cool or deep, highlights lean warm or white.</summary>
        public static class PAL
        {
            public static readonly string[] fire = { "#1f0b10", "#4a1118", "#8c1d1c", "#cc3a1a", "#f2701f", "#ffae35", "#ffe27a", "#fff8d6" };
            public static readonly string[] ember = { "#1a0a0e", "#3d1012", "#701a14", "#a8301a", "#e0561e", "#ff8a2a", "#ffc46a" };
            public static readonly string[] lava = { "#14060a", "#380a10", "#6e1210", "#ac2410", "#e8501a", "#ff8c2a", "#ffd25a" };
            public static readonly string[] smoke = { "#0e0c12", "#1d1a22", "#2e2a35", "#433e4b", "#5c5664", "#7b7484", "#a39cab" };
            public static readonly string[] dust = { "#1c1610", "#33281c", "#4f3f2c", "#6e5a40", "#927a58", "#b89f78", "#dcc8a2" };
            public static readonly string[] ice = { "#0c1430", "#162c5c", "#1f4f94", "#2f7fcc", "#58b4ec", "#9bdcff", "#d8f4ff", "#ffffff" };
            public static readonly string[] water = { "#081830", "#0e2e5a", "#14508c", "#1c76bc", "#36a2e0", "#78ccf4", "#c4ecff", "#ffffff" };
            public static readonly string[] electric = { "#0a0f2e", "#172a78", "#2550d0", "#3f8cff", "#7cc8ff", "#c8f0ff", "#ffffff" };
            public static readonly string[] volt = { "#24160a", "#5e3a0c", "#a8680f", "#e8a218", "#ffd23c", "#fff08a", "#ffffff" };
            public static readonly string[] poison = { "#0d1a0c", "#173a14", "#265e18", "#3f8a1e", "#6cb82a", "#a8e04a", "#e0ff8a" };
            public static readonly string[] holy = { "#2a1c08", "#5a3e10", "#9a6c18", "#d8a428", "#ffd84a", "#fff09a", "#fffbe6", "#ffffff" };
            public static readonly string[] heal = { "#08201a", "#0f3f2c", "#17663e", "#24924e", "#3ec466", "#7ee88a", "#c8ffc4", "#ffffff" };
            public static readonly string[] arcane = { "#140a26", "#2b1252", "#481c88", "#6b2cc0", "#9a48ec", "#c684ff", "#ecc8ff", "#ffffff" };
            public static readonly string[] shadow = { "#050308", "#0f0a18", "#1c1230", "#2c1a4a", "#432468", "#5e3290", "#8048b8", "#a970e0" };
            public static readonly string[] blood = { "#14040a", "#3a0a14", "#6a101c", "#a01824", "#d42a30", "#ff5a50", "#ff9a8a" };
            public static readonly string[] earth = { "#140e0a", "#2a1e14", "#47321e", "#69492a", "#8e6638", "#b88a52", "#dcb47c" };
            public static readonly string[] stone = { "#0e0e12", "#1c1c24", "#2c2c38", "#42424f", "#5c5c6b", "#7d7d8c", "#a4a4b2", "#d0d0da" };
            public static readonly string[] gold = { "#1e1206", "#4a2c08", "#86520c", "#c48412", "#f0b424", "#ffe066", "#fff6c4", "#ffffff" };
            public static readonly string[] leaf = { "#0c1a0e", "#163418", "#225224", "#357530", "#4f9a3a", "#7cc048", "#b4e070", "#e4ffb0" };
            public static readonly string[] wood = { "#160c06", "#2e1a0c", "#4a2c14", "#6a421e", "#8e5c2c", "#b47c40", "#d8a464" };
            public static readonly string[] metal = { "#0c0e14", "#1c2230", "#2e3648", "#4a5468", "#6e7a90", "#9aa6ba", "#d0d8e6", "#ffffff" };
            public static readonly string[] bone = { "#1a1814", "#3a352c", "#5e5648", "#8a806c", "#b8ad96", "#e4dcc8", "#fffaf0" };
            public static readonly string[] neon = { "#1a0516", "#3d0a33", "#701560", "#b0228f", "#f53cd1", "#ff86e6", "#ffd2f6", "#ffffff" };
            public static readonly string[] cyber = { "#041418", "#08303a", "#0c5260", "#108088", "#18b4b0", "#4ce8d8", "#b4fff0", "#ffffff" };
            public static readonly string[] matrix = { "#020a04", "#05200c", "#0a3c16", "#106624", "#1a9a34", "#3cd650", "#a4ffa8", "#e8ffe8" };
            public static readonly string[] candy = { "#ff4a5a", "#ff9a2a", "#ffe03c", "#5ad84a", "#3cc8ff", "#7a6cff", "#f53cd1" };
            public static readonly string[] night = { "#07060d", "#0c0a18", "#131026", "#1b1734", "#241f44", "#2f2956" };

            /// <summary>The ramps by name, in the JS object's order (for options that name a palette).</summary>
            public static readonly IReadOnlyDictionary<string, string[]> byName = new Dictionary<string, string[]>
            {
                ["fire"] = fire, ["ember"] = ember, ["lava"] = lava, ["smoke"] = smoke, ["dust"] = dust, ["ice"] = ice,
                ["water"] = water, ["electric"] = electric, ["volt"] = volt, ["poison"] = poison, ["holy"] = holy,
                ["heal"] = heal, ["arcane"] = arcane, ["shadow"] = shadow, ["blood"] = blood, ["earth"] = earth,
                ["stone"] = stone, ["gold"] = gold, ["leaf"] = leaf, ["wood"] = wood, ["metal"] = metal, ["bone"] = bone,
                ["neon"] = neon, ["cyber"] = cyber, ["matrix"] = matrix, ["candy"] = candy, ["night"] = night,
            };
        }

        /// <summary>The same ramps as color numbers.</summary>
        public static class RAMP
        {
            public static readonly int[] fire = ramp(PAL.fire);
            public static readonly int[] ember = ramp(PAL.ember);
            public static readonly int[] lava = ramp(PAL.lava);
            public static readonly int[] smoke = ramp(PAL.smoke);
            public static readonly int[] dust = ramp(PAL.dust);
            public static readonly int[] ice = ramp(PAL.ice);
            public static readonly int[] water = ramp(PAL.water);
            public static readonly int[] electric = ramp(PAL.electric);
            public static readonly int[] volt = ramp(PAL.volt);
            public static readonly int[] poison = ramp(PAL.poison);
            public static readonly int[] holy = ramp(PAL.holy);
            public static readonly int[] heal = ramp(PAL.heal);
            public static readonly int[] arcane = ramp(PAL.arcane);
            public static readonly int[] shadow = ramp(PAL.shadow);
            public static readonly int[] blood = ramp(PAL.blood);
            public static readonly int[] earth = ramp(PAL.earth);
            public static readonly int[] stone = ramp(PAL.stone);
            public static readonly int[] gold = ramp(PAL.gold);
            public static readonly int[] leaf = ramp(PAL.leaf);
            public static readonly int[] wood = ramp(PAL.wood);
            public static readonly int[] metal = ramp(PAL.metal);
            public static readonly int[] bone = ramp(PAL.bone);
            public static readonly int[] neon = ramp(PAL.neon);
            public static readonly int[] cyber = ramp(PAL.cyber);
            public static readonly int[] matrix = ramp(PAL.matrix);
            public static readonly int[] candy = ramp(PAL.candy);
            public static readonly int[] night = ramp(PAL.night);
        }
    }
}
