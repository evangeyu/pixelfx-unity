// port-of: src/fx/critters/ghost.js@d50863cfe7cc0590910d3b14631e64c0b0d0cbaf
using System;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class GhostFx : Effect
    {
        public const string ID = "critters/ghost";
        private static readonly Meta META = new Meta
        {
            name = "Ghost",
            desc = "A sheet ghost bobs over the floor: its scalloped hem ripples and trails its drift, little arms flutter, it glances about and blinks, motes trickle off its hem.",
            tags = new[] { "critter", "ghost", "spirit", "undead", "spooky", "float", "loop" },
            size = new double[] { 96, 100 },
            origin = new double[] { 48, 90 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#10142a", "#232c52", "#3e4f86", "#6b84bb", "#a3b8e2", "#d8e4ff", "#ffffff" },
                ["hover"] = 14.0,
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 2.4, R = 10.5;
        [ThreadStatic] private static CritterGrid grid;

        private static (double x, double y) at(double t, double hover)
        {
            double a = (t / D) * TAU;
            return (4 * sin(a), -hover - 3 * sin(2 * a + 0.8));
        }

        private static double halfW(double h)
        {
            const double top = 2 * R + 9;
            if (h > top || h < -1) return -1;
            if (h > top - R) return Math.Sqrt(Math.Max(0, R * R - pow(h - (top - R), 2)));
            return lerp(R + 2.2, R, pow(h / (top - R), 0.7));
        }

        private static double sheet(CritterGrid g, int[] C, double t, double lagX)
        {
            g.clear();
            const double top = 2 * R + 9, HW = R + 2.2, NL = 4, LW = (2 * HW) / NL;
            double ph = (t / D) * TAU * 2;
            double off(double h) => lagX * pow(1 - clamp(h / top), 1.4);
            (int j, double u, double d) lobe(double X)
            {
                int j = (int)clamp(Math.Floor((X + HW) / LW), 0, NL - 1);
                double c = -HW + (j + 0.5) * LW, u = (X - c) / (LW / 2);
                return (j, u, (2.2 + 1.1 * sin(ph - j * 1.5)) * Math.Sqrt(Math.Max(0, 1 - u * u)));
            }
            bool inside(double x, double y)
            {
                double h = -y, X = x - off(h);
                if (h < 0 && -h > lobe(X).d) return false;
                double hw = halfW(Math.Max(0, h));
                return hw >= 0 && Math.Abs(X) <= hw;
            }
            bool arm(double x, double y)
            {
                foreach (int s in new[] { -1, 1 })
                {
                    double ax = s * (R + 1.2) + off(13), ay = -13 + 1.6 * sin(ph + s * 1.3);
                    if (pow((x - ax) / 3.0, 2) + pow((y - ay) / 2.2, 2) <= 1) return true;
                }
                return false;
            }
            bool any(double x, double y) => inside(x, y) || arm(x, y);
            const double lx = -9, ly = -top - 1;
            bool lit(double x, double y, double k) => any(lx + (x - lx) / k, ly + (y - ly) / k);

            g.shade(-19, -top - 2, 19, 5, (x, y, o2) =>
            {
                if (!any(x, y)) return 0;
                double h = -y, X = x - off(h);
                int i = lit(x, y, 0.62) ? 5 : 4;
                if (!any(x + 2.4, y + 1.8)) i = 3;
                if (!any(x + 1.2, y + 1) && X > 2) i = 2;
                if (h > top - R - 2 && X < 1 && !any(x - 1.5, y - 1.5) && any(x - 0.6, y - 0.6)) i = 6;
                if (h < 1)
                {
                    var L = lobe(X);
                    if (L.u > 0.1 || -h > L.d - 1.2) i = Math.Min(i, 3);
                }
                if (h < 7 && h >= -0.5)
                {
                    for (int j = 1; j < 4; j++)
                    {
                        double cx = -HW + j * LW + 0.6 * sin(ph - j), w = (7 - h) * 0.09;
                        if (Math.Abs(X - cx) <= w + 0.3) i = Math.Min(i, 3);
                        else if (cx - X > w + 0.3 && cx - X < w + 1.3 && i == 4) i = 5;
                    }
                }
                o2.a = (h < 2 ? 0.86 : 0.95);
                return C[i];
            });
            return top;
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), hover = o.num("hover", 14), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var S = at(t, hover);
            double lagX = at(t - 0.3, hover).x - S.x;
            var g = (grid ??= new CritterGrid(-20, -40, 40, 46));
            double top = sheet(g, C, t, lagX);

            double wt = wrap(t, D);
            int look = wt < 0.7 ? 0 : wt < 1.3 ? 1 : wt < 1.9 ? -1 : 0;
            bool blink = wt > 1.95 && wt < 2.03;
            double ey = -top + R - 1, mo = 0.5 + 0.5 * sin((t / D) * TAU * 2);
            foreach (int s in new[] { -1, 1 })
            {
                double ex = s * 4 - (s > 0 ? 1 : 0) + look;
                if (blink) { g.set(ex, ey + 2, C[1]); g.set(ex + 1, ey + 2, C[1]); }
                else
                {
                    for (int k = 0; k < 4; k++) { g.set(ex, ey + k, C[0]); g.set(ex + 1, ey + k, C[0]); }
                    g.set(ex + (look < 0 ? 0 : 1), ey, C[2]);
                }
            }
            double my = ey + 6;
            g.set(look - 1, my, C[1]); g.set(look, my, C[1]);
            if (mo > 0.4) { g.set(look - 1, my + 1, C[0]); g.set(look, my + 1, C[0]); }
            g.outline((x, y, nx, ny) => ny > 0 ? C[2] : C[1], 0.95);
            g.draw(p, 1, S.x, S.y);

            cycle(t, D, 12, seed * 3 + 1, r => r.range(1, 1.7), (age, L, r, i) =>
            {
                var S0 = at(wrap(t - age, D), hover);
                double k = age / L, x0 = S0.x + r.range(-10, 10), y0 = S0.y + 1.5;
                double x = x0 + sin(age * 2.2 + i) * 2.4, y = y0 + r.range(5, 11) * age - 3 * age * age;
                double a = Math.Min(1, k * 6) * Math.Min(1, (1 - k) * 2.2), tw = 0.6 + 0.4 * sin(age * 8 + i * 1.7);
                p.dot(x, y, tw > 0.8 ? C[6] : C[5], a);
                if (r.chance(0.3)) p.dot(x, y - 1, C[4], a * 0.7);
                p.glow(x, y, 7, C[4], 0.42 * a * tw);
            });
            p.glow(S.x, S.y - top * 0.55, 54, C[3], 0.3);
            p.glow(S.x - 3, S.y - top * 0.72, 14, C[5], 0.12);
        }

        public override void drawBack(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), hover = o.num("hover", 14), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var S = at(t, hover);
            double hgt = clamp((-S.y - 8) / 16);
            shadow(p, S.x, 0, 11 - 3 * hgt, 1.6, C[0], 0.55 - 0.2 * hgt);
            for (int x = -24; x <= 24; x += 6) p.glow(S.x + x, -1, 16, C[4], 0.14 * (1 - Math.Abs(x) / 34.0) * (1 - 0.4 * hgt));
        }
    }
}
