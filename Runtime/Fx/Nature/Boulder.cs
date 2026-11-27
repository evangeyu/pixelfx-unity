// The impact (rocks thrown up that tumble and bounce and kick up dust where they land, gravel, dust rolling out
// along the floor and climbing, a ring on the floor, a white flash) is adapted from Sprite Fusion's open-source
// explosion (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/nature/boulder.js@3152de68568f730da12f1c597b490e0d53717e52
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.NatureLib;

namespace PixelFx.Effects
{
    public sealed class Boulder : Effect
    {
        public const string ID = "nature/boulder";

        private static readonly Meta META = new Meta
        {
            name = "Boulder",
            desc = "A spinning boulder arcs right shedding dust and pebbles, smashes into the floor in a white flash and bursts into tumbling chunks, gravel and rolling dust.",
            tags = new[] { "nature", "earth", "rock", "projectile", "impact", "directional", "one-shot" },
            size = new double[] { 264, 120 },
            origin = new double[] { 40, 104 },
            duration = 2.3,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#100e12", "#1e1a22", "#302a36", "#463e4c", "#5e5464", "#7c7080", "#a0949e", "#cec4c8" },
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["size"] = 11.0,
                ["seed"] = 11.0,
            },
        };

        public override Meta meta => META;

        private const double X0 = 6, Y0 = -26, VX = 220, VY = -170, G = 860;
        private static readonly double[][] PITS = { new[] { 0.42, 0.12 }, new[] { -0.3, 0.38 } };

        // the boulder's own surface, turning with it: a few shallow pits, a mossy rim along one side
        private static void surface(Painter p, double x, double y, double r, double a, int[] S, int[] M)
        {
            double c = cos(a), s = sin(a);
            (double px, double py) at(double u, double v) => (x + (u * c - v * s) * r, y + (u * s + v * c) * r);
            foreach (var uv in PITS)
            {
                var (px, py) = at(uv[0], uv[1]);
                p.px(px, py, S[3]);
            }
            for (var k = 0; k < 9; k++)
            {
                double g = 3.6 + (k / 8.0) * 1.3, rr = k % 3 == 1 ? 0.78 : 0.92;
                var (px, py) = at(cos(g) * rr, sin(g) * rr);
                p.px(px, py, M[k % 3 == 1 ? 0 : py < y ? 2 : 1]);
            }
        }

        private int[] S, MOSSC, bandCols;
        private int DUST, DUST2;
        private double RAD, tHit, xHit, t;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private List<double[]> shape;
        private bool hit, thrown;

