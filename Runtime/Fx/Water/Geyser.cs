// The column (a banded white core, strands running through it, light down its length) and the slam with its
// floor ring follow Sprite Fusion's open-source holy-light (https://www.spritefusion.com/pixel-art-vfx/holy-light),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/water/geyser.js@2840d89db09c6745a055d6dcc9238617dcc27953
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WaterLib;

namespace PixelFx.Effects
{
    public sealed class Geyser : Effect
    {
        public const string ID = "water/geyser";

        private static readonly Meta META = new Meta
        {
            name = "Geyser",
            desc = "A pool heaves and burbles faster and faster, then blasts a white column of water skyward with a churning foam head; it rains back down in drops and steam, slumps and sputters out.",
            tags = new[] { "water", "geyser", "eruption", "steam", "column", "nature", "one-shot" },
            size = new double[] { 184, 168 },
            origin = new double[] { 92, 146 },
            duration = 5,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = WATER, ["height"] = 100.0, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private const double SY = 0.22, G = 820, ERUPT = 1.15, FALL = 2.6, GONE = 3.3;
        // small spurts while it builds, and the sputters after: [time, height]
        private static readonly double[][] SPURTS = { new double[] { 0.46, 7 }, new double[] { 0.72, 12 }, new double[] { 0.92, 9 }, new double[] { 1.04, 15 }, new[] { GONE + 0.15, 15 }, new[] { GONE + 0.55, 8 } };
        private static readonly double[][] POP = { new double[] { 1, 0 }, new double[] { -1, 0 }, new[] { 0.7, -0.7 }, new[] { -0.7, -0.7 }, new double[] { 0, -1 } };

        private sealed class Plink
        {
            public double x, y, s, age;
        }

        private sealed class Pop
        {
            public double x, y, age, r;
        }

        private int[] C;
        private Rng R;
        private double HMAX, S, V0, t;
        private Particles ps;
        private Mist mist;
        private Lights lights;
        private Ripples rings;
        private Drops drops;
        private readonly List<Plink> plinks = new List<Plink>();
        private readonly List<Pop> pops = new List<Pop>();
        private readonly HashSet<string> done = new HashSet<string>();

        private static double poolR(double tt) => (12 + 7 * smooth(0, 1, tt) + 15 * ease.outCubic(clamp((tt - ERUPT) / 1.2))) * (1 - 0.25 * smooth(GONE, 4.6, tt));
        private static double poolK(double tt) => smooth(0, 0.2, tt) * (1 - smooth(4.0, 4.85, tt));

        // how tall the column stands: a fast blast, surging while it holds, slumping when the pressure goes
        private double top(double tt)
        {
            if (tt < ERUPT || tt > GONE) return 0;
            return HMAX * ease.outCubic(clamp((tt - ERUPT) / 0.3)) * (0.93 + 0.07 * noise(tt * 2.2, S)) * (1 - ease.inQuad(clamp((tt - FALL) / (GONE - FALL))));
        }

        private static double head(double tt) => smooth(ERUPT + 0.08, ERUPT + 0.3, tt) * (1 - smooth(FALL + 0.1, FALL + 0.45, tt));

        private static double spurt(double tt)
        {
            double h = 0;
            foreach (var sp in SPURTS) h = Math.Max(h, sp[1] * sin(Math.PI * clamp((tt - sp[0]) / 0.2)));
            return h;
        }

        private bool once(string key, double at)
        {
            if (done.Contains(key) || t < at) return false;
            done.Add(key);
            return true;
        }

        private bool emit(double rate, double dt) => R.chance(Math.Min(1, rate * dt));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed"));
            HMAX = o.num("height");
            S = o.num("seed");
            ps = new Particles(new ParticlesOpts { rng = R });
            mist = new Mist();
            lights = new Lights();
            rings = new Ripples(SY);
            plinks.Clear();
            pops.Clear();
            V0 = Math.Sqrt(2 * G * HMAX);
            t = 0;
            drops = new Drops(sy: SY, g: G, onLand: d =>
            {
                var inPool = hypot(d.x, d.z) < poolR(t);
                rings.add(d.x, d.z, 0.6, (inPool ? 2.5 : 1.5) + d.s * 1.6, 0.32 + d.s * 0.1, n: 1, k: inPool ? 0.95 : 0.7, hot: 0.05);
                plinks.Add(new Plink { x = d.x, y = d.z * SY, s = d.s, age = 0 });
                if (d.s > 1 && !d.small)
                    for (var i = 0; i < 2; i++)
                    {
                        double a = R.range(0, TAU), v = R.range(8, 28);
                        drops.add(new Drop { x = d.x, z = d.z, h = 0.5, vx = cos(a) * v, vz = sin(a) * v, vh = R.range(45, 95), s = 1, small = true, life = 1 });
                    }
            });
            done.Clear();
        }

