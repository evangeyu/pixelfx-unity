// The motes drifting in the light and the glints follow Sprite Fusion's open-source holy-light and sparkle
// (https://www.spritefusion.com/pixel-art-vfx/sparkle), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/iris.js@022b4ba67998bba6943eb6aefbc748ec23df8868
using System;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Iris : Effect
    {
        public const string ID = "transitions/iris";
        public static readonly Meta META = TransitionsLib.screenMeta(
            "Iris",
            "A lit iris closes onto a warm spotlight where dust drifts, holds as its rim twinkles, snaps shut into a glint, then pops open from a flash with a white-hot rim throwing sparks.",
            new[] { "iris", "circle", "spotlight", "wipe" },
            2.2,
            ("palette", new[] { "#1c140c", "#3b2a18", "#6e5233", "#a8875a", "#d9bd8a", "#f3e2bd", "#fff7e8", "#ffffff" }),
            ("focus", new double[] { 160, 100 })
        );
        public override Meta meta => META;

        private const int W = TransitionsLib.W, H = TransitionsLib.H;
        private const double D = 2.2, CLOSE = 0.62, SNAP = 0.9, SHUT = 0.99, POP = 1.2, OPEN = 1.75, RS = 24, RW = 5, GLO = 16;

        private int[] C;
        private int ink;
        private Rng R;
        private double fx, fy, R0, t, prevR;
        private Particles ps;
        private Lights lights;
        private bool shut, popped;
        private readonly double end = D - 0.05;

        private double radius(double t) =>
            t < CLOSE ? RS + (R0 - RS) * (1 - ease.inOutCubic(t / CLOSE))
                : t < SNAP ? RS + sin((t - CLOSE) * 22) * 0.8 * (1 - (t - CLOSE) / (SNAP - CLOSE))
                    : t < SHUT ? RS * (1 - ease.inCubic((t - SNAP) / (SHUT - SNAP)))
                        : t < POP ? 0 : R0 * ease.outQuart(clamp((t - POP) / (OPEN - POP)));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            ink = hex(o.str("color"));
            R = new Rng(o.num("seed", 1));
            (fx, fy) = TransitionsLib.vec2(o, "focus", 160, 100);
            R0 = Math.Max(Math.Max(hypot(0 - fx, 0 - fy), hypot(W - fx, 0 - fy)), Math.Max(hypot(0 - fx, H - fy), hypot(W - fx, H - fy))) + RW + 2;
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            t = 0; shut = false; popped = false; prevR = R0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            double r = radius(t);
            if (t > CLOSE - 0.25 && t < SNAP && R.chance(0.25))
            {
                double a = R.range(0, TAU), d = Math.Sqrt(R.next()) * r * 0.9;
                ps.spawn(P.EMBER, fx + cos(a) * d, fy + sin(a) * d, R.range(-6, 6), -R.range(4, 14), R.range(0.4, 0.8), 0, 1);
            }
            if (t > CLOSE - 0.1 && t < SNAP && R.chance(0.3))
            {
                double a = R.range(0, TAU);
                ps.spawn(P.STAR, fx + cos(a) * (r + 1), fy + sin(a) * (r + 1), 0, 0, R.range(0.2, 0.4), R.chance(0.5) ? WHITE : C[6], R.range(1, 2.4));
            }
            if (!shut && t >= SHUT)
            {
                shut = true;
                lights.add(fx, fy, 50, C[5], 0.7, 0.3);
            }
            if (!popped && t >= POP)
            {
                popped = true;
                lights.add(fx, fy, 140, C[5], 0.7, 0.45);
                lights.add(fx, fy, 50, WHITE, 0.9, 0.12);
                for (int i = 0; i < 40; i++)
                {
                    double a = R.range(0, TAU), v = R.range(150, 420);
                    ps.spawn(P.SPARK, fx + cos(a) * 3, fy + sin(a) * 3, cos(a) * v, sin(a) * v, R.range(0.2, 0.5));
                }
            }
            if (t > POP && t < OPEN - 0.1)
            {
                double vr = (r - prevR) / dt;
                for (int k = 0; k < 2; k++)
                {
                    if (!R.chance(0.6)) continue;
                    double a = R.range(0, TAU), x = fx + cos(a) * r, y = fy + sin(a) * r;
                    if (x < 0 || y < 0 || x >= W || y >= H) continue;
                    ps.spawn(P.MOTE, x, y, cos(a) * vr * 0.35, sin(a) * vr * 0.35, Math.Min(R.range(0.2, 0.45), end - t), R.chance(0.5) ? C[6] : C[5], 0.7);
                }
            }
            prevR = r;
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p0, double _t, Opts o)
        {
            var p = TransitionsLib.clipTo(p0);
            double r = radius(t);
            double hot = t >= POP ? 1 - smooth(POP, OPEN, t) : t < SNAP ? 0.45 + 0.25 * smooth(CLOSE - 0.2, CLOSE, t) : 0.7;
            double rw = RW + (t >= POP ? 3 * hot : 0);
            if (t < OPEN + 0.05 && !(t >= SHUT && t < POP && r <= 0))
            {
                for (int y = 0; y < H; y++)
                {
                    double dy = y + 0.5 - fy, xo = Math.Sqrt(Math.Max(0, (r + rw) * (r + rw) - dy * dy));
                    if (xo <= 0)
                    {
                        TransitionsLib.rect(p0, 0, y, W, 1, ink);
                        continue;
                    }
                    int a0 = (int)clamp(Math.Floor(fx - xo), 0, W), b1 = (int)clamp(Math.Ceiling(fx + xo), 0, W);
                    if (a0 > 0) TransitionsLib.rect(p0, 0, y, a0, 1, ink);
                    if (b1 < W) TransitionsLib.rect(p0, b1, y, W - b1, 1, ink);
                    double g = r > GLO ? Math.Sqrt(Math.Max(0, (r - GLO) * (r - GLO) - dy * dy)) : 0;
                    for (int x = a0; x < b1; x++)
                    {
                        double dx = x + 0.5 - fx;
                        if (Math.Abs(dx) < g) continue;
                        double d = hypot(dx, dy) - r;
                        if (d >= 0)
                        {
                            double q = d / rw, lit = 0.5 - (0.5 * (dx * 0.7 + dy * 0.7)) / (r + d + 0.01), h = hot * (0.55 + 0.6 * lit);
                            p0.px(x, y, q >= 1 ? ink : q < 0.2 ? (h > 0.5 ? WHITE : h > 0.3 ? C[6] : C[5]) : q < 0.4 ? (h > 0.38 ? C[6] : C[5]) : q < 0.65 ? (h > 0.3 ? C[5] : C[4]) : q < 0.85 ? C[3] : C[2]);
                            if (q < 0.5) p0.light(x, y, C[5], 0.45 * h * (1 - q * 2));
                        }
                        else if (d > -GLO)
                        {
                            double u = 1 + d / GLO;
                            p0.light(x, y, C[5], (0.18 + 0.3 * hot) * u * u);
                        }
                    }
                }
            }
            else if (t >= SHUT && t < POP) TransitionsLib.rect(p0, 0, 0, W, H, ink);
            if (r > 0 && r < 80 && t < SHUT)
            {
                double k = 1 - r / 80;
                p.glow(fx, fy, r * 1.15 + 6, C[5], 0.18 + 0.32 * k);
                p.glow(fx, fy, r * 0.6 + 3, C[6], 0.25 * k);
            }
            if (t > 0.08 && t < SNAP)
            {
                double a = -2.4 + ((t - 0.08) / (SNAP - 0.08)) * TAU, gx = fx + cos(a) * (r + 1), gy = fy + sin(a) * (r + 1);
                if (gx > 2 && gy > 2 && gx < W - 2 && gy < H - 2)
                    TransitionsLib.glint(p, gx, gy, 7 + 3 * sin(t * 9), t * 3, C[6], C[5], 0.9);
            }
            double s = t - SHUT;
            if (s > -0.06 && s < 0.22) TransitionsLib.glint(p, fx, fy, 14 * (1 - Math.Abs(s + 0.01) / 0.23), s * 4, C[6], C[5]);
            double u2 = t - POP;
            if (u2 >= 0 && u2 < 0.18)
            {
                TransitionsLib.glint(p, fx, fy, 20 * (1 - u2 / 0.18), 0.4 - u2 * 3, C[6], C[5]);
                p.glow(fx, fy, 60, WHITE, 0.6 * (1 - u2 / 0.18));
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
