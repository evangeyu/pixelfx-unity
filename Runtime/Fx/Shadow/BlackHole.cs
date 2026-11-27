// The dithered tone ramp and the brighter, bluer approaching side are adapted from Sprite Fusion's open-source
// black-hole (https://www.spritefusion.com/pixel-art-vfx/black-hole), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/shadow/black-hole.js@d2a0e717b21dbb38198a246bef8f5505f421137f
using System;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class BlackHole : Effect
    {
        public const string ID = "shadow/black-hole";

        private static readonly Meta META = new Meta
        {
            name = "Black hole",
            desc = "A tilted disk of banded rings turns round a black hole, its far side bent up over the top and under the bottom; debris spirals in, stretches and is swallowed.",
            tags = new[] { "shadow", "black-hole", "void", "space", "gravity", "dark", "magic", "loop" },
            size = new double[] { 184, 132 },
            origin = new double[] { 92, 124 },
            duration = 4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = ShadowLib.VOID, ["rock"] = new[] { "#120d1c", "#2e2440", "#544468", "#857399" }, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private const double Y = -70, RS = 13.5, E = 17.5, SI = 0.25, SI_ARCH = 0.46, TILT = -0.14, D = 4, ROUT = 60;
        private static readonly double CT = cos(TILT), ST = sin(TILT);
        private static readonly (double r0, double r1, int n, double hot, double k)[] BANDS =
        {
            (18, 24, 5, 1.35, 0.3),
            (26, 34, 3, 0.92, 1.9),
            (35.5, 46, 2, 0.64, 3.7),
            (47.5, 60, 1, 0.42, 5.2),
        };
        private static readonly double[] BAYER = { 0.5 / 16, 8.5 / 16, 2.5 / 16, 10.5 / 16, 12.5 / 16, 4.5 / 16, 14.5 / 16, 6.5 / 16, 3.5 / 16, 11.5 / 16, 1.5 / 16, 9.5 / 16, 15.5 / 16, 7.5 / 16, 13.5 / 16, 5.5 / 16 };
        private static readonly int ICE = hex("#e4f7ff");

        private static bool disk(double X, double Z, double t, out double I, out double dop)
        {
            double rho = Math.Sqrt(X * X + Z * Z);
            for (var bi = 0; bi < BANDS.Length; bi++)
            {
                var b = BANDS[bi];
                if (rho < b.r0 || rho > b.r1) continue;
                double w = (rho - b.r0) / (b.r1 - b.r0), ph = Math.Atan2(Z, X) - (TAU * b.n * t) / D;
                double streak = 0.62 + 0.22 * cos(7 * ph + rho * 0.8 + b.k) + 0.16 * cos(13 * ph - rho * 1.6 + b.k * 2);
                double lane = 0.72 + 0.28 * cos(rho * 2.3 + b.k);
                double edge = smooth(0, 0.18, w) * (1 - smooth(0.78, 1, w));
                I = b.hot * streak * lane * (0.35 + 0.65 * edge);
                dop = -X / rho;
                return true;
            }
            I = 0;
            dop = 0;
            return false;
        }

        private static void hole(Painter p, int[] C, double t, double pulse)
        {
            int[] RAMP = { C[1], C[2], C[3], C[4], C[5], C[6], C[7], WHITE };
            int n = RAMP.Length;
            double W = ROUT + 2, H = 42;
            p.shade(-W, Y - H, W, Y + H, (x, y, @out) =>
            {
                double dx = x, dy = y - Y, u = dx * CT + dy * ST, v = -dx * ST + dy * CT, r = Math.Sqrt(u * u + v * v);
                bool hasS = false;
                double sI = 0, sDop = 0;
                if (v > 0) hasS = disk(u, -v / SI, t, out sI, out sDop);
                if (!hasS && r > RS)
                {
                    double k = 1 - (E * E) / (r * r), bu = u * k, bv = v * k, si = k > 0 ? SI_ARCH : SI;
                    if (-bv / si > 0) hasS = disk(bu, -bv / si, t, out sI, out sDop);
                }
                if (!hasS || sI < 0.06)
                {
                    if (r < RS - 0.4) return C[0];
                    if (r < RS + 0.7)
                    {
                        double a = Math.Atan2(v, u), f2 = 0.5 + 0.5 * cos(3 * a + (TAU * 2 * t) / D) + pulse * 0.4;
                        @out.k = 0.3;
                        return f2 > 0.55 ? WHITE : C[7];
                    }
                    return 0;
                }
                double I = sI * 1.3 * (1 + 0.55 * sDop) * (1 + 0.25 * pulse), f = clamp(I) * (n - 1);
                int i = (int)Math.Floor(f);
                if (f - i > BAYER[(((int)Math.Floor(y) & 3) << 2) | ((int)Math.Floor(x) & 3)]) i = Math.Min(n - 1, i + 1);
                if (i == 0 && I < 0.12) return 0;
                int c = RAMP[i];
                if (sDop > 0.35 && i >= n - 3) c = mix(c, ICE, Math.Min(1, (sDop - 0.35) * 2));
                if (sDop < -0.4 && i >= 2 && i < n - 2) c = mix(c, C[3], 0.35);
                if (i >= n - 4 && (((int)Math.Floor(x) + (int)Math.Floor(y)) & 1) == 0) @out.k = 0.3 * Math.Min(1, I - 0.35);
                return c;
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            p.glow(0, -1, 44, C[4], 0.12);
            p.glow(0, Y, 80, C[4], 0.32);
            p.glow(0, Y, 46, mix(C[6], C[5], 0.5), 0.45);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var K = fit(o.colors("rock"), 4);
            double S = o.num("seed");
            double pulse = pow(Math.Max(0, cos((TAU * 2 * t) / D)), 12);
            cycle(t, D, 10, S + 3, r => r.range(1.6, 2.6), (age, L, r, _) =>
            {
                double x0 = r.range(-60, 60), u = pow(age / L, 1.5), sx = sign(x0);
                double tx = (sx != 0 ? sx : 1) * r.range(40, 56), ty = Y + r.range(4, 9);
                double x = x0 + (tx - x0) * u, y = -1 + (ty + 1) * u - sin(PI * u) * 10;
                p.px(x, y, u > 0.6 ? K[3] : K[2]);
                if (age < 0.25) p.disc(x0, -1.5, 2 + age * 8, K[2], 0.4 * (1 - age / 0.25));
            });
            hole(p, C, t, pulse);
            cycle(t, D, 40, S + 7, r => r.range(0.5, 0.9), (age, L, r, _) =>
            {
                double a0 = r.range(0, TAU), d0 = r.range(48, 76), q = pow(age / L, 1.6), d = RS + 2 + (d0 - RS - 2) * (1 - q), a = a0 + 0.9 * q;
                double x = cos(a) * d * 1.15, y = Y + sin(a) * d * 0.75;
                double q2 = pow(Math.Max(0, age - 0.09) / L, 1.6), d2 = RS + 2 + (d0 - RS - 2) * (1 - q2), a2 = a0 + 0.9 * q2;
                if (d < RS + 3 || y > -3 || y < -120 || Y + sin(a2) * d2 * 0.75 < -120 || Math.Abs(x) > 90) return;
                int col = r.pick(new[] { WHITE, C[7], C[6], C[5] });
                p.line(cos(a2) * d2 * 1.15, Y + sin(a2) * d2 * 0.75, x, y, colorFn((u, __) => u > 0.6 ? col : C[4]), Math.Min(1, age * 6));
                p.glow(x, y, 3, col, 0.3);
            });
            cycle(t, D, 22, S, r => r.range(1.4, 2.4), (age, L, r, _) =>
            {
                double ph0 = r.range(0, TAU), rho0 = r.range(58, 80), hgt = r.range(-8, 8), size = r.range(1.6, 2.8);
                (double x, double y, double Z, double rho) at(double aa)
                {
                    double q = clamp(aa / L), rho = RS + 1 + (rho0 - RS - 1) * (1 - pow(q, 1.5)), ph = ph0 + 2.4 * pow(q, 1.6) * (1 + 1.5 * q);
                    double X = cos(ph) * rho, Z = sin(ph) * rho, sx = X, sy = -Z * SI + hgt * (1 - q);
                    return (sx * CT - sy * ST, Y + sx * ST + sy * CT, Z, rho);
                }
                var a = at(age);
                var b = at(age - 0.04);
                bool hidden = a.Z > 0 && hypot(a.x, a.y - Y) < RS + 1;
                if (hidden) return;
                if (a.rho < RS + 3)
                {
                    p.px(a.x, a.y, WHITE);
                    p.glow(a.x, a.y, 6, C[6], 0.6);
                    return;
                }
                double heat = 1 - smooth(16, 34, a.rho), len = 1 + heat * 7;
                if (heat > 0.05)
                {
                    double dx = a.x - b.x, dy = a.y - b.y, l = hypot(dx, dy);
                    if (l == 0) l = 1;
                    p.line(a.x - (dx / l) * len, a.y - (dy / l) * len, a.x, a.y, colorFn((u, __) => u > 0.7 ? WHITE : u > 0.35 ? C[6] : C[4]));
                    p.glow(a.x, a.y, 4, C[6], 0.4 * heat);
                }
                else
                {
                    double hd = hypot(a.x, a.y - Y);
                    if (hd == 0) hd = 1;
                    double lx = -a.x / hd, ly = -(a.y - Y) / hd;
                    var c = at(age - 0.09);
                    var d = at(age - 0.15);
                    p.px(b.x, b.y, C[3]);
                    p.dot(c.x, c.y, C[3], 0.7);
                    p.dot(d.x, d.y, C[2], 0.5);
                    bool s2 = size > 2.2;
                    p.px(a.x, a.y, K[2]);
                    p.px(a.x + 1, a.y, K[1]);
                    p.px(a.x, a.y + 1, K[1]);
                    if (s2)
                    {
                        p.px(a.x + 1, a.y + 1, K[0]);
                        p.px(a.x - 1, a.y, K[1]);
                        p.px(a.x, a.y - 1, K[2]);
                    }
                    p.px(a.x + round(lx * 1.4), a.y + round(ly * 1.4), s2 ? C[6] : C[5]);
                    p.glow(a.x, a.y, 4, C[5], 0.15);
                }
            });
            ShadowLib.halo(p, 0, Y, RS - 0.4, RS + 4, C[6], 0.35 + 0.3 * pulse);
            ShadowLib.unlight(p, -RS, Y - RS, RS, Y + RS, (x, y) =>
            {
                double dx = x, dy = y - Y, v = -dx * ST + dy * CT, u = dx * CT + dy * ST;
                return u * u + v * v < (RS - 0.6) * (RS - 0.6) && !(v > 0 && disk(u, -v / SI, t, out _, out _));
            });
        }
    }
}
