// The hit recipe (a tracer from the right, a flash and a ripple over a hex shell mapped by longitude and
// latitude, sparks glancing off) is adapted from Sprite Fusion's open-source shield
// (https://www.spritefusion.com/pixel-art-vfx/shield), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/scifi/force-field.js@2297fe09c7ab0673a0b21af19301730e2eb85acd
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ScifiLib;

namespace PixelFx.Effects
{
    public sealed class ForceField : Effect
    {
        public const string ID = "scifi/force-field";

        private static readonly Meta META = new Meta
        {
            name = "Force field",
            desc = "A glassy dome of hex plates over the hero: plates glint, tracers from the right slam into it, a ripple and cracks of light race across, sparks glance off.",
            tags = new[] { "scifi", "shield", "barrier", "dome", "hex", "hit", "defense", "loop" },
            size = new double[] { 184, 104 },
            origin = new double[] { 76, 84 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#0b1030", "#152a63", "#1d4f9e", "#2582d2", "#36b9ee", "#8ae8ff", "#d4fbff", "#ffffff" },
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["radius"] = 44.0,
                ["seed"] = 5.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose HOLD = Pose.of("turn", 1, "crouch", 3, "lean", 1, "fx", -9, "fy", -38, "bx", 10, "by", -38, "ffx", -5, "fbx", 6);
        private static readonly Pose HIT_ = HOLD.with(Pose.of("x", -2, "crouch", 5, "lean", -3));
        private static readonly Act ACT = new Act
        {
            poses = new List<Key>
            {
                new Key(0, HOLD),
                new Key(0.42, HOLD),
                new Key(0.42, HIT_, "snap"),
                new Key(0.7, HOLD.with(Pose.of("x", -1))),
                new Key(1.1, HOLD),
                new Key(1.5, HOLD),
                new Key(1.5, HIT_.with(Pose.of("crouch", 4, "lean", -2)), "snap"),
                new Key(1.75, HOLD),
                new Key(2.4, HOLD),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.42, stop = 0.07, shake = 0.16, amp = 2 },
                new Hit { t = 1.5, stop = 0.03, shake = 0.08, amp = 1 },
            },
        };

        public override Act act => ACT;

        private static readonly double S3 = Math.Sqrt(3), SA = 0.13, CA = Math.Sqrt(1 - SA * SA);
        private const double D = 2.4, G = 6.3, KY = 1.12;

        private sealed class ShotSpec
        {
            public double t, lon, lat;
            public bool big;
            public double[] N;
        }

        private static readonly ShotSpec[] SHOTS =
        {
            new ShotSpec { t = 0.42, lon = 0.66, lat = 0.62, big = true, N = new[] { cos(0.62) * sin(0.66), sin(0.62), cos(0.62) * cos(0.66) } },
            new ShotSpec { t = 1.5, lon = 0.95, lat = 0.26, big = false, N = new[] { cos(0.26) * sin(0.95), sin(0.26), cos(0.26) * cos(0.95) } },
        };

        private sealed class ShellPt
        {
            public int x, y, q, r, id;
            public double X, Y, Z, lon, lat, e, corner, rim, sil;
            public bool seam, bevel;
        }

        private static readonly ConcurrentDictionary<double, (List<ShellPt> near, List<ShellPt> far)> shells = new ConcurrentDictionary<double, (List<ShellPt>, List<ShellPt>)>();
        [ThreadStatic] private static Dictionary<string, List<List<double[]>>> _crackCache;
        private static Dictionary<string, List<List<double[]>>> crackCache => _crackCache ??= new Dictionary<string, List<List<double[]>>>();
        [ThreadStatic] private static Dictionary<string, Ghosts> _ghostCache;
        private static Dictionary<string, Ghosts> ghostCache => _ghostCache ??= new Dictionary<string, Ghosts>();

        private static double atan2(double y, double x)
        {
            if (x == 0) return y > 0 ? PI * 0.5 : y < 0 ? -PI * 0.5 : 0;
            if (y == 0) return x > 0 ? y : 1.0 / y < 0 ? -PI : PI;
            const double pi_lo = 1.2246467991473531772e-16;
            double z = atan(Math.Abs(y / x));
            if (x > 0) return y > 0 ? z : -z;
            return y > 0 ? (PI - (z - pi_lo)) : -(PI - (z - pi_lo));
        }

        private static (int q, int r, double e, double corner) cell(double gx, double gy)
        {
            double fq = (S3 / 3) * gx - gy / 3, fr = (2.0 / 3) * gy, fs = -fq - fr;
            int q = roundi(fq), r = roundi(fr), s = roundi(fs);
            double dq = Math.Abs(q - fq), dr = Math.Abs(r - fr), ds = Math.Abs(s - fs);
            if (dq > dr && dq > ds) q = -r - s;
            else if (dr > ds) r = -q - s;
            double hx = S3 * (q + r / 2.0), hy = 1.5 * r, dx = gx - hx, dy = gy - hy, ax = Math.Abs(dx);
            double e = Math.Max(ax, Math.Max(Math.Abs(ax / 2 + (dy * S3) / 2), Math.Abs(ax / 2 - (dy * S3) / 2))) / (S3 / 2);
            int k = roundi((atan2(dy, dx) - PI / 6) / (PI / 3));
            double ca = PI / 6 + (k * PI) / 3;
            return (q, r, e, hypot(dx - cos(ca), dy - sin(ca)));
        }

        private static (double x, double y, double f) project(double R, double lon, double lat)
        {
            double X = cos(lat) * sin(lon), Y = sin(lat), Z = cos(lat) * cos(lon);
            return (R * X, -R * (Y * CA - Z * SA), Y * SA + Z * CA);
        }

        private static (List<ShellPt> near, List<ShellPt> far) shell(double R)
        {
            if (shells.TryGetValue(R, out var g)) return g;
            var near = new List<ShellPt>();
            var far = new List<ShellPt>();
            int N = (int)Math.Ceiling(R) + 1, W = 2 * N + 1;
            var ids = new[] { new Dictionary<int, int>(), new Dictionary<int, int>() };
            int yMax = (int)Math.Ceiling(R * SA) + 1;
            for (var y = -N; y <= yMax; y++)
                for (var x = -N; x <= N; x++)
                {
                    double u = (x + 0.5) / R, vy = -(y + 0.5) / R, q = u * u + vy * vy;
                    if (q > 1) continue;
                    double vz = Math.Sqrt(1 - q);
                    for (var si = 0; si < 2; si++)
                    {
                        int s = si == 0 ? 1 : -1;
                        double Y = vy * CA + s * vz * SA, Z = -vy * SA + s * vz * CA;
                        if (Y < 0) continue;
                        double lon = atan2(u, Z), lat = asin(Math.Min(1, Y));
                        var c = cell(lon * G, lat * G * KY);
                        int id = c.q * 1000 + c.r;
                        (s > 0 ? near : far).Add(new ShellPt { x = x, y = y, X = u, Y = Y, Z = Z, lon = lon, lat = lat, q = c.q, r = c.r, id = id, e = c.e, corner = c.corner, rim = 1 - vz, sil = (1 - Math.Sqrt(q)) * R });
                        ids[si][(y + N) * W + x + N] = id;
                    }
                }
            var lists = new[] { near, far };
            for (var i = 0; i < 2; i++)
            {
                bool has(int x, int y, out int v) => ids[i].TryGetValue((y + N) * W + x + N, out v);
                foreach (var q in lists[i])
                {
                    bool hr = has(q.x + 1, q.y, out var rv), hd = has(q.x, q.y + 1, out var dv), hl = has(q.x - 1, q.y, out var lv), hu = has(q.x, q.y - 1, out var uv);
                    q.seam = (hr && rv != q.id) || (hd && dv != q.id);
                    q.bevel = !q.seam && ((hl && lv != q.id) || (hu && uv != q.id));
                }
            }
            g = (near, far);
            shells[R] = g;
            return g;
        }

        private static List<List<double[]>> cracks(double R, double seed, ShotSpec s)
        {
            string key = $"{R}:{seed}:{s.lon}:{Rng.traceOn}";
            if (crackCache.TryGetValue(key, out var cached)) return cached;
            var rn = new Rng(seed * 13 + 5);
            var @out = new List<List<double[]>>();
            List<double[]> toScreen(List<double[]> path, double u0, double u1)
            {
                var pts = new List<double[]>();
                for (var i = 0; i < path.Count; i++)
                {
                    double lon = path[i][0], lat = path[i][1];
                    if (lat < 0.03 || lat > 1.52 || Math.Abs(lon) > 1.5) break;
                    var (px, py, pf) = project(R, lon, lat);
                    pts.Add(new[] { px, py, pf, u0 + ((u1 - u0) * i) / (path.Count - 1) });
                }
                return pts;
            }
            for (var i = 0; i < 5; i++)
            {
                double a = (i / 5.0) * TAU + rn.range(-0.35, 0.35), L = rn.range(0.42, 0.8);
                var path = bolt(rn, s.lon, s.lat, s.lon + (cos(a) * L) / cos(s.lat), s.lat + sin(a) * L, jag: 0.2, depth: 4);
                @out.Add(toScreen(path, 0, 1));
                foreach (var f in forks(rn, path, count: rn.Int(0, 2), len: L * 0.5, jag: 0.25, spread: 0.9))
                {
                    int j = -1;
                    for (var idx = 0; idx < path.Count; idx++)
                        if (path[idx][0] == f[0][0] && path[idx][1] == f[0][1]) { j = idx; break; }
                    double u0 = (double)Math.Max(0, j) / (path.Count - 1);
                    @out.Add(toScreen(f, u0, u0 + 0.5));
                }
            }
            crackCache[key] = @out;
            return @out;
        }

        private static bool glints(double S, int q, int r) => rand(S, q, r, 3) < 0.2;
        private static double glintAt(double S, int q, int r)
        {
            double g = rand(S, q, r) * 1.7;
            return g < 1.4 ? 1 + g : g - 1.4;
        }

        private static Ghosts ghosts(double seed, int[] SP, int[] C, double R)
        {
            string key = $"{R}:{seed}:{string.Join(",", SP)}:{string.Join(",", C)}:{Rng.traceOn}";
            if (ghostCache.TryGetValue(key, out var g)) return g;
            double W = META.size[0] - META.origin[0];
            var rn = new Rng(seed);
            g = new Ghosts(D, ground: _ => 0, sparks: SP, box: new double[] { -70, -80, W - 6, 14 });
            int smokeCol = hex("#5b5f78");
            foreach (var s in SHOTS)
            {
                var (hx, hy, _) = project(R, s.lon, s.lat);
                double n = s.big ? 1 : 0.55;
                for (var i = 0; i < 24 * n; i++)
                {
                    double a = (s.big ? -0.9 : -0.55) + rn.range(-0.7, 0.65), sp = rn.range(100, 280) * (0.7 + 0.3 * n);
                    g.add(s.t + rn.range(0, 0.02), P.SPARK, hx, hy, cos(a) * sp, sin(a) * sp - 30, rn.range(0.25, 0.75));
                }
                for (var i = 0; i < 7 * n; i++)
                {
                    double a = -0.9 + rn.range(-1.2, 1.2), sp = rn.range(30, 90);
                    g.add(s.t + rn.range(0, 0.05), P.MOTE, hx, hy, cos(a) * sp, sin(a) * sp - 15, rn.range(0.3, 0.6), rn.pick(new[] { C[5], C[6], C[4] }), 0.7);
                }
                for (var i = 0; i < 3 * n; i++)
                    g.add(s.t + 0.04 + i * 0.07, P.STAR, hx + rn.range(-6, 6), hy + rn.range(-5, 5), 0, -4, rn.range(0.3, 0.5), C[6], rn.range(1, 2));
                for (var i = 0; i < 3 * n; i++)
                    g.add(s.t + 0.03 + i * 0.04, P.SMOKE, hx + 2 + rn.range(-2, 2), hy - 1, rn.range(8, 22), rn.range(-14, -4), rn.range(0.9, 1.3), smokeCol, rn.range(2.2, 3.4));
            }
            for (var r = 0; r < 12; r++)
                for (var q = -14; q <= 14; q++)
                {
                    if (!glints(seed, q, r)) continue;
                    double lon = (S3 * (q + r / 2.0)) / G, lat = (1.5 * r) / (G * KY);
                    var (x, y, f) = project(R, lon, lat);
                    if (f < 0.25 || lat < 0.15 || lat > 1.45 || Math.Abs(lon) > 1.3) continue;
                    g.add(glintAt(seed, q, r) + 0.03, P.STAR, x, y, 0, -3, 0.4, C[6], 1.4 + rand(q, r, 9));
                }
            ghostCache[key] = g;
            return g;
        }

        private static void drawShell(Painter p, double t, double R, double S, int[] C, bool near)
        {
            double ph = t / D;
            var (N, F) = shell(R);
            var ages = new double[SHOTS.Length];
            for (var i = 0; i < SHOTS.Length; i++) ages[i] = since(t, SHOTS[i].t, D);
            double sk = clamp((ph - 0.72) / 0.26), scanLat = -0.2 + sk * 2, scanK = sin(PI * sk);
            foreach (var q in near ? N : F)
            {
                double ff = q.rim * q.rim, rp = 0, hot = 0;
                for (var i = 0; i < SHOTS.Length; i++)
                {
                    var s = SHOTS[i];
                    double age = ages[i];
                    if (age >= 1) continue;
                    double d = acos(clamp(q.X * s.N[0] + q.Y * s.N[1] + q.Z * s.N[2], -1, 1)), f = 0.06 + 3.1 * age, k = (1 - age) * (s.big ? 1 : 0.7);
                    double df = (d - f) / 0.15;
                    rp = Math.Max(rp, Math.Max(exp(-(df * df)) * k, d < f ? 0.22 * k * k * (1 - d / f) : 0));
                    double hr = s.big ? 0.3 : 0.17;
                    if (age < 0.55 && d < hr) hot = Math.Max(hot, age < 0.07 && d < hr * 0.75 ? 2 : pow(1 - age / 0.55, 1.5) * (1.1 - (0.6 * d) / hr));
                }
                double gl = 0;
                if (glints(S, q.q, q.r))
                {
                    double a = since(t, glintAt(S, q.q, q.r), D);
                    if (a < 0.45) gl = 1 - a / 0.45;
                }
                double ds = (q.lat - scanLat) / 0.09, sc = scanK * exp(-(ds * ds));
                if (!near)
                {
                    if (q.seam) p.blend(q.x + 0.5, q.y + 0.5, rp > 0.3 ? C[5] : C[3], clamp(0.18 + 0.25 * ff + 0.6 * rp + 0.3 * sc));
                    else p.blend(q.x + 0.5, q.y + 0.5, C[2], 0.04 + 0.06 * ff + 0.15 * rp);
                    continue;
                }
                if (q.sil < 1.15)
                {
                    double lit = -q.X * 0.55 + q.Y * 0.85;
                    p.px(q.x, q.y, rp > 0.4 || lit > 0.8 ? WHITE : lit > 0.3 ? C[6] : C[5]);
                    p.light(q.x, q.y, C[4], 0.3);
                    continue;
                }
                if (hot >= 2)
                {
                    p.px(q.x, q.y, q.seam ? C[6] : WHITE);
                    continue;
                }
                if (q.seam)
                {
                    double I = 0.12 + 0.5 * ff + 0.08 * sin(q.lon * 2.3 + q.lat * 3 - ph * TAU) + (q.corner < 0.32 ? 0.18 : 0) + 0.9 * gl + 0.7 * sc + 1.3 * rp + hot;
                    int c = gl > 0.6 || rp > 0.55 || hot > 0.5 ? WHITE : I > 0.8 ? C[6] : I > 0.55 ? C[5] : C[4];
                    if (I > 0.36) p.px(q.x, q.y, c);
                    else p.blend(q.x + 0.5, q.y + 0.5, c, 0.3 + I);
                    p.light(q.x, q.y, C[4], 0.04 + 0.08 * I);
                }
                else
                {
                    double a = 0.05 + 0.34 * ff * q.rim + 0.1 * pow(q.e, 4) + (q.bevel ? 0.12 + 0.2 * ff : 0) + 0.35 * gl + 0.1 * sc + 0.3 * rp + 0.6 * hot;
                    int c = hot > 0.6 ? WHITE : hot > 0.3 || gl > 0.5 ? C[6] : rp > 0.4 || q.bevel ? C[5] : ff > 0.5 ? C[4] : C[3];
                    p.blend(q.x + 0.5, q.y + 0.5, c, clamp(a));
                    if (rp > 0.1 || hot > 0 || gl > 0) p.light(q.x, q.y, C[4], 0.06 * (rp + hot + gl));
                }
            }
        }

        private static void drawFoot(Painter p, double t, int[] C, double R, bool near)
        {
            bool keep(double g) => (sin(g) >= 0) == near;
            band(p, 0, 0, R + 1, SA, 2, 1, new[] { C[1], C[3], C[5], C[6] }, keep);
            for (var i = 0; i < 10; i++)
            {
                double g = (i / 10.0) * TAU + 0.31;
                if (!keep(g)) continue;
                double x = cos(g) * (R - 0.5), y = sin(g) * R * SA, k = 0.5 + 0.5 * cos(TAU * (2 * (t / D) - i / 10.0));
                p.px(x - 1, y, C[2]);
                p.px(x + 1, y, C[2]);
                p.px(x, y, k > 0.6 ? WHITE : C[5]);
                p.glow(x, y, 6 + 4 * k, C[4], (near ? 0.25 : 0.15) * (0.4 + k));
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double R = o.num("radius", 44);
            for (double x = -R; x <= R; x += R / 3) p.glow(x, -1, 22, C[3], 0.1);
            drawFoot(p, t, C, R, false);
            drawShell(p, t, R, o.num("seed", 5), C, false);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var SP = fit(o.colors("sparks"), 4);
            double R = o.num("radius", 44), seed = o.num("seed", 5), W = META.size[0] - META.origin[0];
            drawShell(p, t, R, seed, C, true);
            drawFoot(p, t, C, R, true);
            foreach (var s in SHOTS)
            {
                double age = since(t, s.t, D);
                var (hx, hy, _) = project(R, s.lon, s.lat);
                double n = s.big ? 1 : 0.6;
                if (s.big && age < 0.9)
                {
                    double fade = 1 - smooth(0.35, 0.9, age), reach = clamp(age / 0.09);
                    var crk = cracks(R, seed, s);
                    for (var pass = 0; pass < 2; pass++)
                        foreach (var c in crk)
                            for (var i = 1; i < c.Count; i++)
                            {
                                double x0 = c[i - 1][0], y0 = c[i - 1][1], f0 = c[i - 1][2];
                                double x1 = c[i][0], y1 = c[i][1], f1 = c[i][2], u = c[i][3];
                                if (u > reach || f0 < 0.05 || f1 < 0.05) continue;
                                double k = fade * (1.2 - u * 0.4);
                                if (pass == 0)
                                {
                                    if (age < 0.32)
                                        foreach (var (ox, oy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                                            p.line(x0 + ox, y0 + oy, x1 + ox, y1 + oy, age < 0.12 ? C[6] : C[5], k * (1 - age / 0.32));
                                    continue;
                                }
                                p.line(x0, y0, x1, y1, age < 0.12 + u * 0.08 ? WHITE : age < 0.3 + u * 0.1 ? C[6] : C[5], k);
                                if (i % 3 == 0) p.glow(x1, y1, 6, C[4], 0.35 * fade * (1 - u * 0.5));
                            }
                }
                double tk = (t - (s.t - 0.1)) / 0.1;
                if (tk >= 0 && tk < 1)
                {
                    double sx = W - 3, sy = hy - 12, L = hypot(sx - hx, sy - hy);
                    (double x, double y) at(double d) => (sx + ((hx - sx) * Math.Max(0, d)) / L, sy + ((hy - sy) * Math.Max(0, d)) / L);
                    double h = L * tk;
                    var (x, y) = at(h);
                    var (x2, y2) = at(h - 2);
                    var (x7, y7) = at(h - 7);
                    var (x16, y16) = at(h - 16);
                    p.line(x16, y16, x7, y7, SP[3]);
                    p.line(x7, y7, x2, y2, SP[1]);
                    p.line(x2, y2, x, y, SP[0]);
                    p.px(x, y, WHITE);
                    p.glow(x, y, 9, SP[1], 0.55);
                }
                if (age < 0.14) sparkle(p, hx, hy, (7 * (1 - age / 0.14) + 1) * n, C[6], C[5], 0.4);
                flash(p, t, s.t, hx, hy, 56 * n, C[4], 0.45, 0.45);
                flash(p, t, s.t, hx, hy, 12, WHITE, 0.5 * n, 0.08);
                flash(p, t, s.t, hx + 3, hy, 22, SP[1], 0.4 * n, 0.15);
            }
            double a0 = since(t, SHOTS[0].t, D);
            p.glow(0, -R * 0.45, R * 1.3, C[3], 0.11 + 0.1 * Math.Max(0, 1 - a0 * 2));
            ghosts(seed, SP, C, R).at(t).draw(p);
        }
    }
}
