// port-of: src/fx/holy/heal-aoe.js@5e7c9d9fa3dccdc9a73c541397f1dcc06a43f75c
using System;
using static PixelFx.Px;
using static PixelFx.Effects.HolyLib;

namespace PixelFx.Effects
{
    public sealed class HealAoe : Effect
    {
        public const string ID = "holy/heal-aoe";

        private static readonly Meta META = new Meta
        {
            name = "Healing ring",
            desc = "A seed of green light sinks into the floor and a soft ring rolls out from it; the floor glows where it passes and plus signs sprout and float up.",
            tags = new[] { "holy", "heal", "aoe", "ring", "plus", "ground", "one-shot" },
            size = new double[] { 256, 136 },
            origin = new double[] { 128, 104 },
            duration = 2.9,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = GREEN, ["reach"] = 104.0, ["seed"] = 6.0 },
        };

        public override Meta meta => META;

        private const double SY = 0.2, SEED = 0.3, ROLL = 1.0;

        private sealed class Site
        {
            public double x, z, t0, rise, life, sway;
            public int L, thick;
            public bool popped;
        }

        private sealed class Rider
        {
            public double a, w;
        }

        private int[] C, C2, C3, C07;
        private double REACH;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private Site[] sites;
        private Rider[] riders;
        private double t;
        private bool released;

