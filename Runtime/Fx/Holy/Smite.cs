// port-of: src/fx/holy/smite.js@bbfe3825e06e97aece43af1099acaf5f3e3a379b
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.HolyLib;

namespace PixelFx.Effects
{
    public sealed class Smite : Effect
    {
        public const string ID = "holy/smite";

        private static readonly Meta META = new Meta
        {
            name = "Smite",
            desc = "A glint marks the spot, then a bolt of light drops like a hammer: a white flash, a shockwave over the floor, stone chips flying and cracks that glow and cool.",
            tags = new[] { "holy", "smite", "strike", "impact", "light", "ground", "one-shot" },
            size = new double[] { 224, 176 },
            origin = new double[] { 112, 148 },
            duration = 2.8,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = GOLD, ["stone"] = "#5a5066", ["seed"] = 9.0 },
        };

        public override Meta meta => META;

        private const double TOP = -148, SY = 0.38, MARK = 0.42, HIT = 0.54, LEN = 44;
        private static readonly int OUTLINE = hex("#1a1422");

        // a chip of stone: lit side, shaded side, outline
        private static void chip(Painter p, Bit b, int[] st)
        {
            double r = 0.6 + b.s * 0.7, fade = Math.Min(1, b.life / 0.5), lx = cos(b.a) * r * 0.4, ly = sin(b.a) * r * 0.4;
            p.shade(b.x - r - 1, b.y - r - 1, b.x + r + 1, b.y + r + 1, (x, y, o) =>
            {
                double dx = x - b.x, dy = y - b.y, d = hypot(dx * 1.2, dy);
                if (d > r + 0.9) return 0;
                var lit = dx * lx + dy * ly;
                o.c = d > r ? OUTLINE : lit < -0.3 ? st[3] : lit > 0.5 ? st[1] : st[2];
                o.a = fade;
                return 0;
            });
        }

        private sealed class Crack
        {
            public List<double[]> pts, fork;
            public double L, cool;
        }

