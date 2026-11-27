// port-of: src/fx/shadow/void-orb.js@63f0c0f52086f7a1d86b3a36c3e14ee68692ec6a
using System;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class VoidOrb : Effect
    {
        public const string ID = "shadow/void-orb";

        private static readonly Meta META = new Meta
        {
            name = "Void orb",
            desc = "A black orb hangs in the air, a pale rim crawling round it; a dark vortex winds into it, motes and streaks are pulled in, and light bends round its edge.",
            tags = new[] { "shadow", "void", "orb", "vortex", "dark", "magic", "loop" },
            size = new double[] { 168, 160 },
            origin = new double[] { 84, 150 },
            duration = 3.2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = ShadowLib.VOID, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private const double Y = -62, R = 12, D = 3.2, WIND = (TAU * 2) / D;
        private const int VR = 48, ARMS = 3, K = 7;
        private const double GAP = R + 9, E = R + 4.5;
        private static readonly double[] GULPS = { 0.2, 0.68 };

        private static double wrap01(double x) => x - Math.Floor(x);

        private static double gulp(double t)
        {
            double s = 0;
            foreach (var g in GULPS)
            {
                double x = ((wrap01(t / D - g + 0.5) - 0.5) * D) / 0.07;
                s += exp(-(x * x));
            }
            return s;
        }

        private static readonly (double cx, double cy, double rho, int n, double ph, double s, double sy)[] SOURCES =
        {
            (0, 0, 6, 1, 0, 2.6, 0.75),
            (1, -1, 8, -1, 2.2, 2, 0.6),
            (18, -6, 24, 1, 0.4, 2.4, 0.7),
            (-26, 10, 30, 1, 2.6, 2, 0.55),
            (8, 22, 20, 2, 4.1, 1.6, 0.8),
            (-12, -26, 34, 1, 5.3, 1.8, 0.6),
            (34, 18, 16, 2, 1.2, 1.4, 0.9),
        };

        private sealed class Tab
        {
            public int n;
            public double[] r, th, ln, nz;
        }

        private static readonly Lazy<Tab> TAB = new Lazy<Tab>(buildTables);
        private static Tab tables() => TAB.Value;

        private static Tab buildTables()
        {
            int n = VR * 2, N = n * n;
            double[] r = new double[N], th = new double[N], ln = new double[N], nz = new double[N];
            for (var j = 0; j < n; j++)
                for (var i = 0; i < n; i++)
                {
                    double x = i - VR + 0.5, y = j - VR + 0.5;
                    int k = j * n + i;
                    double a = Math.Atan2(y, x), d = hypot(x, y), l = log(Math.Max(1, d));
                    r[k] = d;
                    th[k] = a;
                    ln[k] = l;
                    nz[k] = fbm(cos(a) * 2.5 + l * 2.4, sin(a) * 2.5 + l * 2.4, 17, 3);
                }
            return new Tab { n = n, r = r, th = th, ln = ln, nz = nz };
        }

        private static void vortex(Painter p, int[] C, double t, double g)
        {
            var T = tables();
            int n = T.n;
            double wf = (TAU * 12) / D;
            for (var j = 0; j < n; j++)
                for (var i = 0; i < n; i++)
                {
                    int k = j * n + i;
                    double r = T.r[k];
                    if (r < GAP || r > VR) continue;
                    double th = T.th[k], ln = T.ln[k], nz = T.nz[k];
                    double env = smooth(VR, VR * 0.42, r) * smooth(GAP, GAP + 4, r);
                    double ph = ARMS * th + K * ln + WIND * t + nz * 2.6, cs = cos(ph);
                    double A = (0.5 + 0.5 * cs) * env * (1 + 0.4 * g);
                    if (A < 0.16) continue;
                    double x = i - VR + 0.5, y = Y + j - VR + 0.5, hot = 1 - smooth(GAP, GAP + 16, r);
                    double fil = cos(12 * th + 28 * ln + wf * t + nz * 1.6);
                    double dash = cos(9 * ln * 2.2 + 2.2 * th + wf * 0.75 * t);
                    if (fil > 0.86 && A > 0.3 && dash > -0.55)
                    {
                        int c = hot > 0.6 ? C[7] : (hot > 0.25 || fil > 0.97) && dash > 0 ? C[6] : C[5];
                        p.px(x, y, c);
                        p.light(x, y, c, 0.1 + 0.2 * hot);
                        continue;
                    }
                    if (A > 0.36 && A < 0.46 && sin(ph) > 0)
                    {
                        p.px(x, y, hot > 0.4 ? C[6] : C[4]);
                        continue;
                    }
                    p.blend(x, y, A > 0.6 ? C[3] : C[2], Math.Min(0.75, (A - 0.16) * 1.4));
                }
        }

        private static void lensing(Painter p, int[] C, double t, double g)
        {
            double st = 0.7 / E;
            for (double a = 0; a < TAU; a += st)
            {
                double f = 0.5 + 0.5 * cos(5 * a - (TAU * 2 * t) / D) + 0.5 * g;
                p.px(cos(a) * E, Y + sin(a) * E, f > 0.85 ? C[5] : f > 0.45 ? C[4] : C[3]);
            }
            foreach (var s in SOURCES)
            {
                double q = (TAU * s.n * t) / D + s.ph, sx = s.cx + s.rho * cos(q), sy = s.cy + s.rho * sin(q) * s.sy;
                double b = Math.Max(0.3, hypot(sx, sy)), al = Math.Atan2(sy, sx), root = Math.Sqrt(b * b + 4 * E * E);
                (double r, double a0, double w)[] images =
                {
                    ((b + root) / 2, al, 1),
                    ((root - b) / 2, al + PI, 0.55),
                };
                foreach (var (r, a0, w) in images)
                {
                    if (r < R + 1.5) continue;
                    double mag = (r / b) * w, hw = Math.Min(PI, (s.s * 1.6) / (2 * b)), step = 0.6 / r;
                    for (double a = a0 - hw; a <= a0 + hw + 1e-6; a += step)
                    {
                        double u = hw > 0 ? Math.Abs(a - a0) / hw : 0, x = cos(a) * r, y = Y + sin(a) * r;
                        p.dot(x, y, u < 0.3 && mag > 0.8 ? WHITE : u < 0.65 ? C[7] : C[5], Math.Min(1, mag * 1.4) * (1.15 - u));
                        if (mag > 1.2 && u < 0.6) p.dot(x + cos(a), y + sin(a), C[6], 0.8);
                    }
                    p.glow(cos(a0) * r, Y + sin(a0) * r, 4 + Math.Min(10, hw * r), C[6], Math.Min(0.5, 0.18 * mag));
                }
            }
        }

        private static void orb(Painter p, int[] C, double t, double g)
        {
            p.shade(-R - 1, Y - R - 1, R + 1, Y + R + 1, (x, y, _) =>
            {
                double dx = x, dy = y - Y, d = Math.Sqrt(dx * dx + dy * dy);
                if (d > R + 0.5) return 0;
                double a = Math.Atan2(dy, dx);
                if (d > R - 0.6)
                {
                    double f = 0.5 * cos(3 * a - (TAU * 2 * t) / D) + 0.3 * cos(7 * a + (TAU * 3 * t) / D + 1) + 0.25 * cos(13 * a - (TAU * 5 * t) / D + 2) + g;
                    return f > 0.5 ? WHITE : f > 0.05 ? C[6] : f > -0.4 ? C[5] : C[4];
                }
                if (R - d < 1.4 && cos(a - 0.8) > 0.6) return C[2];
                double qx = dx + R * 0.42, qy = dy + R * 0.45;
                if (qx * qx + qy * qy < 1.6) return C[3];
                return C[0];
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double g = gulp(t);
            p.glow(0, -1, 52, C[4], 0.22 + 0.1 * g);
            vortex(p, C, t, g);
            lensing(p, C, t, g);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double g = gulp(t), S = o.num("seed");
            cycle(t, D, 14, S + 2, r => r.range(1.6, 2.4), (age, L, r, _) =>
            {
                double x0 = r.range(-44, 44), u = pow(age / L, 1.7);
                int sx = (int)sign(x0);
                double side = sx != 0 ? sx : 1, ea = PI / 2 + side * r.range(0.3, 1);
                double ex = cos(ea) * R, ey = Y + sin(ea) * R, mx = x0 * 0.2, my = -18 - r.range(0, 12);
                double x = (1 - u) * (1 - u) * x0 + 2 * (1 - u) * u * mx + u * u * ex, y = (1 - u) * (1 - u) * -1 + 2 * (1 - u) * u * my + u * u * ey;
                if (age < 0.5) p.disc(x0, -1.5, 2 + age * 6, C[3], 0.4 * (1 - age / 0.5));
                p.dot(x, y, u > 0.6 ? C[7] : u > 0.25 ? C[6] : C[5], Math.Min(1, age * 4));
                if (u > 0.3) p.glow(x, y, 3, C[5], 0.25);
            });
            cycle(t, D, 30, S, r => r.range(1.1, 1.8), (age, L, r, _) =>
            {
                double th0 = r.range(0, TAU);
                if (sin(th0) > 0.75) th0 = -th0;
                double r0 = r.range(30, 64), sw = r.range(1.4, 2.6);
                int col = r.pick(new[] { WHITE, C[7], C[6], C[6], C[5] });
                (double x, double y, double rr) pos(double aa)
                {
                    double u = clamp(aa / L), k = pow(u, 1.8), rr = R + 1 + (r0 - R - 1) * (1 - k), th = th0 - sw * (k + 0.5 * u);
                    return (cos(th) * rr, Y + sin(th) * rr, rr);
                }
                var (x, y, rr) = pos(age);
                var (tx, ty, _) = pos(age - 0.05);
                double a = Math.Min(1, age * 5);
                if (rr < R + 3)
                {
                    p.px(x, y, WHITE);
                    p.glow(x, y, 5, C[6], 0.5);
                    return;
                }
                p.line(tx, ty, (tx + x) / 2, (ty + y) / 2, C[4], a * 0.8);
                p.line((tx + x) / 2, (ty + y) / 2, x, y, col, a);
                p.glow(x, y, 3, col, 0.3 * a);
            });
            cycle(t, D, 9, S + 1, 0.42, (age, L, r, _) =>
            {
                double th = r.range(0, TAU);
                if (sin(th) > 0.45) th = -th;
                double r0 = r.range(56, 74), u = age / L, k = (exp(3 * u) - 1) / (exp(3) - 1), rr = r0 - (r0 - R - 1) * k;
                double len = 2 + 10 * k, ca = cos(th), sa = sin(th);
                for (double d = 0; d <= len; d += 0.5)
                    p.dot(ca * (rr + d), Y + sa * (rr + d), d < 1 ? WHITE : d < len * 0.5 ? C[6] : C[4], d < len * 0.5 ? 1 : 1.2 - d / len);
                p.glow(ca * rr, Y + sa * rr, 4, C[6], 0.4);
            });
            foreach (var gp in GULPS)
            {
                double u = wrap01(t / D - gp) / (0.4 / D);
                if (u >= 1) continue;
                double rr = R + 2 + (VR - R) * (1 - ease.inQuad(u));
                ShadowLib.ringFast(p, 0, Y, rr, 1, C[4], 0.35 * (1 - u));
                ShadowLib.ringLight(p, 0, Y, rr, 4, C[5], 0.3 * (1 - u));
            }
            orb(p, C, t, g);
            ShadowLib.halo(p, 0, Y, R - 0.5, R + 7, C[6], 0.6 + 0.3 * g);
            ShadowLib.halo(p, 0, Y, R - 0.5, R + 46, C[4], 0.38 + 0.15 * g);
            ShadowLib.unlight(p, -R, Y - R, R, Y + R, (x, y) => x * x + (y - Y) * (y - Y) < (R - 0.6) * (R - 0.6));
        }
    }
}
