// port-of: src/fx/shadow/soul-drain.js@180649ad575376cfec76edaf4943a8274ae9a5fd
using System;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class SoulDrain : Effect
    {
        public const string ID = "shadow/soul-drain";

        private static readonly Meta META = new Meta
        {
            name = "Soul drain",
            desc = "Pale souls are torn loose on the right and dragged down a funnel of streaks into a black crystal vessel, which flares violet as each one lands.",
            tags = new[] { "shadow", "soul", "drain", "necromancy", "funnel", "directional", "magic", "loop" },
            size = new double[] { 208, 120 },
            origin = new double[] { 40, 110 },
            duration = 3.2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = ShadowLib.VOID, ["soul"] = new[] { "#2c3f66", "#7d9fd0", "#cfe6ff", "#ffffff" }, ["seed"] = 8.0 },
        };

        public override Meta meta => META;

        private const double VY = -50, D = 3.2, TRAVEL = 1.45;
        private const int LINES = 11, SOULS = 4;

        private struct StreamLine
        {
            public double sx, sy, c1x, c1y, c2x, c2y;
        }

        private static readonly StreamLine[] LN = MakeLines();
        private static StreamLine[] MakeLines()
        {
            var arr = new StreamLine[LINES];
            for (var i = 0; i < LINES; i++)
            {
                double sx = 96 + rand(i, 1) * 64, sy = -88 + rand(i, 2) * 72, bend = (rand(i, 3) - 0.5) * 50;
                arr[i] = new StreamLine { sx = sx, sy = sy, c1x = sx * 0.55, c1y = sy + bend, c2x = 22 + rand(i, 4) * 14, c2y = VY + (sy - VY) * 0.25 };
            }
            return arr;
        }

        private static double wrapD(double x) => ((x % D) + D) % D;

        private static (double x, double y) along(StreamLine L, double u)
        {
            double v = 1 - u, a = v * v * v, b = 3 * v * v * u, c = 3 * v * u * u, d = u * u * u;
            return (a * L.sx + b * L.c1x + c * L.c2x, a * L.sy + b * L.c1y + c * L.c2y + d * (VY - L.sy) + d * L.sy);
        }

        private static (double born, int line) soul(int j) =>
            ((j + 0.15 + rand(j, 7) * 0.5) * (D / SOULS), (int)Math.Floor(rand(j, 8) * LINES));

        private static double landings(double t)
        {
            double f = 0;
            for (var j = 0; j < SOULS; j++)
            {
                double since = wrapD(t - soul(j).born - TRAVEL);
                f += exp(-since / 0.14) * (since < 1 ? 1 : 0);
            }
            return Math.Min(1.4, f);
        }

        private static double vessel(Painter p, int[] C, double t, double f)
        {
            double y0 = VY + sin((TAU * t) / D) * 1.5, W = 9, UP = 14, DN = 12;
            p.shade(-W - 1, y0 - UP - 1, W + 1, y0 + DN + 1, (x, y, _) =>
            {
                double dy = y - y0, half = dy < 0 ? W * (1 + dy / UP) : W * (1 - dy / DN);
                if (half <= 0 || Math.Abs(x) > half + 0.6) return 0;
                if (Math.Abs(x) > half - 0.4) return f > 0.5 ? C[6] : C[1];
                bool ridge = Math.Abs(x + dy * 0.12) < 0.6, heart = Math.Abs(x) + Math.Abs(dy - 1) < 2.6 + f * 1.5;
                if (heart) return f > 0.4 ? WHITE : C[6];
                if (ridge) return f > 0.3 ? C[7] : C[5];
                if (x < 0) return dy < 0 ? (f > 0.2 ? C[5] : C[4]) : C[3];
                return dy < 0 ? C[2] : C[1];
            });
            p.glow(0, y0, 30 + 14 * f, C[5], 0.5 + 0.5 * f);
            p.glow(0, y0 + 1, 8, WHITE, 0.25 + 0.6 * f);
            return y0;
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            for (var i = 0; i < LINES; i++)
            {
                var L = LN[i];
                double ph = wrapD(t + i * 0.37) / D;
                double px = 0, py = 0;
                bool hasPrev = false;
                for (double u = 0; u <= 1.0001; u += 0.01)
                {
                    var (x, y) = along(L, u);
                    double dash = (((u * 5 - ph * 10 + i * 0.3) % 1) + 1) % 1;
                    if (hasPrev) p.line(px, py, x, y, u > 0.6 ? C[3] : C[2], 0.4 + 0.6 * u);
                    if (dash < 0.18) p.px(x, y, u > 0.7 ? C[7] : u > 0.35 ? C[6] : C[5]);
                    px = x; py = y; hasPrev = true;
                }
            }
            p.glow(10, VY, 40, C[4], 0.22);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var S = fit(o.colors("soul"), 4);
            double seed = o.num("seed");
            double f = landings(t);
            cycle(t, D, 10, seed, r => r.range(0.8, 1.3), (age, Lf, r, _) =>
            {
                double x = r.range(100, 150), y = r.range(-80, -20) - age * 18, u = age / Lf;
                p.dot(x, y, S[2], (1 - u) * 0.8);
                p.glow(x, y, 4, S[1], 0.2 * (1 - u));
            });
            cycle(t, D, 22, seed + 1, r => r.range(0.4, 0.7), (age, Lf, r, _) =>
            {
                var L = LN[(int)Math.Floor(r.next() * LINES)];
                double u0 = r.range(0.15, 0.5), q = u0 + (1 - u0) * pow(age / Lf, 2.2), q2 = u0 + (1 - u0) * pow(Math.Max(0, age - 0.06) / Lf, 2.2);
                var (x, y) = along(L, q);
                var (tx, ty) = along(L, q2);
                p.line(tx, ty, x, y, colorFn(v => v > 0.7 ? WHITE : v > 0.35 ? C[6] : C[4]));
                p.glow(x, y, 4, C[6], 0.35);
            });
            double y0 = vessel(p, C, t, f);
            for (var k = 0; k < 6; k++)
            {
                double a = (TAU * (2 * t)) / D + (k * TAU) / 6, ex = cos(a) * 15, ey = sin(a) * 5 - 2, z = sin(a);
                p.px(ex, y0 + ey, z > 0 ? C[7] : C[4]);
                if (z > 0) p.glow(ex, y0 + ey, 4, C[6], 0.35);
            }
            for (var j = 0; j < SOULS; j++)
            {
                var s = soul(j);
                double age = wrapD(t - s.born);
                if (age > TRAVEL) continue;
                var L = LN[s.line];
                double u = pow(age / TRAVEL, 1.8);
                var (x, y) = along(L, u);
                if (age < 0.18)
                {
                    double k = 1 - age / 0.18;
                    ShadowLib.ringFast(p, L.sx, L.sy, 3 + 9 * (1 - k), 1, k > 0.5 ? S[2] : S[1]);
                    p.glow(L.sx, L.sy, 12, S[1], 0.5 * k);
                }
                for (var k = 14; k >= 1; k--)
                {
                    double uu = pow(Math.Max(0, age - k * 0.03) / TRAVEL, 1.8);
                    var (tx, ty) = along(L, uu);
                    double w = sin(t * 12 + k * 0.8 + j) * k * 0.16;
                    double r = Math.Max(0.5, 2.6 - k * 0.17);
                    p.disc(tx, ty + w, r, k < 4 ? S[2] : k < 9 ? S[1] : C[5], 0.75 * (1 - k / 15.0));
                }
                double near = smooth(0.82, 1, u), hr = 3.4 - near * 1.6;
                p.circle(x, y, hr + 0.8, S[1]);
                p.circle(x, y, hr, S[2]);
                p.px(x - 1, y - 2, S[3]);
                p.px(x - 2, y - 1, S[3]);
                if (near < 0.5)
                {
                    p.px(x - 1.5, y, S[0]);
                    p.px(x + 1.5, y, S[0]);
                    p.px(x, y + 1.6, S[0]);
                    p.px(x, y + 2.4, S[0]);
                }
                p.glow(x, y, 10, S[1], 0.5);
            }
            for (var j = 0; j < SOULS; j++)
            {
                double since = wrapD(t - soul(j).born - TRAVEL);
                if (since < 0.3)
                {
                    double k = since / 0.3;
                    ShadowLib.ringFast(p, 0, y0, 6 + 18 * ease.outCubic(k), Math.Max(1, 2 * (1 - k)), k < 0.4 ? C[7] : k < 0.7 ? C[5] : C[3]);
                }
            }
            ShadowLib.halo(p, 0, y0, 4, 22, C[6], 0.25 * f);
        }
    }
}
