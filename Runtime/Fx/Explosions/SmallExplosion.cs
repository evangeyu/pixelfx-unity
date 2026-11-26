// The particle recipe (fire puffs that cool into smoke, sparks, embers, burning brands, grit, rocks, scorch) is
// adapted from Sprite Fusion's open-source explosion (https://www.spritefusion.com/pixel-art-vfx/explosion),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/explosions/small-explosion.js@64b98a2976bf623829fe4bc9bdfc2b4ae894672a
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class SmallExplosion : Effect
    {
        public const string ID = "explosions/small-explosion";

        private static readonly Meta META = new Meta
        {
            name = "Explosion",
            desc = "A ground blast: a white flash and shock rings, fire that cools into a rolling smoke column, sparks, burning brands that land and keep burning, tumbling rocks and a glowing scorch.",
            tags = new[] { "explosion", "fire", "smoke", "debris", "impact", "one-shot" },
            size = new double[] { 300, 240 },
            origin = new double[] { 150, 196 },
            duration = 5.4,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#4a1712", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" }, ["stone"] = "#4a3f69", ["size"] = 1.0, ["seed"] = 7.0 },
        };

        public override Meta meta => META;

        private static readonly int SOOT = hex("#0d0a12"), SOOT2 = hex("#17121d"), OUTLINE = hex("#1a1422"), WARM = rgb(255, 176, 96);

        private sealed class Stone
        {
            public int light, body, shade, dust;
        }

        private static Stone stone(int c)
        {
            c = hex(c);
            return new Stone { light = mix(scale(c, 1.35), WHITE, 0.08), body = c, shade = scale(c, 0.64), dust = mix(scale(c, 1.2), rgb(150, 140, 150), 0.3) };
        }

        // the floor under the blast: white-hot, cooling through the fire ramp to soot
        private static void scorch(Painter p, int[] F, double t, double rx0, double cool, double fade)
        {
            if (fade <= 0) return;
            var rx = rx0 * Math.Min(1, t / 0.08);
            double ry = 4;
            var heat = (int[])F.Clone();
            Array.Reverse(heat);
            for (double y = 0; y <= 2; y++)
                for (var x = Math.Floor(-rx); x <= Math.Ceiling(rx); x++)
                {
                    double dx = (x + 0.5) / rx, dy = (y + 0.5) / ry, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > 1) continue;
                    double k = rand(x * 31 + y, 3), T = Math.Pow(clamp(1 - t / cool), 1.4) * (1.25 - d) - k * 0.35;
                    if (T > 0.06)
                    {
                        var c = heat[(int)Math.Min(heat.Length - 1, Math.Floor((1 - Math.Min(1, T)) * (heat.Length - 1)))];
                        p.dot(x, y, c, fade);
                        if ((i32(x) & 3) == 0) p.glow(x + 0.5, y, 6, c, 0.18 * T * fade);
                    }
                    else p.dot(x, y, d < 0.5 ? SOOT : SOOT2, (d < 0.95 - k * 0.3 ? 1 : 1 - d) * fade);
                }
        }

        // a rock: a lit side, a shaded side, an outline, spinning
        private static void rock(Painter p, Bit b, Stone st)
        {
            double r = 0.6 + b.s * 0.75, fade = Math.Min(1, b.life / 0.5), lx = Math.Cos(b.a) * r * 0.4, ly = Math.Sin(b.a) * r * 0.4;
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

        private sealed class Flash
        {
            public double r, life, max;
        }

        private sealed class Ring
        {
            public double r0, r1, life, max, thick;
            public int c;
        }

        private int[] F;
        private double S, RAD, Y, t;
        private Stone st;
        private Rng R;
        private Particles ps;
        private Blazes blazes;
        private Bits rocks;
        private Lights lights;
        private List<Flash> flashes;
        private List<Ring> rings;
        private int[] bandRamp;

        public override void create(Opts o)
        {
            F = fit(o.colors("palette"), 8);
            S = o.num("size");
            RAD = 18 * S;
            var POWER = 0.9 * Math.Pow(S, 0.8);
            const double EARTH = 1.6;
            st = stone(o.color("stone"));
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { F[6], F[5], F[3], F[2] }, onLand = (x, y) => blazes.add(x, y - 0.25, R.range(0.9, 1.5), R.range(0.55, 0.85)) });
            blazes = new Blazes(ps);
            rocks = new Bits(floor);
            lights = new Lights();
            flashes = new List<Flash>();
            rings = new List<Ring>();
            Y = -RAD * 0.3;
            t = 0;

            // the fireball
            flashes.Add(new Flash { r = RAD * 1.05, life = 0.06, max = 0.06 });
            rings.Add(new Ring { r0 = RAD * 0.45, r1 = RAD * 2.7, life = 0.34, max = 0.34, thick = 3, c = F[5] });
            rings.Add(new Ring { r0 = RAD * 0.3, r1 = RAD * 1.6, life = 0.22, max = 0.22, thick = 1.8, c = F[3] });
            lights.add(0, Y, RAD * 3.4, WARM, 0.6 * POWER, 0.7);
            lights.add(0, Y, RAD * 1.6, WHITE, 0.6, 0.08);
            for (var i = 0; i < 5; i++) ps.spawn(P.FIRE, R.range(-2.5, 2.5), Y + R.range(-2.5, 2.5), R.range(-20, 20), R.range(-40, -10), R.range(0.18, 0.3), 0, R.range(RAD * 0.4, RAD * 0.55));
            for (var i = 0; i < round(28 * POWER); i++)
            {
                double a = R.range(0, TAU), d = R.range(0, RAD * 0.55), sp = R.range(40, 210) * POWER;
                ps.spawn(P.FIRE, Math.Cos(a) * d, Y + Math.Sin(a) * d, Math.Cos(a) * sp, Math.Sin(a) * sp * 0.8 - 40, R.range(0.55, 1.15), 0, R.range(RAD * 0.22, RAD * 0.46), 0, R.chance(0.45) ? PF.SMOKES | PF.BIG : 0);
            }
            for (var i = 0; i < 5; i++)
            {
                double a = R.range(0, TAU), d = R.range(RAD * 0.1, RAD * 0.5);
                ps.spawn(P.SMOKE, Math.Cos(a) * d, Y + Math.Sin(a) * d, Math.Cos(a) * 30, Math.Sin(a) * 20 - 30, R.range(0.9, 1.5), rgb(34, 29, 38), R.range(RAD * 0.15, RAD * 0.26), R.range(0.06, 0.2), PF.BIG);
            }
            for (var i = 0; i < 5; i++) ps.spawn(P.FIRE, R.range(-RAD * 0.25, RAD * 0.25), Y, R.range(-12, 12), R.range(-180, -100), R.range(0.8, 1.3), 0, R.range(RAD * 0.24, RAD * 0.36), R.range(0, 0.1), R.chance(0.6) ? PF.SMOKES | PF.BIG : 0);
            for (var i = 0; i < round(10 * POWER); i++)
            {
                double a = R.range(0, TAU), d = R.range(0, RAD * 0.7), sp = R.range(15, 100);
                ps.spawn(P.SMOKE, Math.Cos(a) * d, Y + Math.Sin(a) * d, Math.Cos(a) * sp, Math.Sin(a) * sp * 0.6 - 35, R.range(1.8, 2.8), 0, R.range(RAD * 0.26, RAD * 0.44), R.range(0.12, 0.45), PF.BIG);
            }
            for (var i = 0; i < round(80 * POWER); i++)
            {
                double a = R.range(0, TAU), sp = R.range(140, 380) * POWER;
                ps.spawn(P.SPARK, 0, Y, Math.Cos(a) * sp, Math.Sin(a) * sp - 70, R.range(0.18, 0.6));
            }
            for (var i = 0; i < round(40 * POWER); i++)
            {
                double a = R.range(0, TAU), sp = R.range(30, 150);
                ps.spawn(P.EMBER, Math.Cos(a) * RAD * 0.4, Y + Math.Sin(a) * RAD * 0.4, Math.Cos(a) * sp, Math.Sin(a) * sp - 75, R.range(1.2, 2.6), F[3]);
            }
            for (var i = 0; i < round(R.range(9, 14) * Math.Max(0, POWER - 0.55)); i++)
            {
                double a = -Math.PI / 2 + R.range(-1.35, 1.35), sp = R.range(170, 330);
                ps.spawn(P.BRAND, 0, Y, Math.Cos(a) * sp, Math.Sin(a) * sp, R.range(0.7, 1.3));
            }
            // the ground's part: dust rolling out along the floor, rocks and grit thrown up, a dust column
            for (var i = 0; i < round(RAD * 0.5); i++)
            {
                var s = R.sign();
                ps.spawn(P.SMOKE, s * R.range(0, RAD * 0.6), -R.range(1, 5 + RAD * 0.04), s * R.range(3, 9.5) * RAD, -R.range(2, 15), R.range(1.1, 2.0), st.dust, R.range(4, 7) + RAD / 6, R.range(0, 0.06), PF.BIG);
            }
            for (var i = 0; i < 26 * Math.Min(1.5, S); i++)
                rocks.add(new Bit { kind = B.CHUNK, x = R.range(-0.4, 0.4) * RAD, y = -3, vx = R.range(-9, 9) * RAD * 0.25, vy = -R.range(7, 16) * RAD * 0.9, g = 1, drag = 0.4, bounce = 0.3, life = R.range(1.8, 2.6), a = R.range(0, TAU), va = R.range(-16, 16), s = R.Int(1, 3) });
            for (var i = 0; i < round(EARTH * RAD * 4); i++)
            {
                double u = R.range(-1, 1), a = -Math.PI / 2 + u * 0.5, sp = R.range(5, 15) * RAD * (1 - 0.45 * Math.Abs(u));
                ps.spawn(P.GRIT, u * 0.25 * RAD, -1, Math.Cos(a) * sp, Math.Sin(a) * sp, R.range(1.2, 2.2), R.pick(new[] { st.light, st.body, st.body, st.shade }), R.chance(0.45) ? 2 : 1);
            }
            for (var i = 0; i < round(EARTH * 12); i++)
                ps.spawn(P.SMOKE, R.range(-0.3, 0.3) * RAD, -R.range(2, RAD * 0.6), R.range(-15, 15), -R.range(60, 190) * EARTH * 0.6, R.range(1.6, 2.6), st.dust, R.range(5, 9) * Math.Sqrt(S) + RAD / 7, R.range(0, 0.15), PF.BIG);
            bandRamp = new[] { st.body, st.light, F[3], F[6] };
        }

        private static readonly Func<double, bool> FarHalf = g => Math.Sin(g) < 0, NearHalf = g => Math.Sin(g) >= 0;

        public override void update(double dt, Opts o)
        {
            t += dt;
            for (var i = flashes.Count - 1; i >= 0; i--)
                if ((flashes[i].life -= dt) <= 0) flashes.RemoveAt(i);
            for (var i = rings.Count - 1; i >= 0; i--)
                if ((rings[i].life -= dt) <= 0) rings.RemoveAt(i);
            rocks.update(dt);
            // rocks that hit hard kick up dust
            foreach (var b in rocks.list)
                if (b.rest && !b.flag)
                {
                    b.flag = true;
                    for (var i = 0; i < 3; i++) ps.spawn(P.DUST, b.x + R.range(-1.5, 1.5), -0.5, R.sign() * R.range(10, 55) * 0.6, -R.range(2, 22), R.range(0.3, 0.65), st.dust, R.range(1.3, 2.8));
                }
            blazes.update(dt);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            scorch(p, F, t, 22 * S, 1.2 + RAD / 14, 1 - smooth(META.duration - 1.2, META.duration - 0.2, t));
            ps.draw(p, "back");
            blazes.drawBack(p);
            var k = t / 0.5;
            if (k < 1) band(p, 0, 0.5, 80 * S * ease.outCubic(k), 0.16, Math.Max(1, (2 + RAD / 9) * (1 - k)), 1.15 - k, bandRamp, FarHalf);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var k = t / 0.5;
            if (k < 1) band(p, 0, 0.5, 80 * S * ease.outCubic(k), 0.16, Math.Max(1, (2 + RAD / 9) * (1 - k)), 1.15 - k, bandRamp, NearHalf);
            foreach (var b in rocks.list) rock(p, b, st);
            ps.draw(p, "front");
            foreach (var f in flashes)
            {
                double k2 = f.life / f.max, r = f.r * (0.8 + 0.2 * k2);
                p.circle(0, Y, r + 1.2, F[2]);
                p.circle(0, Y, r, k2 > 0.45 ? F[6] : F[5]);
                p.circle(0, Y, r * 0.6, k2 > 0.45 ? WHITE : F[6]);
            }
            foreach (var r in rings)
            {
                double k2 = r.life / r.max, e = 1 - Math.Pow(k2, 3);
                p.ring(0, Y, r.r0 + (r.r1 - r.r0) * e, Math.Max(1, r.thick * k2 + 0.4), r.c, Math.Min(1, k2 * 1.6));
            }
            lights.draw(p);
        }
    }
}