        private double front(double tt) => tt < SEED ? 0 : REACH * ease.outCubic(seg(tt, SEED, SEED + ROLL));
        private double passed(double d) => SEED + ROLL * (1 - cbrt(1 - Math.Min(0.999, d / REACH)));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            C2 = new[] { C[2], C[3], C[4], C[5], C[6], C[7] };
            C3 = new[] { C[3], C[4], C[5], C[6], C[7] };
            C07 = new[] { C[0], C[1], C[2], C[3], C[4], C[5], C[6] };
            REACH = o.num("reach");
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            // where plus signs sprout: scattered over the floor, each waiting for the ring to reach it
            sites = new Site[26];
            for (var i = 0; i < 26; i++)
            {
                double a = R.range(0, TAU), d = REACH * Math.Sqrt(R.range(0.04, 0.92));
                var big = i % 5 < 2;
                sites[i] = new Site
                {
                    x = cos(a) * d, z = sin(a) * d, t0 = passed(d) + R.range(0, 0.06),
                    rise = R.range(18, 34), life = R.range(0.9, 1.3), sway = R.range(0, TAU),
                    L = big ? 3 + (i % 5 == 0 ? 1 : 0) : i % 5 == 2 ? 1 : 2, thick = big ? 3 : 1, popped = false,
                };
            }
            // the rolling ring carries little lights round with it
            riders = new Rider[14];
            for (var i = 0; i < 14; i++)
                riders[i] = new Rider { a = ((double)i / 14) * TAU + R.range(-0.2, 0.2), w = R.range(0.6, 1.1) * (i % 2 != 0 ? 1 : -1) };
            t = 0;
            released = false;
        }

        private void wash(Painter p)
        {
            // the floor glows behind the front and fades after it
            var fr = front(t);
            if (fr < 2 || t > 2.6) return;
            p.shade(-fr - 1, -fr * SY - 1, fr + 1, fr * SY + 1, (x, y, o) =>
            {
                var d = hypot(x, y / SY);
                if (d > fr) return 0;
                double age = t - passed(d), k = exp(-age / 0.35) * smooth(fr, fr - 6, d) * (1 - smooth(1.4, 1.9, t));
                if (k < 0.04) return 0;
                o.l = C[4];
                o.k = 0.32 * k;
                return 0;
            });
        }

        private void ring(Painter p, bool back)
        {
            if (t < SEED) return;
            double u = seg(t, SEED, SEED + ROLL + 0.25), fr = front(t), k = u < 0.7 ? 1 : (1 - u) / 0.3;
            if (k <= 0) return;
            var keep = back ? FAR : NEAR;
            band(p, 0, 0, fr, SY, Math.Max(2, 7 * (1 - u * 0.7)), k, C2, keep, t < SEED + 0.08);
            oval(p, 0, 0, fr + 1, (fr + 1) * SY, colorFn(g => sin(g) > 0.3 ? WHITE : C[6]), k * (back ? 0.7 : 1), keep);
            // a crest of light blades flickers up along the front as it rolls
            for (int j = 0, n = (int)Math.Ceiling(fr * 0.9); j < n; j++)
            {
                double g = ((double)j / n) * TAU;
                var near = sin(g) >= 0;
                if (near == back || rand(j, Math.Floor(t * 20)) > 0.45) continue;
                double x = cos(g) * fr, y = sin(g) * fr * SY, h = (1 + rand(j, 7) * 4) * k * (near ? 1 : 0.6);
                for (var i = 1; i <= h; i++) p.dot(x, y - i, i > h - 1 ? WHITE : C[6], k * (1.2 - i / (h + 1)));
            }
            // lights riding round the ring as it rolls
            foreach (var r in riders)
            {
                var g = r.a + r.w * (t - SEED) * 2.2;
                var near = sin(g) >= 0;
                if (near == back) continue;
                double x = cos(g) * fr, y = sin(g) * fr * SY;
                if (near) sparkle(p, x, y - 1, 2 + (sin(t * 9 + r.a * 5) > 0.3 ? 1 : 0), WHITE, C[6], 0.35 * k);
                else p.dot(x, y, C[6], k);
            }
            if (!back)
                for (var i = 0; i < 8; i++)
                {
                    var g = ((double)i / 8) * TAU;
                    p.glow(cos(g) * fr, sin(g) * fr * SY - 2, 16, C[4], 0.22 * k);
                }
        }

        private void sprouts(Painter p, bool back)
        {
            foreach (var s in sites)
            {
                var a = t - s.t0;
                if (a < 0 || a > s.life || (s.z < 0) != back) continue;
                double u = a / s.life, h = s.rise * ease.outCubic(u), x = s.x + sin(a * 4 + s.sway) * 1.5 * u, y = s.z * SY - 2 - h;
                double pop = ease.outBack(clamp(a / 0.12), 2.6), end = s.life - 0.15;
                var L = Math.Max(1, roundi(s.L * pop - (back ? 1 : 0)));
                if (a < 0.04) sparkle(p, x, y, 3, WHITE, C[6], 0.5);
                else if (a < end) plus(p, x, y, L, back && L < 3 ? 1 : s.thick, back ? C07 : C, back ? 0.8 : 1, !back && sin(a * 12 + s.sway * 3) > 0.8);
                else
                {
                    var v = (a - end) / 0.15;
                    p.dot(x + (2 + v * 5), y + (2 + v * 5) - v * 2, v < 0.4 ? WHITE : C[6], 1 - v);
                    p.dot(x + (2 + v * 5), y - (2 + v * 5) - v * 2, v < 0.4 ? WHITE : C[6], 1 - v);
                    p.dot(x - (2 + v * 5), y + (2 + v * 5) - v * 2, v < 0.4 ? WHITE : C[6], 1 - v);
                    p.dot(x - (2 + v * 5), y - (2 + v * 5) - v * 2, v < 0.4 ? WHITE : C[6], 1 - v);
                }
                // a thread of light still ties it to the floor while it rises
                if (u < 0.5)
                    for (double j = 1; j < h * (1 - u * 2); j += 1.5)
                        p.dot(s.x, s.z * SY - 2 - h + j + 3, C[5], (1 - j / h) * (1 - u * 2) * (back ? 0.5 : 0.8));
                p.glow(x, y, 7 + L * 2, C[5], (back ? 0.2 : 0.34) * (a < end ? 1 : 1 - (a - end) / 0.15));
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the seed gathers: motes slide in over the floor to a point that brightens
            if (t < SEED - 0.04 && R.chance(0.7))
            {
                double a = R.range(0, TAU), D = R.range(24, 48), x = cos(a) * D, y = sin(a) * D * SY - R.range(1, 8);
                double T = R.range(0.16, 0.24), l = orOne(hypot(x, y + 3)), v = (l * 3) / (exp(3 * T) - 1);
                ps.spawn(P.STREAK, x, y, (-x / l) * v, ((-3 - y) / l) * v, T, R.chance(0.5) ? C[6] : C[5]);
            }
            if (!released && t >= SEED)
            {
                released = true;
                lights.add(0, -16, 76, C[5], 0.85, 0.55);
                lights.add(0, -6, 28, WHITE, 0.8, 0.12);
                for (var i = 0; i < 10; i++) ps.spawn(P.MOTE, R.range(-2, 2), -R.range(2, 10), R.range(-25, 25), -R.range(80, 170), R.range(0.3, 0.6), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 1));
                for (var i = 0; i < 16; i++)
                {
                    double a = R.range(Math.PI * 1.05, Math.PI * 1.95), sp = R.range(40, 120);
                    ps.spawn(P.STAR, 0, -3, cos(a) * sp, sin(a) * sp, R.range(0.4, 0.8), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 2));
                }
            }
            foreach (var s in sites)
                if (!s.popped && t >= s.t0)
                {
                    s.popped = true;
                    // a splash of dew where each one breaks the floor
                    for (var i = 0; i < 3; i++) ps.spawn(P.STAR, s.x + R.range(-3, 3), s.z * SY - 1, R.range(-10, 10), -R.range(15, 40), R.range(0.3, 0.6), R.chance(0.5) ? WHITE : C[6], R.range(0.5, 1.2), 0, s.z < 0 ? 4 : 0);
                }
            // dew rising off the glowing floor behind the ring
            if (t > SEED + 0.1 && t < 1.9 && R.chance(0.35))
            {
                double fr = front(t), a = R.range(0, TAU), d = fr * Math.Sqrt(R.next());
                ps.spawn(P.EMBER, cos(a) * d, sin(a) * d * SY - 1, R.range(-5, 5), -R.range(10, 30), R.range(0.5, 1), C[5], 1, 0, sin(a) < 0 ? 4 : 0);
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            wash(p);
            ring(p, true);
            sprouts(p, true);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            ring(p, false);
            // the seed: a point of light pulsing on the floor, then a flare as it lets go
            if (t < SEED)
            {
                var k = t / SEED;
                sparkle(p, 0, -3, 2 + 4 * k * k, WHITE, C[6], 0.3 + 0.4 * k);
                p.glow(0, -3, 10 + 16 * k, C[4], 0.5 * k);
            }
            else if (t < SEED + 0.2) flare(p, 0, -3, 22 * pow(1 - (t - SEED) / 0.2, 1.5), 1 - (t - SEED) / 0.2, C3);
            // as it lets go, a jet of light leaps out of the floor, lets go of it and dissolves upward
            var g = seg(t, SEED, SEED + 0.5);
            if (g > 0 && g < 1)
            {
                double top = -4 - 46 * ease.outCubic(Math.Min(1, g * 2.2)) - 10 * g, bot = -2 - 50 * ease.inQuad(seg(g, 0.35, 1)), w = 1 + 2.4 * (1 - g);
                if (bot - top > 2)
                {
                    p.beam(0, bot, 0, top, w * 2, colorFn((u, v) => v < 0.45 ? WHITE : u > 0.8 ? C[5] : C[6]));
                    p.glowLine(0, bot, 0, top, 12, C[5], 0.55 * (1 - g));
                    sparkle(p, 0, top, 4 * (1 - g) + 1, WHITE, C[6], 0.5 * (1 - g));
                }
            }
            sprouts(p, false);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
