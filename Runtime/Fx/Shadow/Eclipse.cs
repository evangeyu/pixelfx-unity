// port-of: src/fx/shadow/eclipse.js@c2470b8ce9331480f33a35afbda4dbc409ded984
using System;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Eclipse : Effect
    {
        public const string ID = "shadow/eclipse";

        private static readonly Meta META = new Meta
        {
            name = "Eclipse",
            desc = "A black moon over the sun: a breathing pearl corona with long streamers, a thin white rim, and one diamond bead blazing on its edge.",
            tags = new[] { "shadow", "eclipse", "moon", "sun", "corona", "sky", "magic", "loop" },
            size = new double[] { 160, 144 },
            origin = new double[] { 80, 72 },
            duration = 4,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts { ["palette"] = ShadowLib.VOID, ["pearl"] = new[] { "#5a4f8a", "#a99be0", "#e6defa", "#fffaf2" }, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double R = 19, D = 4, BEAD = -0.72;
        private static double breathe(double t, double k, double ph) => sin((TAU * k * t) / D + ph);

        private struct Stream
        {
            public double a, len, curl, ph;
            public int k;
        }

        private static readonly Stream[] STREAMS = MakeStreams();
        private static Stream[] MakeStreams()
        {
            var arr = new Stream[30];
            for (var i = 0; i < 30; i++)
            {
                double side = i % 2 != 0 ? 0 : PI, spread = (rand(i, 1) - 0.5) * (rand(i, 2) < 0.7 ? 1.3 : 3.1);
                double a = side + spread, eq = Math.Abs(cos(a));
                arr[i] = new Stream { a = a, len = (10 + rand(i, 3) * 28) * (0.45 + 0.75 * eq), curl = (rand(i, 4) - 0.5) * 0.00018, k = 1 + (i % 3), ph = rand(i, 5) * TAU };
            }
            return arr;
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var Q = fit(o.colors("pearl"), 4);
            double S = o.num("seed");
            cycle(t, D, 26, S, r => r.range(1.2, 2.6), (age, L, r, _) =>
            {
                double x = r.range(-78, 78), y = r.range(-70, 70);
                if (hypot(x, y) < R + 22) return;
                double k = sin((PI * age) / L);
                p.dot(x, y, k > 0.7 ? WHITE : Q[1], k * 1.2);
                if (k > 0.85 && r.next() < 0.4)
                {
                    p.dot(x - 1, y, Q[0], 0.8);
                    p.dot(x + 1, y, Q[0], 0.8);
                }
            });
            double b = 1 + 0.08 * breathe(t, 1, 0);
            p.glow(0, 0, 72 * b, C[4], 0.38);
            p.glow(0, 0, 46 * b, Q[1], 0.34);
            foreach (var s in STREAMS)
            {
                double L = s.len * (1 + 0.18 * breathe(t, s.k, s.ph));
                for (double d = 4; d <= L; d += 0.5)
                {
                    double u = d / L, a = s.a + s.curl * d * d, r = R + 1 + d, x = cos(a) * r, y = sin(a) * r;
                    p.dot(x, y, u < 0.3 ? Q[2] : u < 0.65 ? Q[1] : C[5], u < 0.75 ? 1 : (1 - u) * 4);
                }
                p.glowLine(cos(s.a) * (R + 4), sin(s.a) * (R + 4), cos(s.a) * (R + L * 0.6), sin(s.a) * (R + L * 0.6), 3, Q[1], 0.12);
            }
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var Q = fit(o.colors("pearl"), 4);
            double b = 1 + 0.08 * breathe(t, 1, 0);
            double W = R + 10;
            p.shade(-W, -W, W, W, (x, y, @out) =>
            {
                double r = Math.Sqrt(x * x + y * y);
                if (r < R - 0.5 || r > R + 9 * b) return 0;
                double a = Math.Atan2(y, x), e = (r - R) / (9 * b);
                double streak = 0.55 + 0.3 * cos(a * 23 + sin(a * 5) * 2) + 0.15 * cos(a * 41 - (TAU * t) / D);
                double I = pow(1 - e, 2.2) * streak * (0.75 + 0.4 * Math.Abs(cos(a)));
                if (r < R + 0.9) return Q[3];
                if (I < 0.1) return 0;
                if (I > 0.45 && (((int)Math.Floor(x) + (int)Math.Floor(y)) & 1) == 0) @out.k = 0.2 * I;
                return I > 0.72 ? Q[2] : I > 0.42 ? Q[1] : I > 0.22 ? C[5] : C[4];
            });
            p.shade(-R, -R, R, R, (x, y, _) =>
            {
                double r = Math.Sqrt(x * x + y * y);
                if (r >= R - 0.5) return 0;
                return r > R - 2.2 && x < -R * 0.45 ? C[1] : C[0];
            });
            double bx = cos(BEAD) * (R + 0.4), by = sin(BEAD) * (R + 0.4), k = 0.75 + 0.25 * breathe(t, 2, 1);
            for (var i = 0; i < 8; i++)
            {
                double a = (i * PI) / 4 + 0.12, len = (i % 2 != 0 ? 7 : 22) * k * (i == 1 || i == 5 ? 1.6 : 1);
                for (double d = 1; d <= len; d += 0.5)
                {
                    double u = d / len, x = bx + cos(a) * d, y = by + sin(a) * d;
                    if (x * x + y * y < (R - 0.5) * (R - 0.5)) break;
                    p.dot(x, y, u < 0.35 ? WHITE : u < 0.7 ? Q[2] : Q[1], u < 0.5 ? 1 : (1 - u) * 2.2);
                }
            }
            p.circle(bx, by, 3 * k, Q[2]);
            p.circle(bx, by, 2.2 * k, Q[3]);
            p.circle(bx, by, 1.4, WHITE);
            p.glow(bx, by, 46 * k, Q[2], 0.8 * k);
            p.glow(bx, by, 14, WHITE, 0.8);
            ShadowLib.halo(p, 0, 0, R - 0.5, R + 16, Q[2], 0.35 * b);
            ShadowLib.unlight(p, -R, -R, R, R, (x, y) => x * x + y * y < (R - 0.6) * (R - 0.6));
        }
    }
}
