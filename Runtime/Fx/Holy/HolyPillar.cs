// port-of: src/fx/holy/holy-pillar.js@0bb153e1bc9959fcbc492c18cf6689260bff39db
using System;
using static PixelFx.Px;
using static PixelFx.Effects.HolyLib;

namespace PixelFx.Effects
{
    public sealed class HolyPillar : Effect
    {
        public const string ID = "holy/holy-pillar";

        private static readonly Meta META = new Meta
        {
            name = "Holy pillar",
            desc = "Light breaks through from above: a sun opens at the top and a fan of shafts converges on the mark, pulsing, while a sigil burns on the floor; then the fan folds shut.",
            tags = new[] { "holy", "pillar", "light", "rays", "aoe", "sigil", "ground", "one-shot" },
            size = new double[] { 192, 232 },
            origin = new double[] { 96, 204 },
            duration = 3.5,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = GOLD, ["shafts"] = 7.0, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double TOP = -204, PY = -1, SUN = TOP + 38, SY = 0.24, RX = 26;
        // the sun opens, the fan unfolds and pours down, it holds and pulses, folds shut, the light lifts away
        private const double OPEN = 0.3, HIT = 0.66, FOLD = 2.05, SHUT = 2.45, LIFT = 2.75, DMAX = PY - TOP;
        private static double frac(double x) => x - Math.Floor(x);

        private sealed class Shaft
        {
            public double th, spread, b, ph, far;
        }

        private sealed class Mote
        {
            public double x, y, v, amp, f, ph;
        }

        private int[] C, WING;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private Feathers feathers;
        private Shaft[] shafts;
        private Mote[] motes;
        private float[] row;
        private byte[] core;
        private double t;
        private bool hit, shut, glinted;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            var N = Math.Max(3, i32(o.num("shafts")));
            R = new Rng(o.num("seed"));
            var mid = (N - 1) / 2.0;
            WING = new[] { C[2], C[3], C[4], C[5], C[6], WHITE };
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[3] } });
            lights = new Lights();
            feathers = new Feathers(R, 0);
            // the shafts: spread angle, how fast each widens, how bright, its pulse offset
            shafts = new Shaft[N];
            for (var i = 0; i < N; i++)
            {
                double off = i - mid, far = Math.Abs(off) / mid;
                shafts[i] = new Shaft
                {
                    th = off * (0.4 / mid) + R.range(-0.02, 0.02),
                    spread = R.range(0.05, 0.085) * (1 - far * 0.25),
                    b = (1 - far * 0.35) * R.range(0.8, 1),
                    ph = R.range(0, 1),
                    far = far,
                };
            }
            motes = new Mote[72];
            for (var i = 0; i < 72; i++)
                motes[i] = new Mote { x = R.range(-80, 80), y = R.range(0, 1), v = R.range(7, 18), amp = R.range(0.5, 2.5), f = R.range(0.6, 1.5), ph = R.range(0, TAU) };
            for (var i = 0; i < 6; i++)
                feathers.add(new Feather
                {
                    x = R.range(-46, 46), y = R.range(-150, -100), vx = R.range(-8, 8), vy = R.range(0, 8),
                    a = R.range(-0.4, 0.4), len = R.range(7, 9), wid = R.range(1.9, 2.3), life = R.range(1.4, 1.7),
                    sink = R.range(26, 36), back = i % 3 == 0, delay = HIT + 0.1 + i * 0.16 + R.range(0, 0.08),
                });
            row = new float[192];
            core = new byte[192];
            t = 0;
            hit = false;
            shut = false;
            glinted = false;
        }

        // each shaft's angle now: unfolding from the middle with an overshoot, folding back shut at the end
        private static double angle(Shaft s, double tt)
        {
            double st = s.far * 0.1, open = ease.outBack(seg(tt, OPEN + st, OPEN + st + 0.42), 1.5), fold = ease.inOutCubic(seg(tt, FOLD - s.far * 0.1, SHUT));
            return s.th * open * (1 - fold);
        }

        // how far down each shaft the light reaches (it pours from the sky), and where it lifts away at the end
        private static double frontD(Shaft s, double tt) => DMAX * (1 - ease.inQuad(seg(tt, OPEN + s.far * 0.06, HIT + s.far * 0.06)));
        private static double liftD(double tt) => DMAX * ease.inQuad(seg(tt, SHUT + 0.05, LIFT));
        private static double fade(double tt) => smooth(OPEN, OPEN + 0.1, tt) * (1 - smooth(LIFT - 0.05, LIFT + 0.05, tt));
        private static double width(Shaft s, double d, double tt) => (1.4 + d * s.spread) * lerp(1, 0.25, smooth(SHUT, LIFT, tt));

        // brightness along a shaft: a pulse of light runs down each one, one after another
        private static double pulse(Shaft s, double d, double tt)
        {
            if (tt < HIT || tt > SHUT) return 1;
            var D = DMAX * (1 - frac((tt - HIT) / 0.6 + s.ph));
            return 1 + 0.9 * exp(-pow((d - D) / 12, 2));
        }

        // light of all the shafts at a point (for motes)
        private double lightAt(double x, double y)
        {
            var dy = PY - y;
            if (dy <= 0) return 0;
            double I = 0;
            foreach (var s in shafts)
            {
                double a = angle(s, t), d = dy / cos(a), xc = tan(a) * dy, hw = width(s, d, t) / 2 / cos(a);
                if (d < liftD(t) || d < frontD(s, t)) continue;
                var v = (x - xc) / hw;
                if (Math.Abs(v) < 1) I += (1 - v * v) * s.b;
            }
            return I * fade(t);
        }

        private void fan(Painter p)
        {
            var k = fade(t);
            if (k <= 0) return;
            var lift = liftD(t);
            for (var y = (int)Math.Ceiling(TOP); y < PY; y++)
            {
                var dy = PY - (y + 0.5);
                Array.Clear(row, 0, 192);
                Array.Clear(core, 0, 192);
                var any = false;
                foreach (var s in shafts)
                {
                    double a = angle(s, t), ca = cos(a), d = dy / ca;
                    if (d < lift || d < frontD(s, t) - 6) continue;
                    double xc = tan(a) * dy, hw = width(s, d, t) / 2 / ca, soft = smooth(frontD(s, t) - 6, frontD(s, t) + 4, d) * smooth(lift, lift + 6, d);
                    var I0 = s.b * pulse(s, d, t) * soft * k;
                    for (var x = (int)Math.Floor(xc - hw); x <= Math.Ceiling(xc + hw); x++)
                    {
                        double v = (x + 0.5 - xc) / hw;
                        var i = x + 96;
                        if (i < 0 || i >= 192 || Math.Abs(v) >= 1) continue;
                        row[i] = (float)(row[i] + I0 * pow(1 - v * v, 1.3));
                        any = true;
                    }
                    var ci = roundi(xc - 0.5) + 96;
                    if (ci >= 0 && ci < 192) core[ci] = (byte)Math.Max((int)core[ci], (int)Math.Min(255.0, I0 * 200));
                }
                if (!any) continue;
                for (var i = 0; i < 192; i++)
                {
                    var I = row[i];
                    if (I < 0.02) continue;
                    var x = i - 96;
                    p.blend(x, y, C[6], Math.Min(0.6, I * 0.38));
                    p.light(x, y, C[4], Math.Min(0.9, I * 0.32));
                    // a fine bright line runs down the middle of each shaft
                    if (core[i] != 0) p.dot(x, y, core[i] > 150 ? WHITE : C[6], Math.Min(1, core[i] / 180.0));
                }
            }
            // where the shafts converge, the light gathers to a point
            if (t > HIT - 0.05) p.glow(0, PY - 3, 20, C[5], 0.5 * k);
        }

        // the sun: a halo that opens at the top like an iris, rays ticking round it, then closes with a glint
        private void sun(Painter p)
        {
            var r = 15 * ease.outBack(seg(t, 0.02, 0.45), 1.8) * (1 - ease.inBack(seg(t, SHUT, LIFT + 0.1), 1.5));
            if (r > 0.5)
            {
                var spin = t * 0.6;
                p.glow(0, SUN, Math.Min(32, r * 3), C[4], 0.5);
                p.glow(0, SUN, r * 1.4, WHITE, 0.35);
                p.circle(0, SUN, r * 0.45, WHITE);
                oval(p, 0, SUN, r * 0.62, r * 0.62, C[6], 1);
                oval(p, 0, SUN, r, r, colorFn(g => sin(g * 6 + spin * 4) > 0.5 ? WHITE : C[5]), 1);
                for (var j = 0; j < 16; j++)
                {
                    double g = spin + (j * TAU) / 16, l = j % 2 != 0 ? 3 : 6;
                    p.line(cos(g) * (r + 2), SUN + sin(g) * (r + 2), cos(g) * (r + 2 + l), SUN + sin(g) * (r + 2 + l), colorFn(u => u < 0.4 ? C[6] : C[4]), alphaFn(u => 1.1 - u));
                }
            }
            if (t > LIFT && t < LIFT + 0.3) sparkle(p, 0, SUN, 10 * (1 - (t - LIFT) / 0.3), WHITE, C[5], 0.6);
        }

        // the sigil burning on the floor: two rings and a turning band of marks; white-hot, then gold, then cooling
        private void sigil(Painter p, bool back)
        {
            if (t < HIT) return;
            double u = seg(t, HIT, HIT + 0.2), heat = 1 - smooth(SHUT, SHUT + 0.8, t), outv = 1 - smooth(SHUT + 0.4, SHUT + 1, t);
            if (outv <= 0) return;
            var keep = back ? FAR : NEAR;
            // it burns in round from the front, both ways
            bool burnt(double g) => Math.Abs((((g - Math.PI / 2 + Math.PI) % TAU + TAU) % TAU) - Math.PI) <= u * Math.PI + 0.01;
            int col(double g, bool hot)
            {
                if (!burnt(g)) return 0;
                var flick = rand(round(g * 40), Math.Floor(t * 20)) < 0.18;
                return t < HIT + 0.08 || (flick && heat > 0.4) ? WHITE : heat > 0.6 ? (hot ? C[6] : C[5]) : heat > 0.3 ? C[4] : heat > 0.1 ? C[3] : C[2];
            }
            bool keepBurnt(double g) => keep(g) && burnt(g);
            oval(p, 0, 0, RX, RX * SY, colorFn(g => col(g, true)), outv, keepBurnt);
            oval(p, 0, 0, RX * 0.72, RX * 0.72 * SY, colorFn(g => col(g, false)), outv, keepBurnt);
            // marks between the rings, turning slowly
            for (var j = 0; j < 12; j++)
            {
                var g = t * 0.35 + (j * TAU) / 12;
                if (!keep(g) || !burnt(g)) continue;
                double r0 = RX * 0.78, r1 = RX * (j % 3 == 0 ? 0.95 : 0.88);
                var c = col(g, j % 2 == 0);
                if (c != 0) p.line(cos(g) * r0, sin(g) * r0 * SY, cos(g) * r1, sin(g) * r1 * SY, c, outv);
            }
            if (!back)
            {
                for (var i = -2; i <= 2; i++) p.glow(i * RX * 0.45, -2, 16, C[4], (0.34 - Math.Abs(i) * 0.05) * outv * (0.5 + 0.5 * heat));
                p.glow(0, -1, 10, WHITE, 0.3 * heat * outv);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // light gathers to the sun as it opens
            if (t < OPEN + 0.1 && R.chance(0.5))
            {
                double a = R.range(0, TAU), D = R.range(22, 34), x = cos(a) * D, y = SUN + sin(a) * D, T = R.range(0.18, 0.28), v = ((D - 10) * 3) / (exp(3 * T) - 1);
                ps.spawn(P.STREAK, x, y, (-x / D) * v, ((SUN - y) / D) * v, T, R.chance(0.5) ? C[6] : C[5]);
            }
            if (!hit && t >= HIT)
            {
                hit = true;
                lights.add(0, -30, 64, C[5], 0.85, 0.5);
                lights.add(0, -6, 30, WHITE, 0.8, 0.12);
                for (var i = 0; i < 26; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.2, 1.2), sp = R.range(70, 190);
                    ps.spawn(P.SPARK, R.range(-3, 3), -2, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.6));
                }
            }
            // while it holds: embers off the burning sigil, a few feathers drifting down through the shafts
            if (t > HIT && t < SHUT + 0.1 && R.chance(0.35))
            {
                double g = R.range(0, TAU), r = RX * (R.chance(0.5) ? 1 : 0.72);
                ps.spawn(P.EMBER, cos(g) * r, sin(g) * r * SY - 1, R.range(-6, 6), -R.range(12, 30), R.range(0.5, 0.8), C[5], 1, 0, sin(g) < 0 ? 4 : 0);
            }
            if (t > HIT && t < FOLD && R.chance(0.05)) ps.spawn(P.STAR, R.range(-1, 1) * 40, -R.range(20, 160), 0, R.range(2, 8), R.range(0.3, 0.6), R.chance(0.5) ? WHITE : C[6], R.range(0.8, 1.8));
            // the fan snaps shut on the mark: a flash where the shafts become one
            if (!shut && t >= SHUT)
            {
                shut = true;
                lights.add(0, -60, 70, C[5], 0.7, 0.35);
                for (var i = 0; i < 12; i++) ps.spawn(P.STAR, R.range(-4, 4), -R.range(10, 170), R.range(-25, 25), R.range(-10, 10), R.range(0.4, 0.8), R.chance(0.5) ? WHITE : C[6], R.range(0.8, 2));
            }
            if (!glinted && t >= LIFT)
            {
                glinted = true;
                lights.add(0, SUN, 40, WHITE, 0.6, 0.2);
            }
            ps.update(dt);
            feathers.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            fan(p);
            sigil(p, true);
            feathers.draw(p, WING, "back");
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            sigil(p, false);
            // dust motes drifting down, lit only where a shaft catches them
            foreach (var m in motes)
            {
                double y = TOP + wrap(m.y * DMAX + t * m.v, DMAX), x = m.x + sin(t * m.f + m.ph) * m.amp, I = lightAt(x, y);
                if (I < 0.2) continue;
                p.dot(x, y, I > 0.7 ? WHITE : C[6], Math.Min(1, I * 1.3));
                p.light(x, y, C[5], 0.4 * Math.Min(1, I));
            }
            sun(p);
            if (t > HIT - 0.02 && t < HIT + 0.25) sparkle(p, 0, PY - 2, 12 * (1 - (t - HIT) / 0.25), WHITE, C[5], 0.7);
            if (t > SHUT && t < SHUT + 0.2) sparkle(p, 0, PY - 2, 8 * (1 - (t - SHUT) / 0.2), WHITE, C[5], 0.5);
            feathers.draw(p, WING, "front");
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
