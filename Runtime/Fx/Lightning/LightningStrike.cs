// The stepped leader, the stroke flicker, the cooling channel and the scorch follow Sprite Fusion's open-source
// lightning (https://www.spritefusion.com/pixel-art-vfx/lightning), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/lightning/lightning-strike.js@252bdc884409f10453f6b2c4a7d39459300a3086
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.LightningLib;

namespace PixelFx.Effects
{
    public sealed class LightningStrike : Effect
    {
        public const string ID = "lightning/lightning-strike";

        private static readonly Meta META = new Meta
        {
            name = "Lightning strike",
            desc = "A targeted strike: a sigil charges on the floor, the scene darkens, a thick bolt slams into it, arcs race out along the cracks it splits, the channel crumbles to a scorch.",
            tags = new[] { "lightning", "electric", "strike", "spell", "target", "impact", "ground", "one-shot" },
            size = new double[] { 240, 264 },
            origin = new double[] { 120, 228 },
            duration = 3,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = VOLT, ["sparks"] = PLASMA, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private const double W = 120, TOP = -224, RX = 28, SY = 0.22, REACH = 52, LEAD0 = 0.48, MEET = -30;
        private const int STEPS = 9;
        private static readonly (double t, double k)[] STROKES = { (0.76, 1), (1.04, 0.8), (1.26, 0.55) };
        private static readonly double[] FLICK = { 1, 0.72, 0.3, 0.95, 0.5, 0.8, 0.22 };
        private static readonly int NIGHT = hex("#04030a"), DUST = hex("#6e6382"), ASH = hex("#5b5566");
        private static readonly int[] STONE = { hex("#655b7a"), hex("#4a4263"), hex("#342d45") };
        private static readonly double S1 = STROKES[0].t;
        private static readonly double[] DAS = { 0, 0.06, 0.12 };
        private static readonly double[][] HEART = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, -1 } };

        private static double level(double a)
        {
            if (a < 0) return 0;
            var i = (int)Math.Floor(a * 30 + 1e-4);
            return i < FLICK.Length ? FLICK[i] : 0;
        }

        private sealed class Crack
        {
            // x, y, distance along the crack from the strike
            public List<double[]> pts;
            public double w;
        }

        // the cracks the strike splits in the floor: Lichtenberg branches lying on the floor's face
        private static List<Crack> cracks(Rng R)
        {
            var output = new List<Crack>();
            void grow(double x, double y, double a, double len, double w, double d, int depth)
            {
                var pts = new List<double[]> { new[] { x, y, d } };
                for (double s = 0; s < len; s += 1.5)
                {
                    a += R.range(-0.32, 0.32);
                    x += cos(a) * 1.5;
                    y = clamp(y + sin(a) * 0.45, 0, 5);
                    d += 1.5;
                    pts.Add(new[] { x, y, d });
                    if (depth < 2 && s > 3 && R.chance(0.09)) grow(x, y, a + R.sign() * R.range(0.5, 1.2), (len - s) * R.range(0.3, 0.6), w * 0.6, d, depth + 1);
                }
                output.Add(new Crack { pts = pts, w = w });
            }
            for (var i = 0; i < 6; i++) grow(R.range(-1, 1), R.range(0, 1), i % 2 != 0 ? R.range(-0.5, 0.7) : Math.PI + R.range(-0.7, 0.5), REACH * R.range(0.55, 1), 1, 0, 0);
            return output;
        }

