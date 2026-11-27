// The twinkles (spinning glints at the tips, motes shed as it turns) follow Sprite Fusion's open-source sparkle
// (https://www.spritefusion.com/pixel-art-vfx/sparkle), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/star-iris.js@b46315a107bab00a2a2e37f2a202ed23251e81a2
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class StarIris : Effect
    {
        public const string ID = "transitions/star-iris";
        public static readonly Meta META = TransitionsLib.screenMeta(
            "Star iris",
            "A five-point star iris spins shut on the middle of the screen, its gold rim lit and its tips twinkling and shedding motes; it closes on a glint and spins open again from a flash.",
            new[] { "iris", "star", "gold", "wipe" },
            2.2,
            ("palette", PAL.gold),
            ("focus", new double[] { 160, 96 })
        );
        public override Meta meta => META;

        private const int W = TransitionsLib.W, H = TransitionsLib.H;
        private const double CLOSE = 0.98, OPEN0 = 1.16, OPEN1 = 2.0, RMAX = 430, INNER = 0.46, RW = 4;

        private static (double r, double a) starAt(double t)
        {
            if (t < CLOSE) return (RMAX * pow(1 - ease.inOutQuad(t / CLOSE), 1.3), -Math.PI / 2 + ease.inOutCubic(t / CLOSE) * 1.6 * TAU);
            if (t < OPEN0) return (0, 0);
            double u = clamp((t - OPEN0) / (OPEN1 - OPEN0));
            return (RMAX * pow(ease.inOutCubic(u), 1.15), -Math.PI / 2 - ease.inOutCubic(u) * 1.6 * TAU);
        }

        private static double[][] points(double fx, double fy, double r, double a)
        {
            var pts = new double[10][];
            for (int i = 0; i < 10; i++)
            {
                double rr = (i & 1) != 0 ? r * INNER : r, an = a + (i * Math.PI) / 5;
                pts[i] = new[] { fx + cos(an) * rr, fy + sin(an) * rr };
            }
            return pts;
        }

        private int[] C;
        private int ink;
        private Rng R;
        private double fx, fy, t;
        private (double r, double a) prev;
        private Particles ps;
        private Lights lights;
        private bool shut, opened;
        private readonly double end = META.duration - 0.05;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            ink = hex(o.str("color"));
            R = new Rng(o.num("seed", 1));
            (fx, fy) = TransitionsLib.vec2(o, "focus", 160, 96);
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            t = 0; shut = false; opened = false; prev = starAt(0);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            var s = starAt(t);
            var pts = points(fx, fy, s.r, s.a);
            double spin = (s.a - prev.a) / dt;
            if (s.r > 2)
                for (int i = 0; i < 10; i += 2)
                {
                    double x = pts[i][0], y = pts[i][1];
                    if (x < 0 || y < 0 || x >= W || y >= H || !R.chance(0.35)) continue;
                    double an = s.a + (i * Math.PI) / 5, v = spin * s.r * 0.25;
                    ps.spawn(R.chance(0.6) ? P.STAR : P.MOTE, x, y, -sin(an) * v + cos(an) * 20, cos(an) * v + sin(an) * 20, Math.Min(R.range(0.25, 0.55), end - t), R.chance(0.5) ? C[6] : C[5], R.range(0.6, 1.8));
                }
            if (!shut && t >= CLOSE)
            {
                shut = true;
                lights.add(fx, fy, 60, C[5], 0.7, 0.3);
            }
            if (!opened && t >= OPEN0)
            {
                opened = true;
                lights.add(fx, fy, 120, C[5], 0.7, 0.4);
                lights.add(fx, fy, 40, WHITE, 0.8, 0.12);
                for (int i = 0; i < 24; i++)
                {
                    double a = R.range(0, TAU), v = R.range(60, 200);
                    ps.spawn(P.STAR, fx, fy, cos(a) * v, sin(a) * v, R.range(0.3, 0.6), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 2));
                }
            }
            prev = s;
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p0, double _t, Opts o)
        {
            var p = TransitionsLib.clipTo(p0);
            var s = starAt(t);
            if (t >= CLOSE && t < OPEN0) TransitionsLib.rect(p0, 0, 0, W, H, ink);
            else if (s.r < RMAX - 2)
            {
                var pts = points(fx, fy, s.r, s.a);
                var xs = new List<double>(10);
                for (int y = 0; y < H; y++)
                {
                    double yc = y + 0.5;
                    xs.Clear();
                    for (int i = 0, j = 9; i < 10; j = i++)
                    {
                        double xi = pts[i][0], yi = pts[i][1], xj = pts[j][0], yj = pts[j][1];
                        if ((yi > yc) != (yj > yc)) xs.Add(xi + ((yc - yi) * (xj - xi)) / (yj - yi));
                    }
                    xs.Sort();
                    int x = 0;
                    for (int k = 0; k + 1 < xs.Count; k += 2)
                    {
                        int a = (int)clamp(round(xs[k]), 0, W);
                        if (a > x) TransitionsLib.rect(p0, x, y, a - x, 1, ink);
                        x = Math.Max(x, (int)clamp(round(xs[k + 1]), 0, W));
                    }
                    if (x < W) TransitionsLib.rect(p0, x, y, W - x, 1, ink);
                }
                for (int i = 0, j = 9; i < 10; j = i++)
                {
                    double ax = pts[j][0], ay = pts[j][1], bx = pts[i][0], by = pts[i][1], L = hypot(bx - ax, by - ay);
                    if (L < 0.5) continue;
                    double ux = (bx - ax) / L, uy = (by - ay) / L, nx = -uy, ny = ux;
                    bool lit = nx * -0.6 + ny * -0.8 > 0.1;
                    for (double sx = 0; sx <= L; sx += 0.5)
                    {
                        double x0 = ax + ux * sx, y0 = ay + uy * sx;
                        if (x0 < -RW || y0 < -RW || x0 > W + RW || y0 > H + RW) continue;
                        for (double d = 0; d < RW; d += 0.5)
                        {
                            int c = d < 1 ? (lit ? WHITE : C[6]) : d < 2 ? C[5] : d < 3 ? C[4] : C[3];
                            p.px(x0 + nx * d, y0 + ny * d, c);
                        }
                        if (sx % 2 == 0) p.light(x0, y0, C[5], 0.5);
                    }
                }
                for (int i = 0; i < 10; i += 2)
                {
                    double x = pts[i][0], y = pts[i][1];
                    if (x < 2 || y < 2 || x > W - 2 || y > H - 2) continue;
                    TransitionsLib.glint(p, x, y, 5 + 3 * sin(t * 13 + i), t * 2 + i, C[6], C[5]);
                }
                if (s.r < 140) p.glow(fx, fy, s.r * 0.7 + 8, C[5], 0.35 * (1 - s.r / 140));
            }
            double u = t - CLOSE;
            if (u > -0.05 && u < 0.2) TransitionsLib.glint(p, fx, fy, 14 * (1 - Math.Abs(u) / 0.2), u * 4, C[6], C[5]);
            double v2 = t - OPEN0;
            if (v2 >= 0 && v2 < 0.16)
            {
                TransitionsLib.glint(p, fx, fy, 18 * (1 - v2 / 0.16), 0.3 - v2 * 5, C[6], C[5]);
                p.glow(fx, fy, 50, WHITE, 0.5 * (1 - v2 / 0.16));
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
