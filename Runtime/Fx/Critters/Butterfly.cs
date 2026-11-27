// port-of: src/fx/critters/butterfly.js@ebb916c077997a34d948548b7680676e69a38530
using System;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class Butterfly : Effect
    {
        public const string ID = "critters/butterfly";
        private static readonly Meta META = new Meta
        {
            name = "Butterfly",
            desc = "An iridescent butterfly wanders a loop in bursts of quick wingbeats and open-winged glides, its veined, spotted wings shedding a twinkling trail of glowing dust.",
            tags = new[] { "critter", "butterfly", "insect", "flying", "magic", "glow", "loop" },
            size = new double[] { 128, 88 },
            origin = new double[] { 64, 44 },
            duration = 3.2,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#0b0f24", "#16224f", "#1f3f8a", "#2f74c8", "#4fb4f0", "#a0e6ff", "#ffffff" },
                ["spots"] = new[] { "#3a1a08", "#c8641a", "#ffb43c", "#fff0b0" },
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 3.2;
        [ThreadStatic] private static CritterGrid grid;
        private static readonly double[][] FORE = { new double[] { 0, -1 }, new double[] { 3, -6 }, new double[] { 8, -11 }, new double[] { 13, -12.5 }, new double[] { 16.5, -10.5 }, new double[] { 16.5, -6 }, new double[] { 13, -1.5 }, new double[] { 7, 1 }, new double[] { 2, 1.5 } };
        private static readonly double[][] HIND = { new double[] { 0, 1 }, new double[] { 6, 1.5 }, new double[] { 11, 4 }, new double[] { 12.5, 8.5 }, new double[] { 10.5, 12.5 }, new double[] { 6.5, 13.5 }, new double[] { 3, 11 }, new double[] { 0.5, 6 } };
        private static readonly (double a, double b)[] BURSTS = { (0, 0.95), (1.5, 2.55) };
        private static readonly (double x, double y)[] FSPOTS = { (13.2, -10.2), (15.2, -8.4), (14.6, -5.6), (11.6, -11.4) };

        private static bool flapping(double t)
        {
            foreach (var (a, b) in BURSTS) if (t >= a && t < b) return true;
            return false;
        }

        private static double fold(double t)
        {
            t = wrap(t, D);
            foreach (var (a, b) in BURSTS)
                if (t >= a && t < b)
                {
                    double n = round((b - a) * 6.3), ph = ((t - a) / (b - a)) * n;
                    return 0.14 + 0.86 * (0.5 + 0.5 * cos(ph * TAU));
                }
            return 1;
        }

        private static (double x, double y, double vx) at(double t)
        {
            t = wrap(t, D);
            double a = (t / D) * TAU, lift = 0;
            foreach (var (s, e) in BURSTS) lift += -3 * sin(Math.PI * clamp((t - s) / (e - s)));
            return (30 * sin(a) + 6 * sin(3 * a), 12 * sin(2 * a + 0.4) + lift, cos(a));
        }

        private static bool inPoly(double[][] pts, double x, double y)
        {
            bool inside = false;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
            {
                double xi = pts[i][0], yi = pts[i][1], xj = pts[j][0], yj = pts[j][1];
                if ((yi > y) != (yj > y) && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        private static double edgeDist(double[][] pts, double x, double y)
        {
            double m = double.PositiveInfinity;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
            {
                double ax = pts[j][0], ay = pts[j][1], bx = pts[i][0], by = pts[i][1], dx = bx - ax, dy = by - ay, L2 = orOne(dx * dx + dy * dy);
                double u = clamp(((x - ax) * dx + (y - ay) * dy) / L2), px = ax + dx * u - x, py = ay + dy * u - y;
                m = Math.Min(m, hypot(px, py));
            }
            return m;
        }

        private static readonly double[] HIND_VA = { 0.5, 1.0, 1.45 };
        private static readonly double[] FORE_VA = { -1.2, -0.75, -0.3 };

        private static int wingColor(int[] C, int[] Sp, bool hind, double u, double v)
        {
            var pts = hind ? HIND : FORE;
            double e = edgeDist(pts, u, v), r = hypot(u, v), ang = Math.Atan2(v, u);
            if (e < 1) return C[0];
            if (!hind)
            {
                if (u + v * -0.45 > 14.2 || (r > 12.5 && v < -4))
                {
                    foreach (var (sx, sy) in FSPOTS) if (hypot(u - sx, v - sy) < 0.9) return C[6];
                    return C[0];
                }
            }
            else
            {
                if (e < 2 && r > 8) return sin(ang * 10) > 0.5 ? C[5] : C[1];
                double d = hypot(u - 7.6, v - 9.4);
                if (d < 0.7) return C[6];
                if (d < 1.4) return C[0];
                if (d < 2.2) return Sp[2];
            }
            foreach (double va in hind ? HIND_VA : FORE_VA) if (Math.Abs(ang - va) * r < 0.45 && r > 3.5) return C[1];
            if (r < 3) return C[2];
            if (r < 6) return C[3];
            if (!hind && e < 2.4 && v < -3) return C[5];
            return C[4];
        }

        private static void butterfly(CritterGrid g, int[] C, int[] Sp, double w)
        {
            g.clear();
            bool[] hinds = { true, false };
            foreach (int s in new[] { -1, 1 })
                foreach (bool hind in hinds)
                {
                    var pts = hind ? HIND : FORE;
                    g.shade(-20, -15, 20, 16, (x, y) =>
                    {
                        if (sign(x + 0.001) != s) return 0;
                        double u = (Math.Abs(x) - 1) / w, v = y;
                        if (u < 0 || !inPoly(pts, u, v)) return 0;
                        int c = wingColor(C, Sp, hind, u, v);
                        if (w < 0.5 && c != C[0]) c = mix(c, C[1], (0.5 - w) * 1.6);
                        return c;
                    });
                }
            g.ellipse(0, 0.5, 1.6, 2.6, (nx, ny) => nx + ny < -0.4 ? C[3] : C[1]);
            for (int y = 3; y < 10; y++) { g.set(-1, y, y < 6 ? C[2] : C[1]); if (y < 8) g.set(0, y, C[1]); }
            g.set(-1, -3, C[3]); g.set(0, -3, C[2]); g.set(-1, -4, C[2]); g.set(0, -4, C[1]);
            foreach (int s in new[] { -1, 1 })
            {
                double tx = s * 4 - (s > 0 ? 0 : 1), ty = -9.5;
                g.line(s > 0 ? 0 : -1, -5, tx, ty, C[2]);
                g.set(tx, ty, C[6]);
            }
            g.outline(C[0]);
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var Sp = fit(o.colors("spots"), 4);
            var S = at(t);
            double w = fold(t);
            cycle(t, D, 56, seed * 7 + 1, r => r.range(1, 1.8), (age, L, r, i) =>
            {
                double born = wrap(t - age, D);
                var B = at(born);
                double k = age / L;
                if (!flapping(born) && r.chance(0.45)) return;
                double x = B.x + r.range(-9, 9) + sin(age * 3 + i) * 1.5, y = B.y + r.range(-4, 8) + 7 * age + 3 * age * age;
                double tw = 0.5 + 0.5 * sin(age * 11 + i * 2.1), a = Math.Min(1, k * 8) * (1 - k);
                p.dot(x, y, tw > 0.7 ? C[6] : r.chance(0.3) ? Sp[2] : C[5], a * 1.2);
                p.glow(x, y, 6, C[4], 0.5 * a * tw);
                if (i % 9 == 0 && tw > 0.85 && k < 0.5) sparkle(p, x, y, 2, C[6], C[5], 0.3 * a);
            });
            var g = (grid ??= new CritterGrid(-22, -20, 44, 40));
            butterfly(g, C, Sp, w);
            g.draw(p, 1, S.x, S.y);
            p.glow(S.x, S.y, 38, C[4], 0.16 + 0.14 * w);
            p.glow(S.x, S.y, 12, C[5], 0.12 + 0.1 * w);
        }
    }
}
