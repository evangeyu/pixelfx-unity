// port-of: src/fx/critters/bird.js@e07fc4063a8a120d0226f0dd9dbce0327ec33d7e
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.CrittersLib;

namespace PixelFx.Effects
{
    public sealed class Bird : Effect
    {
        public const string ID = "critters/bird";
        private static readonly Meta META = new Meta
        {
            name = "Bird",
            desc = "A songbird flies in place: bursts of wingbeats that lift its body on each downstroke, a glide on spread wings, its tail fanning, a loose feather drifting away.",
            tags = new[] { "critter", "bird", "flying", "animal", "loop" },
            size = new double[] { 112, 80 },
            origin = new double[] { 56, 40 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#0a0e1e", "#18244a", "#24407a", "#3466aa", "#5a94d4", "#9cc8f0", "#eaf6ff" },
                ["breast"] = new[] { "#4a1a0e", "#a8441c", "#e8783a", "#ffb070" },
                ["seed"] = 1.0,
            },
        };
        public override Meta meta => META;

        private const double D = 2.4, GLIDE = 1.5;
        private const int FLAPS = 4;
        [ThreadStatic] private static CritterGrid grid;
        private static readonly int BEAK = hex("#f0b030"), BEAKD = hex("#a86a18");

        private static readonly double[][] POSE_UP = { new double[] { 0, 0 }, new double[] { -1, -8 }, new double[] { -5, -15 }, new double[] { -8, -13.5 }, new double[] { -10.5, -10.5 }, new double[] { -11, -7 }, new double[] { -9, -3 }, new double[] { -6, 1 } };
        private static readonly double[][] POSE_MID = { new double[] { 0, 0 }, new double[] { -3, -2.5 }, new double[] { -9, -2.5 }, new double[] { -10.5, -0.5 }, new double[] { -10, 1.2 }, new double[] { -8.5, 2 }, new double[] { -7, 2.2 }, new double[] { -5, 2 } };
        private static readonly double[][] POSE_DOWN = { new double[] { 0, 0 }, new double[] { -1, 6 }, new double[] { -3.5, 12 }, new double[] { -6, 11 }, new double[] { -7.5, 8.5 }, new double[] { -8, 6 }, new double[] { -7, 3 }, new double[] { -5, 2 } };
        private static readonly double[][] POSE_FOLD = { new double[] { 0, 0 }, new double[] { -3, -4 }, new double[] { -10, -5.5 }, new double[] { -11, -4 }, new double[] { -10, -2.5 }, new double[] { -8.5, -1 }, new double[] { -7, 0.5 }, new double[] { -5, 1.5 } };
        private static readonly double[][] POSE_GLIDE = { new double[] { 0, 0 }, new double[] { -2, -5 }, new double[] { -7, -10 }, new double[] { -10, -9 }, new double[] { -12, -6.5 }, new double[] { -11.5, -3.5 }, new double[] { -9, -1 }, new double[] { -6, 1 } };

        private static double[][] mixPose(double[][] a, double[][] b, double u)
        {
            var r = new double[a.Length][];
            for (int i = 0; i < a.Length; i++) r[i] = new[] { lerp(a[i][0], b[i][0], u), lerp(a[i][1], b[i][1], u) };
            return r;
        }

        private static (double[][] pts, bool down, double u) wing(double t)
        {
            t = wrap(t, D);
            if (t < GLIDE)
            {
                double u = ((t / GLIDE) * FLAPS) % 1;
                if (u < 0.4)
                {
                    double k = ease.inOutSine(u / 0.4);
                    return (k < 0.5 ? mixPose(POSE_UP, POSE_MID, k * 2) : mixPose(POSE_MID, POSE_DOWN, k * 2 - 1), true, u);
                }
                double k2 = ease.inOutSine((u - 0.4) / 0.6);
                return (k2 < 0.5 ? mixPose(POSE_DOWN, POSE_FOLD, k2 * 2) : mixPose(POSE_FOLD, POSE_UP, k2 * 2 - 1), false, u);
            }
            double g = (t - GLIDE) / (D - GLIDE), into = smooth(0, 0.15, g), @out = smooth(0.85, 1, g);
            return (mixPose(mixPose(POSE_UP, POSE_GLIDE, into), POSE_UP, @out), false, 0);
        }

        private static double lift(double t)
        {
            t = wrap(t, D);
            double y = 0;
            for (int k = 0; k < 6; k++) if (wing(t - k * 0.02).down) y -= 0.45;
            if (t >= GLIDE) y += 2.2 * sin(Math.PI * ((t - GLIDE) / (D - GLIDE)));
            return y + 1.2;
        }

