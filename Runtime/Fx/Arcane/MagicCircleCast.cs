// The column of light (banded across, strands wandering in it, pulses and halos climbing it, stars thrown off,
// rings shocking out across the floor) is adapted from Sprite Fusion's open-source holy light
// (https://www.spritefusion.com/pixel-art-vfx/holy-light), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/magic-circle-cast.js@c95d98a086eae877fb894717d3c2931d8bcf7e58
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ArcaneLib;

namespace PixelFx.Effects
{
    public sealed class MagicCircleCast : Effect
    {
        public const string ID = "arcane/magic-circle-cast";

        private static readonly Meta META = new Meta
        {
            name = "Magic circle cast",
            desc = "A circle draws itself on the floor, runes ignite one by one, it flashes, and a column of light fires up and breaks apart into glints.",
            tags = new[] { "arcane", "magic", "circle", "rune", "cast", "column", "summon", "ground", "one-shot" },
            size = new double[] { 200, 220 },
            origin = new double[] { 100, 192 },
            duration = END,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = PAL.arcane, ["seed"] = 6.0 },
        };

        public override Meta meta => META;

        // the circle on the floor (plane px; the floor squashes depth by SY), the column, the beats
        private const double R = 40, R2 = 35, RI = 24, RR = 30, SY = 0.3, TOP = 192, W = 11;
        private const int NRUNE = 8;
        private static readonly double[] PEN = { 0.04, 0.42 }, PEN2 = { 0.1, 0.48 }, INNER = { 0.3, 0.6 }, STAR = { 0.52, 0.88 }, RUNES = { 0.9, 1.3 };
        private const double FLASH = 1.52, BREAK = 2.42, GONE = 3.45, END = 3.9;

        private static double fromFront(double g) => Math.Abs(Math.Atan2(sin(g - Math.PI / 2), cos(g - Math.PI / 2)));
        // when the pens pass angle g: the outer rings are drawn from the front round both sides to the back, the inner
        // ring from the back all the way round
        private static double outerAt(double g, double[] w) => w[0] + (fromFront(g) / Math.PI) * (w[1] - w[0]);
        private static double innerAt(double g) => INNER[0] + (wrap(g + Math.PI / 2, TAU) / TAU) * (INNER[1] - INNER[0]);
        private static double runeAngle(int k) => -Math.PI / 2 + ((k + 0.5) * TAU) / NRUNE;
        private static double runeLit(int k) => RUNES[0] + (k * (RUNES[1] - RUNES[0])) / (NRUNE - 1);
        private static double runeOut(int k) => BREAK + 0.2 + k * 0.08;

        // how bright the drawn circle burns: settled while it's drawn, swelling as the runes light, white at the flash
        private static double level(double t)
        {
            if (t < RUNES[0]) return 0.55;
            if (t < FLASH) return 0.55 + 0.4 * smooth(RUNES[0], FLASH, t);
            if (t < FLASH + 0.07) return 1.2;
            if (t < BREAK) return 0.92;
            return 0.92 * (1 - smooth(BREAK, GONE, t));
        }

        private sealed class Strand
        {
            public double o, w, f;
        }

        private sealed class Edge
        {
            public double[] p0, p1;
            public double t0, dur;
        }

