// The cracks that open in stages and the burst into tumbling pieces follow Sprite Fusion's open-source ice
// shatter (https://www.spritefusion.com/pixel-art-vfx/ice), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/spawn/egg-hatch.js@960bba8ae71947f0cfca35e45af4aa85626d0fb8
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class EggHatch : Effect
    {
        public const string ID = "spawn/egg-hatch";

        private static readonly Meta META = new Meta
        {
            name = "Egg hatch",
            desc = "A speckled egg rocks three times, each rock cracking it further with warm light leaking out, then pops: light pours out of the opening and lit shell halves tumble away.",
            tags = new[] { "spawn", "egg", "hatch", "birth", "crack", "shell", "light", "ground", "one-shot" },
            size = new double[] { 120, 96 },
            origin = new double[] { 60, 84 },
            duration = 3.1,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#1e1826", "#4a3e52", "#857684", "#c4b4ac", "#ece0d2", "#fffaf0" },
                ["glow"] = new[] { "#ff8a2a", "#ffd25a", "#fff3c0" },
                ["speckle"] = "#9a6a52",
                ["seed"] = 31.0,
            },
        };

        public override Meta meta => META;

        private const int EW = 16, EH = 20, ZY = 11;
        private const double POP = 1.98;
        private static readonly (double t0, double amp)[] WOBBLES = { (0.3, 0.11), (0.85, 0.19), (1.4, 0.28) };
        private static readonly double[] LIGHT = { -0.72, 0.5, 0.48 };
        private static readonly (int dx, int dy)[] DIRS4 = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        private sealed class EggPx
        {
            public int x, y;
            public double u, v, half, lit;
            public int c;
        }

        private sealed class ShellPiece
        {
            public int id;
            public double x, y, vx, vy, a, va, r, life, max, born;
            public bool rest;
            public Dictionary<(int, int), (int c, bool edge)> map;
        }

        private static readonly List<EggPx> EGG_TEMPLATE = buildEgg();

        private static List<EggPx> buildEgg()
        {
            var list = new List<EggPx>();
            for (var y = 0; y < EH; y++)
                for (var x = -EW / 2; x < EW / 2; x++)
                {
                    double v = (y + 0.5) / EH, u = (x + 0.5) / (EW / 2.0), dv = 2 * v - 1;
                    double half = Math.Sqrt(Math.Max(0, 1 - dv * dv)) * (1.08 - 0.22 * v);
                    if (Math.Abs(u) <= half) list.Add(new EggPx { x = x, y = y, u = u, v = v, half = half });
                }
            return list;
        }

        private int[] C, G;
        private int SPK;
        private double CRUMBLE, t, cupA, cupV;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private Bits bits;
        private List<EggPx> egg;
        private Dictionary<(int, int), EggPx> at;
        private Dictionary<(int, int), int> crack;
        private int[] zig;
        private Dictionary<(int, int), double>[] near;
        private List<ShellPiece> pieces;
        private bool popped, crumbled;
        private bool[] done;

        private int zigAt(int x) => zig[(int)clamp(x + EW / 2, 0, zig.Length - 1)];

        private static int stage(double t) => t > WOBBLES[2].t0 + 0.05 ? 3 : t > WOBBLES[1].t0 + 0.05 ? 2 : t > WOBBLES[0].t0 + 0.05 ? 1 : 0;

        private static double angle(double t)
        {
            double a = 0;
            foreach (var (t0, amp) in WOBBLES)
            {
                double u = t - t0;
                if (u > 0 && u < 0.55) a += amp * sin(u * 22) * Math.Exp(-u * 5);
            }
            if (t > POP - 0.14 && t < POP) a += 0.05 * sin(t * 120);
            return a;
        }

        private static double inner(double t)
        {
            if (t < POP)
            {
                double st = stage(t);
                return st / 3.0 + 0.25 * Math.Max(0, sin(t * 9)) * (st / 3.0);
            }
            return 1.6 * Math.Exp(-(t - POP) * 2.6);
        }

        private void breakUp(Func<int, int, bool> keep, int n, Func<double, double, (double vx, double vy)> v, Func<double> life)
        {
            var seeds = new (double sx, double sy)[n];
            for (var i = 0; i < n; i++) seeds[i] = (R.range(-EW / 2.0 + 1, EW / 2.0 - 1), R.range(0, EH));
            var cells = new Dictionary<int, List<EggPx>>();
            foreach (var e in egg)
            {
                if (!keep(e.x, e.y)) continue;
                int best = 0;
                double bd = 1e9;
                for (var i = 0; i < n; i++)
                {
                    double d = hypot(e.x - seeds[i].sx, e.y - seeds[i].sy);
                    if (d < bd) { bd = d; best = i; }
                }
                if (!cells.TryGetValue(best, out var list)) cells[best] = list = new List<EggPx>();
                list.Add(e);
            }
            foreach (var px in cells.Values)
            {
                double cx = 0, cy = 0;
                foreach (var e in px) { cx += e.x + 0.5; cy += e.y + 0.5; }
                cx /= px.Count; cy /= px.Count;
                var map = new Dictionary<(int, int), (int, bool)>();
                var mine = new HashSet<(int, int)>();
                foreach (var e in px) mine.Add((e.x, e.y));
                foreach (var e in px)
                {
                    bool edge = false;
                    foreach (var (dx, dy) in DIRS4) if (!mine.Contains((e.x + dx, e.y + dy)) && at.ContainsKey((e.x + dx, e.y + dy))) { edge = true; break; }
                    int c = e.c == C[1] || e.c == C[2] ? C[3] : e.c;
                    map[(roundi(e.x + 0.5 - cx), roundi(-(e.y + 0.5 - cy)))] = (c, edge);
                }
                double r = 0;
                foreach (var e in px) r = Math.Max(r, hypot(e.x + 0.5 - cx, e.y + 0.5 - cy));
                r += 1;
                var (vx, vy) = v(cx, cy);
                double l = life();
                pieces.Add(new ShellPiece { id = pieces.Count + 1, x = cx, y = -cy, vx = vx, vy = vy, a = 0, va = R.range(-10, 10), r = r, map = map, life = l, max = l, born = t });
            }
        }

        private void pop()
        {
            popped = true;
            breakUp((x, y) => y >= zigAt(x), 6, (cx, _) => (cx * R.range(8, 13) + R.range(-14, 14), -R.range(140, 210)), () => R.range(0.95, 1.15));
            for (var i = 0; i < 14; i++)
            {
                double a = -PI / 2 + R.range(-1.2, 1.2), sp = R.range(70, 170);
                bits.add(new Bit { kind = B.SHARD, x = R.range(-5, 5), y = -ZY - R.range(0, 4), vx = cos(a) * sp, vy = sin(a) * sp, g = 0.9, drag = 0.6, bounce = 0.3, life = R.range(0.55, 0.85), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1.2, 2.4), c = R.pick(new[] { C[5], C[5], C[4], G[2] }) });
            }
            for (var i = 0; i < 12; i++)
            {
                double a = -PI / 2 + R.range(-1.1, 1.1), sp = R.range(50, 110);
                ps.spawn(P.STAR, R.range(-3, 3), -ZY - 2, cos(a) * sp, sin(a) * sp, R.range(0.4, 0.9), R.pick(new[] { WHITE, G[2], G[1] }), R.range(1, 2.2));
            }
            for (var i = 0; i < 10; i++)
            {
                double a = -PI / 2 + R.range(-1, 1), sp = R.range(100, 200);
                ps.spawn(P.SPARK, R.range(-3, 3), -ZY - 1, cos(a) * sp, sin(a) * sp, R.range(0.2, 0.45));
            }
            for (var i = 0; i < 4; i++)
            {
                double s = R.sign();
                ps.spawn(P.DUST, s * R.range(5, 8), -1, s * R.range(25, 50), -R.range(2, 6), R.range(0.15, 0.25), C[5], R.range(1, 1.8));
            }
            lights.add(0, -ZY - 10, 40, G[1], 0.9, 0.55);
            lights.add(0, -ZY - 2, 18, WHITE, 0.9, 0.12);
            cupV = R.sign() * 3;
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 6);
            G = fit(o.colors("glow"), 3);
            SPK = o.color("speckle", hex("#9a6a52"));
            R = new Rng(o.num("seed", 31));
            egg = new List<EggPx>(EGG_TEMPLATE.Count);
            at = new Dictionary<(int, int), EggPx>(EGG_TEMPLATE.Count);
            foreach (var src in EGG_TEMPLATE)
            {
                var ep = new EggPx { x = src.x, y = src.y, u = src.u, v = src.v, half = src.half };
                egg.Add(ep);
                at[(ep.x, ep.y)] = ep;
            }
            bool has(int x, int y) => at.ContainsKey((x, y));
            foreach (var e in egg)
            {
                double nx = clamp(e.u / Math.Max(0.05, e.half), -1, 1), ny = (2 * e.v - 1) * 0.9, nz = Math.Sqrt(Math.Max(0, 1 - nx * nx - ny * ny));
                double d = nx * LIGHT[0] + ny * LIGHT[1] + nz * LIGHT[2];
                bool edge = !has(e.x - 1, e.y) || !has(e.x + 1, e.y) || !has(e.x, e.y - 1) || !has(e.x, e.y + 1);
                int c = d > 0.9 ? WHITE : d > 0.62 ? C[5] : d > 0.32 ? C[4] : d > 0.02 ? C[3] : d > -0.3 ? C[2] : C[1];
                if (edge && nx > 0.25 && ny < 0.55) c = C[3];
                else if (rand(e.x, e.y, 3) < 0.08 && e.v > 0.12 && !edge) c = d > 0.2 ? SPK : mix(SPK, C[1], 0.5);
                e.c = c;
                e.lit = d;
            }
            crack = new Dictionary<(int, int), int>();
            void walk(double x, double y, double a, int len, int s)
            {
                int px = roundi(x), py = roundi(y);
                for (var i = 0; i < len; i++)
                {
                    double side = (i % 2 != 0 ? 1 : -1) * R.range(0.6, 1.3);
                    a += R.range(-0.25, 0.25);
                    x += cos(a) * 1.8 - sin(a) * side * 0.6;
                    y += sin(a) * 1.8 + cos(a) * side * 0.6;
                    int nx = roundi(x), ny = roundi(y);
                    for (int j = 1, n = Math.Max(Math.Abs(nx - px), Math.Abs(ny - py)); j <= n; j++)
                    {
                        var k = (roundi(px + ((nx - px) * (double)j) / n), roundi(py + ((ny - py) * (double)j) / n));
                        if (!at.ContainsKey(k)) return;
                        if (!crack.ContainsKey(k)) crack[k] = s;
                    }
                    px = nx; py = ny;
                }
            }
            walk(2, 15, -2.2, 3, 0);
            walk(2, 15, 0.3, 2, 0);
            walk(-2, 13, -0.6, 3, 1);
            walk(-2, 13, 2.7, 3, 1);
            walk(3, 11, 1.9, 2, 1);
            walk(2, 15, 1.5, 2, 1);
            var zigList = new List<int>(EW);
            for (var x = -EW / 2; x < EW / 2; x++)
            {
                int mod = (((x + 8) % 3) + 3) % 3;
                int y = ZY + (mod == 0 ? 1 : mod == 1 ? 0 : -1);
                zigList.Add(y);
                if (has(x, y)) crack[(x, y)] = 2;
            }
            zig = zigList.ToArray();
            near = new Dictionary<(int, int), double>[3];
            for (var s = 0; s < 3; s++)
            {
                var pts = new List<(int cx, int cy)>();
                foreach (var kv in crack) if (kv.Value <= s) pts.Add(kv.Key);
                var m = new Dictionary<(int, int), double>(egg.Count);
                foreach (var e in egg)
                {
                    double best = 9;
                    foreach (var (cx, cy) in pts) best = Math.Min(best, hypot(cx - e.x, cy - e.y));
                    m[(e.x, e.y)] = best;
                }
                near[s] = m;
            }
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, G[2], G[1], G[0] } });
            lights = new Lights();
            bits = new Bits(_ => 0);
            pieces = new List<ShellPiece>();
            t = 0; popped = false; crumbled = false; cupA = 0; cupV = 0;
            done = new bool[3];
            CRUMBLE = META.duration - 0.55;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            for (var i = 0; i < WOBBLES.Length; i++)
            {
                double t0 = WOBBLES[i].t0;
                if (!done[i] && t >= t0 + 0.05)
                {
                    done[i] = true;
                    lights.add(i == 1 ? -3 : 2, -14 + i, 8 + i * 2, G[1], 0.25 + i * 0.08, 0.18);
                    for (var j = 0; j < 2 + i * 2; j++) ps.spawn(P.STAR, R.range(-5, 5), -R.range(8, 17), R.range(-20, 20), -R.range(10, 30), R.range(0.25, 0.5), R.pick(new[] { WHITE, G[2] }), R.range(0.6, 1.4));
                    for (var j = 0; j < i + 1; j++) bits.add(new Bit { kind = B.SHARD, x = R.range(-4, 4), y = -R.range(10, 16), vx = R.range(-50, 50), vy = -R.range(40, 90), g = 0.9, drag = 0.5, bounce = 0.3, life = R.range(0.5, 0.8), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1, 1.6), c = C[4] });
                    ps.spawn(P.DUST, R.sign() * R.range(5, 7), -0.5, R.sign() * R.range(8, 18), -R.range(1, 3), R.range(0.15, 0.25), C[5], R.range(0.8, 1.4));
                }
            }
            if (!popped && t >= POP) pop();
            if (popped && t < POP + 0.6 && R.chance(0.35))
                ps.spawn(P.MOTE, R.range(-4, 4), -ZY - 1, R.range(-8, 8), -R.range(40, 80), Math.Min(R.range(0.4, 0.8), META.duration - 0.1 - t), R.pick(new[] { G[2], G[1], WHITE }), 0.7);
            if (popped && !crumbled && t >= CRUMBLE)
            {
                crumbled = true;
                breakUp((x, y) => y < zigAt(x), 4, (cx, _) => (cx * R.range(4, 8), -R.range(40, 80)), () => R.range(0.38, 0.48));
                for (var i = 0; i < 3; i++) ps.spawn(P.DUST, R.range(-6, 6), -1, R.sign() * R.range(10, 25), -R.range(2, 6), R.range(0.15, 0.25), C[5], R.range(1, 1.6));
            }
            if (popped)
            {
                cupV += (-cupA * 90 - cupV * 4) * dt;
                cupA += cupV * dt;
            }
            for (var i = pieces.Count - 1; i >= 0; i--)
            {
                var q = pieces[i];
                if ((q.life -= dt) <= 0) { pieces.RemoveAt(i); continue; }
                if (q.rest) continue;
                q.vy += 900 * dt;
                q.vx -= q.vx * 0.6 * dt;
                q.x += q.vx * dt;
                q.y += q.vy * dt;
                q.a += q.va * dt;
                double g = -q.r * 0.45;
                if (q.y > g && q.vy > 0)
                {
                    q.y = g;
                    if (q.vy > 80) { q.vy *= -0.35; q.vx *= 0.6; q.va *= 0.5; }
                    else { q.rest = true; q.vx = q.vy = 0; }
                }
            }
            bits.update(dt);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            if (!crumbled)
            {
                double sx = popped ? 0 : -angle(t) * 8, k = popped ? 1 - smooth(POP, CRUMBLE, t) * 0.4 : 1;
                for (var y = -1; y <= 1; y++)
                    for (var x = -10; x <= 10; x++)
                    {
                        double dx = (x + 0.5 - sx) / 9.5, dy = (y + 0.5) / 1.8, d = dx * dx + dy * dy;
                        if (d < 1) p.blend(x, y, C[0], 0.5 * k * (1 - d));
                    }
            }
            double g = inner(t);
            if (g > 0.05) p.glow(0, -3, 22, G[0], 0.18 * Math.Min(1.2, g));
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            int st = stage(t);
            double a = popped ? cupA * 0.03 : angle(t), ca = cos(a), sa = sin(a), g = inner(t);
            if (!crumbled)
                p.shade(-12, -EH - 4, 12, 1, (x, y, @out) =>
                {
                    int ux = (int)Math.Floor(x * ca + y * sa), uy = (int)Math.Floor(-(-x * sa + y * ca));
                    bool hasE = at.TryGetValue((ux, uy), out var e);
                    bool inside = hasE && !(popped && uy >= zigAt(ux));
                    if (!inside)
                    {
                        bool n = false;
                        foreach (var (dx, dy) in DIRS4)
                            if (at.ContainsKey((ux + dx, uy + dy)) && !(popped && uy + dy >= zigAt(ux + dx))) { n = true; break; }
                        if (n && !(popped && uy >= zigAt(ux) && uy <= zigAt(ux) + 1)) @out.c = C[0];
                        return 0;
                    }
                    if (popped)
                    {
                        @out.c = uy >= zigAt(ux) - 1 ? (g > 0.9 ? WHITE : g > 0.4 ? G[2] : g > 0.12 ? G[1] : C[4]) : e.c;
                        if (uy >= zigAt(ux) - 1) { @out.k = 0.25 * g; @out.l = G[1]; }
                        return 0;
                    }
                    if (crack.TryGetValue((ux, uy), out var cs) && cs < st)
                    {
                        bool fresh = t - WOBBLES[cs].t0 < 0.17;
                        @out.c = fresh ? WHITE : rand(ux, uy, (int)(t * 20)) < 0.25 + 0.1 * st ? G[1] : G[0];
                        @out.k = 0.14 + 0.06 * st;
                        @out.l = G[1];
                        return 0;
                    }
                    if ((crack.TryGetValue((ux, uy + 1), out var c1) && c1 < st) || (crack.TryGetValue((ux + 1, uy), out var c2) && c2 < st))
                    {
                        @out.c = e.lit > 0.3 ? C[2] : C[1];
                        return 0;
                    }
                    double dn = st > 0 ? near[st - 1][(ux, uy)] : 9, k = Math.Min(1, g * 1.5);
                    int @base = st > 0 && e.c != SPK ? mix(e.c, G[0], 0.05 * st * k) : e.c;
                    @out.c = dn < 1.6 ? mix(@base, G[1], (st >= 2 ? 0.32 : 0.2) * k) : dn < 2.7 && st >= 2 ? mix(@base, G[1], 0.14 * k) : @base;
                    return 0;
                });
            double q = t - POP;
            if (popped && q < 1.2 && !crumbled && g > 0.22)
            {
                double oy = -ZY + 0.5;
                const int rx = 7;
                for (var y = -2; y <= 2; y++)
                    for (var x = -rx; x <= rx; x++)
                    {
                        double d = hypot((x + 0.5) / rx, (y + 0.5) / 2.2);
                        if (d > 1) continue;
                        if (g < 0.6 && d > 0.75) continue;
                        p.px(x, oy + y, g > 1 ? (d < 0.7 ? WHITE : G[2]) : g > 0.6 ? (d < 0.5 ? G[2] : G[1]) : d < 0.45 ? G[1] : G[0]);
                    }
                p.glow(0, oy, 16, G[1], 0.6 * g);
                if (q < 0.65)
                {
                    double rk = q / 0.65, L = 36 * ease.outCubic(clamp(q / 0.1)) * (1 - rk * 0.6);
                    for (var i = 0; i < 7; i++)
                    {
                        double an = -PI / 2 + (i - 3) * 0.24 + 0.05 * sin(t * 6 + i), len = L * (i % 2 != 0 ? 0.65 : 1);
                        int w = i % 2 != 0 ? 1 : 2;
                        double x1 = cos(an) * len, y1 = oy + sin(an) * len;
                        for (var j = 0; j < w; j++)
                            p.line(j * 0.8 - 0.4, oy - 1, x1 + j * 0.8 - 0.4, y1,
                                colorFn((double u) => u < 0.3 ? WHITE : u < 0.65 ? G[2] : G[1]),
                                alphaFn((double u) => (1 - u * u) * (1.1 - rk)));
                        p.glowLine(0, oy, x1, y1, 5, G[1], 0.35 * (1 - rk));
                    }
                }
                if (q < 0.1) p.glow(0, oy - 4, 30, WHITE, 0.6 * (1 - q / 0.1));
                p.glowLine(0, oy, 0, oy - 26, 8, G[1], 0.25 * g);
            }
            if (!popped && g > 0) p.glow(0, -EH * 0.55, 7 + 2 * st, G[1], 0.05 * g);
            foreach (var s in pieces)
            {
                double c2 = cos(s.a), s2 = sin(s.a), f = Math.Min(1, s.life / 0.4);
                int r = (int)Math.Ceiling(s.r);
                bool hot = t - s.born < 0.35;
                for (var py = -r; py <= r; py++)
                    for (var px = -r; px <= r; px++)
                    {
                        int ux = roundi(px * c2 + py * s2), uy = roundi(-px * s2 + py * c2);
                        if (s.map.TryGetValue((ux, uy), out var m) && rand(ux, uy, s.id) < f)
                            p.px(Math.Floor(s.x) + px, Math.Floor(s.y) + py, m.edge ? (hot ? G[2] : C[4]) : m.c);
                    }
                if (hot) p.glow(s.x, s.y, 6, G[1], 0.3);
            }
            bits.draw(p);
            if (popped && q < 0.9) sparkle(p, -3, -ZY - 6, round(4 * (1 - q / 0.9)), WHITE, G[1], 0.4);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
