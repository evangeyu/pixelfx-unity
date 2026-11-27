// The cut's tapered smear (white at the rim, cooling down the ramp with age), the dotted trace it leaves, the
// tip glint, the sparks off the end and the shavings flung off the line are adapted from Sprite Fusion's
// open-source slash (https://www.spritefusion.com/pixel-art-vfx/slash), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/slash-wipe.js@f8d811858b6a43e03eefddb36ea52799d4108406
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class SlashWipe : Effect
    {
        public const string ID = "transitions/slash-wipe";
        public static readonly Meta META = TransitionsLib.screenMeta(
            "Slash wipe",
            "A white-hot blade edge slices across the screen, light ahead of it and sparks spraying back over the cover; a second cut flashes through and the cover splits apart.",
            new[] { "slash", "blade", "cut", "sparks", "wipe" },
            1.7,
            ("palette", new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#b8c9e8", "#e8f1ff", "#ffffff" }),
            ("sparks", new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" }),
            ("seed", 2.0)
        );
        public override Meta meta => META;

        private const int W = TransitionsLib.W, H = TransitionsLib.H;
        private const double D = 1.7, SL = 0.55, HALO = 18;
        private static readonly double CS = 1 / hypot(1, SL);
        private const double T0 = 0.06, SWEEP = 0.62, E0 = -(H / 2.0) * SL - 4, E1 = W + (H / 2.0) * SL + 24;
        private const double CUT = 0.84, CSW = 0.07, CHOLD = 0.05, CTRAIL = 0.12, SLIP = CUT + 0.12, SPLIT = CUT + CSW + CHOLD + CTRAIL;

        private static double edgeAt(double t) => E0 + (E1 - E0) * ease.outCubic(clamp((t - T0) / SWEEP));
        private static double speedAt(double t) => t < T0 || t > T0 + SWEEP ? 0 : ((E1 - E0) * 3 * pow(1 - (t - T0) / SWEEP, 2)) / SWEEP;
        private static double xAt(double e, double y) => e + (H / 2.0 - y) * SL;

        private sealed class Half
        {
            public int s;
            public List<double[]> pts;
            public double mx, my, spin;
        }

        private int[] C;
        private int n, ink;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private double ux, uy, nx, ny, LC;
        private double[] A, B;
        private Half[] halves;
        private double t, acc;
        private bool entered, tipped, split;
        private readonly double end = D - 0.05;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            ink = hex(o.str("color"));
            R = new Rng(o.num("seed", 2));
            n = C.Length;
            ps = new Particles(new ParticlesOpts { rng = R, sparks = o.colors("sparks") });
            lights = new Lights();
            double th = R.range(0.42, 0.56);
            ux = cos(th); uy = sin(th); nx = uy; ny = -ux;
            double cx = W / 2.0 + R.range(-24, 24), cy = H / 2.0 + R.range(-10, 10);
            var area = new List<double[]> { new double[] { -24, -24 }, new double[] { W + 24, -24 }, new double[] { W + 24, H + 24 }, new double[] { -24, H + 24 } };
            double[] findEnd(int s)
            {
                double lo = 0, hi = 400;
                for (int k = 0; k < 30; k++)
                {
                    double m = (lo + hi) / 2, x = cx + s * ux * m, y = cy + s * uy * m;
                    if (x >= 0 && x <= W && y >= 0 && y <= H) lo = m;
                    else hi = m;
                }
                return new[] { cx + s * ux * lo, cy + s * uy * lo };
            }
            A = findEnd(-1);
            B = findEnd(1);
            LC = hypot(B[0] - A[0], B[1] - A[1]);
            halves = new Half[2];
            int[] signs = { 1, -1 };
            for (int hi = 0; hi < 2; hi++)
            {
                int s = signs[hi];
                var pts = TransitionsLib.halfPlane(area, cx, cy, s * nx, s * ny);
                double mx = 0, my = 0;
                foreach (var pt in pts) { mx += pt[0] / pts.Count; my += pt[1] / pts.Count; }
                halves[hi] = new Half { s = s, pts = pts, mx = mx, my = my, spin = s * R.range(0.5, 0.9) };
            }
            t = 0; acc = 0; entered = false; tipped = false; split = false;
        }

        private (double dx, double dy, double rot, double sep) placeOf(Half hf)
        {
            double slip = 5 * ease.outCubic(clamp((t - SLIP) / 0.12)) * (hf.s > 0 ? 1 : -0.4), u = Math.Max(0, t - SPLIT);
            double sep = 30 * u + 0.5 * 1500 * u * u, rot = hf.spin * u * u;
            return (ux * slip + hf.s * nx * sep, uy * slip + hf.s * ny * sep, rot, sep);
        }

        private static double[] moved(Half hf, (double dx, double dy, double rot, double sep) pl, double[] q)
        {
            double c = cos(pl.rot), s = sin(pl.rot), lx = q[0] - hf.mx, ly = q[1] - hf.my;
            return new[] { hf.mx + lx * c - ly * s + pl.dx, hf.my + lx * s + ly * c + pl.dy };
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            double sp = speedAt(t), e = edgeAt(t);
            if (!entered && t >= T0)
            {
                entered = true;
                lights.add(4, 4, 60, C[5], 0.6, 0.25);
            }
            for (acc += sp * dt * 0.035; acc > 1; acc--)
            {
                double y = R.range(4, H - 4), x = xAt(e, y) - 1, a0 = Math.PI + R.range(-0.1, 0.6);
                int cnt = R.Int(5, 10);
                if (x < 0 || x >= W) continue;
                for (int i = 0; i < cnt; i++)
                {
                    double a = a0 + R.range(-0.75, 0.75), v = R.range(0.2, 1) * (140 + 0.22 * sp);
                    ps.spawn(P.SPARK, x, y + R.range(-2, 2), cos(a) * v, sin(a) * v, R.range(0.15, 0.4));
                    if (R.chance(0.4)) ps.spawn(P.MOTE, x, y, cos(a) * v * 0.45, sin(a) * v * 0.45 - 20, R.range(0.2, 0.5), R.chance(0.5) ? C[6] : C[5], 0.7);
                }
                lights.add(x, y, R.range(30, 46), C[5], 0.35, 0.14);
            }
            if (!tipped && t >= CUT + CSW)
            {
                tipped = true;
                for (int i = 0; i < 12; i++)
                {
                    double a = Math.Atan2(uy, ux) + R.range(-0.5, 0.5), v = R.range(150, 400);
                    ps.spawn(P.SPARK, B[0] - ux * 2, B[1] - uy * 2, cos(a) * v, sin(a) * v, R.range(0.12, 0.35));
                }
                for (int i = 0; i < 18; i++)
                {
                    double k = R.range(0.1, 1), x = A[0] + (B[0] - A[0]) * k, y = A[1] + (B[1] - A[1]) * k, s = R.sign(), v = R.range(30, 100);
                    ps.spawn(P.MOTE, x, y, s * nx * v + ux * 20, s * ny * v - 10, R.range(0.25, 0.55), R.chance(0.5) ? C[5] : C[4], 0.6);
                }
                for (int i = 0; i < 5; i++)
                    lights.add(A[0] + ((B[0] - A[0]) * (i + 0.5)) / 5, A[1] + ((B[1] - A[1]) * (i + 0.5)) / 5, 46, C[5], 0.45, 0.3);
            }
            if (!split && t >= SPLIT)
            {
                split = true;
                for (int i = 0; i < 46; i++)
                {
                    double k = R.range(0, 1), x = A[0] + (B[0] - A[0]) * k, y = A[1] + (B[1] - A[1]) * k, s = R.sign(), v = R.range(80, 320);
                    double a = Math.Atan2(s * ny, s * nx) + R.range(-0.7, 0.7);
                    ps.spawn(P.SPARK, x, y, cos(a) * v, sin(a) * v, Math.Min(R.range(0.15, 0.45), end - t));
                }
                for (int i = 0; i < 6; i++)
                    lights.add(A[0] + ((B[0] - A[0]) * (i + 0.5)) / 6, A[1] + ((B[1] - A[1]) * (i + 0.5)) / 6, 56, C[5], 0.5, 0.35);
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p0, double _t, Opts o)
        {
            var p = TransitionsLib.clipTo(p0);
            if (t < CUT + CSW + CHOLD + 0.02 || t < SLIP)
            {
                double e = edgeAt(t), sp = speedAt(t), Ls = clamp(sp * 0.0065, 1.5, 8), echo = clamp(sp / 900) * 0.6;
                for (int y = 0; y < H; y++)
                {
                    double xe = xAt(e, y + 0.5);
                    int ia = (int)clamp(Math.Floor(xe - (Ls + 10) / CS), 0, W), ib = (int)clamp(Math.Ceiling(xe + HALO / CS), 0, W);
                    if (ia > 0) TransitionsLib.rect(p0, 0, y, ia, 1, ink);
                    for (int x = ia; x < ib; x++)
                    {
                        double d = (xe - (x + 0.5)) * CS;
                        if (d < 0)
                        {
                            double uu = 1 + d / HALO;
                            p0.light(x, y, C[5], 0.32 * uu * uu);
                            if (d > -4)
                            {
                                double d4 = 1 + d / 4;
                                p0.light(x, y, WHITE, 0.3 * d4 * d4);
                            }
                            continue;
                        }
                        if (d < 1) p0.px(x, y, WHITE);
                        else if (d < 2) p0.px(x, y, C[6]);
                        else
                        {
                            double q = (d - 2) / Ls;
                            p0.px(x, y, q < 0.3 ? C[5] : q < 0.55 ? C[4] : q < 0.8 ? C[3] : q < 1 ? C[2] : ink);
                            if (echo > 0 && Math.Abs(d - Ls - 7) < 0.5 && (x + y) % 3 == 0) p0.dot(x, y, C[4], echo);
                        }
                        if (d < Ls + 2) p0.light(x, y, C[5], 0.3 * (1 - d / (Ls + 2)));
                    }
                }
            }
            if (t >= SLIP)
            {
                double heat = 1 - clamp((t - CUT - 0.05) / 0.5);
                foreach (var hf in halves)
                {
                    var pl = placeOf(hf);
                    var pts = new List<double[]>(hf.pts.Count);
                    foreach (var q in hf.pts) pts.Add(moved(hf, pl, q));
                    var a = moved(hf, pl, A);
                    var b = moved(hf, pl, B);
                    double c = cos(pl.rot), sn = sin(pl.rot), mx = hf.s * (nx * c - ny * sn), my = hf.s * (nx * sn + ny * c);
                    int[] rim = { heat > 0.55 ? WHITE : heat > 0.25 ? C[6] : C[5], heat > 0.4 ? C[6] : C[4], heat > 0.3 ? C[5] : C[3], heat > 0.3 ? C[4] : ink };
                    double deep = clamp(1 + pl.sep * 0.5, 1, 4);
                    TransitionsLib.fillConvex(p0, pts, (x, y) =>
                    {
                        double d = (x - a[0]) * mx + (y - a[1]) * my;
                        if (d < deep)
                        {
                            if (d < 2) p0.light(x, y, C[5], 0.4 * heat * (1 - d / 2));
                            return rim[Math.Max(0, (int)Math.Floor(d))];
                        }
                        return ink;
                    });
                    if (heat > 0)
                        for (int i = 0; i < 8; i++)
                        {
                            double k = (i + 0.5) / 8;
                            p.glow(a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k, 12 + pl.sep * 0.15, C[5], 0.3 * heat);
                        }
                }
            }
            double u = t - CUT;
            if (u >= 0 && u < CSW + CHOLD + CTRAIL + 0.25)
            {
                double head = LC * ease.outExpo(clamp(u / CSW)), tail = LC * smooth(CSW + CHOLD, CSW + CHOLD + CTRAIL, u), age = clamp(u / (CSW + CHOLD + CTRAIL));
                double Wc = 3.6 * (1 - (tail / LC) * 0.55), span = head - tail, sn = Math.Abs(nx);
                if (span > 1 && tail < LC - 1 && t < SPLIT)
                    for (int y = 0; y < H; y++)
                    {
                        double x0 = A[0] + ((y + 0.5 - A[1]) * ux) / uy, hw = (Wc + 1) / sn;
                        for (int x = Math.Max(0, (int)Math.Floor(x0 - hw)); x < Math.Min(W, (int)Math.Ceiling(x0 + hw)); x++)
                        {
                            double px = x + 0.5 - A[0], py = y + 0.5 - A[1], s = px * ux + py * uy, v = (s - tail) / span;
                            if (v < 0 || v > 1) continue;
                            double w = Wc * pow(sin(Math.PI * pow(v, 2.2)), 0.6);
                            if (w < 0.35) continue;
                            double q = Math.Abs(px * nx + py * ny) / w;
                            if (q > 1) continue;
                            int ci = q < 0.34 && age < 0.5 ? 0 : (int)round(q * (n - 1) * 0.75 + age * 2.4 - v * 0.8 + 0.4);
                            p0.dot(x, y, C[n - 1 - (int)clamp(ci, 0, n - 1)], Math.Min(1, v / 0.4));
                            if (q < 0.5) p0.light(x, y, C[5], 0.4 * (1 - age));
                        }
                    }
                if (tail > 2 && t < SPLIT)
                    for (double s = 0; s < tail; s += 1.6) p.dot(A[0] + ux * s, A[1] + uy * s, C[5], 0.7 * (0.4 + (0.6 * s) / LC));
                if (u < 0.3)
                {
                    double hx = A[0] + ux * head, hy = A[1] + uy * head;
                    p.glow(hx, hy, 46, C[4], 0.55 * (1 - u / 0.3));
                }
                double g = u - CSW * 0.6;
                if (g > 0 && g < 0.24)
                    sparkle(p, B[0] - ux * 3, B[1] - uy * 3, 11 * ease.outBack(Math.Min(1, g / 0.05)) * (1 - g / 0.24), C[6], C[4], 0.7);
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
