// The plasma ball (a lit rim, filaments from a white-hot heart, motes riding round it, zaps that spark where
// they land) follows Sprite Fusion's open-source energy orb (https://www.spritefusion.com/pixel-art-vfx/energy),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/scifi/energy-core.js@e0b4c8f981aee6a9630c9810f717cb7a25684e67
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ScifiLib;

namespace PixelFx.Effects
{
    public sealed class EnergyCore : Effect
    {
        public const string ID = "scifi/energy-core";

        private static readonly Meta META = new Meta
        {
            name = "Energy core",
            desc = "A plasma core beating in a steel cage: it swells and throws a shock ring on each beat, two tilted rings orbit it, and arcs jump to the bars and spark.",
            tags = new[] { "scifi", "reactor", "core", "power", "plasma", "machine", "prop", "ground", "loop" },
            size = new double[] { 112, 100 },
            origin = new double[] { 56, 88 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#1a0516", "#3d0a33", "#701560", "#b0228f", "#f53cd1", "#ff86e6", "#ffd2f6", "#ffffff" },
                ["metal"] = new[] { "#0e0d14", "#1e1c27", "#312e3e", "#4b4759", "#6f6a82", "#9d98b0" },
                ["seed"] = 35.0,
            },
        };

        public override Meta meta => META;

        private const double D = 2.4, CY = -36, R0 = 11, RC = 24, TOPY = -64, BOTY = -9, SLOT = 0.1;
        private const int NS = 24;
        private static readonly (double b, double k, bool strong)[] BEATS = { (0.05, 1, true), (0.25, 0.5, false), (1.25, 1, true), (1.45, 0.5, false) };
        private static readonly (double x, double z)[] BARS = buildBars();

        private static (double x, double z)[] buildBars()
        {
            var bars = new (double, double)[6];
            for (var i = 0; i < 6; i++)
            {
                double a = (i / 6.0) * TAU + PI / 6;
                bars[i] = (RC * sin(a), cos(a));
            }
            return bars;
        }

        private sealed class RingDef
        {
            public double r, tilt;
            public Func<double, double> spin;
        }

        private static readonly RingDef[] RINGS =
        {
            new RingDef { r = 17, tilt = 1.15, spin = t => TAU * (t / D) },
            new RingDef { r = 19, tilt = -0.9, spin = t => -TAU * 2 * (t / D) + 1 },
        };

        private sealed class ArcDef
        {
            public int s;
            public List<double[]> path;
            public List<List<double[]>> fk;
        }

        private sealed class SetupCache
        {
            public int[] C;
            public List<ArcDef> arcs;
            public Ghosts g;
        }

        [ThreadStatic] private static Dictionary<string, SetupCache> _cache;
        private static Dictionary<string, SetupCache> cache => _cache ??= new Dictionary<string, SetupCache>();

        private static double env(double a) => a < 0.03 ? a / 0.03 : Math.Exp(-(a - 0.03) / 0.12);

        private static double pulseAt(double t)
        {
            double m = 0;
            foreach (var (b, k, _) in BEATS) m = Math.Max(m, k * env(since(t, b, D)));
            return m;
        }

        private static (double x, double y, double z) ringPt(double r, double tilt, double spin, double a)
        {
            double x = r * cos(a), z0 = r * sin(a), y = -z0 * sin(tilt), z = z0 * cos(tilt);
            return (x * cos(spin) + z * sin(spin), CY - y, -x * sin(spin) + z * cos(spin));
        }

        private static SetupCache setup(Opts o)
        {
            double seed = o.num("seed", 35);
            var C = fit(o.colors("palette"), 8);
            string key = $"{seed}:{string.Join(",", C)}:{Rng.traceOn}";
            if (cache.TryGetValue(key, out var v)) return v;
            var rn = new Rng(seed);
            var g = new Ghosts(D, ground: _ => 0, sparks: new[] { WHITE, C[6], C[5], C[4] }, haze: C[5], box: new double[] { -54, -98, 54, 11 });
            var barPool = new List<(double x, double z)>();
            foreach (var b in BARS) if (b.z > -0.2) barPool.Add(b);
            var arcs = new List<ArcDef>();
            for (var s = 0; s < NS; s++)
            {
                double ts = s * SLOT;
                bool hot = false;
                foreach (var (b, _, strong) in BEATS) if (strong && since(ts, b, D) < 0.16) { hot = true; break; }
                for (var n = 0; n < (hot ? 2 : 1); n++)
                {
                    if (!hot && !rn.chance(0.4)) continue;
                    var bar = rn.pick(barPool);
                    double ty = rn.range(TOPY + 8, BOTY - 6), ang = Math.Atan2(ty - CY, bar.x);
                    double sx = cos(ang) * R0, sy = CY + sin(ang) * R0;
                    var path = bolt(rn, sx, sy, bar.x - sign(bar.x) * 1.5, ty, jag: 0.3, depth: 4);
                    arcs.Add(new ArcDef { s = s, path = path, fk = forks(rn, path, count: rn.Int(0, 1), len: 7, jag: 0.35) });
                    for (var i = 0; i < 5; i++)
                    {
                        double a = Math.Atan2(ty - sy, bar.x - sx) + PI + rn.range(-1.2, 1.2), sp = rn.range(60, 170);
                        g.add(ts, P.SPARK, bar.x, ty, cos(a) * sp, sin(a) * sp - 40, rn.range(0.2, 0.5));
                    }
                }
            }
            foreach (var (b, _, strong) in BEATS)
            {
                if (!strong) continue;
                for (var i = 0; i < 12; i++)
                {
                    double a = rn.range(0, TAU), sp = rn.range(40, 110);
                    g.add(b + 0.02, P.MOTE, cos(a) * R0, CY + sin(a) * R0, cos(a) * sp, sin(a) * sp, rn.range(0.25, 0.5), rn.pick(new[] { WHITE, C[6], C[5] }), 0.7);
                }
            }
            v = new SetupCache { C = C, arcs = arcs, g = g };
            cache[key] = v;
            return v;
        }

