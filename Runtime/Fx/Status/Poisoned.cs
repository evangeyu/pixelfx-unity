// port-of: src/fx/status/poisoned.js@8ea6920947faa3e5ad16305817dffdb51e6e1671
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Poisoned : Effect
    {
        public const string ID = "status/poisoned";

        private static readonly Meta META = new Meta
        {
            name = "Poisoned",
            desc = "Sick to the bone: green rolls up the body in waves, dark veins creep from a wound, toxic sweat drips and hisses; every 0.8 s it wobbles, blisters pop and a ring pulses out.",
            tags = new[] { "status", "poison", "toxic", "dot", "debuff", "sick", "loop" },
            size = new double[] { 72, 64 },
            origin = new double[] { 36, 54 },
            duration = 1.6,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#0e1d14", "#173320", "#23552e", "#318232", "#55b92f", "#8eea3f", "#cfff63", "#f6ffc2" }, ["veins"] = "#2c1a3a", ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private static readonly Pose SICK = Pose.of("turn", 0.8, "crouch", 4, "lean", 4, "hy", 1, "fx", 2, "fy", -20, "bx", 8, "by", -14, "ffx", 3, "fbx", -3);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, SICK.with(Pose.of("x", -1, "crouch", 5, "lean", 5))),
                new Key(0.2, SICK.with(Pose.of("x", 0))),
                new Key(0.5, SICK.with(Pose.of("x", 1))),
                new Key(0.8, SICK.with(Pose.of("x", 1, "crouch", 5, "lean", 5))),
                new Key(1, SICK.with(Pose.of("x", 0))),
                new Key(1.3, SICK.with(Pose.of("x", -1))),
                new Key(1.6, SICK.with(Pose.of("x", -1, "crouch", 5, "lean", 5))),
            },
        };

        public override Act act => ACT;

        private const double D = 1.6, TICK = 0.8, G = 760;
        private static double since(double t) => ((t % TICK) + TICK) % TICK;

        public override double actorAlpha(double t, Opts o) => 0;

        private struct Blister
        {
            public int x, y;
            public double r;
        }

        private sealed class BodyCache
        {
            public List<List<(int x, int y, double u)>> veins;
            public int wx, wy;
            public Blister[][] blisters;
            public List<(int x, int y)> sweat;
        }

        [ThreadStatic] private static ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), BodyCache>> _BODIES;
        private static ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), BodyCache>> BODIES => _BODIES ??= new ConditionalWeakTable<Mask, Dictionary<(double seed, bool trace), BodyCache>>();

        private static BodyCache body(Actor a, double seed)
        {
            if (!BODIES.TryGetValue(a.mask, out var m))
            {
                m = new Dictionary<(double, bool), BodyCache>();
                BODIES.Add(a.mask, m);
            }
            var key = (seed, Rng.traceOn);
            if (m.TryGetValue(key, out var cached)) return cached;
            var S = StatusLib.shape(a);
            int H = S.h, W = S.w;
            var R = new Rng(seed * 7 + 3);
            var (l, r) = S.rows[roundi(H * 0.6)];
            int wx = r - 1, wy = roundi(H * 0.6);
            var veins = new List<List<(int, int, double)>>();
            void walk(double x, double y, double ang, double len, int depth)
            {
                var pts = new List<(int, int, double)>();
                for (var s = 0; s < len; s++)
                {
                    ang += R.range(-0.5, 0.5);
                    x += cos(ang);
                    y += sin(ang);
                    int rx = roundi(x), ry = roundi(y);
                    if (!S.on(rx, ry)) break;
                    pts.Add((rx, ry, s / len));
                    if (depth < 2 && s > 2 && R.chance(0.16)) walk(x, y, ang + R.sign() * R.range(0.6, 1.1), len * 0.55, depth + 1);
                }
                veins.Add(pts);
            }
            for (var i = 0; i < 4; i++) walk(wx, wy, PI + (i / 4.0 - 0.45) * 2.2, 11, 0);
            var skin = new List<(int, int)>();
            var blistCand = new List<(int, int)>();
            foreach (var (bx, by) in S.body)
            {
                if (luma(StatusLib.colorAt(a, bx, by)) > 0.55 && S.on(bx - 1, by) && S.on(bx + 1, by)) skin.Add((bx, by));
                if (by > 4 && S.on(bx - 1, by) && S.on(bx + 1, by) && S.on(bx, by - 1)) blistCand.Add((bx, by));
            }
            (int, int) pick(List<(int, int)> list) => list[(int)Math.Floor(R.next() * list.Count)];
            var blisters = new Blister[2][];
            for (var ti = 0; ti < 2; ti++)
            {
                blisters[ti] = new Blister[3];
                for (var bi = 0; bi < 3; bi++)
                {
                    var (bx, by) = pick(blistCand);
                    blisters[ti][bi] = new Blister { x = bx, y = by, r = R.range(1.1, 1.8) };
                }
            }
            var E = StatusLib.eyes(a);
            var sweat = new List<(int, int)>();
            foreach (var e in E) sweat.Add((e.x0 < W / 2.0 ? e.x0 - 1 : e.x1 + 1, e.y0 - 1));
            foreach (var side in new[] { -1, 1 })
                foreach (var (hx, hy) in S.body)
                    if (hy > H * 0.5 && hy < H * 0.7 && (side < 0 ? hx <= l + 1 : hx >= r - 1) && !S.on(hx, hy + 1))
                    {
                        sweat.Add((hx, hy));
                        break;
                    }
            if (sweat.Count == 0) sweat.Add(pick(skin.Count > 0 ? skin : S.body));
            var @out = new BodyCache { veins = veins, wx = wx, wy = wy, blisters = blisters, sweat = sweat };
            m[key] = @out;
            return @out;
        }

        private static Func<int, double> offsets(double t, int H)
        {
            double lean = 1.3 * sin((t / D) * TAU), ph = since(t);
            double w = ph < 0.12 ? sin((ph / 0.12) * PI) : 0;
            return my => round(lean * (1 - (double)my / H) + w * sin(my * 0.42 + ph * 40));
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var P = fit(o.colors("palette"), 8);
            double ph = since(t);
            double k = ph / 0.55;
            if (k < 1) band(p, 0, 0, 5 + 22 * Math.Sqrt(k), 0.18, Math.Max(1, 2.5 * (1 - k)), 1 - k, new[] { P[3], P[4], P[5], P[6] }, g => sin(g) < 0);
            p.shade(-28, -3, 28, 6, (x, y, @out) =>
            {
                double d = hypot(x / 24, (y - 0.5) / 4);
                if (d < 1)
                {
                    @out.l = P[4];
                    @out.k = (0.14 + 0.2 * exp(-ph / 0.2)) * (1 - d) * (1 - d);
                }
                return 0;
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var P = fit(o.colors("palette"), 8);
            var a = o.as_<Actor>("actor");
            var S = StatusLib.shape(a);
            int H = S.h;
            var B = body(a, o.num("seed"));
            var off = offsets(t, H);
            double ph = since(t);
            int tick = ((int)Math.Floor(t / TICK)) % 2;
            int vein = o.color("veins");
            foreach (var (mx, my) in S.body)
            {
                int c = StatusLib.colorAt(a, mx, my);
                double l = luma(c), wave = 0.5 + 0.5 * sin(TAU * (((double)my / H) * 1.6 + (t / D) * 2));
                int sick = P[clampi(1 + roundi(l * 6.2), 1, 7)];
                double wk = 0.22 + 0.4 * wave * wave;
                p.px(a.x + mx + off(my), a.y + my, mix(c, wave > 0.85 && l > 0.4 ? mix(sick, P[6], 0.3) : sick, wk));
            }
            double grow = smooth(0, D * 0.55, t) * (1 - smooth(D * 0.62, D, t)) * 1.15;
            foreach (var pts in B.veins)
                foreach (var (vx, vy, vu) in pts)
                    if (vu < grow) p.px(a.x + vx + off(vy), a.y + vy, vu > grow - 0.12 ? P[2] : vein);
            p.px(a.x + B.wx + off(B.wy), a.y + B.wy, P[6]);
            p.px(a.x + B.wx + off(B.wy) - 1, a.y + B.wy, P[3]);
            p.glow(a.x + B.wx, a.y + B.wy, 6, P[5], 0.3);
            foreach (var bl in B.blisters[tick])
            {
                double x = a.x + bl.x + off(bl.y), y = a.y + bl.y, grow2 = clamp(ph / 0.16);
                bool pop = ph > 0.38;
                if (!pop)
                {
                    double r = bl.r * grow2;
                    p.circle(x, y, r + 0.6, P[3]);
                    p.circle(x - 0.2, y - 0.2, r, P[5]);
                    if (r > 0.8) p.px(x - 0.5, y - 0.8, WHITE);
                    p.glow(x, y, 4, P[5], 0.3 * grow2);
                }
                else if (ph < 0.56)
                {
                    double k = (ph - 0.38) / 0.18;
                    for (var j = 0; j < 6; j++)
                    {
                        double an = (j / 6.0) * TAU + bl.x, d = bl.r + 0.5 + k * 3.5;
                        p.dot(x + cos(an) * d, y + sin(an) * d - k * 2, j % 2 != 0 ? P[6] : P[5], 1.2 - k);
                    }
                    p.glow(x, y, 6, P[6], 0.4 * (1 - k));
                }
            }
            for (var i = 0; i < B.sweat.Count; i++)
            {
                var (sx, sy) = B.sweat[i];
                double per = D / 2, age = (((t - i * 0.37) % per) + per) % per, gather = 0.35;
                double x = a.x + sx + 0.5 + off(sy), y0 = a.y + sy;
                if (age < gather)
                {
                    double k = age / gather;
                    double run = round(k * 2);
                    p.px(x, y0 + run, k > 0.5 ? P[6] : P[5]);
                    if (k > 0.5) p.px(x, y0 + run - 1, P[4]);
                    continue;
                }
                double f = age - gather, fallH = -1 - (y0 + 2), tf = Math.Sqrt((2 * Math.Max(1, fallH)) / G);
                if (f < tf)
                {
                    double y = y0 + 2 + 0.5 * G * f * f;
                    p.line(x, y - Math.Min(3, G * f * 0.012), x, y, P[4]);
                    p.px(x, y, P[6]);
                    continue;
                }
                double h = f - tf;
                if (h > 0.4) continue;
                double kk = h / 0.4;
                p.line(x - 1 - kk * 2, -1, x + 1 + kk * 2, -1, P[kk < 0.4 ? 6 : 4], 1.2 - kk);
                for (var j = 0; j < 3; j++) p.dot(x + (j - 1) * (2 + 3 * kk), -2 - (j % 2) - 5 * kk * (1 - kk), P[6], 1 - kk);
                p.disc(x + sin(kk * 6) * 1.5, -3 - kk * 6, 1 + 1.5 * kk, P[5], 0.35 * (1 - kk));
                p.glow(x, -1.5, 5, P[5], 0.35 * (1 - kk));
            }
            double kBand = ph / 0.55;
            if (kBand < 1) band(p, 0, 0, 5 + 22 * Math.Sqrt(kBand), 0.18, Math.Max(1, 2.5 * (1 - kBand)), 1 - kBand, new[] { P[3], P[4], P[5], P[6] }, g => sin(g) >= 0);
            p.glow(0, a.y + H * 0.45, 26, P[4], 0.14 + 0.2 * exp(-ph / 0.18));
        }

        private static int clampi(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
