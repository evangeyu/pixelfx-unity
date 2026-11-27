// The bolt (a branching path, a stepped leader, strokes that flicker frame by frame, light along the channel) and
// the rain (streaks with lit heads, splashes that throw droplets) are adapted from Sprite Fusion's open-source
// lightning (https://www.spritefusion.com/pixel-art-vfx/lightning), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/storm.js@b6fb1b121b23df7400fdefbe653d5267ff6a1e55
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class Storm : Effect
    {
        public const string ID = "weather/storm";

        private static readonly Meta META = new Meta
        {
            name = "Storm",
            desc = "Driving rain at two depths under a churning cloud deck; a forked bolt strikes in a double flash that lights the sky and the rain, then sheet lightning glows in the clouds.",
            tags = new[] { "weather", "storm", "rain", "lightning", "thunder", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 170 },
            duration = 10,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#09080f", "#121120", "#1b1a30", "#262541", "#363a5c", "#4f5d8c", "#7790c6", "#c2d6ff" },
                ["bolt"] = new[] { "#2a1a6e", "#4835c2", "#6a6cff", "#78b8ff", "#c6ebff", "#ffffff" },
                ["seed"] = 5.0,
            },
        };

        public override Meta meta => META;

        private const double D = 10, SLANT = 0.42;
        // the strike: a stepped leader feels its way down, the first stroke, a restrike down the same channel
        private const double T_LEAD = 2.62, T1 = 3.0, T2 = 3.3, T_SHEET = 6.4, T_FAR = 8.6;
        private const double BX0 = 62, BY0 = -136, BX1 = 52, BY1 = 3;
        private static readonly double[] F1 = { 1, 0.62, 0.95, 0.4, 0.7, 0.22 }, F2 = { 0.92, 0.5, 0.8, 0.3, 0.12 };

        private static double env(double t, double t0, double[] E)
        {
            var i = Math.Floor((t - t0) * 30 + 1e-3);
            return i >= 0 && i < E.Length ? E[(int)i] : 0;
        }

        private static double flashAt(double t) => Math.Max(env(t, T1, F1), env(t, T2, F2));

        // sheet lightning: light that swells inside the clouds with no bolt to see, twice; and a far flicker
        private static double sheetAt(double t)
        {
            var a = t - T_SHEET;
            if (a < 0 || a > 0.9) return 0;
            double p1 = exp(-pow((a - 0.08) / 0.05, 2)), p2 = exp(-pow((a - 0.3) / 0.09, 2)), tail = a > 0.3 ? exp(-(a - 0.3) * 6) * 0.5 : 0;
            return Math.Min(1, 0.7 * p1 + p2 + tail) * (Math.Floor(a * 30) % 3 == 1 ? 0.75 : 1);
        }

        private static double blink(double a, double k) => a < 0 || a > 0.3 ? 0 : k * (exp(-pow((a - 0.06) / 0.04, 2)) + 0.65 * exp(-pow((a - 0.18) / 0.05, 2)));
        private static double farAt(double t) => blink(t - T_FAR, 0.45);
        private static double far2At(double t) => blink(t - 0.9, 0.3);

        // times are snapped so a runtime's accumulated float time (2.9999999) lands on the frame it means
        private static double snap(double t) => round(t * 3e4) / 3e4;

        public override void drawBack(Painter p, double t, Opts o)
        {
            t = snap(t);
            var q = clip(p, META);
            var B = box(META);
            var S = o.num("seed");
            int[] C = fit(o.colors("palette"), 8), V = fit(o.colors("bolt"), 6);
            double f = flashAt(t), sh = sheetAt(t), far = farAt(t), lead = t > T_LEAD && t < T1 ? 0.25 + 0.2 * sin(t * 70) : 0;
            var pre = t > T_LEAD - 0.5 && t < T_LEAD ? 0.12 * Math.Max(0, sin((t - T_LEAD) * 41)) : 0;
            // what lights the clouds from inside: the bolt's root, the sheet lightning, the far flicker
            var srcs = new List<double[]>();
            if (f + lead + pre > 0) srcs.Add(new[] { BX0, BY0 - 6, 150, f + lead * 0.5 + pre });
            if (sh > 0) srcs.Add(new[] { -96, -146, 120, sh });
            if (far > 0) srcs.Add(new[] { 128, -156, 80, far });
            if (far2At(t) > 0) srcs.Add(new[] { -40, -160, 70, far2At(t) });
            double litAt(double x, double y)
            {
                double L = 0;
                foreach (var sr in srcs)
                {
                    var d = hypot(x - sr[0], (y - sr[1]) * 1.5) / sr[2];
                    if (d < 1) L += sr[3] * (1 - d) * (1 - d);
                }
                return Math.Min(1, L);
            }
            sky(p, t, f, V);
            if (sh > 0.05)
                pass(p, META, -170, 0, (x, y, out_) =>
                {
                    var d = hypot(x + 96, (y + 150) * 1.3) / 170;
                    if (d < 1)
                    {
                        out_.l = V[2];
                        out_.k = sh * 0.3 * (1 - d) * (1 - d);
                    }
                });
            veil(p, t, S, C, V, f);
            // far rain behind the bolt; the bolt's root disappears up into the cloud
            rain(q, t, S, C, V, f, 0);
            if (t > T_LEAD && t < T2 + 0.7) bolt(q, t, S, V);
            deck(q, B, t, S, C, V, litAt, srcs.Count > 0);
            crawler(q, t, S, V);
            floor(q, B, t, S, C, V, f);
            strike(q, t, S, C, V);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            t = snap(t);
            var q = clip(p, META);
            var S = o.num("seed");
            int[] C = fit(o.colors("palette"), 8), V = fit(o.colors("bolt"), 6);
            var f = flashAt(t);
            rain(q, t, S, C, V, f, 1);
        }

        // the whole sky lights up with each stroke, most near the bolt
        private static void sky(Painter p, double t, double f, int[] V)
        {
            var k = f * 0.36;
            if (k <= 0.01) return;
            var c = mix(V[2], V[3], 0.6);
            pass(p, META, -170, 9, (x, y, out_) =>
            {
                var d = Math.Abs(x - (BX0 + BX1) / 2) / 230;
                out_.l = c;
                out_.k = k * (0.2 + 0.8 * pow(Math.Max(0, 1 - d), 2.2));
            });
        }

        // the cloud deck, seen from below in perspective: rows of rolls, the nearest and biggest at the top, each row
        // further off hanging a little lower, smaller and hazier. Every roll swells, drifts on the wind and dissolves on
        // its own clock (born once a loop), so the underside churns with no seam. Each row's lower edge catches a 1 px
        // rim of light and throws a line of shadow on the row behind it.
        private sealed class Row
        {
            public double bse, wob, ry, drift;
            public int n;
            public double[] rx, life;
            public int[] tone;
            public bool tex, haze;
        }

        private static readonly Row[] ROWS =
        {
            new Row { bse = -161, wob = 3, n = 18, rx = new double[] { 16, 30 }, ry = 0.8, drift = 15, life = new double[] { 4, 7 }, tone = new[] { 1, 2, 3, 4 }, tex = true },
            new Row { bse = -150, wob = 3, n = 22, rx = new double[] { 10, 20 }, ry = 0.85, drift = 10, life = new[] { 3.5, 6.5 }, tone = new[] { 1, 2, 3, 5 }, tex = true },
            new Row { bse = -140, wob = 3, n = 26, rx = new double[] { 7, 14 }, ry = 0.9, drift = 6, life = new double[] { 3, 6 }, tone = new[] { 2, 2, 3, 5 }, tex = false, haze = true },
        };

        // the storm cell hangs lowest over the strike
        private static double sag(double x) => 9 * exp(-pow((x - 40) / 95, 2)) - 3;

        private struct Roll
        {
            public double x, h, rx;
        }

        // each roll pushes down out of its row, drifts on the wind and draws back up, on its own clock (born once a loop)
        private static List<Roll>[] rolls(double S, double t)
        {
            var output = new List<Roll>[ROWS.Length];
            for (var j = 0; j < ROWS.Length; j++)
            {
                var Rw = ROWS[j];
                var lst = new List<Roll>();
                for (var i = 0; i < Rw.n; i++)
                {
                    double L = Rw.life[0] + rand(S, j, i, 1) * (Rw.life[1] - Rw.life[0]), age = wrap(t - rand(S, j, i, 2) * D, D);
                    if (age >= L) continue;
                    double u = age / L, g = pow(sin(Math.PI * u), 0.6);
                    double rx = Rw.rx[0] + rand(S, j, i, 3) * (Rw.rx[1] - Rw.rx[0]), ry = rx * Rw.ry, x = -200 + rand(S, j, i, 4) * 400 + Rw.drift * (age - L / 2);
                    lst.Add(new Roll { x = x, h = ry * g * (0.6 + 0.4 * rand(S, j, i, 5)), rx = rx * (0.8 + 0.2 * g) });
                }
                output[j] = lst;
            }
            return output;
        }

        // sheets of rain sweeping across on the gusts: a translucent haze, streaked along the rain, that hides the stars
        // and catches the flash where it's thickest
        private static void veil(Painter p, double t, double S, int[] C, int[] V, double f)
        {
            var F = field(S + 11, 256, 128, new[] { 4, 8, 16 });
            var shift = (256 * 2 * t) / D;
            var glow = mix(C[3], V[3], 0.5);
            pass(p, META, -170, -0.5, (x, y, out_) =>
            {
                double n = sample(F, (x - y * SLANT) * 1.9 - shift, y * 0.16 + 7), dens = clamp(0.45 + (n - 0.5) * 2.6);
                out_.c = f > 0.05 ? mix(C[1], glow, Math.Min(1, f * dens * 0.7 * Math.Max(0.25, 1 - Math.Abs(x - BX1) / 220))) : C[1];
                out_.a = 0.4 + 0.38 * dens;
                out_.b = 1;
            });
        }

        private static void deck(Painter q, WBox B, double t, double S, int[] C, int[] V, Func<double, double, double> litAt, bool lit)
        {
            var R = rolls(S, t);
            var F = field(S * 3 + 1, 256, 128);
            var drift = (256 * t) / D;
            var n = ROWS.Length;
            var mo = pow(cos((Math.PI * t) / D), 2);
            var RAMP = new[] { C[0], C[1], C[2], C[3], C[4], C[5], C[6], V[4], WHITE };
            // Float32Arrays in JS
            float[] top = new float[n], bot = new float[n], bulge = new float[n];
            for (var x = B.x0; x < B.x1; x++)
            {
                var cx = x + 0.5;
                double low = -170;
                // each row hangs as a curtain: a wavy base with rolls bulging out of it
                for (var j = 0; j < n; j++)
                {
                    var Rw = ROWS[j];
                    var und = (sample(F, cx * 0.55 + j * 91, 3) * mo + sample(F, cx * 0.55 + j * 91, 60) * (1 - mo) - 0.5) * 2;
                    var c = Rw.bse + sag(cx) * (0.4 + j * 0.3) + 7 * und + Rw.wob * 2 * (sample(F, cx * 1.8 + j * 61 - drift * (0.5 - j * 0.1), 20 + j * 17) - 0.5);
                    double bump = 0;
                    foreach (var b in R[j])
                    {
                        var dx = (cx - b.x) / b.rx;
                        if (dx * dx < 1) bump = Math.Max(bump, b.h * Math.Sqrt(1 - dx * dx));
                    }
                    var y1 = c + bump;
                    top[j] = -999;
                    bot[j] = (float)y1;
                    bulge[j] = (float)bump;
                    low = Math.Max(low, y1);
                }
                int prev = -1;
                double prevBot = -999;
                for (var y = B.y0; y < low; y++)
                {
                    var cy = y + 0.5;
                    var j = 0;
                    while (j < n && !(cy >= top[j] && cy < bot[j])) j++;
                    if (j >= n)
                    {
                        prev = -1;
                        continue;
                    }
                    if (j != prev)
                    {
                        if (prev >= 0 && prev < j) prevBot = cy;
                        prev = j;
                    }
                    var Rw = ROWS[j];
                    double d = bot[j] - cy, th = bayer(x, y);
                    var tone = Rw.tone;
                    // light catches the lower edge of each row, most on the big bulges, and fades up into a dark core
                    int i;
                    if (d < 1) i = bulge[j] > 3 ? tone[3] : tone[3] - 1;
                    else if (cy - prevBot < 1.5 && j > 0) i = Math.Max(0, tone[0] - 1); // shadow under the row in front
                    else if (d < 2 + bulge[j] * 0.25 + th * 2) i = tone[2];
                    else if (d < 6 + bulge[j] * 0.4 + th * 3) i = tone[1];
                    else
                    {
                        var nn = sample(F, cx * 0.9 + j * 77 - drift * (0.6 - j * 0.12), cy * 1.7 + j * 31);
                        i = tone[0] + (Rw.tex && nn > 0.6 ? 1 : 0);
                    }
                    double lk = 0;
                    if (lit)
                    {
                        var Lv = litAt(cx, cy);
                        if (Lv > 0.02)
                        {
                            i = Math.Min(8, i + (int)round(Lv * (d < 1 ? 4.4 : d < 4 ? 3.8 : 3.1)));
                            lk = Lv;
                        }
                    }
                    if (Rw.haze && lk == 0 && d >= 1) q.blend(x, y, RAMP[i], 0.75);
                    else q.px(x, y, RAMP[Math.Max(0, i)]);
                    if (lk > 0.03) q.light(x, y, V[3], lk * (d < 3 ? 0.4 : 0.22));
                }
            }
        }

        // the rain: far drops thin and dim, near drops long with bright heads; the flash lights every drop
        private static void rain(Painter q, double t, double S, int[] C, int[] V, double f, int near)
        {
            int litAt(double x)
            {
                var L = f * (0.3 + 0.7 * Math.Max(0, 1 - Math.Abs(x - BX1) / 170));
                return L > 0.45 ? 2 : L > 0.15 ? 1 : 0;
            }
            if (near == 0)
            {
                int[] BODY = { C[4], C[4], C[5] }, HEAD = { C[5], C[6], C[6] };
                trips(t, D, 300, S * 7 + 1, 22, 28, (u, k, m, i) =>
                {
                    var j = wrap(k, m);
                    double stop = -14 - rand(S, i, j, 1) * 90, y = -176 + (stop + 176) * u, x = -170 + rand(S, i, j, 2) * 360 - (stop - y) * SLANT;
                    double L = 3 + rand(S, i, j, 3) * 2, ux = SLANT / hypot(SLANT, 1), uy = 1 / hypot(SLANT, 1);
                    var lit = litAt(x);
                    int body = BODY[lit], head = HEAD[lit];
                    q.line(x - ux * L, y - uy * L, x - ux * L * 0.4, y - uy * L * 0.4, body);
                    q.line(x - ux * L * 0.4, y - uy * L * 0.4, x, y, head);
                });
                return;
            }
            int[] BODY2 = { C[6], C[6], V[4] }, HEAD2 = { C[7], WHITE, WHITE }, TAIL = { C[4], C[5], V[3] }, COOL = { C[5], C[6], V[4] };
            trips(t, D, 84, S * 7 + 2, 30, 38, (u, k, m, i) =>
            {
                var j = wrap(k, m);
                double z = 1 + rand(S, i, j, 1) * 4, y = -180 + (z + 180) * u, x = -175 + rand(S, i, j, 2) * 370 - (z - y) * SLANT;
                double L = 9 + rand(S, i, j, 3) * 5, ux = SLANT / hypot(SLANT, 1), uy = 1 / hypot(SLANT, 1);
                var lit = litAt(x);
                int body = BODY2[lit], head = HEAD2[lit], tail = TAIL[lit];
                q.line(x - ux * L, y - uy * L, x - ux * L * 0.55, y - uy * L * 0.55, tail);
                q.line(x - ux * L * 0.55, y - uy * L * 0.55, x - ux, y - uy, body);
                q.px(x, y, head);
                // the drop before this one landed: splash
                double dur = D / m, age = u * dur;
                if (age < 0.4)
                {
                    var jp = wrap(k - 1, m);
                    double zp = 1 + rand(S, i, jp, 1) * 4, xp = -175 + rand(S, i, jp, 2) * 370;
                    var lp = litAt(xp);
                    splash(q, xp, zp, age, 0.25 + (zp - 1) / 5.3, new SplashInk { hot = lp != 0 ? WHITE : C[7], cool = COOL[lp] }, rand(S, i, jp, 4));
                }
            });
        }

        // the channel: a jagged trunk, three long forks peeling off it (alternating sides), each with twigs of its own
        private static readonly double[] FORKS = { 0.2, 0.38, 0.55 };

        private static List<WBranch> channel(double S)
        {
            var R = new Rng(S * 31 + 1);
            var P = tree(R, BX0, BY0, BX1, BY1, 0.26, 0.18);
            var pts = P[0].pts;
            var side = R.sign();
            for (var i = 0; i < FORKS.Length; i++)
            {
                var u = FORKS[i];
                var k = (int)Math.Floor(u * (pts.Count - 1));
                double ax = pts[k][0], ay = pts[k][1];
                var bp = pts[Math.Min(pts.Count - 1, k + 3)];
                double a = Math.Atan2(bp[1] - ay, bp[0] - ax) + (i % 2 != 0 ? -side : side) * R.range(0.6, 1.0), l = R.range(36, 56) * (1 - u * 0.45);
                P.AddRange(tree(R, ax, ay, ax + cos(a) * l, ay + sin(a) * l, 0.3, 0.5, 0.6, 1));
            }
            return P;
        }

        private static void bolt(Painter q, double t, double S, int[] V)
        {
            var P1 = channel(S);
            if (t < T1)
            {
                var reach = BY0 + (BY1 - BY0) * pow(Math.Floor(((t - T_LEAD) / (T1 - T_LEAD)) * 9) / 9, 1.25);
                foreach (var br in P1)
                    for (var i = 0; i < br.pts.Count - 1; i++)
                    {
                        double ax = br.pts[i][0], ay = br.pts[i][1], bx = br.pts[i + 1][0], by = br.pts[i + 1][1];
                        if (by > reach) break;
                        q.line(ax, ay, bx, by, br.w >= 1 ? V[2] : V[1]);
                        if (i % 4 == 0) q.glow(ax, ay, 6, V[3], 0.22 * br.w);
                    }
                return;
            }
            // the restrike runs down the same channel, with fewer, shorter forks
            var re = tree(new Rng(S * 31 + 2), BX0, BY0, BX1, BY1, 0.3, 0.3);
            var P2 = new List<WBranch> { P1[0] };
            for (var i = 1; i < re.Count && i <= 2; i++) P2.Add(re[i]);
            var s = t >= T2 ? 2 : 1;
            double a = t - (s == 2 ? T2 : T1), k = env(t, s == 2 ? T2 : T1, s == 2 ? F2 : F1);
            var paths = s == 2 ? P2 : P1;
            if (k > 0) stroke(q, paths, k, V);
            else if (a < 0.5)
            {
                var g = 1 - a / 0.5;
                foreach (var br in paths)
                    if (br.w >= 1)
                        foreach (var pt in br.pts) q.dot(pt[0], pt[1], V[1], g * 0.9);
            }
        }

        // spider lightning crawling along the cloud base while the sheet lightning glows: drawn a frame at a time, the
        // crawl reaching a little further each frame, then gone
        private static void crawler(Painter q, double t, double S, int[] V)
        {
            var a = t - T_SHEET - 0.22;
            if (a < 0 || a > 0.17) return;
            var P = tree(new Rng(S * 7 + 3), -150, -138, -26, -134, 0.2, 0.7);
            double reach = -150 + 130 * Math.Min(1, (Math.Floor(a * 30) + 1) / 3), k = a < 0.1 ? 1 : 0.5;
            foreach (var br in P)
                for (var i = 0; i < br.pts.Count - 1; i++)
                {
                    double ax = br.pts[i][0], ay = br.pts[i][1], bx = br.pts[i + 1][0], by = br.pts[i + 1][1];
                    if (ax > reach) break;
                    q.line(ax, ay, bx, by, br.w >= 1 && k > 0.6 ? V[4] : V[3]);
                    if (br.w >= 1) q.dot(ax, ay + 1, V[2], k);
                    if (i % 3 == 0) q.glow(ax, ay, 10, V[3], 0.35 * k * br.w);
                }
        }

        // a stroke: a violet sheath, a pale blue body, a white-hot core (two pixels wide at the peak), light all along
        private static void stroke(Painter q, List<WBranch> paths, double k, int[] V)
        {
            for (var ps = 0; ps < 3; ps++)
                foreach (var br in paths)
                {
                    var trunk = br.w >= 1;
                    if (!trunk && (k < 0.4 || (ps == 0 && br.w < 0.5))) continue;
                    for (var i = 0; i < br.pts.Count - 1; i++)
                    {
                        double ax = br.pts[i][0], ay = br.pts[i][1], bx = br.pts[i + 1][0], by = br.pts[i + 1][1], l = Math.Max(1, hypot(bx - ax, by - ay));
                        for (double d = 0; d <= l; d += 0.5)
                        {
                            double x = ax + ((bx - ax) * d) / l, y = ay + ((by - ay) * d) / l;
                            if (ps == 0) q.circle(x, y, trunk ? (k > 0.6 ? 2.3 : 1.7) : 1.2, k > 0.6 ? V[2] : V[1]);
                            else if (ps == 1) q.circle(x, y, trunk ? (k > 0.6 ? 1.4 : 0.9) : 0.6, trunk ? V[4] : V[3]);
                            else if (trunk)
                            {
                                q.px(x, y, k > 0.3 ? WHITE : V[4]);
                                if (k > 0.85) q.px(x + 1, y, WHITE);
                            }
                            else if (br.w > 0.4 && k > 0.6) q.px(x, y, V[4]);
                        }
                        if (ps == 0 && i % 3 == 0) q.glow(ax, ay, trunk ? 18 : 8, V[3], (trunk ? 0.5 : 0.3) * k * br.w);
                    }
                }
        }

        // where the bolt lands: a blinding hit, sparks that skip off the wet floor, steam, a glow that cools
        private static void strike(Painter q, double t, double S, int[] C, int[] V)
        {
            var a = t - T1;
            if (a < 0 || a > 1.8) return; // the last spray is gone by 1.6 s
            var k = flashAt(t);
            if (k > 0)
            {
                // arcs skitter out along the wet floor, new ones every frame
                var fr = Math.Floor(t * 30 + 1e-3);
                var Rc = new Rng(S * 977 + fr);
                for (var i = 0; i < 4; i++)
                {
                    double side = i % 2 != 0 ? 1 : -1, l = Rc.range(10, 30) * (0.6 + 0.4 * k);
                    foreach (var br in tree(Rc, BX1 + side, BY1 - 1, BX1 + side * l, BY1 + Rc.range(-2, 3), 0.35, 0.5, 0.6, 1))
                    {
                        q.polyline(br.pts, k > 0.6 && br.w > 0.5 ? V[4] : V[3]);
                        var mid = br.pts[br.pts.Count >> 1];
                        q.glow(mid[0], mid[1], 8, V[3], 0.3 * k);
                    }
                }
                q.circle(BX1, BY1 - 1, 2 + 3 * k, V[4]);
                q.circle(BX1, BY1 - 1, 1 + 2 * k, WHITE);
                q.glow(BX1, BY1 - 12, 95, V[2], 0.55 * k);
                q.glow(BX1, BY1 - 4, 40, V[3], 0.5 * k);
                q.glow(BX1, BY1 - 2, 14, WHITE, 0.6 * k);
            }
            var ps = new Particles(new ParticlesOpts { rng = new Rng(S * 13 + 5), ground = _ => 4, sparks = new[] { WHITE, V[4], V[3], V[2] }, haze = V[2] });
            var R = ps.R;
            var steam = mix(C[4], V[3], 0.3);
            void burst(int n, double pow)
            {
                for (var i = 0; i < n; i++)
                {
                    double an = -Math.PI / 2 + R.range(-1.35, 1.35), sp = R.range(110, 420) * pow;
                    ps.spawn(P.SPARK, BX1, BY1 - 1, cos(an) * sp, sin(an) * sp, R.range(0.18, 0.6));
                }
                // a skirt of spray and steam blown out along the floor
                for (var i = 0; i < 6 * pow; i++)
                {
                    var sd = R.sign();
                    ps.spawn(P.VAPOUR, BX1 + sd * R.range(2, 8), BY1 - R.range(1, 3), sd * R.range(30, 90), -R.range(4, 16), R.range(0.6, 1.2), steam, R.range(2.5, 4.5), R.range(0, 0.08));
                }
            }
            burst(48, 1);
            double tt = 0;
            var second = false;
            const double dt = 1.0 / 120;
            for (; tt + dt <= a; tt += dt)
            {
                if (!second && tt >= T2 - T1)
                {
                    second = true;
                    burst(16, 0.7);
                }
                ps.update(dt);
            }
            ps.draw(q);
            if (a < 1.6) q.glow(BX1, BY1, 16, V[2], 0.4 * pow(1 - a / 1.6, 2));
        }

        // the wet floor: a dark sheen, a broken lip of light, pools that reflect the sky and flash with it, mist kicked
        // up by the rain drifting along the ground
        private static void floor(Painter q, WBox B, double t, double S, int[] C, int[] V, double f)
        {
            WField F = field(S + 3, 256, 128), M = field(S + 4, 256, 128, new[] { 4, 8, 16 });
            var wind = (256 * 3 * t) / D;
            pass(q, META, -14, -0.5, (x, y, out_) =>
            {
                var m = sample(M, x * 1.1 - wind, y * 4 + 9) - 0.4;
                if (m <= 0) return;
                out_.c = f > 0.1 ? mix(C[4], V[3], f) : C[4];
                out_.a = Math.Min(0.3, m * 0.9) * (1 + y / 14);
                out_.b = 1;
            });
            pass(q, META, 0, 9, (x, y, out_) =>
            {
                bool pool(double yy) => sample(F, x * 1.3 + 31, yy * 9) > 0.6 - yy * 0.006;
                var wet = pool(y);
                var lip = wet && !pool(y - 1);
                out_.b = 1;
                out_.c = C[1];
                out_.a = 0.5;
                if (y < 1)
                {
                    out_.c = sample(F, x * 2, 50) > 0.5 ? C[4] : C[3];
                    out_.a = 1;
                    out_.b = 0;
                }
                else if (wet)
                {
                    var d = Math.Abs(x - BX1) / 150;
                    if (f > 0.06)
                    {
                        out_.c = (d < 0.25 && f > 0.5) || lip ? V[4] : V[3];
                        out_.a = clamp(f * (1.35 - d) * (lip ? 1.4 : 1));
                        out_.b = 0;
                    }
                    else
                    {
                        out_.c = lip ? C[5] : C[3];
                        out_.a = lip ? 1 : 0.7;
                    }
                    out_.l = V[3];
                    out_.k = f * 0.25 * Math.Max(0, 1 - d);
                }
            });
            // the bolt's reflection in the pools, broken by ripples
            if (f > 0.2)
                for (var y = 1; y < 10; y++)
                    if (rand(y, Math.Floor(t * 30), 3) < 0.8) q.dot(BX1 + sin(y * 1.7 + t * 40) * 1.2, y, y < 4 ? WHITE : V[4], f * (1.1 - y / 12.0));
        }
    }
}