        // the sigil on the floor: a ring of dashes turning slowly, crosshair ticks, an inner ring and a heart; drawn in
        // from the front, charging brighter; half picks the far (behind) or near part
        private static void sigil(Painter p, double t, int[] C, double k, bool near)
        {
            double reveal = clamp(t / 0.22), spin = t * 0.8, burnt = t > S1 ? t - S1 : -1;
            if (burnt > 0.45) return;
            var a0 = burnt < 0 ? 1 : burnt < 0.07 ? 1 : 1 - (burnt - 0.07) / 0.38;
            var hot = burnt >= 0 && burnt < 0.07;
            bool on(double a) => (sin(a) >= 0) == near;
            double from(double a) => Math.Abs((((a - Math.PI / 2) % TAU) + TAU + Math.PI) % TAU - Math.PI) / Math.PI;
            for (var i = 0; i < 22; i++)
            {
                var a = (i / 22.0) * TAU + spin;
                if (!on(a) || from(a) > reveal) continue;
                foreach (var da in DAS)
                {
                    double x = cos(a + da) * RX, y = sin(a + da) * RX * SY;
                    p.dot(x, y, hot ? WHITE : near ? (k > 0.7 ? C[6] : C[5]) : k > 0.7 ? C[4] : C[3], a0);
                    if (near) p.dot(x, y + 1, hot ? C[6] : C[2], a0);
                }
                if (i % 3 == 0) p.glow(cos(a) * RX, sin(a) * RX * SY, 5, C[4], 0.3 * k * a0);
            }
            for (var j = 0; j < 4; j++)
            {
                var a = spin * -0.5 + (j * TAU) / 4 + Math.PI / 4;
                if (!on(a) || reveal < 1) continue;
                p.line(cos(a) * (RX - 5), sin(a) * (RX - 5) * SY, cos(a) * (RX + 5), sin(a) * (RX + 5) * SY, hot ? WHITE : near ? C[6] : C[4], a0);
            }
            if (t > 0.3)
                for (double a = 0; a < TAU; a += 0.09)
                {
                    if (!on(a)) continue;
                    p.dot(cos(a) * 14, sin(a) * 14 * SY, hot ? WHITE : near ? C[4] : C[2], a0 * clamp((t - 0.3) / 0.12));
                }
            if (near && burnt < 0)
            {
                var pulse = 0.6 + 0.4 * sin(t * (10 + 30 * k));
                p.px(0, 0, k > 0.5 ? WHITE : C[6]);
                foreach (var dd in HEART) p.px(dd[0], dd[1], C[5]);
                p.glow(0, -1, 10 + 10 * k, C[5], 0.3 + 0.4 * k * pulse);
            }
        }

        // keep forks on the canvas and above the floor
        private static Bolt keep(Bolt b)
        {
            var output = new Bolt();
            foreach (var q in b.paths)
            {
                var pts = new List<double[]>();
                foreach (var pt in q.pts)
                {
                    if (Math.Abs(pt[0]) > W - 5 || pt[1] > -3 || pt[1] < TOP + 6) break;
                    pts.Add(pt);
                }
                if (q.w >= 1 || pts.Count > 3) output.paths.Add(new BoltPath { w = q.w, pts = q.w >= 1 ? q.pts : pts });
            }
            return output;
        }

        private static Func<double, double, double[]> drift(double dx) => (x, y) => new[] { x + dx * sin((Math.PI * y) / TOP), y };

        private sealed class Now
        {
            public int i;
            public double st, sk, a, k;
        }

        private int[] C;
        private Rng R;
        private double seed;
        private Particles ps, hot;
        private Lights lights;
        private double X0;
        private Bolt main;
        private Bolt[] bolts;
        private List<double[]> end;
        private List<Crack> tree;
        private double[] gone;
        private double t;
        private int struck;

