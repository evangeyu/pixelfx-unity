// The flame-puff, smoke, spark, debris and floor-ring recipe is adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), and the column's levels, pulses and strands from its
// holy light (https://www.spritefusion.com/pixel-art-vfx/holy-light), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/flame-pillar.js@c840c42a7a29e1e7fa7816fe44b6d24a91e3e22f
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class FlamePillar : Effect
    {
        public const string ID = "fire/flame-pillar";

        private static readonly Meta META = new Meta
        {
            name = "Flame pillar",
            desc = "The floor cracks and glows, a column of fire erupts white-hot and roars, spewing embers and shedding flame, then collapses into rolling smoke.",
            tags = new[] { "fire", "pillar", "eruption", "spell", "ground", "one-shot" },
            size = new double[] { 184, 256 },
            origin = new double[] { 92, 232 },
            duration = 5,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["stone"] = "#4a3f69",
                ["height"] = 140.0,
                ["seed"] = 5.0,
            },
        };

        public override Meta meta => META;

        private const double ERUPT = 0.55, RISE = 0.12, FALL = 1.95, GONE = 2.45;
        private static readonly int SOOT = hex("#0d0a12"), OUTLINE = hex("#1a1422"), WARM = rgb(255, 176, 96);

        private sealed class Stone
        {
            public int light, body, shade, dust;
        }

        private static Stone stone(int c)
        {
            c = hex(c);
            return new Stone { light = mix(scale(c, 1.35), WHITE, 0.08), body = c, shade = scale(c, 0.64), dust = mix(scale(c, 1.2), rgb(150, 140, 150), 0.3) };
        }

        private static void rock(Painter p, Bit b, Stone st)
        {
            double r = 0.6 + b.s * 0.75, fade = Math.Min(1, b.life / 0.5), lx = cos(b.a) * r * 0.4, ly = sin(b.a) * r * 0.4;
            p.shade(b.x - r - 1, b.y - r - 1, b.x + r + 1, b.y + r + 1, (x, y, out_) =>
            {
                double dx = x - b.x, dy = y - b.y, d = hypot(dx * 1.15, dy);
                if (d > r + 0.9) return 0;
                var lit = dx * lx + dy * ly;
                out_.c = d > r ? OUTLINE : lit < -0.4 ? st.light : lit > 0.6 ? st.shade : st.body;
                out_.a = fade;
                return 0;
            });
        }

        private sealed class Crack
        {
            public List<double[]> pts;
            public double t0, grow, w;
        }

        private sealed class Strand
        {
            public double o, w, f;
        }

        private int[] H;
        private double HMAX, S;
        private Stone st;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private int GLOW;
        private List<Crack> cracks;
        private Strand[] strands;
        private double t;
        private bool erupted, fell;

        private List<double[]> crack(double x, double y, double a, double len, double t0, double w)
        {
            var pts = new List<double[]> { new[] { x, y } };
            for (double d = 0; d < len; d += 2)
            {
                a += R.range(-0.55, 0.55);
                x += cos(a) * 2;
                y += sin(a) * 0.76;
                pts.Add(new[] { x, y });
            }
            cracks.Add(new Crack { pts = pts, t0 = t0, grow = R.range(0.22, 0.36), w = w });
            return pts;
        }

        public override void create(Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            H = hotFirst(F);
            HMAX = o.num("height");
            st = stone(o.color("stone"));
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { H[1], H[2], H[4], H[5] } });
            bits = new Bits(floor);
            lights = new Lights();
            GLOW = mix(mix(H[3], H[4], 0.5), WHITE, 0.25);
            S = o.num("seed") * 13;
            // the cracks: jagged lines racing out from the middle across the floor (squashed for perspective), with branches
            cracks = new List<Crack>();
            for (var i = 0; i < 9; i++)
            {
                var a = (i / 9.0) * TAU + R.range(-0.25, 0.25);
                var pts = crack(R.range(-1, 1), R.range(-0.3, 0.3), a, R.range(20, 40), R.range(0, 0.16), 1);
                var j = 3 + R.Int(0, pts.Count - 6);
                if (pts.Count > 8) crack(pts[j][0], pts[j][1], a + R.sign() * R.range(0.5, 1), R.range(6, 14), 0.18 + R.range(0, 0.15), 0);
            }
            // strands of hotter flame running up the column
            strands = new Strand[7];
            for (var i = 0; i < 7; i++) strands[i] = new Strand { o = (rand(i, S, 1) - 0.5) * 1.4, w = 0.05 + rand(i, S, 2) * 0.06, f = 1 + rand(i, S, 3) * 2 };
            t = 0;
            erupted = false;
            fell = false;
        }

        private double height(double tt) => tt < ERUPT ? 0 : tt < ERUPT + RISE ? HMAX * ease.outCubic((tt - ERUPT) / RISE) : tt < FALL ? HMAX * (1 + 0.05 * noise(tt * 3, S)) : HMAX * (1 - ease.inQuad(clamp((tt - FALL) / (GONE - FALL))));
        private double width(double tt) => tt < ERUPT ? 0 : tt < FALL ? 12 * (1 + 0.45 * exp(-(tt - ERUPT) * 7)) * (0.94 + 0.06 * noise(tt * 9, S + 1)) : 12 * (1 - smooth(FALL, GONE, tt)) + 1.5 * (1 - smooth(GONE - 0.1, GONE, tt));
        private double heat(double tt) => smooth(0, ERUPT, tt) * 0.75 + 0.25 * smooth(ERUPT - 0.05, ERUPT + 0.1, tt) - smooth(GONE - 0.3, META.duration - 0.6, tt) * 1.05;

        private void column(Painter p)
        {
            double h = height(t), w0 = width(t);
            if (h < 1 || w0 < 0.3) return;
            // a crown of tongues where the column breaks into the air, drawn first so the column flows up into them
            if (t < FALL + 0.25)
            {
                var k = clamp(w0 / 12);
                FrameNoise NZ = (rate, seed, off) => noise(t * rate + off, seed);
                for (var i = 0; i < 5; i++)
                {
                    double n = (S + i) * 17, dx = (i - 2) * w0 * 0.4, th = (12 + 12 * (0.5 + 0.5 * noise(t * 3.3 + i, n))) * k * (i == 2 ? 1.2 : i % 4 == 0 ? 0.6 : 0.9);
                    flameTongue(p, dx + noise(t * 2, n + 2) * 1.5, -h + 12, th, 3.4 * k * (i % 4 == 0 ? 0.7 : 1), -dx * 0.3 + noise(t * 2.2, n + 1) * 3, NZ, n, H, LAYERS);
                }
            }
            var lvlC = new[] { H[0], H[1], H[2], H[3], H[4], H[5], H[6], H[7] };
            for (var y = 0; y >= -h; y--)
            {
                double v = -y / h, cx = noise(-y * 0.04 + t * 1.6, S + 2) * 1.6 * v;
                // licks bulge out of the sides and run up them; a wider splash at the foot; the top thins into tongues
                double foot = 1 + 0.7 * pow(Math.Max(0, 1 - -y / 12.0), 2), top = 1 - smooth(0.82, 1, v) * 0.7;
                double wl = w0 * foot * top * (1 + 0.65 * pow(Math.Max(0, noise(y * 0.2 + t * 8, S + 3)), 1.5)), wr = w0 * foot * top * (1 + 0.65 * pow(Math.Max(0, noise(y * 0.2 + t * 8, S + 4)), 1.5));
                var pulse = ((-y * 0.032 + t * 3.6) % 1) < 0.09 ? 1 : 0;
                for (var x = Math.Floor(cx - wl * 1.15); x <= Math.Ceiling(cx + wr * 1.15); x++)
                {
                    double dx = x + 0.5 - cx, q = Math.Abs(dx) / (dx < 0 ? wl : wr);
                    if (q > 1.15) continue;
                    var lvl = q < 0.12 ? 0 : q < 0.26 ? 1 : q < 0.42 ? 2 : q < 0.56 ? 3 : q < 0.7 ? 4 : q < 0.84 ? 5 : q < 0.96 ? 6 : 7;
                    foreach (var s in strands)
                        if (Math.Abs(dx / w0 - s.o - 0.06 * sin(t * s.f * 3 + s.o * 9)) < s.w) lvl = Math.Max(0, lvl - 1);
                    lvl = Math.Max(0, lvl - pulse);
                    if (lvl == 7 && rand(x, y, Math.Floor(t * 20)) < 0.5) continue;
                    p.px(x, y, lvlC[lvl]);
                }
                if (y % 12 == 0) p.glow(cx, y, w0 * 2.4 + 8, GLOW, 0.28 * clamp(w0 / 12));
            }
            p.glow(0, -h * 0.45, 92, GLOW, 0.3 * clamp(w0 / 12));
        }

        private void cracksDraw(Painter p)
        {
            var k = heat(t);
            if (k <= -0.05) return;
            foreach (var c in cracks)
            {
                var n = Math.Floor(c.pts.Count * clamp((t - c.t0) / c.grow));
                for (var i = 1; i < n; i++)
                {
                    double u = (double)i / c.pts.Count, hot = k * (1 - 0.45 * u), x0 = c.pts[i - 1][0], y0 = c.pts[i - 1][1], x1 = c.pts[i][0], y1 = c.pts[i][1];
                    if (hot < 0)
                    {
                        // cooled: soot that fades away
                        var a = 1 + hot * 3;
                        if (a > 0) p.line(x0, y0, x1, y1, SOOT, a);
                        continue;
                    }
                    var col = hot > 0.85 ? H[1] : hot > 0.65 ? H[2] : hot > 0.45 ? H[4] : hot > 0.25 ? H[5] : hot > 0.1 ? H[6] : H[7];
                    // the crack: a hot seam with a darker glowing lip, wider near the middle
                    if (truthy(c.w) && i < c.pts.Count * 0.5 && hot > 0.2)
                    {
                        p.line(x0, y0 + 1, x1, y1 + 1, hot > 0.6 ? H[5] : H[6]);
                        p.line(x0, y0 - 1, x1, y1 - 1, H[7]);
                    }
                    p.line(x0, y0, x1, y1, col);
                    if (i % 2 == 0) p.glow(x1, y1, 5 + 7 * hot, GLOW, 0.3 * hot);
                }
            }
            // the floor glows from beneath while it's hot
            if (k > 0) floorLight(p, 0, 0.5, 44, 8, GLOW, 0.35 * k);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the charge: the crust in the middle glows, little flames lick out of it, heat leaks up the cracks
            if (t < ERUPT && R.chance(0.6 * dt * 60 * smooth(0.15, ERUPT, t))) ps.spawn(P.FIRE, R.range(-5, 5), -1, R.range(-6, 6), -R.range(20, 45), R.range(0.15, 0.3), 0, R.range(1, 2.2));
            if (t < ERUPT && R.chance(0.5 * dt * 60 * smooth(0, ERUPT, t)))
            {
                var c = R.pick(cracks);
                var i = R.Int(0, Math.Floor(c.pts.Count * clamp((t - c.t0) / c.grow)) - 1);
                if (i >= 0)
                {
                    double x = c.pts[i][0], y = c.pts[i][1];
                    if (R.chance(0.5)) ps.spawn(P.FIRE, x, y - 1, R.range(-5, 5), -R.range(15, 35), R.range(0.15, 0.3), 0, R.range(0.8, 1.6));
                    else ps.spawn(P.EMBER, x, y - 1, R.range(-15, 15), -R.range(30, 70), R.range(0.5, 1), H[3], 1);
                }
            }
            if (!erupted && t >= ERUPT)
            {
                erupted = true;
                lights.add(0, -40, 90, WARM, 0.7, 0.6);
                lights.add(0, -8, 44, WHITE, 0.7, 0.1);
                for (var i = 0; i < 70; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.1, 1.1), sp = R.range(100, 260);
                    ps.spawn(P.SPARK, R.range(-4, 4), -2, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.7));
                }
                for (var i = 0; i < 18; i++) bits.add(new Bit { kind = B.CHUNK, x = R.range(-6, 6), y = -2, vx = R.range(-110, 110), vy = -R.range(150, 330), g = 1, drag = 0.4, bounce = 0.3, life = R.range(1.6, 2.4), a = R.range(0, TAU), va = R.range(-16, 16), s = R.Int(1, 3) });
                for (var i = 0; i < 60; i++)
                {
                    double a = -Math.PI / 2 + R.range(-0.9, 0.9), sp = R.range(80, 260);
                    ps.spawn(P.GRIT, R.range(-5, 5), -1, cos(a) * sp, sin(a) * sp, R.range(1, 1.8), R.pick(new[] { st.light, st.body, st.body, st.shade }), R.chance(0.4) ? 2 : 1);
                }
                for (var i = 0; i < 14; i++)
                {
                    var s = R.sign();
                    ps.spawn(P.SMOKE, s * R.range(2, 10), -R.range(1, 4), s * R.range(40, 110), -R.range(2, 10), R.range(1, 1.8), st.dust, R.range(4, 7), R.range(0, 0.06), PF.BIG);
                }
            }
            // the roar: flame shed off the sides, a billowing cap, embers spewed high
            double h = height(t), w = width(t);
            if (t > ERUPT && t < GONE && h > 4)
            {
                if (R.chance(0.9 * dt * 60))
                {
                    var s = R.sign();
                    var y = -R.range(4, h * 0.9);
                    ps.spawn(P.FIRE, s * w * R.range(0.7, 1.1), y, s * R.range(15, 40), -R.range(30, 70), R.range(0.25, 0.5), 0, R.range(1.6, 3.2), 0, R.chance(0.35) ? PF.SMOKES : 0);
                }
                if (R.chance(0.7 * dt * 60)) ps.spawn(P.FIRE, R.range(-w, w), -h + R.range(0, 6), R.range(-20, 20), -R.range(30, 80), R.range(0.35, 0.7), 0, R.range(3, 5.5), 0, R.chance(0.6) ? PF.SMOKES | (t < FALL - 0.3 ? PF.BIG : 0) : 0);
                if (t < FALL && R.chance(0.5 * dt * 60)) ps.spawn(P.EMBER, R.range(-w, w) * 0.6, -h + 4, R.range(-60, 60), -R.range(50, 110), R.range(0.7, 1.3), H[3], R.chance(0.2) ? 2 : 1);
            }
            // the collapse: the falling top breaks into puffs that roll off as smoke
            if (t >= FALL && !fell) fell = true;
            if (fell && t < GONE - 0.1 && R.chance(1.6 * dt * 60)) ps.spawn(P.FIRE, R.range(-w - 2, w + 2), -h - R.range(0, 8), R.range(-30, 30), -R.range(10, 50), R.range(0.4, 0.75), 0, R.range(3.5, 6.5), 0, PF.SMOKES);
            bits.update(dt);
            foreach (var b in bits.list)
                if (b.rest && !b.flag)
                {
                    b.flag = true; // dusted
                    for (var i = 0; i < 3; i++) ps.spawn(P.DUST, b.x + R.range(-1.5, 1.5), -0.5, R.sign() * R.range(8, 35), -R.range(2, 18), R.range(0.3, 0.6), st.dust, R.range(1.3, 2.6));
                }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            cracksDraw(p);
            simDraw(p, ps, H, "back");
            var k = (t - ERUPT) / 0.45;
            if (k > 0 && k < 1) band(p, 0, 0.5, 84 * ease.outCubic(k), 0.18, Math.Max(1, 4 * (1 - k)), 1.15 - k, new[] { st.body, st.light, H[4], H[1] }, g => sin(g) < 0);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            column(p);
            foreach (var b in bits.list) rock(p, b, st);
            simDraw(p, ps, H, "front");
            var k = (t - ERUPT) / 0.45;
            if (k > 0 && k < 1) band(p, 0, 0.5, 84 * ease.outCubic(k), 0.18, Math.Max(1, 4 * (1 - k)), 1.15 - k, new[] { st.body, st.light, H[4], H[1] }, g => sin(g) >= 0, k < 0.15);
            // the eruption's white flash at the foot
            var f = (t - ERUPT) / 0.08;
            if (f > 0 && f < 1)
            {
                p.ellipse(0, -2, 16 * (1 - f * 0.3), 6, H[2]);
                p.ellipse(0, -3, 11 * (1 - f * 0.3), 4, f < 0.5 ? WHITE : H[1]);
            }
            lights.draw(p);
        }
    }
}
