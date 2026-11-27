// port-of: src/fx/shadow/necro-skulls.js@fbc8262598a79bd193eab4ecac05d60829065e91
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class NecroSkulls : Effect
    {
        public const string ID = "shadow/necro-skulls";

        private static readonly Meta META = new Meta
        {
            name = "Necro skulls",
            desc = "Spectral skulls circle a cold green flame on a tilted orbit, passing behind and before it, eyes lit, trailing curls of ghost smoke.",
            tags = new[] { "shadow", "necromancy", "skull", "orbit", "ghost", "spectral", "magic", "loop" },
            size = new double[] { 136, 116 },
            origin = new double[] { 68, 108 },
            duration = 3,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#040e10", "#0a2228", "#0f3d44", "#16615f", "#23907f", "#45c4a0", "#9af0c8", "#e8fff4" },
                ["bone"] = new[] { "#0c1a1c", "#2c4a4a", "#5c847c", "#a6cdb8", "#e4fff0" },
                ["seed"] = 6.0,
            },
        };

        public override Meta meta => META;

        private const double CY = -52, FB = -32, FH = 34, RX = 42, RY = 11, TILT = -0.12, D = 3;
        private const int N = 5;

        private static readonly string[] SKULL =
        {
            "...kkkkk...",
            ".kkhhhllkk.",
            "khhhhlllmmk",
            "khhllllllmk",
            "kleeeleeemk",
            "kleeeleeedk",
            "kmleelleedk",
            ".kmllnllmk.",
            ".kmmlnlmdk.",
            "..kmmmmmk..",
            "..ktgtgtk..",
            "...kkkkk...",
        };

        private struct SkullPos
        {
            public double x, y, z, a;
        }

        private static SkullPos skullAt(int i, double t)
        {
            double a = (TAU * t) / D + (i * TAU) / N, ex = cos(a) * RX, ey = sin(a) * RY;
            double bob = sin((TAU * 2 * t) / D + i * 1.7) * 2;
            return new SkullPos { x = ex * cos(TILT) - ey * sin(TILT), y = CY + ex * sin(TILT) + ey * cos(TILT) + bob, z = sin(a), a = a };
        }

        private static void tail(Painter p, int[] C, int i, double t)
        {
            for (var k = 8; k >= 1; k--)
            {
                double tt = t - k * 0.05;
                var s = skullAt(i, tt);
                double age = k / 8.0, r = 2 + age * 3.6, a = (1 - age) * 0.5 * (0.6 + 0.4 * (s.z + 1) / 2);
                p.disc(s.x, s.y - age * 7 + 2, r, age < 0.4 ? C[5] : age < 0.7 ? C[4] : C[3], a);
            }
        }

        private static void drawSkull(Painter p, int[] C, int[] K, SkullPos s, double t, int i)
        {
            bool front = s.z >= 0;
            double depth = 0.55 + 0.45 * (s.z + 1) / 2;
            var pal = front
                ? new Dictionary<char, int> { ['k'] = K[0], ['d'] = K[1], ['m'] = K[2], ['l'] = K[3], ['h'] = K[4], ['e'] = C[0], ['n'] = C[0], ['t'] = K[3], ['g'] = K[0] }
                : new Dictionary<char, int> { ['k'] = K[0], ['d'] = K[0], ['m'] = K[1], ['l'] = K[2], ['h'] = K[3], ['e'] = C[0], ['n'] = C[0], ['t'] = K[2], ['g'] = K[0] };
            double x0 = round(s.x) - 5, y0 = round(s.y) - 6;
            p.sprite(SKULL, pal, x0, y0);
            double k = (0.5 + 0.5 * sin((TAU * 3 * t) / D + i * 2.1)) * 0.5 + 0.5;
            foreach (double ex in new[] { 3.0, 7.0 })
            {
                p.px(x0 + ex + 0.5, y0 + 5.5, front ? (k > 0.75 ? WHITE : C[7]) : C[6]);
                if (front) p.px(x0 + ex + 0.5, y0 + 4.5, C[5]);
                p.glow(x0 + ex + 1, y0 + 6, 6, C[5], 0.45 * depth * k);
            }
            p.glow(s.x, s.y, 11, C[4], 0.18 * depth);
        }

        private static void flame(Painter p, int[] C, double t)
        {
            double W = 10, scroll = t / D;
            p.shade(-W - 4, FB - FH - 4, W + 4, FB + 2, (x, y, @out) =>
            {
                double u = (FB - y) / FH;
                if (u < -0.04 || u >= 1) return 0;
                double n1 = tileNoise(x * 0.3, y * 0.2 + scroll * 8, 0, 8, 3), n2 = tileNoise(x * 0.6, y * 0.45 + scroll * 16, 0, 16, 5);
                double prof = u < 0.22 ? 0.35 + 0.65 * Math.Sqrt(Math.Max(0, u) / 0.22) : pow(1 - (u - 0.22) / 0.78, 0.85);
                double w = W * prof * (1 + 0.3 * n1) + n2 * 2.2 * u, sway = n1 * 3 * u * u, d = Math.Abs(x - sway) / Math.Max(0.6, w);
                if (d > 1) return 0;
                double heat = pow(1 - d, 0.7) * pow(Math.Max(0, 1 - u), 0.55) + n2 * 0.12;
                if ((((int)Math.Floor(x) + (int)Math.Floor(y)) & 1) == 0) @out.k = 0.16 * heat;
                return heat > 0.82 ? WHITE : heat > 0.66 ? C[7] : heat > 0.46 ? C[6] : heat > 0.27 ? C[5] : heat > 0.12 ? C[4] : C[3];
            });
            p.glow(0, FB - FH * 0.35, 40, C[5], 0.45);
            p.glow(0, FB - 5, 12, C[7], 0.25);
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var K = fit(o.colors("bone"), 5);
            p.glow(0, -1, 40, C[4], 0.2);
            var order = new List<(int i, SkullPos s)>();
            for (var i = 0; i < N; i++)
            {
                var s = skullAt(i, t);
                if (s.z < 0) order.Add((i, s));
            }
            sort(order, (a, b) => a.s.z.CompareTo(b.s.z));
            foreach (var (i, _) in order) tail(p, C, i, t);
            foreach (var (i, s) in order) drawSkull(p, C, K, s, t, i);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var K = fit(o.colors("bone"), 5);
            double S = o.num("seed");
            cycle(t, D, 18, S, r => r.range(0.8, 1.4), (age, L, r, _) =>
            {
                double x0 = r.range(-6, 6), u = age / L, x = x0 + sin(u * 5 + r.range(0, 6)) * 3 * u, y = FB - 6 - u * r.range(36, 56);
                p.dot(x, y, u < 0.5 ? C[7] : C[6], u < 0.7 ? 1 : (1 - u) * 3.3);
                p.glow(x, y, 3, C[6], 0.3 * (1 - u));
            });
            flame(p, C, t);
            var order = new List<(int i, SkullPos s)>();
            for (var i = 0; i < N; i++)
            {
                var s = skullAt(i, t);
                if (s.z >= 0) order.Add((i, s));
            }
            sort(order, (a, b) => a.s.z.CompareTo(b.s.z));
            foreach (var (i, _) in order) tail(p, C, i, t);
            foreach (var (i, s) in order) drawSkull(p, C, K, s, t, i);
            ShadowLib.halo(p, 0, CY, 0, 46, C[4], 0.12);
        }
    }
}