        private List<double[]> chan(int i) => bolts[i].paths[0].pts;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            seed = o.num("seed");
            R = new Rng(seed);
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = o.colors("sparks") });
            hot = new Particles(new ParticlesOpts { rng = R, ground = floor });
            lights = new Lights();
            X0 = R.range(8, 18) * (R.chance(0.5) ? 1 : -1);
            main = keep(zigzag(R, X0, TOP, 0, -1, 0.17, 0.5));
            var trunk = main.paths[0].pts;
            Bolt only() => new Bolt { paths = new List<BoltPath> { new BoltPath { pts = trunk, w = 1 } } };
            bolts = new[] { main, bend(only(), drift(1.5)), bend(only(), drift(3)) };
            end = chan(STROKES.Length - 1);
            tree = cracks(R);
            // the spent channel breaks up from the top down, each piece at its own moment
            var lastT = STROKES[STROKES.Length - 1].t;
            gone = new double[end.Count];
            for (var i = 0; i < end.Count; i++) gone[i] = lastT + 0.25 + 0.75 * (0.55 * rand(seed, i, 5) + 0.45 * (1 - end[i][1] / TOP));
            t = 0;
            struck = -1;
        }

        private Now now()
        {
            for (var i = STROKES.Length - 1; i >= 0; i--)
                if (t >= STROKES[i].t) return new Now { i = i, st = STROKES[i].t, sk = STROKES[i].k, a = t - STROKES[i].t, k = level(t - STROKES[i].t) * STROKES[i].k };
            return null;
        }

        private double charge() => pow(clamp(t / S1), 1.5);

        private double heatAt()
        {
            if (struck < 0) return 0;
            var m = double.NegativeInfinity;
            for (var i = 0; i <= struck; i++) m = Math.Max(m, STROKES[i].k * pow(clamp(1 - (t - STROKES[i].t) / 1.6), 1.4));
            return m;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            for (var i = 0; i < STROKES.Length; i++)
            {
                var s = STROKES[i];
                if (struck >= i || t < s.t) continue;
                struck = i;
                var k = s.k;
                lights.add(0, -50, 120, C[4], 0.55 * k, 0.4);
                lights.add(0, -3, 24, WHITE, 0.5 * k, 0.1);
                for (var j = 0; j < round(44 * k); j++)
                {
                    double a = -Math.PI / 2 + R.range(-1.3, 1.3), sp = R.range(110, 320) * (0.65 + 0.35 * k);
                    ps.spawn(P.SPARK, R.range(-1.5, 1.5), -2, cos(a) * sp, sin(a) * sp, R.range(0.2, 0.55));
                }
                for (var j = 0; j < round(12 * k); j++)
                {
                    double a = -Math.PI / 2 + R.range(-1.2, 1.2), sp = R.range(70, 220);
                    hot.spawn(P.SPARK, R.range(-2, 2), -1, cos(a) * sp, sin(a) * sp, R.range(0.5, 1));
                }
                for (var j = 0; j < round(5 * k); j++) hot.spawn(P.EMBER, R.range(-4, 4), -2, R.range(-25, 25), -R.range(30, 80), R.range(0.8, 1.5));
                for (var j = 0; j < round(18 * k); j++)
                {
                    double a = -Math.PI / 2 + R.range(-1.1, 1.1), sp = R.range(50, 190);
                    ps.spawn(P.GRIT, R.range(-3, 3), -1, cos(a) * sp, sin(a) * sp, R.range(1, 1.5), R.pick(STONE), R.chance(0.35) ? 2 : 1);
                }
                for (var j = 0; j < 8; j++) ps.spawn(P.DUST, R.range(-3, 3), -1, R.sign() * R.range(30, 110), -R.range(4, 24), R.range(0.4, 0.8), DUST, R.range(1.5, 3));
                for (var j = 0; j < round(4 * k); j++) ps.spawn(P.SMOKE, R.range(-8, 8), -4, R.range(-10, 10), -R.range(10, 25), R.range(1.1, 1.6), mix(ASH, C[2], 0.3), R.range(3, 6), R.range(0.05, 0.25));
            }
            if (struck >= 0 && t < 1.7 && R.chance(6 * dt)) ps.spawn(P.SMOKE, R.range(-8, 8), -2, R.range(-4, 4), -R.range(9, 17), R.range(1, 1.3), 0, R.range(2, 3.5));
            for (var i = 0; i < gone.Length - 1; i++)
                if (gone[i] <= t && gone[i] > t - dt && rand(seed, i, 6) < 0.5)
                {
                    double x = end[i][0], y = end[i][1];
                    ps.spawn(P.MOTE, x, y, R.range(-8, 8), R.range(6, 22), R.range(0.4, 0.8), R.chance(0.5) ? C[5] : C[4], R.range(0.5, 0.9));
                }
            ps.update(dt);
            hot.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            // the scene darkens a beat before the strike: a soft veil, deepest round the bolt's path, gone at the flash
            var dark = 0.5 * smooth(0.46, 0.66, t) * (1 - smooth(S1 - 0.01, S1 + 0.02, t));
            if (dark > 0.01)
                for (var y = -228; y < 36; y++)
                    for (var x = -W; x < W; x++)
                    {
                        double d = hypot(x / W, (y + 96) / 132.0), a = dark * (1 - smooth(0.55, 1, d));
                        if (a > 0.01) p.blend(x + 0.5, y + 0.5, NIGHT, a);
                    }
            sigil(p, t, C, charge(), false);
            // the cracks: arcs race out along them white, they glow with heat, cool to soot and fade
            if (struck >= 0)
            {
                var s = now();
                double front = REACH * ease.outCubic(clamp((t - S1) / 0.35)), T0 = heatAt(), fade = 1 - smooth(2.3, 2.95, t);
                var elec = s.a < 0.14 ? s.sk * (1 - s.a / 0.14) : 0;
                foreach (var br in tree)
                    foreach (var pt in br.pts)
                    {
                        double x = pt[0], y = pt[1], d = pt[2];
                        if (d > front) break;
                        double q = d / REACH, n = rand(round(x * 2), round(y * 2), 9);
                        var fresh = d > front - 6 && front < REACH;
                        var T = T0 * (1.15 - q) * (br.w < 1 ? 0.8 : 1) - n * 0.25;
                        int c;
                        if (fresh || (elec > 0.3 && n < 0.85)) c = q < 0.5 ? WHITE : C[6];
                        else
                        {
                            var hc = heat(T);
                            c = hc != 0 ? hc : SOOT2;
                        }
                        p.dot(x, y + 1, SOOT, fade);
                        p.dot(x, y, c, fade);
                        if (br.w >= 1 && d < 9) p.dot(x, y + 2, SOOT, fade);
                        if ((fresh || elec > 0.3) && ((int)round(d) & 3) == 0) p.glow(x, y, 7, C[5], 0.4);
                        else if (T > 0.2 && ((int)round(d) & 3) == 0) p.glow(x, y, 5, c, 0.2 * T);
                    }
                scorch(p, 0, 0, 12, T0, fade);
                if (T0 > 0) p.glow(0, -2, 34, heat(0.55), 0.3 * T0);
            }
            ps.draw(p, "back");
            hot.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var s = now();
            var f = (int)Math.Floor(t * 30 + 1e-4);
            var k = charge();
            sigil(p, t, C, k, true);
            // static rising off the charging sigil, more and more of it
            if (t > 0.15 && t < S1)
            {
                var r = rng(seed, 61, f);
                for (var i = 0; i < round(1 + 4 * k); i++)
                {
                    double a = r.range(0, TAU), x = cos(a) * RX, y = sin(a) * RX * SY;
                    crackle(p, zigzag(r, x, y, x + r.range(-2.5, 2.5), y - r.range(4, 9) * (0.6 + k), 0.45, 0.3), 0.45 + 0.4 * k, C, 0.3);
                }
                p.glow(0, -2, 36, C[4], 0.12 + 0.3 * k);
            }
            // the stepped leader feels down from above; a streamer climbs out of the sigil to meet it
            if (t >= LEAD0 && t < S1)
            {
                var u = clamp((t - LEAD0) / (S1 - LEAD0));
                var st = Math.Min(STEPS, (int)Math.Floor(u * STEPS) + 1);
                var fresh = 1 - ((u * STEPS) % 1);
                double reach = TOP + (MEET - TOP) * pow(st / (double)STEPS, 1.2), prev = TOP + (MEET - TOP) * pow((st - 1) / (double)STEPS, 1.2);
                foreach (var q in main.paths)
                {
                    var tk = q.w >= 1;
                    for (var i = 0; i < q.pts.Count - 1; i++)
                    {
                        double ax = q.pts[i][0], ay = q.pts[i][1], bx = q.pts[i + 1][0], by = q.pts[i + 1][1];
                        if (by > reach)
                        {
                            if (ay <= reach && i > 0)
                            {
                                p.px(ax, ay, WHITE);
                                p.glow(ax, ay, 7, C[5], 0.5 * fresh + 0.15);
                            }
                            break;
                        }
                        var young = by > prev;
                        p.line(ax, ay, bx, by, young ? (fresh > 0.4 ? (tk ? C[6] : C[5]) : C[4]) : tk ? C[3] : C[2]);
                        if (i % 4 == 0 && ay > TOP + 14) p.glow(ax, ay, young ? 8 : 5, C[4], young ? 0.3 * fresh + 0.1 : 0.12);
                    }
                }
                if (t > 0.62)
                {
                    var h = -MEET * ease.outQuad((t - 0.62) / (S1 - 0.62));
                    var r = rng(seed, 77, f);
                    var b = zigzag(r, 0, -1, r.range(-2, 2), -Math.Max(3, h), 0.3, 0.3);
                    var tp = b.paths[0].pts;
                    var tip = tp[tp.Count - 1];
                    crackle(p, b, 0.85, C, 0.45);
                    p.px(tip[0], tip[1], WHITE);
                    p.glow(tip[0], tip[1], 9, C[5], 0.5);
                }
            }
            // the strokes, the dart that runs down the channel before each flicker, the channel cooling and crumbling
            var next = -1;
            for (var i = 0; i < STROKES.Length; i++)
                if (STROKES[i].t > t)
                {
                    next = i;
                    break;
                }
            if (next > 0 && t > STROKES[next].t - 0.06)
            {
                var tr = chan(next);
                var u = (t - (STROKES[next].t - 0.06)) / 0.06;
                var i1 = (int)Math.Floor(u * tr.Count);
                trace(p, tr, C[3], 1);
                trace(p, tr, C[6], 1, i1 - 18, i1);
                for (var i = Math.Max(0, i1 - 18); i < Math.Min(tr.Count, i1); i += 4)
                    if (tr[i][1] > TOP + 14) p.glow(tr[i][0], tr[i][1], 9, C[4], 0.35);
            }
            else if (s != null && s.k > 0)
            {
                var hero = s.i == 0 && s.a < 1 / 30.0;
                stroke(p, bolts[s.i], s.k, C, s.i == 0 ? 1.5 : 1.2, new StrokeOpts { hero = hero, core = s.k > 0.6 ? (hero ? 1.2 : 0.8) : 0, minY = TOP + 14 });
                var r = 4.5 * s.k;
                p.circle(0, -1, r + 1.5, C[2]);
                p.circle(0, -1, r + 0.5, C[5]);
                p.circle(0, -1, r * 0.65, WHITE);
                if (s.a < 0.07) sparkle(p, 0, -2, round(12 * s.k * (1 - s.a / 0.07)), C[6], C[4], 0.25);
                p.glow(0, -16, 96, C[3], 0.42 * s.k);
                p.glow(0, -3, 22, C[5], 0.3 * s.k);
                if (hero) p.glow(X0 * 0.5, -110, 170, C[3], 0.3);
            }
            else if (s != null)
            {
                var lastT = STROKES[STROKES.Length - 1].t;
                var crumble = s.i == STROKES.Length - 1;
                var cool = clamp((s.a - 0.23) / 0.45);
                var tr = chan(s.i);
                for (var i = 0; i < tr.Count - 1; i++)
                {
                    if (crumble && t >= gone[i]) continue;
                    var h = crumble ? 1 - clamp((t - lastT - 0.23) / (gone[i] - lastT - 0.23)) : 1 - cool;
                    p.line(tr[i][0], tr[i][1], tr[i + 1][0], tr[i + 1][1], h > 0.7 ? C[5] : h > 0.4 ? C[4] : h > 0.15 ? C[3] : C[2]);
                    if (i % 6 == 0 && h > 0.3 && tr[i][1] > TOP + 14) p.glow(tr[i][0], tr[i][1], 6, C[4], 0.15 * h);
                }
            }
            // arcs crawl out along the cracks as they split, and again with every flicker
            if (s != null && s.a < 0.4)
            {
                var r = rng(seed, 91, f);
                var run = s.i == 0 ? REACH * ease.outCubic(clamp(s.a / 0.35)) : REACH * clamp(s.a / 0.22);
                foreach (var br in tree)
                {
                    if (br.w < 1 || r.next() < 0.3) continue;
                    var i1 = br.pts.FindIndex(pt => pt[2] > run);
                    var j1 = i1 < 0 ? br.pts.Count : i1;
                    var j0 = Math.Max(0, j1 - r.Int(7, 13));
                    var pts = new List<double[]>();
                    for (var j = j0; j < j1; j++) pts.Add(new[] { br.pts[j][0] + r.range(-0.6, 0.6), br.pts[j][1] - 1.5 - r.range(0, 2.5) });
                    if (pts.Count > 1) crackle(p, new Bolt { paths = new List<BoltPath> { new BoltPath { pts = pts, w = 1 } } }, 0.9 * (1 - s.a / 0.4) + 0.1, C, 0.35);
                }
            }
            ps.draw(p, "front");
            hot.draw(p, "front");
            lights.draw(p);
        }
    }
}