        private static double[][] wingPts(double[][] pts, bool far)
        {
            var r = new double[pts.Length][];
            for (int i = 0; i < pts.Length; i++)
                r[i] = new[] { 1 + pts[i][0] - (far ? 1 : 0), -2 + pts[i][1] * (far ? 0.85 : 1) - (far ? 1 : 0) };
            return r;
        }

        private static void bird(CritterGrid g, int[] C, int[] Br, double t, double[][] pts)
        {
            g.clear();
            g.poly(wingPts(pts, true), C[1]);
            double tf = 0.25 + 0.35 * sin((t / D) * TAU * 2);
            for (int i = 0; i < 3; i++)
            {
                double a = Math.PI + (i - 1) * tf * 0.5 + 0.1, L = 9 - Math.Abs(i - 1);
                g.poly(new[]
                {
                    new[] { -7.0, -2.4 },
                    new[] { -7 + cos(a) * L, -1 + sin(a) * L - 1.2 },
                    new[] { -7 + cos(a) * L, -1 + sin(a) * L + 1.2 },
                    new[] { -7.0, 0.6 },
                }, i == 0 ? C[3] : C[2]);
            }
            bool inBody(double x, double y)
            {
                double a1 = (x + 1) / 8.5, b1 = y / 5.2, a2 = x - 6.5, b2 = y + 3;
                return a1 * a1 + b1 * b1 <= 1 || a2 * a2 + b2 * b2 <= 4.6 * 4.6;
            }
            g.shade(-10, -9, 12, 6, (x, y) =>
            {
                if (!inBody(x, y)) return 0;
                bool top = !inBody(x, y - 2.2), under = !inBody(x + 0.5, y + 1.6);
                if (y > -0.5 && x > -2.5) return under ? Br[1] : x > 3 && y < 2 ? Br[3] : Br[2];
                if (y > 1.5) return under ? C[4] : C[5];
                return top ? (x > 2 ? C[5] : C[4]) : y < -3.5 && x > 3 ? C[4] : C[3];
            });
            g.poly(new[] { new[] { 10.5, -4.5 }, new[] { 14.5, -3.0 }, new[] { 10.5, -2.0 } }, (_, y) => y < -3 ? BEAK : BEAKD);
            g.set(8, -4, C[0]); g.set(8, -5, C[6]); g.set(9, -4, C[0]);
            g.line(5, -7, 9, -6.5, C[2]);
            var wp = wingPts(pts, false);
            double edge(double x, double y)
            {
                double m = double.PositiveInfinity;
                for (int i = 1; i < 3; i++)
                {
                    double ax = wp[i - 1][0], ay = wp[i - 1][1], bx = wp[i][0], by = wp[i][1], dx = bx - ax, dy = by - ay, L2 = orOne(dx * dx + dy * dy);
                    double u = clamp(((x - ax) * dx + (y - ay) * dy) / L2);
                    m = Math.Min(m, hypot(ax + dx * u - x, ay + dy * u - y));
                }
                return m;
            }
            g.poly(wp, (x, y) => { double d = edge(x, y); return d < 1.2 ? C[5] : d < 3 ? C[4] : C[3]; });
            for (int i = 3; i < 7; i++) g.line(wp[1][0], wp[1][1], lerp(wp[1][0], wp[i][0], 0.92), lerp(wp[1][1], wp[i][1], 0.92), C[2]);
            g.outline(C[0]);
        }

        public override void draw(Painter p, double time, Opts o)
        {
            double t = shift(time, D, o.num("seed", 1));
            var C = fit(o.colors("palette"), 7);
            var Br = fit(o.colors("breast"), 4);
            var w = wing(t);
            double y = lift(t);
            var g = (grid ??= new CritterGrid(-26, -26, 52, 46));
            if (w.down && w.u > 0.1)
            {
                double s = t - 0.05;
                var ws = wing(s);
                g.clear();
                g.poly(wingPts(ws.pts, false), C[6]);
                Array.Fill(g.a, 0.42);
                g.draw(p, 1, 0, round(lift(s)));
            }
            bird(g, C, Br, t, w.pts);
            g.draw(p, 1, 0, round(y));
            double fa = wrap(t - 0.45, D);
            if (fa < 1.8)
            {
                double fx = -6 - 14 * fa - 3 * sin(fa * 5), fy = 4 + 9 * fa + 1.5 * cos(fa * 5) * fa, rock = sin(fa * 5) * 0.8;
                double a = Math.Min(1, (1.8 - fa) * 2);
                for (int i = -2; i <= 2; i++) p.dot(fx + i * cos(rock), fy + i * sin(rock) * 0.8, i < 0 ? C[5] : C[4], a);
                p.dot(fx + 2.6 * cos(rock), fy + 2.6 * sin(rock) * 0.8, C[3], a);
            }
            p.glow(2, y - 6, 16, C[5], 0.12);
        }
    }
}
