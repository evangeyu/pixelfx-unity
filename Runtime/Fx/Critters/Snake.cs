// port-of: src/fx/critters/snake.js@d9fc950685332b36a9f76633d83e5214dcca7d76
using System;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class Snake : Effect
    {
        public const string ID = "critters/snake";
        private static readonly Meta META = new Meta
        {
            name = "Snake",
            desc = "A snake slithers along the floor, head raised: humps rise and roll back down its patterned body to the tail, dust puffs where it touches down, its forked tongue flicks.",
            tags = new[] { "critter", "snake", "reptile", "ground", "loop" },
            size = new double[] { 136, 56 },
            origin = new double[] { 68, 48 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#081410", "#123a1e", "#1d5e2a", "#2f8a36", "#5cb848", "#a8e070", "#e8ffc0" },
                ["belly"] = new[] { "#4a3a14", "#b08a34", "#f0d878" },
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 2.4, HEAD = 30, LEN = 70, K = TAU / 30, W = (TAU * 2) / D;
        [ThreadStatic] private static CritterGrid grid;
        [ThreadStatic] private static CritterSwarm swarm;
        private static readonly int TONGUE = hex("#e8304a"), DUST = hex("#8a7f92");

        private static double lift(double u, double t)
        {
            double wave = pow(Math.Max(0, sin(K * u - W * t)), 0.85), env = smooth(8, 18, u) * (1 - smooth(LEN - 14, LEN - 2, u));
            double neck = u < 12 ? 6 * pow(1 - u / 12, 2) : 0;
            return 7 * wave * env + neck;
        }

        private static double radius(double u) => u < 6 ? 3.3 : lerp(3.4, 0.6, pow((u - 6) / (LEN - 6), 1.3));
        private static double bob(double t) => 0.8 * sin(W * t);

        private static double tongueFlick(double t)
        {
            foreach (double t0 in new[] { 0.3, 1.5 })
            {
                double k = (t - t0) / 0.5;
                if (k >= 0 && k < 1) return pow(Math.Max(0, sin(k * PI * 3)), 0.6);
            }
            return 0;
        }

        private static void snake(CritterGrid g, int[] C, int[] B, double t)
        {
            g.clear();
            double hb = bob(t);
            for (double u = LEN; u >= 2; u -= 0.5)
            {
                double x = HEAD - u, r0 = radius(u), hump = lift(u, t), cy = -r0 - hump + (u < 12 ? hb * (1 - u / 12) : 0);
                double slope = lift(u + 0.5, t) - lift(u - 0.5, t), r = r0 * Math.Sqrt(1 + slope * slope);
                for (int y = (int)Math.Floor(cy - r); y <= Math.Ceiling(cy + r); y++)
                {
                    double v = (y + 0.5 - cy) / r;
                    if (Math.Abs(v) > 1) continue;
                    int c = v < -0.5 ? C[4] : v < 0.1 ? C[3] : v < 0.45 ? C[2] : v < 0.8 ? B[1] : B[0];
                    double dm = Math.Abs(((u + 2) % 7) - 3.5) / 3.5 + Math.Abs(v + 0.25) / 0.55;
                    if (dm < 0.85 && v < 0.35 && u > 4) c = dm < 0.5 ? C[1] : C[2];
                    if (v < -0.62 && hump > 4.5 && dm >= 0.85) c = hump > 6 ? C[6] : C[5];
                    if (v > 0.45 && v < 0.8 && ((int)Math.Floor(u) % 3) == 0) c = B[2];
                    g.set(x, y, c);
                }
            }

            double hx = HEAD + 2, hy = -9.5 + hb;
            g.shade(hx - 5, hy - 4, hx + 6, hy + 4, (x, y) =>
            {
                double dx = (x - hx) / (x > hx ? 5.6 : 4.6), dy = (y - hy) / (3.6 - Math.Max(0, x - hx) * 0.18);
                if (dx * dx + dy * dy > 1) return 0;
                if (dy > 0.55) return B[1];
                return dy < -0.3 ? (dx < 0.3 ? C[5] : C[4]) : C[3];
            });
            g.line(hx - 1, hy + 1.5, hx + 5, hy + 1.2, C[1]);
            g.set(hx + 1, hy - 2, C[0]); g.set(hx + 2, hy - 2, B[2]); g.set(hx + 1, hy - 1, B[2]); g.set(hx + 2, hy - 1, C[0]);
            g.set(hx + 1, hy - 3, C[6]);
            g.set(hx + 5, hy - 1, C[1]);
            g.outline(C[0]);
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            var B = fit(o.colors("belly"), 3);
            double hb = bob(t), e = tongueFlick(t), tx = HEAD + 7.5, ty = -8.2 + hb;
            if (e > 0.05)
            {
                double L = 7 * e, wig = sin(t * 60) * 0.6 * e;
                p.line(tx, ty, tx + L, ty + wig, TONGUE);
                if (L > 3) { p.px(tx + L + 1, ty + wig - 1, TONGUE); p.px(tx + L + 1, ty + wig + 1, TONGUE); }
            }
            var g = (grid ??= new CritterGrid(-44, -24, 88, 26));
            snake(g, C, B, t);
            g.draw(p);

            var sw = (swarm ??= new CritterSwarm()).begin(t);
            cycle(t, D, 26, seed * 7 + 1, r => r.range(0.6, 1.1), (age, L, r, _) =>
            {
                double born = wrap(t - age, D);
                int m = r.Int(0, 2);
                double u = (PI + W * born + m * TAU) / K;
                if (u < 18 || u > LEN - 10) return;
                double x = HEAD - u + r.range(-2, 2) - r.range(6, 16) * age;
                sw.add(P.SMOKE, x, -0.5 - age * r.range(3, 8), 0, 0, age, L, DUST, r.range(1.8, 3.4));
            });
            sw.draw(p);
            p.glow(HEAD + 3.5, -11 + hb, 4, B[2], 0.35);
        }

        public override void drawBack(Painter p, double time, Opts o)
        {
            double seed = o.num("seed", 1), t = shift(time, D, seed);
            var C = fit(o.colors("palette"), 7);
            for (int u = 2; u <= (int)LEN; u += 2)
            {
                double h = lift(u, t), r = radius(u);
                shadow(p, HEAD - u, -0.2, 2.2 + r * 0.4, 1.2, C[0], 0.5 * (1 - clamp(h / 10)) + 0.1);
            }
            shadow(p, HEAD + 2, -0.2, 5, 1.2, C[0], 0.35);
        }
    }
}
