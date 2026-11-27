// The impact flash, cracks racing out from the impact, the white flash before the burst, and the glass
// splinters, glints and cold light of the burst are adapted from Sprite Fusion's open-source ice shatter
// (https://www.spritefusion.com/pixel-art-vfx/ice), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/transitions/shatter-wipe.js@ab23b72a030c19a49243b179b18069c867d90996
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class ShatterWipe : Effect
    {
        public const string ID = "transitions/shatter-wipe";
        public static readonly Meta META = TransitionsLib.screenMeta(
            "Shatter wipe",
            "A dark glass pane drops over the screen and bounces; cracks race out from an impact with a flash, then it bursts into tumbling glass shards with lit edges that fall away.",
            new[] { "shatter", "glass", "break", "shards", "wipe" },
            2.8,
            ("palette", new[] { "#0c1430", "#162c5c", "#1f4f94", "#2f7fcc", "#58b4ec", "#9bdcff", "#d8f4ff", "#ffffff" }),
            ("seed", 2.0)
        );
        public override Meta meta => META;

        private const int W = TransitionsLib.W, H = TransitionsLib.H;
        private const double D = 2.8, LAND = 0.55, GP = (2.0 * H) / (LAND * LAND), REST = 0.3, CRACK = 1.32, BREAK = 1.62, WAVE = 520;
        private const double LX = -0.6, LY = -0.8;
        private static readonly double[] L3 = { -0.42, -0.56, 0.71 };

        private struct BounceInfo { public double t0, v, T; }
        private static readonly BounceInfo[] BOUNCES = MakeBounces();
        private static BounceInfo[] MakeBounces()
        {
            var outList = new BounceInfo[3];
            double t0 = LAND, v = GP * LAND * REST;
            for (int k = 0; k < 3; k++)
            {
                double T = (2 * v) / GP;
                outList[k] = new BounceInfo { t0 = t0, v = v, T = T };
                t0 += T;
                v *= REST;
            }
            return outList;
        }

        private static double paneY(double t)
        {
            if (t < LAND) return -H + 0.5 * GP * t * t;
            foreach (var b in BOUNCES)
                if (t < b.t0 + b.T) { double dt = t - b.t0; return -(b.v * dt - 0.5 * GP * dt * dt); }
            return 0;
        }

        private struct CrackPx { public int x, y; public double t0; }

        private sealed class ShardCell
        {
            public List<double[]> pts, lp;
            public double cx, cy, d, r, tb;
            public bool broke, gone, edgeOn;
            public double vx, vy, a, va, phi, vphi, psi, z, vz, g;
        }

        private sealed class Pattern
        {
            public double Ix, Iy;
            public List<CrackPx> cracks;
            public List<ShardCell> cells;
        }

        private static Pattern buildPattern(Rng R)
        {
            double Ix = W * R.range(0.4, 0.6), Iy = H * R.range(0.36, 0.54);
            const int NR = 13;
            int[] RING = { 0, 9, 21, 37, 58, 86, 122, 168, 232 };
            var ang = new double[NR];
            var speed = new double[NR];
            for (int i = 0; i < NR; i++) ang[i] = ((i + R.range(-0.3, 0.3)) / NR) * TAU;
            for (int i = 0; i < NR; i++) speed[i] = R.range(800, 1300);
            var V = new double[NR][][];
            for (int i = 0; i < NR; i++)
            {
                V[i] = new double[RING.Length][];
                for (int j = 0; j < RING.Length; j++)
                {
                    if (j == 0) V[i][j] = new[] { Ix, Iy };
                    else
                    {
                        double rr = RING[j] * R.range(0.84, 1.16), aa = ang[i] + R.range(-0.07, 0.07);
                        V[i][j] = new[] { Ix + cos(aa) * rr, Iy + sin(aa) * rr };
                    }
                }
            }
            List<double[]> jag(double[] A, double[] Bp)
            {
                double dx = Bp[0] - A[0], dy = Bp[1] - A[1], L = orOne(hypot(dx, dy));
                int n = L > 18 ? 2 : 1;
                var outPts = new List<double[]>(n + 2) { A };
                for (int k = 1; k <= n; k++)
                {
                    double f = (double)k / (n + 1) + R.range(-0.08, 0.08), off = R.range(-1, 1) * Math.Min(3, L * 0.07);
                    outPts.Add(new[] { A[0] + dx * f - (dy / L) * off, A[1] + dy * f + (dx / L) * off });
                }
                outPts.Add(Bp);
                return outPts;
            }
            var rad = new List<double[]>[NR][];
            for (int i = 0; i < NR; i++)
            {
                rad[i] = new List<double[]>[RING.Length - 1];
                for (int j = 0; j < RING.Length - 1; j++) rad[i][j] = jag(V[i][j], V[i][j + 1]);
            }
            var ring = new List<double[]>[NR][];
            for (int i = 0; i < NR; i++)
            {
                ring[i] = new List<double[]>[RING.Length];
                for (int j = 0; j < RING.Length; j++)
                    ring[i][j] = j != 0 ? jag(V[i][j], V[(i + 1) % NR][j]) : null;
            }
            var keep = new bool[NR][];
            for (int i = 0; i < NR; i++)
            {
                keep[i] = new bool[RING.Length];
                for (int j = 0; j < RING.Length; j++)
                    keep[i][j] = j <= 2 || j == RING.Length - 1 || R.chance(0.78 - 0.07 * j);
            }
            var cracks = new List<CrackPx>();
            double reach(int i, double x, double y) => CRACK + hypot(x - Ix, y - Iy) / speed[i];
            void trace(List<double[]> pts, Func<double, double, double> when)
            {
                for (int k = 1; k < pts.Count; k++)
                {
                    double ax = pts[k - 1][0], ay = pts[k - 1][1], bx = pts[k][0], by = pts[k][1];
                    int n = (int)Math.Ceiling(hypot(bx - ax, by - ay) * 2);
                    for (int s = 0; s < n; s++)
                    {
                        double x = ax + ((bx - ax) * s) / n, y = ay + ((by - ay) * s) / n;
                        if (x >= 0 && y >= 0 && x < W && y < H)
                            cracks.Add(new CrackPx { x = (int)Math.Floor(x), y = (int)Math.Floor(y), t0 = when(x, y) });
                    }
                }
            }
            for (int i = 0; i < NR; i++)
                foreach (var e in rad[i]) trace(e, (x, y) => reach(i, x, y));
            for (int i = 0; i < NR; i++)
                for (int j = 1; j < RING.Length - 1; j++)
                {
                    if (!keep[i][j]) continue;
                    int i2 = (i + 1) % NR;
                    var e = ring[i][j];
                    double start = Math.Max(reach(i, V[i][j][0], V[i][j][1]), reach(i2, V[i2][j][0], V[i2][j][1])) + R.range(0.02, 0.07);
                    double ax = e[0][0], ay = e[0][1];
                    trace(e, (x, y) => start + hypot(x - ax, y - ay) / 420);
                }
            sort(cracks, (a, b) => a.t0 - b.t0);
            var cells = new List<ShardCell>();
            for (int i = 0; i < NR; i++)
                for (int j = 0, jb; j < RING.Length - 1; j = jb + 1)
                {
                    for (jb = j; !keep[i][jb + 1]; jb++) { }
                    int i2 = (i + 1) % NR;
                    var pts = new List<double[]>();
                    void addSide(int r, bool rev)
                    {
                        var segs = new List<double[]>();
                        for (int q = j; q <= jb; q++)
                        {
                            var e = rad[r][q];
                            for (int m = (q > j ? 1 : 0); m < e.Count; m++) segs.Add(e[m]);
                        }
                        if (rev)
                        {
                            for (int m = segs.Count - 2; m >= 0; m--) pts.Add(segs[m]);
                        }
                        else pts.AddRange(segs);
                    }
                    addSide(i, false);
                    for (int m = 1; m < ring[i][jb + 1].Count; m++) pts.Add(ring[i][jb + 1][m]);
                    addSide(i2, true);
                    if (j != 0)
                    {
                        var rg = ring[i][j];
                        for (int m = rg.Count - 2; m >= 1; m--) pts.Add(rg[m]);
                    }
                    else pts.RemoveAt(pts.Count - 1);
                    double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;
                    foreach (var pt in pts)
                    {
                        if (pt[0] < x0) x0 = pt[0]; if (pt[0] > x1) x1 = pt[0];
                        if (pt[1] < y0) y0 = pt[1]; if (pt[1] > y1) y1 = pt[1];
                    }
                    if (x1 < 0 || y1 < 0 || x0 >= W || y0 >= H) continue;
                    double cx = (clamp(x0, 0, W) + clamp(x1, 0, W)) / 2;
                    double cy = (clamp(y0, 0, H) + clamp(y1, 0, H)) / 2;
                    double d = hypot(cx - Ix, cy - Iy);
                    var lp = new List<double[]>(pts.Count);
                    foreach (var pt in pts) lp.Add(new[] { pt[0] - cx, pt[1] - cy });
                    cells.Add(new ShardCell
                    {
                        pts = pts, lp = lp, cx = cx, cy = cy, d = d,
                        r = hypot(x1 - x0, y1 - y0) / 2,
                        tb = BREAK + d / WAVE + R.range(0, 0.04),
                    });
                }
            return new Pattern { Ix = Ix, Iy = Iy, cracks = cracks, cells = cells };
        }

        private int[] C;
        private int ink;
        private Rng R;
        private Pattern pat;
        private double Ix, Iy, t;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private int bounce;
        private bool struck, burst;
        private readonly double end = D - 0.05;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            ink = hex(o.str("color"));
            R = new Rng(o.num("seed", 2));
            pat = buildPattern(R);
            Ix = pat.Ix; Iy = pat.Iy;
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[7], C[6], C[5], C[4] }, haze = C[5] });
            bits = new Bits();
            lights = new Lights();
            t = 0; bounce = -1; struck = false; burst = false;
        }

        private void splinters(double x, double y, int n, double vx, double vy, double spread, double sp0, double sp1)
        {
            var cols = new[] { C[7], C[6], C[5] };
            for (int i = 0; i < n; i++)
            {
                double a = Math.Atan2(vy, vx) + R.range(-spread, spread), sp = R.range(sp0, sp1), life = Math.Min(R.range(0.6, 1.2), end - t);
                if (life > 0.2)
                    bits.add(new Bit
                    {
                        kind = B.SHARD, x = x, y = y, vx = cos(a) * sp, vy = sin(a) * sp,
                        g = 0.8, drag = 0.6, life = life, a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1.5, 3.5), c = R.pick(cols),
                    });
            }
        }

        private void glintAt(double x, double y, double s = -1)
        {
            if (s < 0) s = R.range(1, 2.4);
            ps.spawn(P.STAR, x, y, R.range(-8, 8), R.range(-10, 4), Math.Min(R.range(0.3, 0.6), end - t), R.chance(0.5) ? WHITE : C[6], s);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            while (bounce + 1 < BOUNCES.Length && t >= BOUNCES[bounce + 1].t0)
            {
                double k = BOUNCES[++bounce].v / BOUNCES[0].v;
                if (k < 0.05) continue;
                for (int i = 0; i < 5; i++) lights.add((W * (i + 0.5)) / 5, H - 2, 70, C[5], 0.5 * k, 0.35);
                int n1 = (int)round(26 * k), n2 = (int)round(9 * k);
                for (int i = 0; i < n1; i++) splinters(R.range(4, W - 4), H - 1, 1, R.range(-0.4, 0.4), -1, 0.5, 120 * k, 330 * k);
                for (int i = 0; i < n2; i++) glintAt(R.range(8, W - 8), H - R.range(2, 10));
            }
            if (!struck && t >= CRACK)
            {
                struck = true;
                lights.add(Ix, Iy, 90, C[5], 0.8, 0.35);
                lights.add(Ix, Iy, 34, WHITE, 0.9, 0.1);
                splinters(Ix, Iy, 16, 0, -1, Math.PI, 60, 240);
                for (int i = 0; i < 5; i++) ps.spawn(P.VAPOUR, Ix, Iy, R.range(-40, 40), R.range(-40, 30), R.range(0.35, 0.6), C[6], R.range(2, 3.5));
            }
            if (t > CRACK && t < BREAK && R.chance(0.12))
            {
                var c = pat.cracks[R.Int(0, pat.cracks.Count - 1)];
                if (c.t0 < t) glintAt(c.x, c.y, R.range(0.6, 1.6));
            }
            if (!burst && t >= BREAK)
            {
                burst = true;
                lights.add(Ix, Iy, 170, C[4], 0.55, 0.5);
                lights.add(Ix, Iy, 60, WHITE, 0.8, 0.14);
                splinters(Ix, Iy, 46, 0, -1, Math.PI, 90, 340);
                for (int i = 0; i < 14; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(30, 110);
                    ps.spawn(P.VAPOUR, Ix + cos(a) * 4, Iy + sin(a) * 4, cos(a) * sp, sin(a) * sp, R.range(0.45, 0.8), R.chance(0.6) ? C[6] : C[5], R.range(3, 6));
                }
            }
            foreach (var s in pat.cells)
            {
                if (!s.broke && t >= s.tb)
                {
                    s.broke = true;
                    double dx = s.cx - Ix, dy = s.cy - Iy, d = orOne(hypot(dx, dy)), sp = R.range(40, 130) * (1.15 - Math.Min(1, s.d / 260));
                    s.vx = (dx / d) * sp + R.range(-15, 15);
                    s.vy = (dy / d) * sp * 0.6 - R.range(20, 90);
                    s.a = 0;
                    s.va = R.range(-2.5, 2.5) * (1 + 20 / (s.r + 10));
                    s.phi = 0;
                    s.vphi = R.sign() * R.range(3, 9);
                    s.psi = R.range(0, TAU);
                    s.z = 0;
                    s.vz = R.range(0.25, 0.7);
                    s.g = R.range(0.85, 1.1);
                    s.edgeOn = false;
                    splinters(s.cx, s.cy, s.r > 24 ? 4 : 2, s.vx, s.vy, 1.2, 60, 220);
                    if (R.chance(0.15)) glintAt(s.cx + R.range(-4, 4), s.cy + R.range(-4, 4));
                }
                if (!s.broke || s.gone) continue;
                s.vy += 950 * s.g * dt;
                s.vx -= s.vx * 0.3 * dt;
                s.cx += s.vx * dt;
                s.cy += s.vy * dt;
                s.a += s.va * dt;
                s.phi += s.vphi * dt;
                s.z += s.vz * dt;
                bool on = Math.Abs(cos(s.phi)) < 0.2;
                if (on && !s.edgeOn && t < end - 0.3) glintAt(s.cx, s.cy, R.range(1.4, 2.6));
                s.edgeOn = on;
                if (s.cy - s.r / (1 + s.z) > H + 2) s.gone = true;
            }
            ps.update(dt);
            bits.update(dt);
            lights.update(dt);
        }

        private static void drawShard(Painter p, Painter p0, ShardCell s, int[] C, int ink, bool still)
        {
            List<double[]> pts;
            int face = ink;
            bool sliver = false;
            double gl = 0;
            if (still) pts = s.pts;
            else
            {
                double cp = cos(s.phi), sp = sin(s.phi), ci = cos(s.psi), si = sin(s.psi), ca = cos(s.a), sa = sin(s.a), k = 1 / (1 + s.z);
                pts = new List<double[]>(s.lp.Count);
                foreach (var pt in s.lp)
                {
                    double x = pt[0], y = pt[1], u = x * ci + y * si, v = (-x * si + y * ci) * cp, qx = u * ci - v * si, qy = u * si + v * ci;
                    pts.Add(new[] { s.cx + (qx * ca - qy * sa) * k, s.cy + (qx * sa + qy * ca) * k });
                }
                double nx0 = si * sp, ny0 = -ci * sp, nz = cp, nx = nx0 * ca - ny0 * sa, ny = nx0 * sa + ny0 * ca;
                double d = Math.Abs(nx * L3[0] + ny * L3[1] + nz * L3[2]);
                gl = pow(d, 6);
                double g1 = clamp(1 - Math.Abs(cp) / 0.3), graze = g1 * g1;
                face = mix(mix(ink, C[2], 0.12 + 0.4 * gl), C[3], 0.55 * graze);
                sliver = Math.Abs(cp) < 0.2;
                if (Math.Abs(cp) * s.r < 1.5) face = C[5];
            }
            TransitionsLib.fillConvex(p0, pts, face);
            double a2 = 0;
            for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++) a2 += pts[j][0] * pts[i][1] - pts[i][0] * pts[j][1];
            double sg = a2 > 0 ? 1 : -1;
            for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
            {
                double ax = pts[j][0], ay = pts[j][1], bx = pts[i][0], by = pts[i][1], dx = bx - ax, dy = by - ay, L = hypot(dx, dy);
                if (L < 0.5) continue;
                double mx = (dy / L) * sg, my = (-dx / L) * sg, el = mx * LX + my * LY;
                if (still) { p.line(ax, ay, bx, by, el > 0 ? C[5] : C[4]); continue; }
                if (el > 0.2 || sliver)
                {
                    p.line(ax - mx, ay - my, bx - mx, by - my, C[4]);
                    p.line(ax, ay, bx, by, gl > 0.5 || sliver ? WHITE : C[6]);
                    p.glow((ax + bx) / 2, (ay + by) / 2, Math.Min(12, 4 + L * 0.3), C[5], 0.12 + 0.3 * gl);
                }
                else p.line(ax, ay, bx, by, el > -0.3 ? C[4] : C[2]);
            }
        }

        public override void draw(Painter p0, double _t, Opts o)
        {
            var p = TransitionsLib.clipTo(p0);
            if (t < BREAK)
            {
                double yb = paneY(t) + H;
                int r1 = Math.Min(H, (int)Math.Floor(yb));
                if (r1 > 0)
                {
                    TransitionsLib.rect(p0, 0, 0, W, r1, ink);
                    double shine = 1 - smooth(0.98, 1.22, t), y0 = yb - H;
                    if (shine > 0)
                    {
                        var bands = new[] { (0, 16, 0.05), (22, 3, 0.1), (30, 1, 0.12) };
                        foreach (var (off, w, a) in bands)
                            for (int y = 0; y < r1; y++)
                            {
                                double xc = W * 0.18 + off + (H - (y - y0)) * 0.7;
                                for (int x = Math.Max(0, (int)Math.Floor(xc - w / 2.0)); x < Math.Min(W, (int)Math.Ceiling(xc + w / 2.0)); x++)
                                    p0.blend(x + 0.5, y + 0.5, C[6], a * shine);
                            }
                        int st = shine > 0.66 ? 0 : shine > 0.33 ? 1 : 2;
                        var edges = new[] { (1, C[6 - st * 2]), (2, C[4 - st]), (3, C[Math.Max(1, 2 - st)]) };
                        foreach (var (dy, c) in edges)
                            if (r1 - dy >= 0 && r1 - dy < H) TransitionsLib.rect(p0, 0, r1 - dy, W, 1, c);
                        double gx = W * clamp(t / (LAND + 0.25)) * 1.2 - 20;
                        for (int x = 0; x < W; x++)
                        {
                            double k = Math.Max(0, 1 - Math.Abs(x - gx) / 28);
                            if (k > 0 && r1 - 1 < H) { p0.px(x, r1 - 1, k > 0.5 ? WHITE : C[6]); p0.light(x, r1 - 1, C[6], 0.5 * k); }
                            for (int d = 0; d < 14 && r1 + d < H; d++)
                            {
                                double f = 1 - d / 14.0;
                                p0.light(x, r1 + d, C[5], 0.3 * shine * f * f * (0.6 + 0.8 * k));
                            }
                        }
                        if (t < LAND + 0.25 && gx > 0 && gx < W && r1 - 1 < H) sparkle(p, gx, r1 - 1, 6, C[6], C[4], 0.5);
                    }
                }
                if (t >= CRACK)
                {
                    foreach (var c in pat.cracks)
                    {
                        if (c.t0 > t) break;
                        double age = t - c.t0;
                        if (c.x + 1 < W && c.y + 1 < H) p0.px(c.x + 1, c.y + 1, C[1]);
                        p0.px(c.x, c.y, age < 0.04 ? WHITE : age < 0.18 ? C[6] : C[5]);
                        if (age < 0.3) p0.light(c.x, c.y, C[5], 0.55 * (1 - age / 0.3));
                    }
                    double u = (t - CRACK) / 0.22;
                    if (u < 1)
                    {
                        flare(p, Ix, Iy, 30 * pow(1 - u, 1.5), 1 - u, C);
                        p.glow(Ix, Iy, 50, WHITE, 0.7 * (1 - u));
                    }
                    double w = (t - (BREAK - 0.07)) / 0.07;
                    if (w > 0) foreach (var c in pat.cracks) { p0.px(c.x, c.y, WHITE); p0.light(c.x, c.y, C[6], 0.4 * w); }
                }
            }
            else
            {
                var fall = new List<ShardCell>();
                foreach (var s in pat.cells)
                {
                    if (!s.broke) drawShard(p, p0, s, C, ink, true);
                    else if (!s.gone) fall.Add(s);
                }
                sort(fall, (a, b) => b.z - a.z);
                foreach (var s in fall) drawShard(p, p0, s, C, ink, false);
            }
            bits.draw(p);
            ps.draw(p);
            lights.draw(p);
        }
    }
}
