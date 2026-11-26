// The rocks, grit, rolling floor dust and dust column are adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/impacts/ground-slam.js@880a0bc93a5926649f3aa5184c71a306afc271b8
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ImpactsLib;

namespace PixelFx.Effects
{
    public sealed class GroundSlam : Effect
    {
        public const string ID = "impacts/ground-slam";

        private static readonly Meta META = new Meta
        {
            name = "Ground slam",
            desc = "Something lands hard: the floor flashes and cracks, two crescent shock waves race out along it, a dust wave and a tall dust cloud rise, rocks erupt, bounce and settle.",
            tags = new[] { "impact", "ground", "slam", "shockwave", "quake", "rocks", "dust", "one-shot" },
            size = new double[] { 288, 208 },
            origin = new double[] { 144, 164 },
            duration = 3.2,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#2a1712", "#5e2c1c", "#a4502a", "#e8893a", "#ffc764", "#fff0b4", "#ffffff" }, ["stone"] = "#4a3f69", ["reach"] = 104.0, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private const double WAVE = 0.6; // seconds for the shock fronts to run out

        // the dent: the floor's edge caves into a shallow dish, its bottom glowing while hot, lips thrown up either side
        private static void crater(Painter p, Stone st, double hot, int[] C, double k)
        {
            for (double x = -12; x <= 11; x++)
            {
                double q = Math.Abs(x + 0.5) / 12, dep = round(2.6 * (1 - q * q));
                if (q < 0.84)
                {
                    for (double y = 0; y < dep; y++) p.dot(x, y, SOOT, k);
                    p.dot(x, dep, hot > 0.5 ? C[5] : hot > 0.2 ? C[4] : st.lip, k);
                }
                else
                {
                    p.dot(x, -1, q > 0.93 ? st.light : st.lip, k);
                    if (q < 0.9) p.dot(x, -2, st.light, k * 0.8);
                }
            }
        }

        private sealed class Ember
        {
            public double x, y, d, life, ph;
        }

        private int[] C, HOT;
        private Stone st;
        private double REACH, t;
        private int dustLit;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private List<Crack> cracks;
        private Spike[] burst;
        private List<Ember> embers;
        private double[] acc;

        private double front(double tt) => 7 + (REACH - 7) * ease.outCubic(clamp((tt - 0.015) / WAVE));
        private static double heat(double tt) => Math.Pow(clamp(1 - tt / 0.8), 1.4);
        // a front's height and thickness
        private static (double h, double w) crest(double u) => (6 + 28 * Math.Pow(1 - u, 0.75), 1.5 + 5 * Math.Pow(1 - u, 0.9));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            st = stone(o.color("stone"));
            REACH = o.num("reach");
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[6], C[5], C[4], C[3] } });
            bits = new Bits(floor);
            lights = new Lights();
            HOT = new[] { WHITE, C[5], C[4], C[3] };
            dustLit = mix(st.dust, WHITE, 0.2);
            cracks = makeCracks(R, 10, len0: 22, len1: 58, dive: 0.55, maxY: 22, forks: 0.7, x00: 2, x01: 9);
            // the flash: a flat half-star hugging the floor, long rays along it, short ones up
            burst = new[]
            {
                new Spike { a = -0.07, len = R.range(34, 40), w = 1.9 }, new Spike { a = Math.PI + 0.07, len = R.range(34, 40), w = 1.9 },
                new Spike { a = -0.42 + R.range(-0.08, 0.08), len = R.range(15, 20), w = 1.5 }, new Spike { a = -Math.PI + 0.42 + R.range(-0.08, 0.08), len = R.range(15, 20), w = 1.5 },
                new Spike { a = -Math.PI / 2 + R.range(-0.15, 0.15), len = R.range(18, 24), w = 1.7 },
                new Spike { a = -1.05 + R.range(-0.1, 0.1), len = R.range(10, 14), w = 1.2 }, new Spike { a = -Math.PI + 1.05 + R.range(-0.1, 0.1), len = R.range(10, 14), w = 1.2 },
            };
            // embers caught in the cracks, flickering as they cool
            embers = new List<Ember>();
            foreach (var c in cracks)
                foreach (var pt in c.pts)
                {
                    double x = pt[0], y = pt[1], d = pt[2];
                    if (d > 3 && d < 32 && R.chance(0.25)) embers.Add(new Ember { x = x, y = y, d = d, life = R.range(0.8, 2.2), ph = R.range(0, TAU) });
                }

            // contact: light floods out, sparks fly off the stone and skitter along the floor
            lights.add(0, -12, 96, C[4], 0.6, 0.6);
            lights.add(0, -4, 50, WHITE, 0.9, 0.14);
            for (var i = 0; i < 56; i++)
            {
                var low = i < 14;
                var s = R.sign();
                var a = low ? (s > 0 ? -R.range(0.04, 0.6) : Math.PI + R.range(0.04, 0.6)) : -Math.PI / 2 + R.range(-1.15, 1.15);
                var sp = low ? R.range(150, 380) : R.range(200, 500);
                ps.spawn(P.SPARK, R.range(-4, 4), -1, Math.Cos(a) * sp, Math.Sin(a) * sp, low ? R.range(0.2, 0.5) : R.range(0.25, 0.65), WHITE, 1, low ? 0 : R.range(0, 0.05));
            }
            // rocks erupt from the dent: three heavy ones that barely clear it, the rest thrown high
            for (var i = 0; i < 20; i++)
            {
                double s = i < 3 ? 4 : R.Int(1, 3), a = -Math.PI / 2 + R.range(-0.5, 0.5), sp = s > 3 ? R.range(110, 190) : R.range(170, 380) * (s > 2 ? 0.8 : 1);
                bits.add(new Bit { kind = B.CHUNK, x = R.range(-7, 7), y = -2, vx = Math.Cos(a) * sp, vy = Math.Sin(a) * sp, g = 1, drag = 0.4, bounce = 0.38, life = R.range(1.9, 2.7), a = R.range(0, TAU), va = R.range(-14, 14), s = s, data = rockShape(R), aux = 0 });
            }
            // grit: a fan of floor bits that bounce once and settle
            for (var i = 0; i < 110; i++)
            {
                double u = R.range(-1, 1), a = -Math.PI / 2 + u * 0.65, sp = R.range(110, 380) * (1 - 0.35 * Math.Abs(u));
                ps.spawn(P.GRIT, u * 6, -1, Math.Cos(a) * sp, Math.Sin(a) * sp, R.range(1, 2.2), R.pick(new[] { st.light, st.body, st.body, st.shade, st.shade, st.lip }), R.chance(0.35) ? 2 : 1);
            }
            // the dust cloud: a column that shoots up and spreads at the top, lit on top, and a heavy bank at its foot
            for (var i = 0; i < 28; i++)
            {
                var core = i < 14;
                var s = R.sign();
                ps.spawn(P.SMOKE, core ? R.range(-5, 5) : s * R.range(4, 12), -R.range(2, 10), core ? R.range(-12, 12) : s * R.range(14, 38), -R.range(50, 130) * (core ? 1 : R.range(0.3, 0.6)), R.range(1.9, 2.7), R.chance(0.35) ? dustLit : st.dust, core ? R.range(4.5, 9) : R.range(4, 7.5), R.range(0.02, 0.22), PF.BIG);
            }
            for (var i = 0; i < 10; i++)
            {
                var s = R.sign();
                ps.spawn(P.SMOKE, s * R.range(2, 14), -R.range(2, 6), s * R.range(20, 70), -R.range(4, 20), R.range(1.4, 2.3), st.dust, R.range(6, 9), R.range(0, 0.08), PF.BIG);
            }
            // fine dust settling out of the cloud while it hangs
            for (var i = 0; i < 26; i++)
                ps.spawn(P.FLAKE, R.range(-22, 22), -R.range(14, 80), R.range(-12, 12), R.range(-10, 4), R.range(1.2, 2), R.chance(0.5) ? st.lip : dustLit, R.range(0.5, 1.2), R.range(0.25, 1));

            t = 0;
            acc = new[] { R.next(), R.next() };
        }

        private void ring(Painter p, bool back)
        {
            var u = clamp((t - 0.015) / (WAVE + 0.1));
            if (t < 0.015 || u >= 0.9) return;
            band(p, 0, 0.5, front(t) + 1, 0.16, Math.Max(1, 4 * Math.Pow(1 - u, 0.8)), u < 0.55 ? 1.1 : (0.9 - u) / 0.35,
                u < 0.35 ? new[] { C[3], C[4], C[5], C[6] } : new[] { st.body, st.light, C[4], C[5] }, g => Math.Sin(g) < 0 == back, t < 0.09);
        }

        private void fronts(Painter p)
        {
            var u = clamp((t - 0.03) / (WAVE + 0.16));
            if (t < 0.03 || u >= 1) return;
            var fr = front(t);
            var (h, w) = crest(u);
            var k = u < 0.7 ? 1 : (1 - u) / 0.3;
            var cols = u < 0.14 ? new[] { WHITE, C[6], C[5] } : u < 0.34 ? new[] { C[6], C[5], C[4] } : u < 0.55 ? new[] { C[5], C[4], st.lip } : new[] { st.lip, st.light, st.dust };
            foreach (var s in new[] { -1.0, 1.0 })
            {
                frontCrescent(p, s * fr, s, h, w, cols, k);
                p.glow(s * fr, -h * 0.3, 8 + h * 0.7, C[4], 0.5 * (1 - u) * k);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // dust kicked up behind the racing fronts, and spray off their crests
            var u = clamp((t - 0.015) / WAVE);
            if (u > 0 && u < 1)
            {
                var fr = front(t);
                var h = crest(u).h;
                for (var k = 0; k < 2; k++)
                {
                    var s = k != 0 ? 1 : -1;
                    for (acc[k] += dt * 120 * (1 - u * 0.7); acc[k] > 1; acc[k]--)
                    {
                        ps.spawn(P.SMOKE, s * (fr - R.range(1, 7)), -R.range(0.5, 3), s * R.range(15, 70) * (1 - u), -R.range(2, 12), R.range(1, 2.1), R.chance(0.3) ? dustLit : st.dust, R.range(2.5, 6.5) * (1 - 0.4 * u), 0, PF.BIG);
                        if (R.chance(0.5)) ps.spawn(P.DUST, s * (fr - R.range(0, 3)), -R.range(0.3, 0.9) * h, s * R.range(-15, 25), -R.range(8, 35), R.range(0.3, 0.6), R.chance(0.5) ? dustLit : st.dust, R.range(1.2, 2.4));
                        if (R.chance(0.4)) ps.spawn(P.GRIT, s * fr, -1, s * R.range(10, 60), -R.range(40, 140) * (1 - u), R.range(0.5, 1), R.pick(new[] { st.light, st.body, st.lip }), 1);
                        if (u < 0.45 && R.chance(0.2)) ps.spawn(P.SPARK, s * fr, -1, s * R.range(60, 200), -R.range(30, 160), R.range(0.12, 0.3));
                    }
                }
            }
            foreach (var b in bits.list) b.aux = b.vy;
            bits.update(dt);
            // rocks that land hard kick up dust
            foreach (var b in bits.list)
                if (b.aux > 70 && b.vy <= 0)
                {
                    var n = b.aux > 200 ? 3 : 2;
                    for (var i = 0; i < n; i++) ps.spawn(P.DUST, b.x + R.range(-1.5, 1.5), -0.5, R.sign() * R.range(8, 35), -R.range(2, 16), R.range(0.3, 0.65), st.dust, R.range(1.3, 2.4) * (0.7 + b.s * 0.25));
                    b.aux = 0;
                }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            double fade = 1 - smooth(META.duration - 0.9, META.duration - 0.15, t), H = heat(t);
            if (t > 0.02) crater(p, st, H, C, fade);
            drawCracks(p, cracks, c => c.len * ease.outCubic(clamp((t - c.t0) / 0.1)), d => H * clamp(1.2 - d / 40), HOT, SOOT, st.light, fade);
            foreach (var e in embers)
            {
                var k = 1 - (t - 0.1) / e.life;
                if (t < 0.1 || k <= 0) continue;
                var f = 0.6 + 0.4 * Math.Sin(t * 23 + e.ph);
                p.px(e.x, e.y, k * f > 0.55 ? C[5] : k * f > 0.25 ? C[4] : C[3]);
                p.glow(e.x, e.y, 4, C[4], 0.35 * k * f);
            }
            ring(p, true);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            ring(p, false);
            fronts(p);
            foreach (var b in bits.list) rock(p, b, st);
            ps.draw(p, "front");
            if (t < 0.035)
            {
                p.ellipse(0, 0, 30, 4.5, colorFn(d => d > 0.8 ? C[4] : d > 0.5 ? C[6] : WHITE));
                star(p, 0, -1, burst, 1, 1, new[] { C[4], C[6], WHITE, WHITE });
            }
            else if (t < 0.07) star(p, 0, -1, burst, 1.25, 0.5, new[] { C[3], C[5], C[6], WHITE });
            // the floor flashes along its length, then the dent glows while the cracks are hot
            if (t < 0.14) p.glowLine(-80, 0, 80, 0, 10, C[5], 0.55 * (1 - t / 0.14));
            var H = heat(t);
            if (H > 0) p.glow(0, 1, 46, C[4], 0.35 * H);
            lights.draw(p);
        }
    }
}