        // the column: a white core banded out to blue edges, shadowed on the right; 1 px strands whose streaks run up
        // in jet time (fast and long low down, bunching where the water slows near the top); it spreads as it rises,
        // its sides ragged and running, a sway through it, light all the way up
        private void column(Painter p, double H, double thin)
        {
            if (H < 1) return;
            double tau(double hh) => (V0 - Math.Sqrt(Math.Max(0, V0 * V0 - 2 * G * Math.Min(hh, HMAX * 0.96)))) / G;
            var LVL = new[] { WHITE, C[6], C[5], C[4], C[3] };
            p.shade(-22, -H - 2, 22, 0, (x, y, out_) =>
            {
                double h = -y, v = h / H, sway = noise(t * 1.6 + h * 0.025, S + 5) * 2.5 * v;
                var rag = noise2(h * 0.2 - t * 11, x < sway ? 3 : 7, S + 6) * (0.5 + 1.8 * v);
                double w = (3.6 + 7.5 * pow(v, 1.8)) * thin + rag, q = (x - sway) / Math.Max(1, w), aq = Math.Abs(q);
                if (aq > 1) return 0;
                var X = Math.Floor(x);
                double streak = noise2(X * 1.618 + 0.3, (tau(h) - t) * 14, S), body = noise2(Math.Floor((x + 40) / 2) * 2.3, (tau(h) - t) * 5, S + 1);
                var lvl = aq < 0.42 ? 0 : aq < 0.7 ? 1 : aq < 0.9 ? 2 : 3;
                if (q > 0.38) lvl++;
                if (streak > 0.28) lvl--;
                if (body < -0.4) lvl++;
                out_.c = LVL[(int)clamp(lvl, 0, 4)];
                return 0;
            });
            p.glowLine(0, 0, 0, -H, 16 + 8 * thin, C[5], 0.12 * thin);
        }

