// The rising band and the column of light it rides in follow Sprite Fusion's open-source heal
// (https://www.spritefusion.com/pixel-art-vfx/heal), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/scifi/teleporter-pad.js@17aa24bb28e13edf7a8a429b3a5aba7e5cad8eee
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ScifiLib;

namespace PixelFx.Effects
{
    public sealed class TeleporterPad : Effect
    {
        public const string ID = "scifi/teleporter-pad";

        private static readonly Meta META = new Meta
        {
            name = "Teleporter pad",
            desc = "A steel pad glows on the floor, its rings rippling outward; a soft column of light rises off it and rings of light lift away, sparkles drifting up through them.",
            tags = new[] { "scifi", "teleporter", "pad", "portal", "beam", "spawn", "ground", "loop" },
            size = new double[] { 96, 104 },
            origin = new double[] { 48, 92 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#120a26", "#26145a", "#3c2296", "#5a3ad2", "#7f66f0", "#b4a2ff", "#e6deff", "#ffffff" },
                ["metal"] = new[] { "#0e0d14", "#1e1c27", "#312e3e", "#4b4759", "#6f6a82", "#9d98b0" },
                ["seed"] = 26.0,
            },
        };

        public override Meta meta => META;

        private const double D = 2.4, RX = 31, RY = 7, PY = -3, IN = 0.78, HIGH = -84;
        [ThreadStatic] private static Dictionary<string, Ghosts> _cache;
        private static Dictionary<string, Ghosts> cache => _cache ??= new Dictionary<string, Ghosts>();

        private static Ghosts ghosts(double seed, int[] C)
        {
            string key = $"{seed}:{string.Join(",", C)}:{Rng.traceOn}";
            if (cache.TryGetValue(key, out var g)) return g;
            var rn = new Rng(seed);
            g = new Ghosts(D, box: new double[] { -46, -90, 46, 10 });
            for (var i = 0; i < 40; i++)
            {
                double a = rn.range(0, TAU), r = Math.Sqrt(rn.next()) * RX * IN * 0.9;
                bool star = i % 3 == 0;
                g.add(rn.range(0, D), star ? P.STAR : P.MOTE, cos(a) * r, PY + sin(a) * r * (RY / RX), rn.range(-4, 4), -rn.range(30, 75), rn.range(0.7, 1.3), rn.pick(new[] { WHITE, C[6], C[5] }), star ? rn.range(1.8, 3.4) : rn.range(0.6, 1.2));
            }
            cache[key] = g;
            return g;
        }

        private static void pad(Painter p, double t, int[] C, int[] H)
        {
            double ph = t / D;
            p.shade(-RX - 1, PY - RY - 1, RX + 1, 2, (x, y, @out) =>
            {
                double u = x / RX, v = (y - PY) / RY, d = Math.Sqrt(u * u + v * v);
                if (d > 1)
                {
                    double vy = (y - 3 - PY) / RY;
                    if (Math.Abs(x) <= RX && y > PY && y <= 1 && Math.Sqrt(u * u + vy * vy) <= 1)
                        @out.c = y == 1 || Math.Abs(x) > RX - 1 ? H[0] : x < -RX * 0.4 ? H[3] : x > RX * 0.4 ? H[1] : H[2];
                    return 0;
                }
                if (d > 0.97) { @out.c = H[0]; return 0; }
                if (d > IN)
                {
                    @out.c = Math.Abs(d - (IN + 0.1)) < 0.03 ? H[1] : d < IN + 0.03 ? C[3] : v < -0.3 ? H[5] : v < 0.2 ? H[4] : H[3];
                    return 0;
                }
                double r = d / IN;
                bool ring = ((((r * 3 - ph * 3) % 1) + 1) % 1) < 0.16;
                double heat = pow(1 - r, 1.5);
                @out.c = r > 0.94 ? C[3] : ring ? (heat > 0.3 ? WHITE : C[6]) : heat > 0.55 ? C[6] : heat > 0.25 ? C[5] : r > 0.8 ? C[3] : C[4];
                return 0;
            });
            for (var i = 0; i < 10; i++)
            {
                double a = (i / 10.0) * TAU + 0.15, x = cos(a) * RX * 0.885, y = PY + sin(a) * RY * 0.885, k = 0.5 + 0.5 * cos(TAU * (2 * ph - i / 10.0));
                p.px(x, y, k > 0.7 ? WHITE : k > 0.4 ? C[5] : C[2]);
                if (k > 0.5) p.glow(x, y, 4, C[4], 0.35 * k);
            }
        }