        private static void plinth(Painter p, int[] C, int[] H, double t, double pulse)
        {
            p.shade(-30, -10, 30, 2, (x, y, @out) =>
            {
                double x29 = x / 29, y7 = (y + 7) / 4, dTop = x29 * x29 + y7 * y7;
                bool top = dTop <= 1, side = Math.Abs(x) <= 29 && y > -7 && y <= 0;
                if (!top && !side) return 0;
                if (top) @out.c = dTop > 0.82 ? H[0] : y < -8 ? H[5] : x < 0 ? H[4] : H[3];
                else @out.c = Math.Abs(x) > 28 || y == 0 ? H[0] : y == -6 ? H[4] : x < -14 ? H[3] : x > 14 ? H[1] : H[2];
                return 0;
            });
            for (var i = 0; i < 7; i++)
            {
                double x = -18 + i * 6, k = 0.5 + 0.5 * cos(TAU * (2 * (t / D) - i / 7.0));
                p.px(x, -3, k > 0.75 ? WHITE : k > 0.4 ? C[5] : C[2]);
                if (k > 0.6) p.glow(x, -3, 4, C[4], 0.3 * k);
            }
            p.glow(0, -8, 26, C[4], 0.25 + 0.3 * pulse);
        }

        private static void barDraw(Painter p, (double x, double z) b, int[] C, int[] H, double pulse, bool back)
        {
            int lit = back ? C[3] : pulse > 0.5 ? C[6] : C[5];
            double inward = -sign(b.x);
            for (var y = (int)TOPY + 2; y < BOTY; y++)
                for (var i = -1; i <= 1; i++)
                {
                    bool face = i == inward;
                    p.px(b.x + i, y, back ? (face ? lit : H[1]) : face ? lit : i == 0 ? H[3] : H[1]);
                }
        }

        private static void hoop(Painter p, double y, double rx, int[] H, int[] C, bool near, double pulse)
        {
            int n = (int)Math.Ceiling(rx * 8);
            for (var i = 0; i < n; i++)
            {
                double g = ((double)i / n) * TAU, s = sin(g);
                if ((s >= 0) != near) continue;
                double x = cos(g) * rx, yy = y + s * 4;
                p.px(x, yy, near ? (s > 0.6 ? H[4] : H[3]) : H[1]);
                p.px(x, yy + 1, near ? H[1] : H[0]);
                if (near && s < 0.3) p.px(x, yy - 1, pulse > 0.5 ? C[5] : C[3]);
            }
        }

        private static void core(Painter p, double t, int[] C, double R, double pulse, double seed)
        {
            double ph = t / D;
            p.shade(-R - 2, CY - R - 2, R + 2, CY + R + 2, (x, y, @out) =>
            {
                double dx = x, dy = y - CY, d = Math.Sqrt(dx * dx + dy * dy) / R;
                if (d > 1.1) return 0;
                if (d > 1) { @out.c = C[2]; return 0; }
                if (d > 0.9) { @out.c = dy < -R * 0.3 && dx < R * 0.3 ? C[6] : C[4]; return 0; }
                double a = Math.Atan2(dy, dx), n = 0.5 + 0.5 * tileFbm((a / TAU) * 6 + ph * 6 + d * 1.5, d * 2.2 - ph * 4, 6, 4, seed, 2);
                bool bandOn = Math.Abs(n - 0.5) < 0.05 + 0.05 * pulse;
                double om = 1 - d, heat = om * om + pulse * 0.45;
                if (bandOn) @out.c = heat > 0.5 ? WHITE : heat > 0.2 ? C[6] : C[5];
                else @out.c = heat > 0.7 ? C[6] : heat > 0.42 ? C[5] : heat > 0.2 ? C[3] : n > 0.5 ? C[2] : C[1];
                return 0;
            });
            int f = (int)Math.Floor(t * 15);
            var r = rng(seed, f, 5);
            for (var i = 0; i < 3; i++)
            {
                double a = (i / 3.0) * TAU + f * 0.7 + r.range(-0.4, 0.4);
                var pts = bolt(r, 0, CY, cos(a) * R * 0.88, CY + sin(a) * R * 0.88, jag: 0.32, depth: 3);
                p.polyline(pts, colorFn((double u) => u < 0.4 ? WHITE : C[6]));
                var last = pts[pts.Count - 1];
                p.px(last[0], last[1], WHITE);
                p.glow(last[0], last[1], 4, C[5], 0.4);
            }
            p.circle(0, CY, 1.8 + pulse * 2, WHITE);
            p.circle(0, CY, 3 + pulse * 2, colorFn((double d) => d > 0.6 ? C[6] : WHITE), 0.0001);
            p.px(-R * 0.45, CY - R * 0.55, WHITE);
            p.px(-R * 0.45 + 1, CY - R * 0.55, C[6]);
        }

