// The impact's particle recipe (fire puffs that cool into smoke, sparks, embers, burning brands that land and
// keep burning, rocks, grit, dust, scorch) is adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/meteor.js@8b88172ce84b477c859cafe32755a2f72c75a250
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class Meteor : Effect
    {
        public const string ID = "fire/meteor";

        private static readonly Meta META = new Meta
        {
            name = "Meteor",
            desc = "A burning rock streaks in from the upper left in a comet of fire and smashes into the floor: a white flash, a fireball, rocks and brands thrown, a glowing crater that cools.",
            tags = new[] { "fire", "meteor", "impact", "explosion", "spell", "debris", "one-shot" },
            size = new double[] { 272, 232 },
            origin = new double[] { 150, 208 },
            duration = 5,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["stone"] = "#4a3f69",
                ["rock"] = new[] { "#120e16", "#2a2230", "#463a4a", "#6a5a66" },
                ["seed"] = 9.0,
            },
        };

        public override Meta meta => META;

        private const double HIT = 0.62, FROM_X = -112, FROM_Y = -142;
        private static readonly int SOOT = hex("#0d0a12"), SOOT2 = hex("#17121d"), OUTLINE = hex("#1a1422"), WARM = rgb(255, 176, 96);
        private static readonly double[][] COMET = { new[] { 36, 7, 0.0 }, new[] { 26, 7.5, -2.5 }, new[] { 26, 7.5, 2.5 }, new[] { 16, 8, 0.0 } };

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

        private int[] H, RK, CRATER;
        private Stone st;
        private Rng R;
        private double S, ux, uy;
        private Particles ps;
        private Blazes blazes;
        private Bits bits;
        private Lights lights;
        private int GLOW;
        private double t;
        private bool hit;
        private (double x, double y) last;

        // the flight: speeding up a touch as it falls
        private static (double x, double y) pos(double tt)
        {
            var k = ease.inQuad(clamp(tt / HIT)) * 0.35 + clamp(tt / HIT) * 0.65;
            return (FROM_X * (1 - k), FROM_Y * (1 - k));
        }

        public override void create(Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            H = hotFirst(F);
            RK = fit(o.colors("rock"), 4);
            st = stone(o.color("stone"));
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            S = o.num("seed") * 11;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { H[1], H[2], H[4], H[5] }, onLand = (x, y) => blazes.add(x, y - 0.25, R.range(0.9, 1.6), R.range(0.5, 0.85)) });
            blazes = new Blazes(ps);
            bits = new Bits(floor);
            lights = new Lights();
            GLOW = mix(mix(H[3], H[4], 0.5), WHITE, 0.25);
            var len = hypot(FROM_X, FROM_Y);
            ux = -FROM_X / len;
            uy = -FROM_Y / len;
            CRATER = new[] { H[0], H[1], H[2], H[3], H[4], H[5], H[6], H[7], H[8] };
            t = 0;
            hit = false;
            last = pos(0);
        }

        // the meteor: a lumpy rock, white-hot on its leading face, cracks glowing over the dark back, an outline
        private void meteor(Painter p, double x, double y, double R0, double cool, double alpha = 1)
        {
            p.shade(x - R0 - 2, y - R0 - 2, x + R0 + 2, y + R0 + 2, (px, py, out_) =>
            {
                out_.a = alpha;
                double dx = px - x, dy = py - y, d = hypot(dx, dy), a = Math.Atan2(dy, dx), rr = R0 * (1 + 0.18 * noise(a * 2.2 + 3, S) + 0.1 * noise(a * 5, S + 1));
                if (d > rr + 1) return 0;
                if (d > rr) return OUTLINE;
                double face = (dx * ux + dy * uy) / Math.Max(1, d), heat = (1 - cool) * (face * 0.6 + 0.5 - (d / rr) * 0.25);
                if (heat > 0.62) return heat > 0.85 ? H[0] : heat > 0.74 ? H[1] : H[2];
                if (heat > 0.42) return H[4];
                var h = rand(Math.Floor(px - x), Math.Floor(py - y), S + 3);
                if (h < 0.22 * (1 - cool * 0.7)) return (1 - cool) > 0.5 ? H[4] : H[6];
                return dx * -0.6 + dy * -0.8 > 0 ? RK[2] : d / rr > 0.6 ? RK[0] : RK[1];
            });
        }

        // the crater: hot rock pooled in the dent cooling to soot, a lip of broken floor
        private void crater(Painter p)
        {
            if (t < HIT) return;
            double a = t - HIT, end = 1 - smooth(META.duration - 1, META.duration - 0.15, t), rx = 36 * Math.Min(1, a / 0.08), ry = 6;
            for (var y = -1; y <= 3; y++)
                for (var x = (int)Math.Floor(-rx); x <= Math.Ceiling(rx); x++)
                {
                    double dx = (x + 0.5) / rx, dy = (y + 0.5) / ry, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > 1) continue;
                    double k = rand(x * 31 + y, S + 5), T = pow(clamp(1 - a / 2.6), 1.3) * (1.25 - d) - k * 0.35;
                    if (T > 0.06)
                    {
                        var c = CRATER[(int)Math.Min(8, Math.Floor((1 - Math.Min(1, T)) * 8))];
                        p.dot(x, y, c, end);
                        if ((x & 3) == 0) p.glow(x + 0.5, y, 7, c, 0.2 * T * end);
                    }
                    else p.dot(x, y, d < 0.55 ? SOOT : SOOT2, (d < 0.95 - k * 0.3 ? 1 : 1 - d) * end);
                }
            // the lip: broken floor heaped round the edge, lit by the glow inside
            for (var x = -40; x <= 40; x++)
            {
                var e = Math.Abs(x) / 40.0;
                var hh = e < 0.7 ? 0 : round(2.4 * sin(((e - 0.7) / 0.3) * Math.PI) * (0.6 + 0.4 * rand(x, S + 7)));
                for (var j = 0; j < hh; j++) p.dot(x, -1 - j, j == hh - 1 ? mix(st.light, H[4], 0.5 * clamp(1 - a / 2)) : st.shade, end);
                if (truthy(hh)) p.dot(x, 0, OUTLINE, end);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < HIT)
            {
                // the flight: a comet of fire shed behind, smoke, sparks, embers
                var (x, y) = pos(t);
                double vx = (x - last.x) / dt, vy = (y - last.y) / dt;
                last = (x, y);
                for (var i = 0; i < 3; i++)
                {
                    if (!R.chance(0.8 * dt * 60)) continue;
                    ps.spawn(P.FIRE, x - ux * R.range(2, 8) + R.range(-3, 3), y - uy * R.range(2, 8) + R.range(-3, 3), vx * 0.15 + R.range(-20, 20), vy * 0.15 + R.range(-30, 10), R.range(0.3, 0.6), 0, R.range(3, 6), 0, R.chance(0.65) ? PF.SMOKES | PF.BIG : 0);
                }
                if (R.chance(0.6 * dt * 60)) ps.spawn(P.SPARK, x, y, vx * 0.35 + R.range(-80, 80), vy * 0.35 + R.range(-80, 40), R.range(0.2, 0.5));
                if (R.chance(0.3 * dt * 60)) ps.spawn(P.EMBER, x, y, vx * 0.1 + R.range(-30, 30), vy * 0.1 + R.range(-40, 0), R.range(0.8, 1.6), H[3], R.chance(0.2) ? 2 : 1);
            }
            else if (!hit)
            {
                hit = true;
                // the impact: flash, fireball thrown up and forward with the rock's momentum, a column, smoke, sparks
                lights.add(0, -40, 100, WARM, 0.95, 0.9);
                lights.add(0, -20, 46, WHITE, 0.9, 0.12);
                for (var i = 0; i < 34; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.3, 1.3) + 0.25, sp = R.range(50, 210);
                    ps.spawn(P.FIRE, R.range(-6, 6), -R.range(2, 10), cos(a) * sp, sin(a) * sp * 0.75 - 30, R.range(0.5, 1.1), 0, R.range(5, 9), 0, R.chance(0.5) ? PF.SMOKES | PF.BIG : 0);
                }
                for (var i = 0; i < 9; i++) ps.spawn(P.FIRE, R.range(-6, 6), -6, R.range(-14, 14), -R.range(130, 220), R.range(0.8, 1.2), 0, R.range(6, 8.5), R.range(0, 0.12), PF.SMOKES | PF.BIG);
                for (var i = 0; i < 20; i++)
                {
                    double a = R.range(-Math.PI, 0), d = R.range(4, 18);
                    ps.spawn(P.SMOKE, cos(a) * d, -R.range(6, 24), cos(a) * R.range(10, 40), -R.range(30, 110), R.range(1.8, 2.8), 0, R.range(8, 12), R.range(0.15, 0.5), PF.BIG);
                }
                for (var i = 0; i < 16; i++)
                {
                    var s = R.sign();
                    ps.spawn(P.SMOKE, s * R.range(4, 18), -R.range(1, 5), s * R.range(60, 130) + 10, -R.range(2, 12), R.range(1.2, 2.0), st.dust, R.range(5, 8), R.range(0, 0.06), PF.BIG);
                }
                for (var i = 0; i < 90; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.3, 1.3) + 0.15, sp = R.range(100, 300);
                    ps.spawn(P.SPARK, 0, -4, cos(a) * sp, sin(a) * sp, R.range(0.2, 0.7));
                }
                for (var i = 0; i < 36; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(40, 150);
                    ps.spawn(P.EMBER, cos(a) * 8, -8 + sin(a) * 6, cos(a) * sp, sin(a) * sp - 70, R.range(1.2, 2.6), H[3]);
                }
                for (var i = 0; i < 10; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1, 1.05), sp = R.range(130, 240);
                    ps.spawn(P.BRAND, 0, -6, cos(a) * sp, sin(a) * sp, R.range(0.7, 1.3));
                }
                for (var i = 0; i < 28; i++)
                    bits.add(new Bit { kind = B.CHUNK, x = R.range(-8, 8), y = -3, vx = R.range(-80, 110), vy = -R.range(140, 340), g = 1, drag = 0.4, bounce = 0.3, life = R.range(1.8, 2.8), a = R.range(0, TAU), va = R.range(-16, 16), s = R.Int(1, 3), ramp = new[] { OUTLINE, st.shade, st.body, st.light, mix(st.light, WHITE, 0.3) } });
                for (var i = 0; i < 80; i++)
                {
                    var u = R.range(-1, 1);
                    double a = -Math.PI / 2 + u * 0.7 + 0.15, sp = R.range(90, 270) * (1 - 0.4 * Math.Abs(u));
                    ps.spawn(P.GRIT, u * 6, -1, cos(a) * sp, sin(a) * sp, R.range(1.2, 2.2), R.pick(new[] { st.light, st.body, st.body, st.shade }), R.chance(0.45) ? 2 : 1);
                }
            }
            bits.update(dt);
            foreach (var b in bits.list)
                if (b.rest && !b.flag)
                {
                    b.flag = true; // dusted
                    for (var i = 0; i < 3; i++) ps.spawn(P.DUST, b.x + R.range(-1.5, 1.5), -0.5, R.sign() * R.range(8, 35), -R.range(2, 18), R.range(0.3, 0.6), st.dust, R.range(1.3, 2.6));
                }
            blazes.update(dt);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            crater(p);
            simDraw(p, ps, H, "back");
            blazes.drawBack(p);
            var k = (t - HIT) / 0.5;
            if (k > 0 && k < 1) band(p, 0, 0.5, 110 * ease.outCubic(k), 0.16, Math.Max(1, 5 * (1 - k)), 1.15 - k, new[] { st.body, st.light, H[4], H[1] }, g => sin(g) < 0);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var k = (t - HIT) / 0.5;
            if (k > 0 && k < 1) band(p, 0, 0.5, 110 * ease.outCubic(k), 0.16, Math.Max(1, 5 * (1 - k)), 1.15 - k, new[] { st.body, st.light, H[4], H[1] }, g => sin(g) >= 0, k < 0.12);
            foreach (var b in bits.list) rock(p, b, st);
            if (t < HIT)
            {
                // the comet: tongues of flame streaming back off the rock, the rock, its light; the floor lights up below
                var (x, y) = pos(t);
                FrameNoise NZ = (rate, seed, off) => noise(t * rate + off, seed);
                floorLight(p, 0, 0.5, 30 + 40 * (t / HIT), 7, GLOW, 0.5 * pow(t / HIT, 2));
                for (var i = 0; i < COMET.Length; i++)
                {
                    double L = COMET[i][0], w = COMET[i][1], off = COMET[i][2];
                    var n = (S + i) * 13;
                    flameBlade(p, x - uy * off, y + ux * off, -ux, -uy, L * (0.85 + 0.25 * NZ(5, n)), w, NZ(3, n + 3) * 3, NZ, n, H, LAYERS, 0.5, 1.6);
                }
                meteor(p, x, y, 6.5, 0);
                p.glow(x, y, 46, GLOW, 0.55);
                p.glow(x, y, 12, H[1], 0.4);
            }
            else
            {
                // the core of the meteor sits half-buried in the crater, cooling
                double a = t - HIT, cool = clamp(a / 2.8), end = 1 - smooth(META.duration - 1.1, META.duration - 0.2, t);
                if (end > 0)
                {
                    meteor(p, 0, 0, 5.5, cool, end);
                    p.glow(0, -2, 22, GLOW, 0.4 * (1 - cool) * end);
                }
            }
            simDraw(p, ps, H, "front");
            // the hero frame: a white-hot flash and a flare of rays
            var f = (t - HIT) / 0.08;
            if (f > 0 && f < 1)
            {
                p.circle(0, -6, 11 * (1 - f * 0.3) + 1.5, H[3]);
                p.circle(0, -6, 11 * (1 - f * 0.3), f < 0.5 ? H[1] : H[2]);
                p.circle(0, -6, 7 * (1 - f * 0.3), f < 0.5 ? WHITE : H[1]);
            }
            var fr = (t - HIT) / 0.24;
            if (fr > 0 && fr < 1) flare(p, 0, -6, 44 * pow(1 - fr, 1.4), 1 - fr, new[] { H[6], H[4], H[2], H[1] });
            lights.draw(p);
        }
    }
}