        private static void lift(Painter p, double t, int[] C, bool near)
        {
            for (var i = 0; i < 4; i++)
            {
                double k = since(t, (i / 4.0) * D, D) / 1.25;
                if (k >= 1) continue;
                double y = lerp(PY, HIGH + 12, pow(k, 0.85)), rx = RX * IN * (1 + 0.08 * k), ry = rx * (RY / RX);
                int c = k < 0.12 ? WHITE : k < 0.4 ? C[6] : k < 0.65 ? C[5] : k < 0.85 ? C[4] : C[3];
                double glint = ((i * 0.37 + k * 1.5) % 1) * TAU;
                int n = (int)Math.Ceiling(rx * 7);
                for (var j = 0; j < n; j++)
                {
                    double g = ((double)j / n) * TAU, sg = sin(g);
                    if ((sg >= 0) != near) continue;
                    double x = cos(g) * rx, yy = y + sg * ry;
                    bool hot = Math.Abs(((g - glint + PI * 3) % TAU) - PI) < 0.25;
                    if (k > 0.85 && (j & 1) != 0) continue;
                    p.px(x, yy, hot && k < 0.8 ? WHITE : near ? c : k < 0.4 ? C[5] : C[3]);
                    if (k < 0.3) p.px(x, yy + 1, near ? C[5] : C[3]);
                }
                if (near) p.glow(0, y + ry * 0.5, rx + 8, C[4], 0.22 * (1 - k));
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var H = fit(o.colors("metal"), 6);
            double seed = o.num("seed", 26), ph = t / D;
            pad(p, t, C, H);
            double W = RX * IN;
            for (var y = (int)HIGH; y < PY; y++)
            {
                double v = (y - PY) / (HIGH - PY), fade = pow(1 - v, 1.6);
                for (var x = (int)Math.Floor(-W); x <= Math.Ceiling(W); x++)
                {
                    double q = Math.Abs(x + 0.5) / W;
                    if (q > 1) continue;
                    double ov = 1 - v;
                    p.blend(x + 0.5, y + 0.5, q > 0.9 ? C[6] : C[5], fade * (0.07 + 0.26 * pow(q, 4) + 0.12 * pow(ov, 4)));
                }
            }
            cycle(t, D, 30, seed + 3, (r) => r.range(0.6, 1.1), (age, life, r, _) =>
            {
                double k = age / life, x = r.range(-0.9, 0.9) * W, y = lerp(PY - 2, HIGH + 10, k), L = 3 + 7 * k;
                p.line(x, y, x, y + L, colorFn((double u) => u < 0.3 ? C[6] : C[4]), (1 - k) * 1.2);
            });
            lift(p, t, C, false);
            for (var y = (int)PY - 6; y > HIGH + 20; y -= 12) p.glow(0, y, W + 8, C[4], 0.16 * (1 - (y - PY) / (HIGH - PY)));
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double seed = o.num("seed", 26), ph = t / D;
            lift(p, t, C, true);
            ghosts(seed, C).at(t).draw(p);
            double k = 0.85 + 0.15 * sin(TAU * 2 * ph);
            foreach (var x in new[] { -RX * 0.6, 0, RX * 0.6 }) p.glow(x, PY, 20, C[4], 0.25 * k);
            p.glow(0, PY, 10, WHITE, 0.3 * k);
        }
    }
}
