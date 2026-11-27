// port-of: src/fx/status/frozen.js@7ef8ecedc74ea65e71899349d414192b1e8b2126
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Frozen : Effect
    {
        public const string ID = "status/frozen";

        private static readonly Meta META = new Meta
        {
            name = "Frozen",
            desc = "Chilled to the bone: frost ferns creep over the body, icicles hang from chin and hands and drip, breath steams, snow settles, a shiver every second, frost spreads underfoot.",
            tags = new[] { "status", "ice", "freeze", "frozen", "cold", "chill", "debuff", "loop" },
            size = new double[] { 72, 64 },
            origin = new double[] { 36, 54 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" }, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private static readonly Pose STIFF = Pose.of("turn", 0.9, "crouch", 1, "fx", -6, "fy", -15, "bx", 7, "by", -15, "ffx", -2, "fbx", 3);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, STIFF.with(Pose.of("crouch", 2))),
                new Key(0.22, STIFF),
                new Key(1, STIFF),
                new Key(1, STIFF.with(Pose.of("crouch", 2)), "snap"),
                new Key(1.22, STIFF),
                new Key(2, STIFF.with(Pose.of("crouch", 2))),
            },
        };

        public override Act act => ACT;

        private const double D = 2, SHIVER = 1;
        private static double since(double t) => ((t % SHIVER) + SHIVER) % SHIVER;

        public override double actorAlpha(double t, Opts o) => 0;

        private static double shake(double t) => since(t) < 0.22 ? ((int)Math.Floor(t * 50) % 2 != 0 ? 1 : -1) : 0;

        private struct Icicle
        {
            public int x, y, period;
            public double len, phase;
        }

        private sealed class PlanCache
        {
            public List<(int x, int y, double u)> ferns;
            public List<Icicle> icicles;
            public List<(int x, int y, int d)> snow;
            public double mx0, my0;
        }

        [ThreadStatic] private static ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), PlanCache>> _PLANS;
        private static ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), PlanCache>> PLANS => _PLANS ??= new ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), PlanCache>>();

        private static PlanCache plan(Actor a, double seed)
        {
            if (!PLANS.TryGetValue(a.mask, out var m))
            {
                m = new Dictionary<(double, bool), PlanCache>();
                PLANS.Add(a.mask, m);
            }
            var key = (seed, Rng.traceOn);
            if (m.TryGetValue(key, out var cached)) return cached;
            var S = StatusLib.shape(a);
            int H = S.h, W = S.w;
            var R = new Rng(seed * 11 + 1);
            var ferns = new List<(int, int, double)>();
            var roots = new List<(int x, int y, int dir)>();
            foreach (var pt in S.side)
                if (pt.y > H * 0.2 && pt.y < H * 0.85) roots.Add(pt);
            shuffle(roots, R);
            int rootLim = Math.Min(6, roots.Count);
            for (var i = 0; i < rootLim; i++)
            {
                var (x0, y0, dir) = roots[i];
                double x = x0, y = y0, ang = dir < 0 ? -0.5 : PI + 0.5;
                ang += R.range(-0.4, 0.4);
                for (var s = 0; s < 9; s++)
                {
                    x += cos(ang) * 1.1;
                    y += sin(ang) * 1.1;
                    int px = roundi(x), py = roundi(y);
                    if (!S.on(px, py)) break;
                    ferns.Add((px, py, s / 9.0));
                    if (s % 2 == 1)
                        foreach (var side in new[] { -1, 1 })
                        {
                            double ba = ang + side * 1.05;
                            int L = 1 + roundi(R.range(0, 2) * (1 - s / 9.0));
                            for (var k = 1; k <= L; k++)
                            {
                                int bx = roundi(x + cos(ba) * k), by = roundi(y + sin(ba) * k);
                                if (S.on(bx, by)) ferns.Add((bx, by, (s + k * 0.6) / 9.0));
                            }
                        }
                    ang += R.range(-0.25, 0.25);
                }
            }
            int clear(int x, int y)
            {
                var n = 0;
                while (n < 7 && y + 1 + n < H && !S.on(x, y + 1 + n)) n++;
                return n;
            }
            var hangs = new List<(int x, int y, int c)>();
            foreach (var (hx, hy) in S.body)
                if (!S.on(hx, hy + 1) && S.on(hx, hy - 1) && hy < H * 0.72 && hy > 4)
                {
                    int c = clear(hx, hy);
                    if (c >= 4) hangs.Add((hx, hy, c));
                }
            (int x, int y, int c)? best(Func<(int x, int y, int c), bool> f, Func<(int x, int y, int c), (int x, int y, int c), double> kfn)
            {
                var sub = new List<(int x, int y, int c)>();
                foreach (var h in hangs) if (f(h)) sub.Add(h);
                if (sub.Count == 0) return null;
                sort(sub, kfn);
                return sub[0];
            }
            var candidates = new[]
            {
                best(h => h.y < H * 0.36, (p1, p2) => p1.x - p2.x),
                best(h => h.y < H * 0.36, (p1, p2) => p2.x - p1.x),
                best(h => h.y >= H * 0.36 && h.y < H * 0.5 && h.x < W / 2.0, (p1, p2) => p2.x - p1.x),
                best(h => h.y >= H * 0.36 && h.y < H * 0.5 && h.x >= W / 2.0, (p1, p2) => p1.x - p2.x),
                best(h => h.y >= H * 0.5 && h.x < W / 2.0, (p1, p2) => p1.x - p2.x),
                best(h => h.y >= H * 0.5 && h.x >= W / 2.0, (p1, p2) => p2.x - p1.x),
            };
            var icicles = new List<Icicle>();
            var icIdx = 0;
            foreach (var cand in candidates)
            {
                if (!cand.HasValue) continue;
                var (x, y, c) = cand.Value;
                icicles.Add(new Icicle { x = x, y = y + 1, len = Math.Min(c - 1, R.range(3, 5.5)), phase = R.next(), period = icIdx % 2 != 0 ? 1 : 2 });
                icIdx++;
            }
            var snow = new List<(int, int, int)>();
            foreach (var (sx, sy) in S.up)
                if (sy < H * 0.6) snow.Add((sx, sy, 1 + (rand(sx, seed, 3) < 0.45 ? 1 : 0)));
            var E = StatusLib.eyes(a);
            double mx0, my0;
            if (E.Count == 2)
            {
                mx0 = (E[0].x1 + E[1].x0 + 1) / 2.0;
                my0 = Math.Max(E[0].y1, E[1].y1) + 2;
            }
            else
            {
                mx0 = W / 2.0;
                my0 = H * 0.38;
            }
            var @out = new PlanCache { ferns = ferns, icicles = icicles, snow = snow, mx0 = mx0, my0 = my0 };
            m[key] = @out;
            return @out;
        }

        private static void frost(Painter p, int[] C, double t, double reach)
        {
            for (var x = -(int)Math.Ceiling(reach) - 1; x <= reach + 1; x++)
            {
                double q = Math.Abs(x + 0.5) / reach, h = rand(x, 17), k = 1 - q * q;
                if (q > 1 + h * 0.15) continue;
                bool tw = sin((t / D) * TAU * 2 + rand(x, 3) * TAU) > 0.94;
                p.px(x, 0, tw || h < 0.3 ? C[7] : q > 0.85 ? C[5] : C[6]);
                if (h < 0.3 * k) p.px(x, -1, C[6]);
                int lim = 1 + roundi(2 * k);
                for (var j = 1; j <= lim; j++) p.dot(x, j, j == 1 ? C[5] : C[4], (1.05 - j / 4.0) * 0.85);
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double reach = 13 + 3.5 * sin((t / D) * TAU);
            p.shade(-28, -3, 28, 6, (x, y, @out) =>
            {
                double d = hypot(x / 24, (y - 0.5) / 4);
                if (d < 1)
                {
                    @out.l = C[4];
                    @out.k = 0.24 * (1 - d) * (1 - d);
                }
                return 0;
            });
            frost(p, C, t, reach);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var a = o.as_<Actor>("actor");
            var S = StatusLib.shape(a);
            int H = S.h;
            var P = plan(a, o.num("seed"));
            double dx = shake(t), ph = since(t);
            double X(double mx) => a.x + mx + dx;
            double Y(double my) => a.y + my;
            foreach (var (mx, my) in S.body)
            {
                int c = StatusLib.colorAt(a, mx, my);
                int ice = C[clampi(1 + roundi(luma(c) * 5.6), 1, 7)];
                bool rim = !S.on(mx - 1, my) || !S.on(mx, my - 1) || !S.on(mx + 1, my);
                p.px(X(mx), Y(my), rim && luma(c) < 0.3 ? (my < H * 0.5 || !S.on(mx - 1, my) ? C[5] : C[3]) : mix(c, ice, 0.38));
            }
            double grow = 0.2 + 0.65 * smooth(0.05, 0.95, ph);
            foreach (var (fx, fy, u) in P.ferns)
                if (u < grow) p.px(X(fx), Y(fy), u > grow - 0.1 ? WHITE : rand(fx, fy, 5) < 0.5 ? C[6] : C[5]);
            foreach (var (sx, sy, d) in P.snow)
            {
                p.px(X(sx), Y(sy) - 1, C[7]);
                if (d > 1) p.px(X(sx), Y(sy) - 2, rand(sx, sy, 9) < 0.5 ? C[7] : C[6]);
            }
            foreach (var ic in P.icicles)
            {
                int per = ic.period;
                double u = ((t / per + ic.phase) % 1 + 1) % 1, L = ic.len * (0.55 + 0.45 * smooth(0, 0.7, u)), x = X(ic.x), y0 = Y(ic.y);
                for (var j = 0; j < L; j++)
                {
                    double v = j / L;
                    p.px(x, y0 + j, v > 0.75 ? WHITE : v < 0.3 ? C[7] : C[6]);
                    if (v < 0.5) p.px(x + 1, y0 + j, C[4]);
                }
                if (u > 0.7 && u < 0.86) p.px(x, y0 + L, C[6]);
                else if (u >= 0.86)
                {
                    double f = (u - 0.86) * per, y = y0 + L + 0.5 * 760 * f * f;
                    if (y < -1)
                    {
                        p.px(x, y, C[6]);
                        p.px(x, y - 1, C[5]);
                    }
                }
                p.glow(x, y0 + L * 0.6, 4, C[5], 0.18);
            }
            for (var i = 0; i < 4; i++)
            {
                double age = ph - 0.35 - i * 0.05;
                if (age < 0 || age > 0.65) continue;
                double u = age / 0.65, x = X(P.mx0) + 1 + StatusLib.travel(16, 0, 2.2, age) + i, y = Y(P.my0) - StatusLib.travel(6, 3, 1, age) - i * 0.5, rad = 0.8 + 2.4 * Math.Sqrt(u);
                p.disc(x, y, rad, C[7], 0.5 * (1 - u) * Math.Min(1, u * 8));
                p.disc(x - rad * 0.2, y - rad * 0.3, rad * 0.5, WHITE, 0.4 * (1 - u));
            }
            cycle(t, D, 9, o.num("seed") + 2, r => r.range(1.2, 1.8), (age, _, r, __) =>
            {
                double x = r.range(-14, 14) + sin(age * 3 + r.next() * TAU) * 1.5, y = a.y - 16 + age * 14;
                if (y > a.y + 2) return;
                p.dot(x, y, r.next() < 0.5 ? WHITE : C[6], Math.Min(1, age * 4));
            });
            if (ph < 0.5)
                for (var i = 0; i < 8; i++)
                {
                    double side = i % 2 != 0 ? 1 : -1, vx = side * (20 + 30 * rand(i, 4)), vy = -(20 + 30 * rand(i, 5));
                    double x = side * (6 + 6 * rand(i, 6)) + vx * ph, y = a.y + 3 * rand(i, 7) + vy * ph + 0.5 * 300 * ph * ph;
                    p.dot(x, y, i % 3 != 0 ? C[6] : WHITE, 1.2 - ph * 2);
                }
            if (ph < 0.25) sparkle(p, X(round(S.w * 0.3)), Y(4), round(3 * (1 - ph / 0.25)), C[6], C[5], 0.4);
            p.glow(0, a.y + H * 0.45, 30, C[4], 0.2 + 0.12 * exp(-ph / 0.2));
            p.glow(0, a.y + 2, 16, C[5], 0.1);
        }

        private static int clampi(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