        // the head: water boiling over at the top and falling back round the column in an umbrella of streaks, foam
        // billows churning in it, shadowed underneath, lit on top
        private void foamHead(Painter p, double H, double k, bool back)
        {
            if (k <= 0.01 || H < 4) return;
            if (back)
            {
                // the umbrella: streaks pouring off the rim of the head, running down and thinning out
                for (var i = 0; i < 16; i++)
                {
                    double side = i % 2 != 0 ? 1 : -1, x0 = side * (5 + 9 * rand(i, S + 20)) * k, len = (14 + 26 * rand(i, S + 21)) * k, speed = 70 + 50 * rand(i, S + 22);
                    for (var j = 0; j < 3; j++)
                    {
                        double f = (t * speed / len + j / 3.0 + rand(i, S + 23)) % 1, y0 = -H + 2 + f * len, x = x0 + side * f * f * 6, L = 1 + 4 * f * (1 - f) * 2;
                        if (f < 0.85) p.line(x, y0, x + side * 0.6, y0 + L, f < 0.4 ? C[6] : f < 0.7 ? C[5] : C[4]);
                    }
                }
            }
            var dim = new[] { C[0], C[1], C[2], C[3], C[3], C[4], C[5], C[5] };
            for (var i = 0; i < 12; i++)
            {
                double a = (i / 12.0) * TAU + t * (i % 2 != 0 ? 1.3 : -1.1), z = sin(a);
                if ((z < 0) != back) continue;
                double rho = (3 + 7 * rand(i, S)) * k, x = cos(a) * rho * 1.25 + noise(t * 3 + i, S + 8) * 2.5;
                double y = -H + z * rho * 0.45 + (rho / 10) * 4 - 4 * (1 - rho / (10 * k)) + noise(t * 3 + i + 50, S + 9) * 2.5, r = (2 + 2.6 * rand(i, S + 2) + 0.7 * sin(t * 7 + i)) * k;
                if (back) billow(p, x, y, r, dim);
                else
                {
                    p.circle(x + r * 0.15, y + r * 0.25, r, C[4]);
                    p.circle(x, y, r * 0.82, rho > 6 * k ? C[5] : C[6]);
                    p.circle(x - r * 0.25, y - r * 0.3, r * 0.5, WHITE);
                }
            }
            if (!back) p.glow(0, -H - 2, 38, C[5], 0.34 * k);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            double H = top(t), hk = head(t), k = t / ERUPT;
            // building: bubbles burst on the heaving mound, faster and faster, steam starts to lift
            if (t < ERUPT && emit(1.5 + 9 * k * k, dt))
            {
                double a = R.range(0, TAU), r = R.range(0, 7), x = cos(a) * r, z = sin(a) * r;
                pops.Add(new Pop { x = x, y = z * SY - R.range(1, 3), age = 0, r = R.range(1, 2) });
                rings.add(x, z, 1, R.range(5, 9), 0.55, n: 1, k: 0.85);
                for (var i = 0; i < R.Int(1, 3); i++) drops.add(new Drop { x = x, z = z, h = 2, vx = R.range(-25, 25), vz = R.range(-15, 15), vh = R.range(50, 120), s = 1, small = true, life = 1 });
            }
            if (t < ERUPT && emit(3 + 7 * k, dt)) mist.add(R.range(-8, 8), -R.range(1, 5), R.range(-10, 10), -R.range(6, 18), 2, R.range(5, 9), R.range(0.9, 1.5), C[6], 0.22);
            for (var n = 0; n < SPURTS.Length; n++)
            {
                double s0 = SPURTS[n][0], hs = SPURTS[n][1];
                if (once("spurt" + n, s0 + 0.08))
                    for (var i = 0; i < 3 + round(hs / 4); i++)
                    {
                        double a = R.range(0, TAU), v = R.range(10, 40);
                        drops.add(new Drop { x = 0, z = 0, h = hs * 0.8, vx = cos(a) * v, vz = sin(a) * v, vh = R.range(20, 90), s = R.chance(0.3) ? 2 : 1 });
                    }
            }
            if (once("erupt", ERUPT))
            {
                // the blast: light, a ring thrown across the ground, water flung high, steam rolling out
                lights.add(0, -26, 64, C[5], 0.85, 0.6);
                lights.add(0, -4, 28, WHITE, 0.75, 0.1);
                rings.add(0, 0, 6, 40, 1.2, n: 2, gap: 3, k: 1.2, hot: 0.12, glint: 1);
                for (var i = 0; i < 44; i++)
                {
                    double a = R.range(0, TAU), v = R.range(30, 120);
                    drops.add(new Drop { x = cos(a) * 3, z = sin(a) * 3, h = R.range(2, 10), vx = cos(a) * v, vz = sin(a) * v, vh = R.range(180, 400), s = R.chance(0.15) ? 3 : R.chance(0.35) ? 2 : 1, delay = R.range(0, 0.12) });
                }
                for (var i = 0; i < 12; i++)
                {
                    double s = i % 2 != 0 ? 1 : -1;
                    mist.add(s * R.range(3, 9), -R.range(1, 6), s * R.range(30, 80), -R.range(4, 18), 3, R.range(9, 14), R.range(1.2, 1.9), R.chance(0.5) ? C[6] : WHITE, 0.3, R.range(0, 0.15));
                }
                for (var i = 0; i < 14; i++) ps.spawn(P.STAR, R.range(-16, 16), -R.range(8, 80), R.range(-10, 10), -6, R.range(0.3, 0.7), R.chance(0.5) ? WHITE : C[6], R.range(1, 2.6), R.range(0.05, 0.5));
            }
            // holding: the head sheds drops that rain back down, spray hangs off the column, steam pours off the top
            if (hk > 0)
            {
                if (emit(60 * hk, dt))
                {
                    double a = R.range(0, TAU), v = R.range(10, 60);
                    drops.add(new Drop { x = R.range(-9, 9), z = R.range(-4, 4), h = H + R.range(-8, 3), vx = cos(a) * v, vz = sin(a) * v, vh = R.range(-40, 60), s = R.chance(0.08) ? 3 : R.chance(0.3) ? 2 : 1 });
                }
                if (emit(9 * hk, dt)) mist.add(R.range(-8, 8), -H + R.range(-6, 2), R.range(-34, 34), -R.range(14, 34), 3, R.range(8, 13), R.range(0.9, 1.4), R.chance(0.6) ? C[6] : WHITE, 0.2);
                if (emit(5 * hk, dt)) mist.add(R.sign() * R.range(3, 9), -R.range(1, 6), R.sign() * R.range(20, 50), -R.range(2, 10), 3, R.range(8, 12), R.range(1, 1.6), C[6], 0.22);
                if (emit(40 * hk, dt))
                {
                    double s = R.sign(), hh = R.range(8, H * 0.95);
                    ps.spawn(P.FLAKE, s * (3 + 6 * pow(hh / H, 1.8)), -hh, s * R.range(10, 45), R.range(-20, 10), R.range(0.6, 1.2), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 1.3));
                }
                if (emit(4 * hk, dt)) rings.add(R.range(-2, 2), R.range(-2, 2), 4, poolR(t) * R.range(0.7, 1), 0.9, n: 1, k: 0.8);
                if (emit(7 * hk, dt)) ps.spawn(P.STAR, R.range(-14, 14), -R.range(10, H + 8), R.range(-6, 6), -4, R.range(0.25, 0.55), R.chance(0.4) ? WHITE : C[6], R.range(0.8, 2.2), 0);
            }
            if (once("collapse", FALL + 0.12))
            {
                // the head falls apart: a heavy rain of drops all at once
                for (var i = 0; i < 40; i++)
                {
                    double a = R.range(0, TAU), v = R.range(15, 80);
                    drops.add(new Drop { x = R.range(-6, 6), z = R.range(-3, 3), h = top(t) + R.range(-8, 4), vx = cos(a) * v, vz = sin(a) * v, vh = R.range(-40, 60), s = R.chance(0.12) ? 3 : R.chance(0.35) ? 2 : 1, delay = R.range(0, 0.25) });
                }
                for (var i = 0; i < 6; i++) mist.add(R.range(-8, 8), -top(t) + R.range(-6, 6), R.range(-34, 34), -R.range(10, 26), 4, R.range(9, 13), R.range(0.8, 1.2), C[6], 0.18);
            }
            for (var i = pops.Count - 1; i >= 0; i--)
                if ((pops[i].age += dt) > 0.12) pops.RemoveAt(i);
            for (var i = plinks.Count - 1; i >= 0; i--)
                if ((plinks[i].age += dt) > 0.14) plinks.RemoveAt(i);
            drops.update(dt);
            rings.update(dt);
            mist.update(dt);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            // the pool: dark see-through water, a lit far rim
            double pr = poolR(t), pk = poolK(t);
            if (pk > 0)
                p.each(-pr, -pr * SY, pr, pr * SY, (x, y, sx, sy) =>
                {
                    var d = pow(x / pr, 2) + pow(y / (pr * SY), 2);
                    if (d > 1) return;
                    p.blendPx(sx, sy, d < 0.15 ? C[2] : C[1], 0.6 * pk * Math.Min(1, (1 - d) * 4));
                    if (y < 0 && d > 0.78 && d < 0.95) p.blendPx(sx, sy, C[4], 0.7 * pk);
                });
            rings.draw(p, C, -1);
            var u = (t - ERUPT) / 0.4;
            if (u > 0 && u < 1) ring(p, 0, 0.5, 6 + 42 * ease.outCubic(u), SY, 1.5 * (1 - u), C, n: 3, gap: 1.6 + 2 * u, half: -1, hot: u < 0.3, seed: 9);
            foamHead(p, top(t), head(t), true);
            drops.draw(p, C, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            double H = top(t), hk = head(t), k = clamp(t / ERUPT), thin = smooth(ERUPT, ERUPT + 0.12, t) * (1 - 0.55 * smooth(FALL, GONE, t));
            rings.draw(p, C, 1);
            var u = (t - ERUPT) / 0.4;
            if (u > 0 && u < 1) ring(p, 0, 0.5, 6 + 42 * ease.outCubic(u), SY, 1.5 * (1 - u), C, n: 3, gap: 1.6 + 2 * u, half: 1, hot: u < 0.3, seed: 9);
            // foam rides the pool round the foot of the column
            var fk = smooth(ERUPT, ERUPT + 0.3, t) * (1 - smooth(GONE - 0.3, 4.4, t));
            if (fk > 0) lace(p, 0, 0, 8 + 10 * fk, (8 + 10 * fk) * SY + 0.5, fk, C, t, S);
            // the heaving mound while it builds, beating faster
            if (t < ERUPT + 0.05)
            {
                double beat = pow(Math.Max(0, sin(t * (8 + 18 * k * k))), 3), rd = 4 + 3.5 * k + 1.5 * beat, hd = 1.5 + 3 * k + 3 * beat;
                p.shade(-rd - 1, -hd - 1, rd + 1, 0.5, (x, y, out_) =>
                {
                    double dx = x / rd, dy = y / hd, d = dx * dx + dy * dy;
                    if (d > 1 || y > 0.5) return 0;
                    // water heaving up: a white rim where it faces the light, a tinted body, shadow low on the right
                    var lit = -dx * 0.7 - dy * 0.7;
                    var rim = d > 0.68;
                    out_.c = rim ? (lit > 0.3 ? WHITE : lit > -0.15 ? C[6] : C[4]) : lit > 0.55 ? C[6] : lit > 0.12 ? C[5] : lit > -0.3 ? C[4] : C[3];
                    return 0;
                });
                p.px(-rd * 0.35, -hd * 0.6, WHITE);
                p.glow(0, -5, 16 + 16 * k + 8 * beat, C[5], 0.06 + 0.12 * k + 0.12 * beat);
            }
            // spurts while it builds and sputters as it dies: a short white jet with a bead on top
            var sp = spurt(t);
            if (sp > 1 && H < 1)
            {
                p.shade(-2, -sp - 1, 2, 0, (x, y, out_) =>
                {
                    var q = x / (1 + 0.8 * (1 + y / sp));
                    if (Math.Abs(q) > 1) return 0;
                    out_.c = q < -0.3 ? C[6] : q < 0.35 ? WHITE : C[5];
                    return 0;
                });
                p.circle(0, -sp, 1.3, C[6]);
                p.px(0, -sp - 1, WHITE);
                p.glowLine(0, 0, 0, -sp, 8, C[5], 0.3);
            }
            column(p, H, thin);
            // the foot: billows boil out round it
            if (hk > 0 || (H > 1 && t < GONE))
                for (var i = 0; i < 7; i++)
                {
                    double a = (i / 7.0) * TAU + t * 2.1, r = 4 + 2 * sin(t * 5 + i * 1.7), x = cos(a) * r * 1.3, y = sin(a) * r * SY - 2;
                    billow(p, x, y, (1.6 + 1.2 * rand(i, S + 4)) * Math.Max(hk, thin * 0.6), C);
                }
            foamHead(p, H, hk, false);
            foreach (var q in pops)
            {
                var g = q.age / 0.12;
                foreach (var dd in POP) p.dot(q.x + dd[0] * (q.r + 3 * g), q.y + dd[1] * (q.r + 3 * g), C[6], 1 - g);
            }
            foreach (var q in plinks)
            {
                var g = q.age / 0.14;
                if (g < 0.5) p.px(q.x, q.y, WHITE);
                if (q.s > 1) p.line(q.x, q.y - 1, q.x, q.y - 1 - 3 * (1 - g), g < 0.4 ? WHITE : C[6]);
                p.glow(q.x, q.y, 4, C[5], 0.25 * (1 - g));
            }
            drops.draw(p, C, "front");
            // the blast's first two frames: a white burst at the vent
            var f = (t - ERUPT) / 0.07;
            if (f >= 0 && f < 1)
            {
                p.circle(0, -4, 7 * (1 - f * 0.4), WHITE);
                p.ellipse(0, 0, 12, 2.6, colorFn(d => d < 0.6 ? WHITE : C[6]));
            }
            ps.draw(p);
            mist.draw(p, C[5]);
            lights.draw(p);
            // light: the column and its head, the pool round its foot
            if (H > 1) p.glowLine(0, 0, 0, -H, 26, C[4], 0.2 * thin);
            p.glow(0, -2, 46, C[4], 0.24 * Math.Max(hk, 0.3 * k * (t < ERUPT ? 1 : 0)));
            p.glow(0, 2, 60, C[3], 0.12 * poolK(t));
        }
    }
}