        private int[] C, C3, st, st1;
        private int dust;
        private Rng R;
        private Particles ps;
        private Bits chips;
        private Lights lights;
        private Crack[] cracks;
        private double t;
        private bool hit;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            C3 = new[] { C[3], C[4], C[5], C[6], C[7] };
            R = new Rng(o.num("seed"));
            var s0 = o.color("stone");
            st = new[] { scale(s0, 0.5), scale(s0, 0.75), s0, mix(scale(s0, 1.4), WHITE, 0.1) };
            st1 = new[] { st[1], st[2], st[3] };
            dust = mix(s0, hex("#8a8094"), 0.4);
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[3] } });
            chips = new Bits(_ => 0);
            lights = new Lights();
            // cracks across the floor, mostly out to the sides and towards us, each its own length
            cracks = new Crack[7];
            for (var i = 0; i < 7; i++)
            {
                double a = 0.12 + ((double)i / 6) * (Math.PI - 0.24) + R.range(-0.12, 0.12), L = R.range(30, 54) * (Math.Abs(sin(a)) > 0.7 ? 0.6 : 1);
                var raw = bolt(R, 0, 0, cos(a) * L, sin(a) * L, jag: 0.28, depth: 4);
                var pts = new List<double[]>(raw.Count);
                foreach (var pt in raw) pts.Add(new[] { pt[0], pt[1] * SY });
                List<double[]> fork = null;
                if (pts.Count > 6)
                {
                    var mid = pts[(int)Math.Floor(pts.Count * 0.5)];
                    fork = bolt(R, mid[0], mid[1], mid[0] + cos(a + R.sign() * 0.7) * L * 0.35, mid[1] + sin(a + R.sign() * 0.7) * L * 0.35 * SY, jag: 0.3, depth: 3);
                }
                cracks[i] = new Crack { pts = pts, fork = fork, L = L, cool = R.range(1.6, 2.1) };
            }
            t = 0;
            hit = false;
        }

        // the hammer of light: a heavy blunt bolt that falls faster and faster
        private static double tipY(double tt) => lerp(TOP - 6, 0, ease.inCubic(seg(tt, MARK, HIT)));

        private void hammer(Painter p)
        {
            if (t < MARK || t >= HIT + 0.06) return;
            double y1 = t >= HIT ? 0 : tipY(t), y0 = Math.Max(TOP + 5, y1 - LEN * (t >= HIT ? 1 - (t - HIT) / 0.06 : 1));
            var white = t >= HIT;
            if (y1 < TOP + 12) return;
            // speed lines above it
            if (y0 > TOP + 2)
            {
                p.line(-5, Math.Max(TOP, y0 - 70), -5, y0, colorFn(u => u > 0.7 ? C[6] : C[4]), alphaFn(u => u * 0.6));
                p.line(-2, Math.Max(TOP, y0 - 70), -2, y0, colorFn(u => u > 0.7 ? C[6] : C[4]), alphaFn(u => u * 0.9));
                p.line(2, Math.Max(TOP, y0 - 70), 2, y0, colorFn(u => u > 0.7 ? C[6] : C[4]), alphaFn(u => u * 0.8));
                p.line(5, Math.Max(TOP, y0 - 70), 5, y0, colorFn(u => u > 0.7 ? C[6] : C[4]), alphaFn(u => u * 0.5));
            }
            if (y1 - 3 > y0) p.beam(0, y0, 0, y1 - 3, 9, colorFn((u, v) => white || v < 0.35 ? WHITE : v < 0.7 ? C[6] : C[5]));
            // the head: wider, white hot
            p.beam(0, y1 - 6, 0, y1 - 1, 13, colorFn((u, v) => v < 0.6 || white ? WHITE : C[6]));
            p.glowLine(0, y0 + 10, 0, y1, 16, C[5], 0.6);
            p.glow(0, y1 - 4, Math.Min(22, y1 - TOP - 6), WHITE, 0.5);
        }

        private void crack(Painter p)
        {
            if (t < HIT) return;
            var grow = ease.outCubic(seg(t, HIT, HIT + 0.1));
            foreach (var c in cracks)
            {
                for (var pi = 0; pi < (c.fork != null ? 2 : 1); pi++)
                {
                    var path = pi == 0 ? c.pts : c.fork;
                    var n = Math.Max(1, roundi((path.Count - 1) * grow));
                    for (var i = 0; i < n; i++)
                    {
                        double x0 = path[i][0], y0 = path[i][1], x1 = path[i + 1][0], y1 = path[i + 1][1];
                        double d = hypot(x0, y0 / SY) / c.L, heat = clamp(1 - (t - HIT) / c.cool - d * 0.5);
                        if (heat <= 0) continue;
                        var col = heat > 0.85 ? WHITE : heat > 0.65 ? C[6] : heat > 0.45 ? C[5] : heat > 0.3 ? C[4] : heat > 0.18 ? C[3] : C[2];
                        p.line(x0, y0, x1, y1, col, heat < 0.12 ? heat / 0.12 : 1);
                        // wide and deep near the heart, a hairline at the tips
                        if (d < 0.45 && path == c.pts) p.line(x0, y0 + 1, x1, y1 + 1, heat > 0.5 ? C[4] : C[2], heat < 0.12 ? heat / 0.12 : 1);
                        if (i % 2 == 0) p.glow(x0, y0, 10, C[4], 0.45 * heat);
                    }
                }
            }
            // the crater glows at the heart and cools
            var h = clamp(1 - (t - HIT) / 1.6);
            if (h > 0)
            {
                oval(p, 0, 0, 5, 1.6, h > 0.6 ? WHITE : h > 0.3 ? C[5] : C[3], Math.Min(1, h * 3));
                p.glow(0, 0, 18, C[4], 0.45 * h);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < MARK && R.chance(0.25)) ps.spawn(P.STAR, R.range(-10, 10), -R.range(0, 18), 0, -R.range(4, 12), R.range(0.2, 0.4), R.chance(0.5) ? WHITE : C[6], R.range(0.5, 1.2));
            // sparks shed off the sides of the falling hammer
            if (t > MARK && t < HIT && tipY(t) > TOP + 50 && R.chance(0.6)) ps.spawn(P.MOTE, R.sign() * R.range(4, 7), tipY(t) - R.range(4, 30), R.range(-20, 20), -R.range(10, 40), R.range(0.15, 0.3), C[6], 0.7);
            if (!hit && t >= HIT)
            {
                hit = true;
                lights.add(0, -24, 92, C[5], 1, 0.6);
                lights.add(0, -8, 40, WHITE, 0.9, 0.12);
                for (var i = 0; i < 60; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.25, 1.25), sp = R.range(110, 280);
                    ps.spawn(P.SPARK, R.range(-3, 3), -2, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.75));
                }
                for (var i = 0; i < 16; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1, 1), sp = R.range(60, 160);
                    ps.spawn(P.STAR, R.range(-4, 4), -4, cos(a) * sp, sin(a) * sp, R.range(0.4, 0.9), R.chance(0.5) ? WHITE : C[6], R.range(0.8, 2.4));
                }
                for (var i = 0; i < 14; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.2, 1.2), sp = R.range(90, 230);
                    chips.add(new Bit { kind = B.CHUNK, x = R.range(-5, 5), y = -2, vx = cos(a) * sp, vy = sin(a) * sp, g = 1, drag = 0.4, bounce = 0.35, life = R.range(1.2, 1.8), a = R.range(0, TAU), va = R.range(-14, 14), s = R.Int(1, 3) });
                }
                for (var i = 0; i < 34; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1, 1), sp = R.range(60, 220);
                    ps.spawn(P.GRIT, R.range(-4, 4), -1, cos(a) * sp, sin(a) * sp, R.range(0.9, 1.5), R.pick(st1), R.chance(0.4) ? 2 : 1);
                }
                // dust rolls out along the floor, a little smoke lifts off the crater
                for (var i = 0; i < 9; i++)
                {
                    var s = R.sign();
                    ps.spawn(P.SMOKE, s * R.range(2, 10), -R.range(1, 4), s * R.range(50, 130), -R.range(2, 12), R.range(0.7, 1.2), mix(dust, C[4], 0.18), R.range(3.5, 6), R.range(0, 0.06), PF.BIG);
                }
                for (var i = 0; i < 4; i++) ps.spawn(P.SMOKE, R.range(-4, 4), -R.range(2, 8), R.range(-8, 8), -R.range(20, 45), R.range(1.2, 1.8), mix(dust, C[5], 0.25), R.range(4, 6), R.range(0.05, 0.3));
            }
            // the cracks spit embers while they're hot
            if (t > HIT && t < HIT + 1.3 && R.chance(0.5))
            {
                var c = R.pick(cracks);
                var q = R.pick(c.pts);
                if (R.chance(0.75)) ps.spawn(P.EMBER, q[0], q[1] - 1, R.range(-8, 8), -R.range(15, 35), R.range(0.5, 0.9), C[5]);
                else ps.spawn(P.STAR, q[0], q[1] - 2, 0, -R.range(4, 12), R.range(0.3, 0.6), R.chance(0.5) ? WHITE : C[6], R.range(0.8, 1.8));
            }
            chips.update(dt);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            crack(p);
            ps.draw(p, "back");
            var k = seg(t, HIT, HIT + 0.42);
            if (t >= HIT && k < 1) band(p, 0, 0, 6 + 84 * ease.outCubic(k), SY * 0.8, Math.Max(1, 5 * (1 - k)), 1.15 - k, C3, FAR, k < 0.12);
        }

        public override void draw(Painter p, double _, Opts o)
        {
            // the mark: a glint on the floor and a ring closing on it
            if (t < HIT)
            {
                double u = seg(t, 0, MARK), k = smooth(0, 0.08, t), spin = t * 3, rr = lerp(26, 8, ease.inOutCubic(u));
                oval(p, 0, 0, rr, rr * SY, colorFn(g => sin(g * 4 + spin) > 0 ? WHITE : C[5]), k * (0.65 + 0.35 * sin(t * 40)));
                oval(p, 0, 1, rr, rr * SY, C[3], k * 0.6, g => sin(g) > 0);
                var L = (3 + 8 * ease.outBack(clamp(t / 0.2), 2)) * (t > MARK ? 1 + 0.6 * seg(t, MARK, HIT) : 1);
                for (var i = 0; i < 4; i++)
                {
                    double a = spin * 0.3 + (i * Math.PI) / 2, len = i % 2 != 0 ? L * 0.6 : L;
                    p.line(0, -2, cos(a) * len, -2 + sin(a) * len, colorFn(v => v < 0.4 ? WHITE : C[5]), alphaFn(v => 1.2 - v));
                }
                p.px(0, -2, WHITE);
                p.glow(0, -2, 14 + 10 * u, C[5], 0.5 * k);
                p.glowLine(0, TOP + 6, 0, -2, 5, C[4], 0.12 * u);
            }
            hammer(p);
            // the bolt's afterimage: a thread of light from the sky to the mark, thinning out
            var ai = seg(t, HIT + 0.04, HIT + 0.55);
            if (t > HIT + 0.04 && ai < 1)
            {
                var w = 1 + 4 * pow(1 - ai, 2);
                p.beam(0, TOP + 4, 0, -4, w, colorFn((u, v) => v < 0.5 ? WHITE : C[5]), alphaFn(u => (0.3 + 0.7 * u) * (1 - ai * 0.5)));
                p.glowLine(0, TOP + 16, 0, -6, 10, C[5], 0.4 * (1 - ai));
            }
            var kk = seg(t, HIT, HIT + 0.42);
            if (t >= HIT && kk < 1) band(p, 0, 0, 6 + 84 * ease.outCubic(kk), SY * 0.8, Math.Max(1, 5 * (1 - kk)), 1.15 - kk, C3, NEAR, kk < 0.12);
            // the air shock: a dome of light thrown up over the hit
            var d = seg(t, HIT, HIT + 0.28);
            if (t >= HIT && d < 1)
            {
                var r = 8 + 40 * ease.outCubic(d);
                p.arc(0, 0, r, Math.Max(1, 3 * (1 - d)), Math.PI, TAU, colorFn((u, v) => d < 0.2 || v > 0.6 ? WHITE : C[5]), 1.1 - d);
                for (var g = Math.PI * 1.1; g < TAU - 0.2; g += 0.5) p.glow(cos(g) * r, sin(g) * r, 8, C[5], 0.3 * (1 - d));
            }
            // the white hero frame
            if (t >= HIT && t < HIT + 0.07)
            {
                p.circle(0, -6, 16, WHITE);
                p.circle(0, -6, 19, C[6], 0.6);
            }
            foreach (var b in chips.list) chip(p, b, st);
            ps.draw(p, "front");
            if (t >= HIT && t < HIT + 0.25) sparkle(p, 0, -8, 16 * (1 - (t - HIT) / 0.25), WHITE, C[5], 0.7);
            lights.draw(p);
        }
    }
}
