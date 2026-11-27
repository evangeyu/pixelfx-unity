// port-of: src/fx/shadow/hex-sigil.js@8452c54739a41e7dce5a253dc6932391b65fde2c
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class HexSigil : Effect
    {
        public const string ID = "shadow/hex-sigil";

        private static readonly Meta META = new Meta
        {
            name = "Hex sigil",
            desc = "A burning pen traces a cursed sigil in the air, its glyphs pop in one by one, then it flares white and crumbles into falling embers.",
            tags = new[] { "shadow", "hex", "sigil", "rune", "curse", "magic", "circle", "one-shot" },
            size = new double[] { 168, 128 },
            origin = new double[] { 84, 112 },
            duration = 4.2,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = ShadowLib.VOID, ["seed"] = 7.0 },
        };

        public override Meta meta => META;

        private const double CY = -50, RO = 28, RI = 22, RC = 6, GLYPH = 1.62, FLARE = 2.6, BREAK = 2.74;

        private struct Pt
        {
            public double x, y, t;
        }

        private sealed class Glyph
        {
            public double x, y, t;
            public List<(int ax, int ay, int bx, int by)> segs;
            public bool popped;
        }

        private sealed class LightPulse
        {
            public double x, y, r, k, life, max;
        }

        private static (List<Pt> pts, double end) strokes()
        {
            var paths = new List<List<(double x, double y)>>();
            List<(double, double)> circle(double r, double a0, int n = 0)
            {
                int cnt = n != 0 ? n : (int)Math.Ceiling(r * TAU);
                var list = new List<(double, double)>(cnt + 1);
                for (var i = 0; i <= cnt; i++)
                {
                    double a = a0 + ((double)i / cnt) * TAU;
                    list.Add((cos(a) * r, CY + sin(a) * r));
                }
                return list;
            }
            paths.Add(circle(RO, -PI / 2));
            var star = new List<(double, double)>(8);
            for (var i = 0; i <= 7; i++)
            {
                double a = -PI / 2 + ((i * 3) % 7) * (TAU / 7);
                star.Add((cos(a) * RI, CY + sin(a) * RI));
            }
            paths.Add(star);
            paths.Add(circle(RI, -PI / 2));
            paths.Add(circle(RC, PI / 2));
            paths.Add(new List<(double, double)> { (0, CY - 3.5), (2, CY), (0, CY + 3.5), (-2, CY), (0, CY - 3.5) });
            var pts = new List<Pt>();
            double[] speeds = { 420, 700, 550, 380, 300 };
            double t = 0.12;
            for (var k = 0; k < paths.Count; k++)
            {
                var path = paths[k];
                for (var i = 1; i < path.Count; i++)
                {
                    var (x0, y0) = path[i - 1];
                    var (x1, y1) = path[i];
                    double L = hypot(x1 - x0, y1 - y0);
                    for (double d = 0; d < L; d += 0.5)
                        pts.Add(new Pt { x = x0 + ((x1 - x0) * d) / L, y = y0 + ((y1 - y0) * d) / L, t = t + d / speeds[k] });
                    t += L / speeds[k];
                }
                t += 0.04;
            }
            return (pts, t);
        }

        private static List<Glyph> makeGlyphs(double seed)
        {
            var list = new List<Glyph>(7);
            for (var i = 0; i < 7; i++)
            {
                var r = rng(seed, i, 31);
                var segs = new List<(int, int, int, int)> { (1, 0, 1, 2) };
                for (var k = 0; k < 2 + (r.next() < 0.5 ? 1 : 0); k++)
                {
                    int ax = r.Int(0, 2), ay = r.Int(0, 2);
                    int bx = Math.Max(0, Math.Min(2, ax + r.Int(-1, 1)));
                    int by = Math.Max(0, Math.Min(2, ay + r.Int(-1, 1)));
                    if (ax != bx || ay != by) segs.Add((ax, ay, bx, by));
                }
                double ang = -PI / 2 + (i * TAU) / 7 + PI / 7, rr = (RO + RI) / 2;
                list.Add(new Glyph { x = cos(ang) * rr, y = CY + sin(ang) * rr, segs = segs, t = GLYPH + i * 0.07 });
            }
            return list;
        }

        private int[] C;
        private Rng R;
        private List<Pt> Spts;
        private double Send;
        private List<Glyph> G;
        private Particles ps, embers;
        private Puffs puffs;
        private Bits bits;
        private List<LightPulse> lights;
        private double t;
        private int pi;
        private bool flared, broke;

        private Pt pen() => Spts[Math.Min(Spts.Count - 1, pi)];

        public override void create(Opts o)
        {
            double seed = o.num("seed");
            C = fit(o.colors("palette"), 8);
            R = new Rng(seed);
            Func<double, double> floor = _ => 0;
            (Spts, Send) = strokes();
            G = makeGlyphs(seed);
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { WHITE, C[7], C[6], C[5] } });
            embers = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[4] } });
            puffs = new Puffs(new PuffsOpts
            {
                rng = R,
                flame = new[] { WHITE, C[7], C[6], C[5], C[4], C[3], C[2], C[1], C[0] },
                soot = new[] { mix(C[3], C[2], 0.5), mix(C[2], C[1], 0.5) },
                cap = mix(C[4], C[2], 0.5),
                rim = new[] { C[6], C[5], C[4] },
                floor = floor,
            });
            bits = new Bits(floor);
            lights = new List<LightPulse>();
            t = 0; pi = 0; flared = false; broke = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            while (pi < Spts.Count - 1 && Spts[pi + 1].t <= t) pi++;
            if (t > 0.12 && t < Send)
            {
                var q = pen();
                if (R.chance(dt * 70)) ps.spawn(P.SPARK, q.x, q.y, R.range(-70, 70), R.range(-100, 20), R.range(0.12, 0.35));
                if (R.chance(dt * 10)) embers.spawn(P.EMBER, q.x, q.y, R.range(-12, 12), R.range(5, 25), R.range(0.5, 0.9));
            }
            if (t > 0.2 && t < FLARE - 0.05 && R.chance(dt * (8 + 14 * smooth(0.2, FLARE, t))))
            {
                double a = R.range(0, TAU), D0 = R.range(40, 60), T = R.range(0.22, 0.32), v = (D0 * 3) / (exp(3 * T) - 1);
                ps.spawn(P.STREAK, cos(a) * D0, CY + sin(a) * D0, -cos(a) * v, -sin(a) * v, T, R.chance(0.5) ? C[7] : C[6]);
            }
            for (var gi = 0; gi < G.Count; gi++)
            {
                var g = G[gi];
                if (!g.popped && t >= g.t)
                {
                    g.popped = true;
                    lights.Add(new LightPulse { x = g.x, y = g.y, r = 14, k = 0.7, life = 0.2, max = 0.2 });
                    for (var i = 0; i < 4; i++) ps.spawn(P.SPARK, g.x, g.y, R.range(-60, 60), R.range(-70, 20), R.range(0.1, 0.25));
                }
            }
            if (t >= FLARE && !flared)
            {
                flared = true;
                lights.Add(new LightPulse { x = 0, y = CY, r = 96, k = 1.4, life = 0.45, max = 0.45 });
                lights.Add(new LightPulse { x = 0, y = CY, r = 44, k = 1, life = 0.14, max = 0.14 });
                for (var i = 0; i < 24; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(60, 130);
                    ps.spawn(P.SPARK, cos(a) * 13, CY + sin(a) * 13, cos(a) * sp, sin(a) * sp - 30, R.range(0.2, 0.45));
                }
            }
            if (t >= BREAK && !broke)
            {
                broke = true;
                for (var i = 0; i < Spts.Count - 1; i += 7)
                {
                    var q = Spts[i];
                    var n = Spts[i + 1];
                    double a = Math.Atan2(n.y - q.y, n.x - q.x);
                    bits.add(new Bit { kind = B.SHARD, x = q.x, y = q.y, vx = R.range(-8, 8), vy = R.range(-12, 6), g = R.range(0.22, 0.45), drag = 0.6, bounce = 0.25, life = R.range(0.8, 1.2), a = a, va = R.range(-3, 3), s = R.range(2.5, 3.5), c = R.pick(new[] { C[7], C[6], C[6], C[5] }) });
                    if (i % 27 == 0) embers.spawn(P.EMBER, q.x, q.y, R.range(-10, 10), -R.range(10, 40), R.range(0.6, 1.1));
                }
                foreach (var g in G) puffs.spawn(PK.SOOT, g.x, g.y, R.range(-6, 6), -R.range(8, 18), R.range(0.7, 1.1), R.range(3, 5));
                for (var i = 0; i < 8; i++) puffs.spawn(PK.SOOT, R.range(-20, 20), CY + R.range(-20, 20), R.range(-8, 8), -R.range(6, 16), R.range(0.8, 1.2), R.range(3, 6), R.range(0, 0.15));
            }
            for (var i = lights.Count - 1; i >= 0; i--) if ((lights[i].life -= dt) <= 0) lights.RemoveAt(i);
            bits.update(dt);
            ps.update(dt);
            embers.update(dt);
            puffs.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            puffs.draw(p, PK.SOOT, new PuffLight { x = 0, y = CY, k = broke ? 0.3 : 0, reach = 50 });
            double k = t < BREAK ? smooth(0.1, 0.6, t) : 1 - smooth(BREAK, BREAK + 0.6, t);
            if (k > 0) p.glow(0, CY, 52, C[4], 0.3 * k);
        }

        public override void draw(Painter p, double _, Opts o)
        {
            if (!broke)
            {
                double hold = t > Send ? 0.5 + 0.5 * sin((t - Send) * 9) : 0;
                bool white = t >= FLARE;
                for (var i = 0; i < Spts.Count; i++)
                {
                    var q = Spts[i];
                    if (q.t > t) break;
                    double age = t - q.t;
                    p.px(q.x, q.y, white ? WHITE : age < 0.05 ? WHITE : age < 0.15 ? C[7] : age < 0.35 ? C[6] : hold > 0.75 ? C[6] : C[5]);
                }
                if (white)
                    for (var i = 0; i < Spts.Count; i++)
                    {
                        var q = Spts[i];
                        if ((int)(q.x * 2) % 3 == 0) p.light(q.x, q.y, C[6], 0.5);
                    }
                foreach (var g in G)
                {
                    if (t < g.t) continue;
                    double age = t - g.t;
                    int col = white || age < 0.06 ? WHITE : age < 0.2 ? C[7] : hold > 0.75 ? C[7] : C[6];
                    foreach (var (ax, ay, bx, by) in g.segs)
                        p.line(g.x - 2 + ax * 2, g.y - 2 + ay * 2, g.x - 2 + bx * 2, g.y - 2 + by * 2, col);
                    if (age < 0.18) ShadowLib.ringFast(p, g.x, g.y, 2 + 4 * (age / 0.18), 1, age < 0.09 ? C[7] : C[5]);
                    p.glow(g.x, g.y, 6, C[5], 0.25);
                }
                if (t > 0.12 && t < Send + 0.05)
                {
                    var q = pen();
                    sparkle(p, q.x, q.y, 3 + sin(t * 60), C[7], C[6], 0.6);
                    p.glow(q.x, q.y, 16, C[6], 0.55);
                }
            }
            double fu = (t - FLARE) / 0.35, bu = (t - FLARE) / 0.22;
            if (bu > 0 && bu < 1) sparkle(p, 0, CY, 18 * (1 - bu), C[7], C[5], 0.9 * (1 - bu));
            if (fu > 0 && fu < 1) ShadowLib.ringFast(p, 0, CY, RO + 3 + 12 * ease.outCubic(fu), Math.Max(1, 3 * (1 - fu)), fu < 0.4 ? WHITE : fu < 0.7 ? C[6] : C[4]);
            bits.draw(p);
            puffs.draw(p, PK.FLAME);
            ps.draw(p);
            embers.draw(p);
            foreach (var l in lights)
            {
                double q = l.life / l.max;
                p.glow(l.x, l.y, l.r * (0.6 + 0.4 * q), l.k > 1 ? C[5] : C[6], l.k * q * q);
            }
        }
    }
}