        private static void ring(Painter p, double t, RingDef rg, int[] C, bool front, double pulse)
        {
            double spin = rg.spin(t), bead = (t / D) * TAU * 3;
            int n = (int)Math.Ceiling(rg.r * 9);
            for (var i = 0; i < n; i++)
            {
                double a = ((double)i / n) * TAU;
                var (x, y, z) = ringPt(rg.r, rg.tilt, spin, a);
                if ((z >= 0) != front) continue;
                double u = ((((a - bead) / TAU) % 1) + 1) % 1;
                bool head = u > 0.9;
                p.px(x, y, head ? WHITE : !front ? C[3] : z > 0.5 * rg.r || pulse > 0.6 ? C[6] : C[5]);
            }
            if (front)
            {
                var (x, y, _) = ringPt(rg.r, rg.tilt, spin, bead);
                p.glow(x, y, 6, C[5], 0.5);
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var H = fit(o.colors("metal"), 6);
            double pulse = pulseAt(t);
            hoop(p, BOTY, RC, H, C, false, pulse);
            hoop(p, TOPY, RC, H, C, false, pulse);
            foreach (var b in BARS) if (b.z < 0) barDraw(p, b, C, H, pulse, true);
            foreach (var rg in RINGS) ring(p, t, rg, C, false, pulse);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var sc = setup(o);
            int[] C = sc.C, H = fit(o.colors("metal"), 6);
            double seed = o.num("seed", 35), pulse = pulseAt(t), R = R0 * (1 + 0.14 * pulse);
            plinth(p, C, H, t, pulse);
            core(p, t, C, R, pulse, seed);
            foreach (var rg in RINGS) ring(p, t, rg, C, true, pulse);
            foreach (var b in BARS) if (b.z >= 0) barDraw(p, b, C, H, pulse, false);
            hoop(p, BOTY, RC, H, C, true, pulse);
            hoop(p, TOPY, RC, H, C, true, pulse);
            p.shade(-15, TOPY - 7, 15, TOPY, (x, y, @out) =>
            {
                double x14 = x / 14.5, yt = (y - TOPY) / 6.5, d = x14 * x14 + yt * yt;
                if (d > 1) return 0;
                double l = -x * 0.05 - (y - TOPY) * 0.12;
                @out.c = d > 0.8 ? H[0] : l > 0.55 ? H[5] : l > 0.3 ? H[4] : H[3];
                return 0;
            });
            p.px(0, TOPY - 7, pulse > 0.4 ? WHITE : C[5]);
            p.glow(0, TOPY - 7, 5, C[4], 0.4 + 0.4 * pulse);
            int s = ((int)Math.Floor(t / SLOT)) % NS;
            double k = 1 - (t - Math.Floor(t / SLOT) * SLOT) / SLOT;
            foreach (var a in sc.arcs)
            {
                if (a.s != s) continue;
                strokeArc(p, a.path, C[2], C[5], C[4], k);
                foreach (var f in a.fk) strokeArc(p, f, C[2], C[5], C[4], k, 0.6);
                var last = a.path[a.path.Count - 1];
                p.glow(last[0], last[1], 8, C[5], 0.6 * k);
            }
            foreach (var (b, _, strong) in BEATS)
            {
                double a = since(t, b, D);
                if (!strong || a > 0.45) continue;
                double q = a / 0.45, r = R0 + 34 * ease.outCubic(q);
                p.ring(0, CY, r, Math.Max(1, 3 * (1 - q)), q < 0.25 ? WHITE : q < 0.5 ? C[6] : C[5], 1.1 - q);
                p.glowRing(0, CY, r, 6, C[4], 0.35 * (1 - q));
            }
            sc.g.at(t).draw(p);
            p.glow(0, CY, 46, C[4], 0.2 + 0.3 * pulse);
            p.glow(0, CY, 9, WHITE, 0.35 + 0.4 * pulse);
        }
    }
}
