// port-of: src/fx/critters/eyeball.js@54f541c6bb691e9e18e6adf435ca3b97a68d17d0
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class Eyeball : Effect
    {
        public const string ID = "critters/eyeball";
        private static readonly Meta META = new Meta
        {
            name = "Eyeball",
            desc = "A bloodshot eyeball floats in its fleshy lids: its glowing iris snaps from one look to the next, it blinks, and its nerve sways behind it as it bobs.",
            tags = new[] { "critter", "eyeball", "eye", "monster", "spooky", "float", "loop" },
            size = new double[] { 96, 108 },
            origin = new double[] { 48, 100 },
            duration = 3.2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#2a1420", "#6a3040", "#b07078", "#dcbcb4", "#f4e9de", "#ffffff" },
                ["flesh"] = new[] { "#1e0c16", "#4a1a2c", "#7c2c40", "#b04a58", "#e07a80" },
                ["iris"] = new[] { "#0c2a14", "#1f6a2a", "#3fae3a", "#9be05a", "#e8ffb0" },
                ["hover"] = 48.0,
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 3.2;
        private const int R = 13;
        [ThreadStatic] private static CritterGrid grid;
        [ThreadStatic] private static CritterGrid nerve;
        private static readonly int VEIN = hex("#c42a3a"), SHCOL = hex("#0d0a12");
        private static readonly (double t0, double x, double y)[] LOOKS =
        {
            (0, 0, 0), (0.55, 4.2, -1.2), (1.15, -4.4, 0.8), (1.95, 1.2, 3.4), (2.5, -2, -3.4), (3.0, 0, 0),
        };

        private static (double x, double y) look(double t)
        {
            int i = LOOKS.Length - 1;
            while (i > 0 && t < LOOKS[i].t0) i--;
            var (t0, x1, y1) = LOOKS[i];
            var (_, x0, y0) = LOOKS[(i + LOOKS.Length - 1) % LOOKS.Length];
            double u = ease.outBack(clamp((t - t0) / 0.08), 2.2);
            return (lerp(x0, x1, u), lerp(y0, y1, u));
        }

        private static double lid(double t) => t > 1.74 && t < 1.92 ? sin(Math.PI * ((t - 1.74) / 0.18)) : 0;
        private static (double x, double y) at(double t, double hover) { double a = (t / D) * TAU; return (1.5 * sin(a), -hover - 3 * sin(2 * a + 0.4)); }

        private static List<double[][]> veins(double seed)
        {
            var @out = new List<double[][]>(7);
            var r = rng(seed, 77);
            for (int i = 0; i < 7; i++)
            {
                double a = (i / 7.0) * TAU + r.range(-0.3, 0.3), d = R - 0.5;
                var pts = new double[5][];
                pts[0] = new[] { cos(a) * d, sin(a) * d };
                for (int k = 0; k < 4; k++)
                {
                    a += r.range(-0.35, 0.35);
                    d -= r.range(1.2, 2.1);
                    pts[k + 1] = new[] { cos(a) * d, sin(a) * d };
                }
                @out.Add(pts);
            }
            return @out;
        }

        private static void eye(CritterGrid g, int[] C, int[] Fl, int[] I, double t, double seed)
        {
            g.clear();
            var (lx, ly) = look(t);
            double L = lid(t);
            var V = veins(seed);
            bool lit(double x, double y, double k) => hypot(-4 + (x + 4) / k, -4.5 + (y + 4.5) / k) <= R;
            g.shade(-R, -R, R, R, (x, y) =>
            {
                if (hypot(x, y) > R) return 0;
                if (!(hypot(x + 2, y + 2.2) <= R)) return C[2];
                return lit(x, y, 0.5) ? C[5] : lit(x, y, 0.8) ? C[4] : C[3];
            });
            int veinFade = mix(VEIN, C[3], 0.45);
            foreach (var pts in V)
            {
                var sh = new double[pts.Length][];
                for (int k = 0; k < pts.Length; k++)
                {
                    double x = pts[k][0], y = pts[k][1], s = 0.35 * (1 - hypot(x, y) / R);
                    sh[k] = new[] { x + lx * s, y + ly * s };
                }
                for (int k = 1; k < sh.Length; k++) g.line(sh[k - 1][0], sh[k - 1][1], sh[k][0], sh[k][1], k < 2 ? VEIN : veinFade);
            }
            double fx = 1 - 0.32 * pow(Math.Abs(lx) / R, 1.4) * 3, fy = 1 - 0.32 * pow(Math.Abs(ly) / R, 1.4) * 3;
            double ir = 6.4, pr = 2 + 0.4 * sin((t / D) * TAU * 2);
            g.shade(lx - ir - 1, ly - ir - 1, lx + ir + 1, ly + ir + 1, (x, y) =>
            {
                double dx = (x - lx) / (ir * fx), dy = (y - ly) / (ir * fy), d = hypot(dx, dy);
                if (d > 1 || hypot(x, y) > R - 0.5) return 0;
                double pd = hypot((x - lx) / fx, (y - ly) / fy);
                if (pd < pr) return C[0];
                if (d > 0.86) return I[0];
                double ang = Math.Atan2(dy, dx);
                bool streak = sin(ang * 9 + d * 4) > 0.5;
                if (d < 0.5) return streak ? I[4] : I[3];
                if (d < 0.7) return streak ? I[3] : I[2];
                return streak ? I[2] : I[1];
            });
            if (L < 0.5) { g.set(-4, -5, C[5]); g.set(-3, -5, C[5]); g.set(-4, -4, C[5]); g.set(1, -2, C[5]); }
            double up = lerp(-R + 3, R * 0.42, L), dn = lerp(R - 2.2, R * 0.42, L);
            bool flit(double x, double y, double k) => hypot(-4 + (x + 4) / k, -5 + (y + 5) / k) <= R + 0.6;
            g.shade(-R - 1, -R - 1, R + 1, R + 1, (x, y) =>
            {
                if (hypot(x, y) > R + 0.6) return 0;
                double xr = x / R, xr2 = xr * xr, ue = up + 1.8 * xr2, de = dn - 1.4 * xr2;
                int tone = !(hypot(x + 2, y + 2.2) <= R + 0.6) ? Fl[1] : flit(x, y, 0.55) ? Fl[4] : flit(x, y, 0.85) ? Fl[3] : Fl[2];
                if (y < ue) return y > ue - 1.2 ? Fl[0] : tone;
                if (y > de) return y < de + 1.1 ? Fl[0] : tone == Fl[4] ? Fl[3] : tone;
                return 0;
            });
            g.outline(C[0]);
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), hover = o.num("hover", 48), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 6);
            var Fl = fit(o.colors("flesh"), 5);
            var I = fit(o.colors("iris"), 5);
            var S = at(t, hover);
            var ng = (nerve ??= new CritterGrid(-20, -70, 40, 64)).clear();
            for (double s = 0; s <= 20; s += 0.5)
            {
                var B = at(t - s * 0.035, hover);
                double sw = 2.6 * pow(s / 20, 1.3) * sin((t / D) * TAU * 2 - s * 0.16), r = lerp(2, 0.6, s / 20);
                double cx = B.x + 1 + sw, cy = B.y + R - 2 + s;
                ng.shade(cx - r - 1, cy - 1, cx + r + 1, cy + 1, (x, y) =>
                {
                    double v = (x - cx) / Math.Max(0.6, r);
                    if (Math.Abs(v) > 1 || Math.Abs(y - cy) > 0.5) return 0;
                    return v < -0.35 ? Fl[4] : v < 0.4 ? Fl[3] : Fl[2];
                });
            }
            ng.outline(Fl[0]);
            ng.draw(p);
            var g = (grid ??= new CritterGrid(-18, -18, 36, 38));
            eye(g, C, Fl, I, t, seed);
            g.draw(p, 1, S.x, S.y);
            var (lx, ly) = look(t);
            double snap = 0;
            foreach (var (t0, _, _) in LOOKS)
                snap = Math.Max(snap, Math.Max(0, 1 - Math.Abs(wrap(t - t0 + D / 2, D) - D / 2) / 0.2));
            double open = 1 - lid(t);
            p.glow(S.x + lx, S.y + ly, 15, I[3], (0.5 + 0.3 * snap) * open);
            p.glow(S.x + lx, S.y + ly, 5, I[4], 0.4 * open);
            p.glow(S.x, S.y, 50, I[1], 0.3);
            for (int i = 0; i < 8; i++)
            {
                int sp = ((i & 1) != 0 ? 1 : -1) * (i % 3 != 0 ? 1 : 2);
                double a0 = (i * TAU) / 8, rr = 19 + (i % 3) * 2;
                double px = 0, py = 0;
                bool hasPrev = false;
                for (int k = 5; k >= 0; k--)
                {
                    double a = (t / D) * TAU * sp + a0 - sp * k * 0.035, z = sin(a), x = S.x + cos(a) * rr, y = S.y + z * 5 - cos(a) * 3;
                    if (z < 0 && hypot(x - S.x, y - S.y) < R + 1) { hasPrev = false; continue; }
                    if (hasPrev && k > 0) p.line(px, py, x, y, I[2], 0.4 + (5 - k) * 0.12);
                    if (k == 0) { p.px(x, y, z > 0 ? I[4] : I[3]); p.glow(x, y, 5, I[3], 0.45); }
                    px = x; py = y; hasPrev = true;
                }
            }
        }

        public override void drawBack(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), hover = o.num("hover", 48), t = shift(time, D, seed);
            var I = fit(o.colors("iris"), 5);
            var S = at(t, hover);
            shadow(p, S.x, 0, 10, 1.5, SHCOL, 0.5);
            for (int x = -26; x <= 26; x += 6) p.glow(S.x + x, -1, 18, I[2], 0.15 * (1 - Math.Abs(x) / 34.0));
        }
    }
}