        public override void create(Opts o)
        {
            S = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed"));
            RAD = o.num("size");
            DUST = mix(S[6], hex("#9a8f86"), 0.4);
            DUST2 = mix(S[5], hex("#7a7068"), 0.35);
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = o.colors("sparks") });
            MOSSC = new[] { hex("#1f3a1e"), hex("#3f7a2c"), hex("#7cb83a") };
            bandCols = new[] { S[4], S[6], hex("#ffd27a"), WHITE };
            bits = new Bits(_ => 0);
            lights = new Lights();
            shape = stoneShape(R, 8);
            tHit = (-VY + Math.Sqrt(VY * VY - 2 * G * (Y0 + RAD * 0.8))) / G;
            xHit = X0 + VX * tHit;
            t = 0;
            hit = false;
            thrown = false;
        }

        private (double x, double y) at(double tt) => (X0 + VX * tt, Y0 + VY * tt + 0.5 * G * tt * tt);

        private void rock(Bit b)
        {
            b.data = stoneShape(R);
            bits.add(b);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            var f = Math.Min(1, dt * 120);
            if (!thrown)
            {
                thrown = true;
                for (var i = 0; i < 6; i++) ps.spawn(P.DUST, X0 - R.range(0, 6), Y0 + R.range(-4, 4), -R.range(20, 70), R.range(-20, 20), R.range(0.4, 0.7), DUST, R.range(2.5, 4.5));
                lights.add(X0, Y0, 30, WHITE, 0.3, 0.1);
            }
            if (t < tHit)
            {
                // it sheds dust and the odd pebble as it flies
                var (x, y) = at(t);
                if (R.chance(0.5 * f)) ps.spawn(P.DUST, x - R.range(2, 6), y + R.range(-4, 4), -R.range(10, 40), R.range(-10, 10), R.range(0.3, 0.6), DUST, R.range(2, 3.5));
                if (R.chance(0.12 * f)) ps.spawn(P.GRIT, x + R.range(-4, 4), y + R.range(-2, 4), VX * 0.3, R.range(-40, 20), R.range(0.6, 0.9), R.pick(new[] { S[5], S[4] }), R.chance(0.3) ? 2 : 1);
            }
            if (!hit && t >= tHit)
            {
                hit = true;
                double x = xHit, y = -RAD * 0.6;
                lights.add(x, y, 36, WHITE, 0.75, 0.1);
                lights.add(x, y, 60, hex("#ffb060"), 0.45, 0.5);
                // big chunks of the boulder, thrown up and on, spinning
                for (var i = 0; i < 9; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.2, 1.1), sp = R.range(100, 240);
                    rock(new Bit { kind = B.CHUNK, x = x + R.range(-5, 5), y = y + R.range(-5, 5), vx = cos(a) * sp + 30, vy = sin(a) * sp, g = 1, drag = 0.7, bounce = 0.35, life = R.range(1.3, 1.7), a = R.range(0, TAU), va = R.range(-14, 14), s = R.range(2.8, 5.2) });
                }
                for (var i = 0; i < 14; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.4, 1.4), sp = R.range(120, 280);
                    rock(new Bit { kind = B.CHUNK, x = x + R.range(-4, 4), y = y, vx = cos(a) * sp + 25, vy = sin(a) * sp, g = 1, drag = 0.8, bounce = 0.3, life = R.range(1.1, 1.5), a = R.range(0, TAU), va = R.range(-18, 18), s = R.range(1.4, 2.6) });
                }
                for (var i = 0; i < 60; i++)
                {
                    double u = R.range(-1, 1), a = -Math.PI / 2 + u * 1.1, sp = R.range(80, 300) * (1 - 0.3 * Math.Abs(u));
                    ps.spawn(P.GRIT, x + u * 6, -1, cos(a) * sp + 30, sin(a) * sp, R.range(1, 1.8), R.pick(new[] { S[6], S[5], S[4], S[4], S[3] }), R.chance(0.4) ? 2 : 1);
                }
                for (var i = 0; i < 12; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.3, 1.3), sp = R.range(150, 380);
                    ps.spawn(P.SPARK, x, y, cos(a) * sp + 40, sin(a) * sp, R.range(0.15, 0.4));
                }
                // dust rolling out both ways along the floor, and a cloud climbing off the hit
                for (var i = 0; i < 14; i++)
                {
                    var sd = R.sign();
                    ps.spawn(P.SMOKE, x + sd * R.range(2, 10), -R.range(1, 5), sd * R.range(40, 140) + 10, -R.range(4, 20), R.range(1.1, 1.8), R.chance(0.5) ? DUST : DUST2, R.range(4.5, 8), R.range(0, 0.05), PF.BIG);
                }
                for (var i = 0; i < 6; i++) ps.spawn(P.SMOKE, x + R.range(-6, 6), -R.range(4, 14), R.range(-15, 25), -R.range(30, 80), R.range(1.2, 1.8), DUST, R.range(6, 9), R.range(0, 0.1), PF.BIG);
                for (var i = 0; i < 3; i++) ps.spawn(P.STAR, x + R.range(-8, 8), y + R.range(-10, 4), 0, -4, R.range(0.2, 0.4), S[7], R.range(1, 2));
            }
            bits.update(dt);
            foreach (var b in bits.list)
                if (b.rest && !b.flag)
                {
                    b.flag = true;
                    for (var i = 0; i < 2; i++) ps.spawn(P.DUST, b.x + R.range(-1.5, 1.5), -0.5, R.sign() * R.range(8, 35), -R.range(2, 12), Math.Min(R.range(0.3, 0.6), META.duration - 0.05 - t), DUST2, R.range(1.3, 2.6));
                }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            var e = t - tHit;
            // the scar it leaves: a dark dent with cracks running from it, fading at the end
            if (e > 0)
            {
                double fade = 1 - smooth(META.duration - 0.6, META.duration - 0.15, t), w = 10 * Math.Min(1, e / 0.05);
                for (var x = (int)Math.Floor(-w); x <= w; x++)
                {
                    var d = Math.Abs(x) / w;
                    p.dot(xHit + x, 0, d < 0.6 ? S[0] : S[1], fade);
                    if (d < 0.5) p.dot(xHit + x, 1, S[1], fade * 0.8);
                }
                foreach (var sd in new[] { -1, 1 })
                    for (var k2 = 0; k2 < 4; k2++)
                        p.dot(xHit + sd * (w + 2 + k2 * 3), (k2 & 1) != 0 ? 1 : 0, S[1], fade * (1 - k2 / 4.0));
                var k = e / 0.45;
                if (k < 1) band(p, xHit, 0.5, 46 * ease.outCubic(k), 0.18, Math.Max(1, 3 * (1 - k)), 1.15 - k, bandCols, g => sin(g) < 0);
            }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            if (t < tHit)
            {
                var (x, y) = at(t);
                double sp = hypot(VX, VY + G * t), ux = VX / sp, uy = (VY + G * t) / sp;
                // speed lines trailing it
                for (var i = 0; i < 4; i++)
                {
                    double off = (i - 1.5) * RAD * 0.55, nx = -uy * off, ny = ux * off, L = 10 + (i % 2) * 6;
                    p.line(x - ux * (RAD + 2) + nx, y - uy * (RAD + 2) + ny, x - ux * (RAD + 2 + L) + nx, y - uy * (RAD + 2 + L) + ny, i % 2 != 0 ? S[5] : S[6], 0.8);
                }
                drawRock(p, x, y, RAD, t * 13, shape, S);
                surface(p, x, y, RAD * 0.8, t * 13, S, MOSSC);
                p.glow(x, y, RAD * 2, S[6], 0.12);
            }
            var e = t - tHit;
            if (e >= 0 && e < 0.07)
            {
                // the hero frame: the boulder flashes white as it breaks, lines of force burst out
                drawRock(p, xHit, -RAD * 0.8, RAD, tHit * 13, shape, S, 1, true);
                sparkle(p, xHit, -RAD * 0.6, 12 * (1 - e / 0.07), WHITE, hex("#ffd27a"), 0.6);
            }
            if (e >= 0 && e < 0.14)
            {
                var k = e / 0.14;
                for (var i = 0; i < 9; i++)
                {
                    double a = -Math.PI + (i / 8.0) * Math.PI, r0 = RAD + 4 + 16 * k, r1 = r0 + 8 * (1 - k);
                    p.line(xHit + cos(a) * r0, -RAD * 0.6 + sin(a) * r0, xHit + cos(a) * r1, -RAD * 0.6 + sin(a) * r1, k < 0.5 ? WHITE : S[6]);
                }
            }
            if (e > 0)
            {
                var k = e / 0.45;
                if (k < 1) band(p, xHit, 0.5, 46 * ease.outCubic(k), 0.18, Math.Max(1, 3 * (1 - k)), 1.15 - k, bandCols, g => sin(g) >= 0);
            }
            foreach (var b in bits.list) drawRock(p, b.x, b.y, b.s, b.a, (List<double[]>)b.data, S, Math.Min(1, b.life / 0.4));
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