        private int[] C, COL, bandRamp, pick0, pick1, pick2, pick3;
        private double[] rPick;
        private double S;
        private Rng Rg;
        private Particles ps;
        private Lights lights;
        private Strand[] strands;
        private List<Edge> edges;
        private double t;
        private bool flashed, broke;
        private bool[] out_;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            S = o.num("seed");
            Rg = new Rng(S);
            ps = new Particles(new ParticlesOpts { rng = Rg, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            COL = new[] { WHITE, C[6], C[5], C[4], C[3] };
            bandRamp = new[] { C[3], C[5], C[6], WHITE };
            pick0 = new[] { WHITE, C[6], C[5] };
            pick1 = new[] { WHITE, C[6], C[6], C[5] };
            pick2 = new[] { WHITE, C[6] };
            pick3 = new[] { WHITE, WHITE, C[6], C[5] };
            rPick = new[] { R, R2, RI };
            strands = new Strand[9];
            for (var i = 0; i < 9; i++)
                strands[i] = new Strand { o = Rg.range(-0.85, 0.85), w = Rg.range(0.04, 0.1), f = Rg.range(1, 3) };
            // the hexagram: two triangles inside the inner ring, each drawn edge by edge
            double[][] tri(double a0)
            {
                var pts = new double[3][];
                for (var k = 0; k < 3; k++)
                {
                    var a = a0 + (k * TAU) / 3;
                    pts[k] = new[] { cos(a) * RI, sin(a) * RI };
                }
                return pts;
            }
            var A = tri(-Math.PI / 2);
            var Bt = tri(Math.PI / 2);
            edges = new List<Edge>(6);
            for (var k = 0; k < 3; k++)
            {
                edges.Add(new Edge { p0 = A[k], p1 = A[(k + 1) % 3], t0 = STAR[0] + (k * (STAR[1] - STAR[0])) / 3, dur = (STAR[1] - STAR[0]) / 3 });
                edges.Add(new Edge { p0 = Bt[k], p1 = Bt[(k + 1) % 3], t0 = STAR[0] + (k * (STAR[1] - STAR[0])) / 3, dur = (STAR[1] - STAR[0]) / 3 });
            }
            t = 0;
            flashed = false;
            broke = false;
            out_ = new bool[NRUNE];
        }

        private int lineCol(double lvl, double age) => age < 0.05 ? WHITE : age < 0.16 ? C[6] : lvl > 1 ? WHITE : lvl > 0.8 ? C[6] : lvl > 0.45 ? C[5] : lvl > 0.28 ? C[4] : C[3];
        private static double lineA(double lvl) => clamp(lvl / 0.3);

        // a straight line on the floor plane, drawn by a pen from p0 to p1 over [t0, t0 + dur]; only the far (v < 0) or near part
        private void planeLine(Painter p, double[] p0, double[] p1, double t0, double dur, double lvl, bool far)
        {
            var s = clamp((t - t0) / dur);
            if (s <= 0) return;
            double u0 = 0, u1 = s, v0 = p0[1], v1 = p1[1];
            if ((v0 < 0) != (v1 < 0))
            {
                var uc = v0 / (v0 - v1);
                if ((v0 < 0) == far) u1 = Math.Min(u1, uc);
                else u0 = uc;
            }
            else if ((v0 < 0) != far) return;
            if (u1 <= u0) return;
            double xa = p0[0] + (p1[0] - p0[0]) * u0, ya = (v0 + (v1 - v0) * u0) * SY;
            double xb = p0[0] + (p1[0] - p0[0]) * u1, yb = (v0 + (v1 - v0) * u1) * SY;
            p.line(xa, ya, xb, yb, colorFn(q => lineCol(lvl, t - (t0 + (u0 + (u1 - u0) * q) * dur))), lineA(lvl));
        }

        private void circle(Painter p, bool far)
        {
            if (t >= GONE) return;
            double lvl = level(t), a = lineA(lvl);
            Func<double, bool> keep = far ? g => sin(g) < 0 : g => sin(g) >= 0;
            void ring(double r, Func<double, double> when, Func<double, bool> chase) =>
                floorRing(p, 0, 0, r, SY, colorFn(g => chase != null && chase(g) ? WHITE : lineCol(lvl, t - when(g))), alphaFn(g => t < when(g) ? 0 : a), keep);
            // from the moment the runes start to light, two sparks of light chase round the outer ring, faster and faster
            var hasRun = t > RUNES[0] && t < BREAK;
            var run = hasRun ? (t - RUNES[0]) * 5 + pow(t - RUNES[0], 2) * 4 : 0;
            Func<double, bool> chaseFn = !hasRun ? (Func<double, bool>)null : g =>
                Math.Abs(Math.Atan2(sin(g - run), cos(g - run))) < 0.22 ||
                Math.Abs(Math.Atan2(sin(g - run - Math.PI), cos(g - run - Math.PI))) < 0.22;
            ring(R, g => outerAt(g, PEN), chaseFn);
            ring(R2, g => outerAt(g, PEN2), null);
            ring(RI, innerAt, null);
            // ticks across the band between the two outer rings
            for (var j = 0; j < 32; j++)
            {
                var g = ((j + 0.5) * TAU) / 32;
                if (sin(g) < 0 != far) continue;
                var when = outerAt(g, PEN2) + 0.03;
                if (t < when) continue;
                p.line(cos(g) * R2, sin(g) * R2 * SY, cos(g) * R, sin(g) * R * SY, lineCol(lvl, t - when), a * (j % 2 != 0 ? 0.6 : 1));
            }
            foreach (var e in edges) planeLine(p, e.p0, e.p1, e.t0, e.dur, lvl, far);
        }

        // the runes stand on the circle; dim when the inner pen passes, lit one by one, out one by one
        private void runes(Painter p, bool far)
        {
            for (var k = 0; k < NRUNE; k++)
            {
                var g = runeAngle(k);
                if (sin(g) < 0 != far) continue;
                double x = cos(g) * RR, y0 = sin(g) * RR * SY, lit = t - runeLit(k), gone = clamp((t - runeOut(k)) / 0.25);
                if (t < innerAt(g) || gone >= 1) continue;
                if (lit < 0)
                {
                    glyph(p, k, x, y0 - 1, C[3]);
                    continue;
                }
                double rise = 3 * ease.outBack(clamp(lit / 0.2), 2.4), bob = lit > 0.2 ? sin(t * 5 + k) * 0.5 : 0, y = y0 - 1 - rise + bob;
                var hot = lit < 0.07 || (t > FLASH && t < FLASH + 0.07);
                var lvl = level(t);
                glyph(p, k, x, y, hot ? WHITE : lvl > 0.8 ? WHITE : C[6], 1 - gone, hot ? C[6] : C[4]);
                if (lit < 0.1) sparkle(p, x, y - 2, 4 * (1 - lit / 0.1) + 1, C[6], C[5], 0.5);
                p.glow(x, y - 2, 8, C[5], (0.3 + 0.3 * lvl) * (1 - gone));
                p.glow(x, y0, 6, C[4], 0.2 * (1 - gone));
            }
        }

        // the column of light: the thread that climbs first, then the beam that fires up, holds and breaks apart
        private void column(Painter p)
        {
            if (t < FLASH - 0.22 || t > BREAK + 0.6) return;
            if (t < FLASH)
            {
                double a = smooth(FLASH - 0.22, FLASH - 0.04, t), top0 = -(TOP - 10) * ease.outCubic(a);
                for (double y = -1; y >= top0; y--) p.dot(0, y, y > top0 + 6 ? C[6] : WHITE, a * (0.35 + 0.65 * (1 + y / TOP)));
                p.glow(0, top0, 9, C[6], 0.5 * a);
                p.glow(0, -6, 24, C[5], 0.4 * a);
                return;
            }
            double u = t - FLASH, brk = clamp((t - BREAK) / 0.45), top = -TOP * ease.outExpo(clamp(u / 0.09));
            var w = t < BREAK ? W * (1 + 0.38 * exp(-u * 9)) : W * (1 - ease.outCubic(brk) * 0.85);
            var fade = 1 - smooth(BREAK + 0.25, BREAK + 0.55, t);
            var white = u < 0.067;
            if (fade <= 0) return;
            for (var y = 3; y >= Math.Ceiling(top); y--)
            {
                var h = -y;
                double ww = w * (1 + 0.5 * exp(-Math.Max(0, h) / 6.0));
                var pulse = fract(h * 0.022 - u * 2.6) < 0.07 ? 1 : 0;
                for (var x = (int)Math.Floor(-ww * 1.3); x <= Math.Ceiling(ww * 1.3); x++)
                {
                    var q = Math.Abs(x + 0.5) / ww;
                    // as it breaks, holes open and grow and drift upward until only shards are left
                    if (brk > 0 && noise2(x * 0.32, h * 0.11 - (t - BREAK) * 6, S) * 0.5 + 0.5 < brk * 1.25 - 0.1) continue;
                    var lv = q < 0.2 ? 0 : q < 0.42 ? 1 : q < 0.66 ? 2 : q < 0.88 ? 3 : 4;
                    foreach (var s in strands) if (Math.Abs((x + 0.5) / ww - s.o - 0.05 * sin(t * s.f + s.o * 9)) < s.w) lv = Math.Max(0, lv - 1);
                    lv = white ? 0 : Math.Max(0, lv - pulse);
                    var a = (q < 0.88 ? 1 : (1.3 - q) / 0.42) * fade;
                    if (a <= bayer(x, y) * (q < 0.66 ? 0.2 : 1)) continue;
                    p.px(x, y, COL[lv]);
                }
                if ((h & 7) == 0 && h < TOP - ww * 2.4 - 8) p.glow(0, y, ww * 2.4 + 6, C[5], 0.3 * fade);
            }
            // halos climbing it
            for (var i = 0; i < 6; i++)
            {
                var k = (t - (FLASH + 0.08 + i * 0.16)) / 0.8;
                if (k < 0 || k > 1) continue;
                double rx = w * 1.4 * (1 + k * 0.35), ry = rx * 0.3, yc = -3 - ease.outQuad(k) * 120;
                var n = (int)Math.Ceiling(rx * 7);
                for (var j = 0; j < n; j++)
                {
                    var g = ((double)j / n) * TAU;
                    p.dot(cos(g) * rx, yc + sin(g) * ry, k < 0.3 ? WHITE : C[6], (1 - k) * fade * (sin(g) < 0 ? 0.6 : 1));
                }
            }
            // white-hot where it meets the floor
            p.glow(0, -4, 34, C[6], 0.45 * fade);
            p.glow(0, -60, 70, C[4], 0.25 * fade);
        }

        private static readonly double[][] SHOCK_SPECS =
        {
            new[] { 0.0, R * 0.6, R * 2, 6.0, 0.5 },
            new[] { 0.08, R * 0.4, R * 1.4, 3.0, 0.4 },
        };

        private void shock(Painter p, bool far)
        {
            Func<double, bool> keep = g => (sin(g) < 0) == far;
            foreach (var sp in SHOCK_SPECS)
            {
                double d = sp[0], r0 = sp[1], r1 = sp[2], th = sp[3], dur = sp[4];
                var k = (t - FLASH - d) / dur;
                if (k < 0 || k >= 1) continue;
                band(p, 0, 0, r0 + (r1 - r0) * ease.outCubic(k), SY, Math.Max(1, th * (1 - k)), 1.15 - k, bandRamp, keep, k < 0.2);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the pens shed glitter as they write
            if (t > PEN[0] && t < STAR[1] && Rg.chance(0.5))
            {
                double x, y;
                if (t < PEN[1])
                {
                    var g = Math.PI / 2 + Rg.sign() * ((t - PEN[0]) / (PEN[1] - PEN[0])) * Math.PI;
                    x = cos(g) * R;
                    y = sin(g) * R * SY;
                }
                else if (t < INNER[1])
                {
                    var g = -Math.PI / 2 + ((t - INNER[0]) / (INNER[1] - INNER[0])) * TAU;
                    x = cos(g) * RI;
                    y = sin(g) * RI * SY;
                }
                else
                {
                    var active = edges.FindAll(ev => t >= ev.t0 && t < ev.t0 + ev.dur);
                    var e = Rg.pick(active) ?? edges[0];
                    var s = clamp((t - e.t0) / e.dur);
                    x = e.p0[0] + (e.p1[0] - e.p0[0]) * s;
                    y = (e.p0[1] + (e.p1[1] - e.p0[1]) * s) * SY;
                }
                ps.spawn(P.EMBER, x, y - 1, Rg.range(-12, 12), Rg.range(-30, -8), Rg.range(0.25, 0.55), C[6], 1);
            }
            // gathering: light rushes in along the floor to the heart of the circle
            if (t > RUNES[1] - 0.1 && t < FLASH - 0.05 && Rg.chance(0.7))
            {
                double g = Rg.range(0, TAU), D = Rg.range(R * 0.7, R * 1.1), T = Rg.range(0.16, 0.24), v = (D * 3) / (exp(3 * T) - 1);
                double x = cos(g) * D, y = sin(g) * D * SY - 1, l = orOne(hypot(x, y + 2));
                ps.spawn(P.STREAK, x, y, (-x / l) * v, ((-2 - y) / l) * v, T, Rg.chance(0.5) ? C[6] : C[5]);
            }
            if (!flashed && t >= FLASH)
            {
                flashed = true;
                lights.add(0, -56, 104, C[5], 0.9, 0.6);
                lights.add(0, -5, 36, WHITE, 0.8, 0.14);
                for (var i = 0; i < 36; i++)
                {
                    double s = Rg.sign(), sp = Rg.range(80, 175);
                    ps.spawn(P.SPARK, s * Rg.range(0, R * 0.5), -1, s * sp, -Rg.range(30, 180), Rg.range(0.25, 0.7));
                }
                for (var i = 0; i < 26; i++)
                    ps.spawn(P.STAR, Rg.range(-R, R), -Rg.range(1, 6), Rg.range(-20, 20), -Rg.range(40, 130), Rg.range(0.5, 1.1), Rg.pick(pick0), Rg.range(0.8, 2.3));
                // and a spray of twinkles flung out low across the floor
                for (var i = 0; i < 34; i++)
                {
                    var s = Rg.sign();
                    ps.spawn(P.STAR, s * Rg.range(0, 14), -Rg.range(1, 4), s * Rg.range(50, 140), -Rg.range(10, 90), Rg.range(0.4, 0.95), Rg.pick(pick1), Rg.range(0.7, 2.2));
                }
            }
            // glints pop along the burning circle
            if (t > RUNES[0] && t < BREAK + 0.2 && Rg.chance(0.12))
            {
                double g = Rg.range(0, TAU), r = Rg.pick(rPick);
                ps.spawn(P.STAR, cos(g) * r, sin(g) * r * SY - 0.5, 0, -Rg.range(2, 8), Rg.range(0.25, 0.45), Rg.pick(pick2), Rg.range(0.8, 2));
            }
            // the column throws off stars, and light streams up inside it
            if (t > FLASH && t < BREAK)
            {
                if (Rg.chance(0.5)) ps.spawn(P.STAR, Rg.range(-1, 1) * W * 1.5, -Rg.range(0, 120), Rg.range(-10, 10), -Rg.range(30, 85), Rg.range(0.5, 1.1), Rg.pick(pick0), Rg.range(0.7, 2));
                if (Rg.chance(0.35)) ps.spawn(P.MOTE, Rg.range(-1, 1) * W * 0.8, -Rg.range(0, 50), 0, -Rg.range(160, 300), Rg.range(0.2, 0.35), Rg.chance(0.5) ? WHITE : C[6], 0.8);
            }
            // it breaks apart into glints that twinkle as they drift up
            if (!broke && t >= BREAK)
            {
                broke = true;
                for (var i = 0; i < 46; i++)
                    ps.spawn(P.STAR, Rg.range(-1, 1) * W * 0.9, -Rg.range(2, TOP * 0.8), Rg.range(-12, 12), -Rg.range(8, 40), Rg.range(0.5, 1.15), Rg.pick(pick3), Rg.range(0.6, 2.4));
            }
            if (t > BREAK && t < BREAK + 0.4 && Rg.chance(0.8))
            {
                ps.spawn(P.STAR, Rg.range(-1, 1) * W * 0.7, -Rg.range(2, TOP * 0.78), Rg.range(-8, 8), -Rg.range(10, 50), Rg.range(0.4, 0.9), Rg.pick(pick0), Rg.range(0.6, 1.8));
                if (Rg.chance(0.4)) ps.spawn(P.MOTE, Rg.range(-1, 1) * W * 0.5, -Rg.range(2, TOP * 0.7), 0, -Rg.range(60, 140), Rg.range(0.2, 0.4), C[6], 0.7);
            }
            // the runes go out one by one, each in a little puff of glints
            for (var k = 0; k < NRUNE; k++)
                if (!out_[k] && t >= runeOut(k))
                {
                    out_[k] = true;
                    double g = runeAngle(k), x = cos(g) * RR, y = sin(g) * RR * SY - 5;
                    for (var i = 0; i < 4; i++) ps.spawn(P.STAR, x + Rg.range(-2, 2), y + Rg.range(-2, 2), Rg.range(-14, 14), -Rg.range(10, 40), Rg.range(0.3, 0.55), Rg.pick(pick2), Rg.range(0.6, 1.6));
                }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            var lvl = level(t);
            if (t < GONE)
            {
                var k = lvl * smooth(PEN[0], PEN[1] + 0.2, t);
                p.glow(0, 0, R * 1.3, C[4], 0.28 * k);
                p.glow(-R * 0.6, 1, R * 0.7, C[5], 0.12 * k);
                p.glow(R * 0.6, 1, R * 0.7, C[5], 0.12 * k);
            }
            shock(p, true);
            circle(p, true);
            runes(p, true);
            column(p);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            shock(p, false);
            circle(p, false);
            runes(p, false);
            // the pens: white points running round, writing light
            void pen(double x, double y)
            {
                sparkle(p, x, y, 2, C[6], C[5], 0.5);
                p.glow(x, y, 7, C[6], 0.45);
            }
            if (t > PEN[0] && t < PEN[1])
                for (var s = -1; s <= 1; s += 2)
                {
                    var g = Math.PI / 2 + s * ((t - PEN[0]) / (PEN[1] - PEN[0])) * Math.PI;
                    pen(cos(g) * R, sin(g) * R * SY);
                }
            if (t > INNER[0] && t < INNER[1])
            {
                var g = -Math.PI / 2 + ((t - INNER[0]) / (INNER[1] - INNER[0])) * TAU;
                pen(cos(g) * RI, sin(g) * RI * SY);
            }
            foreach (var e in edges)
                if (t > e.t0 && t < e.t0 + e.dur)
                {
                    var s = (t - e.t0) / e.dur;
                    pen(e.p0[0] + (e.p1[0] - e.p0[0]) * s, (e.p0[1] + (e.p1[1] - e.p0[1]) * s) * SY);
                }
            // the flash
            if (t >= FLASH && t < FLASH + 0.24)
            {
                var a = (t - FLASH) / 0.24;
                flare(p, 0, -8, 34 * pow(1 - a, 1.5), 1 - a, C);
                p.glow(0, -26, 56, WHITE, 0.5 * (1 - a));
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
