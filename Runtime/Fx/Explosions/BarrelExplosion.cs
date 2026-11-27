// The blast (fire puffs that cool into smoke, sparks, embers, burning brands that land and keep burning, grit, scorch,
// rings) is adapted from Sprite Fusion's open-source explosion (https://www.spritefusion.com/pixel-art-vfx/explosion),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/explosions/barrel-explosion.js@626b63b7e7ea1969801787b5a96aa53eb7c6d742
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ExplosionsLib;

namespace PixelFx.Effects
{
    public sealed class BarrelExplosion : Effect
    {
        public const string ID = "explosions/barrel-explosion";

        private static readonly Meta META = new Meta
        {
            name = "Barrel explosion",
            desc = "An explosive barrel shudders, its lid bulging and spitting flame, then blows: a fireball column, staves and the lid flying, burning fuel splashed over the floor.",
            tags = new[] { "explosion", "barrel", "fire", "smoke", "debris", "ground", "one-shot" },
            size = new double[] { 300, 240 },
            origin = new double[] { 150, 204 },
            duration = 5.2,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["barrel"] = new[] { "#1c0a0e", "#4a1218", "#7c1a1e", "#b02a26", "#d8483a", "#f08a70" },
                ["seed"] = 8.0,
            },
        };

        public override Meta meta => META;

        private const double BLOW = 0.8, BW = 8, BH = 22;
        private static readonly int OIL = hex("#221a22"), SOOT = hex("#1f1a24"), DUST = hex("#7d7280");
        private static readonly int BAND_LIT = hex("#e8d8b0"), BAND_MID = hex("#b8a888"), BAND_DARK = hex("#6e6050");
        private static readonly int[] GRITS = { hex("#5a4f6b"), hex("#3e3650"), hex("#776c88") };
        private static readonly Func<double, bool> FarHalf = g => sin(g) < 0, NearHalf = g => sin(g) >= 0;

        private sealed class Lid
        {
            public double x, y, vx, vy, a, va;
            public bool on, rest;
        }

        private sealed class Slick
        {
            public double x, w;
        }

        private int[] F, FR, HR, C, RING;
        private Rng R;
        private double X0, X1, Y0, Y1;
        private Particles ps;
        private Blazes blazes;
        private Lights lights;
        private Bits staves;
        private Lid lid;
        // the fuel splashed over the floor: a puddle and the spots that keep burning in it
        private readonly List<Slick> pools = new List<Slick>();
        private double t;
        private bool blown;

        public override void create(Opts o)
        {
            F = fit(o.colors("palette"), 8);
            FR = fireRamp(F);
            HR = heatRamp(FR);
            C = fit(o.colors("barrel"), 6);
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            double W = META.size[0], H = META.size[1], OX = META.origin[0], OY = META.origin[1];
            X0 = -OX + 3;
            X1 = W - OX - 3;
            Y0 = -OY + 3;
            Y1 = H - OY - 3;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { F[6], F[5], F[3], F[2] }, onLand = (x, y) => blazes.add(x, y - 0.25, R.range(1.2, 2.2), R.range(0.6, 1)) });
            blazes = new Blazes(ps);
            lights = new Lights();
            staves = new Bits(floor);
            RING = new[] { hex("#4a3f69"), hex("#6e6390"), F[3], F[6] };
            lid = new Lid { x = 0, y = -BH, vx = 0, vy = 0, a = 0, va = 0, on = false, rest = false };
            pools.Clear();
            t = 0;
            blown = false;
        }

        private void blow()
        {
            blown = true;
            const double y = -BH * 0.5;
            lights.add(0, y - 20, 90, mix(F[3], F[6], 0.45), 0.85, 0.9);
            lights.add(0, y, 44, WHITE, 0.7, 0.09);
            // the fireball: bursting out, then a column of fire driven up out of the drum
            for (var i = 0; i < 5; i++) ps.spawn(P.FIRE, R.range(-3, 3), y + R.range(-3, 3), R.range(-20, 20), R.range(-40, -10), R.range(0.18, 0.28), 0, R.range(9, 12));
            for (var i = 0; i < 30; i++)
            {
                double a = R.range(-Math.PI - 0.15, 0.15), d = R.range(0, 8), sp = R.range(50, 190);
                ps.spawn(P.FIRE, cos(a) * d, y + sin(a) * d, cos(a) * sp, sin(a) * sp * 0.8 - 40, R.range(0.55, 1.05), 0, R.range(5, 10), 0, R.chance(0.5) ? PF.SMOKES | PF.BIG : 0);
            }
            for (var i = 0; i < 12; i++) ps.spawn(P.FIRE, R.range(-6, 6), y - R.range(0, 10), R.range(-14, 14), -R.range(170, 300), R.range(0.7, 1.15), 0, R.range(6, 10), R.range(0, 0.12), R.chance(0.7) ? PF.SMOKES | PF.BIG : 0);
            // oily black smoke
            for (var i = 0; i < 12; i++)
            {
                double a = R.range(-Math.PI, 0), d = R.range(4, 16);
                ps.spawn(P.SMOKE, cos(a) * d, y + sin(a) * d, cos(a) * 30, -R.range(30, 90), R.range(1.6, 2.6), SOOT, R.range(8, 13), R.range(0.1, 0.4), PF.BIG);
            }
            for (var i = 0; i < 90; i++)
            {
                double a = R.range(0, TAU), sp = R.range(160, 400);
                ps.spawn(P.SPARK, 0, y, cos(a) * sp, sin(a) * sp - 70, R.range(0.2, 0.6));
            }
            for (var i = 0; i < 40; i++)
            {
                double a = R.range(0, TAU), sp = R.range(30, 140);
                ps.spawn(P.EMBER, cos(a) * 8, y + sin(a) * 8, cos(a) * sp, sin(a) * sp - 70, R.range(1.2, 2.6), F[3]);
            }
            // burning fuel flung out in arcs: it lands and keeps burning
            for (var i = 0; i < 14; i++)
            {
                double a = -Math.PI / 2 + R.range(-1.2, 1.2), sp = R.range(120, 300);
                ps.spawn(P.BRAND, R.range(-4, 4), y, cos(a) * sp, sin(a) * sp, R.range(0.8, 1.4));
            }
            // the staves: the drum's plates torn off and thrown out, tumbling
            for (var i = 0; i < 9; i++)
            {
                double side = i % 2 != 0 ? 1 : -1, a = -Math.PI / 2 + side * R.range(0.25, 1.15), sp = R.range(170, 330);
                staves.add(new Bit { kind = B.CHUNK, x = side * R.range(2, 6), y = -R.range(4, BH - 4), vx = cos(a) * sp, vy = sin(a) * sp, g = 1, drag = 0.5, bounce = 0.35, life = R.range(3, 3.8), a = R.range(0, TAU), va = R.range(-16, 16), s = R.range(9, 13), heat = R.range(0.4, 0.9) });
            }
            // the lid, flung high and spinning
            lid.on = true;
            lid.x = 0;
            lid.y = -BH;
            lid.vx = R.range(-40, 40);
            lid.vy = -R.range(430, 480);
            lid.a = 0;
            lid.va = R.sign() * R.range(10, 14);
            // the fuel on the floor, and the floor's own dust and grit
            for (var i = 0; i < 7; i++)
            {
                var x = R.range(-34, 34);
                pools.Add(new Slick { x = x, w = R.range(5, 10) });
                blazes.add(x, -0.25, R.range(2.2, 3), R.range(0.8, 1.3));
            }
            for (var i = 0; i < 12; i++)
            {
                var s = R.sign();
                ps.spawn(P.SMOKE, s * R.range(0, 10), -R.range(1, 4), s * R.range(80, 220), -R.range(2, 12), R.range(1.1, 1.8), DUST, R.range(6, 9), R.range(0, 0.05), PF.BIG);
            }
            for (var i = 0; i < 60; i++)
            {
                var u = R.range(-1, 1);
                double a = -Math.PI / 2 + u * 0.7, sp = R.range(120, 330) * (1 - 0.4 * Math.Abs(u));
                ps.spawn(P.GRIT, u * 6, -1, cos(a) * sp, sin(a) * sp, R.range(1.1, 1.9), R.pick(GRITS), R.chance(0.4) ? 2 : 1);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!blown)
            {
                // the drum strains: flame and smoke spitting from the seam under the lid, quicker as it goes
                var k = t / BLOW;
                if (R.chance((6 + 30 * k * k) * dt))
                {
                    var s = R.sign();
                    ps.spawn(P.FIRE, s * R.range(4, 7), -BH + 1, s * R.range(20, 60), -R.range(20, 60), R.range(0.15, 0.3), 0, R.range(1.5, 3));
                    ps.spawn(P.SPARK, s * 6, -BH + 1, s * R.range(40, 140), -R.range(20, 120), R.range(0.1, 0.25));
                }
                if (R.chance(10 * dt)) ps.spawn(P.SMOKE, R.range(-5, 5), -BH, R.range(-8, 8), -R.range(15, 35), R.range(0.8, 1.3), 0, R.range(2.5, 4));
                if (t >= BLOW) blow();
            }
            if (lid.on && !lid.rest)
            {
                lid.vy += 950 * dt;
                lid.vx -= lid.vx * 0.4 * dt;
                lid.x += lid.vx * dt;
                lid.y += lid.vy * dt;
                lid.a += lid.va * dt;
                if (lid.y >= -1 && lid.vy > 0)
                {
                    // a clank: sparks and dust where it lands, then it bounces flat and settles
                    for (var i = 0; i < 6; i++) ps.spawn(P.SPARK, lid.x, -1, R.range(-90, 90), -R.range(40, 140), R.range(0.1, 0.25));
                    for (var i = 0; i < 5; i++) ps.spawn(P.DUST, lid.x + R.range(-4, 4), -0.5, R.sign() * R.range(15, 60), -R.range(4, 18), R.range(0.35, 0.7), DUST, R.range(1.8, 3));
                    lid.y = -1;
                    if (lid.vy > 160)
                    {
                        lid.vy *= -0.3;
                        lid.vx *= 0.5;
                        lid.va *= 0.5;
                    }
                    else
                    {
                        lid.rest = true;
                        lid.a = Math.PI / 2;
                    }
                }
            }
            staves.update(dt);
            for (var i = staves.list.Count - 1; i >= 0; i--)
            {
                var b = staves.list[i];
                if (b.x < X0 + 8 || b.x > X1 - 8) staves.list.RemoveAt(i);
                else if (b.heat > 0) b.heat = Math.Max(0, b.heat - dt * 0.35);
            }
            blazes.update(dt);
            ps.update(dt);
            cull(ps, X0, Y0, X1, Y1);
            fadeEdges(ps, X0, X1, 24, Y1);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            if (blown)
            {
                double u = t - BLOW, out_ = 1 - smooth(META.duration - BLOW - 1, META.duration - BLOW - 0.2, u);
                scorch(p, HR, u, 30, 2.2, out_, 3);
                // the spilled fuel: a dark slick on the floor, lit by its own fire, shrinking as it burns off
                var left = 1 - smooth(1.6, 3.4, u);
                if (left > 0)
                    foreach (var q in pools)
                        for (var x = Math.Floor(-q.w * left); x <= Math.Ceiling(q.w * left); x++)
                        {
                            var e = Math.Abs(x) / (q.w * left + 0.01);
                            p.dot(q.x + x, 1, rand(Math.Floor(q.x + x), Math.Floor(t * 12)) < 0.25 ? F[4] : OIL, out_ * (e < 0.8 ? 1 : 0.6));
                            if (e < 0.6) p.dot(q.x + x, 2, OIL, out_ * 0.8);
                        }
                var k = u / 0.45;
                if (k < 1) band(p, 0, 0.5, 100 * ease.outCubic(k), 0.16, Math.Max(1, 4.5 * (1 - k)), 1.15 - k, RING, FarHalf);
            }
            drawPs(p, ps, "back", FR);
            blazes.drawBack(p);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            if (!blown)
            {
                // the barrel, shaking harder, its lid bulging
                double k = t / BLOW, jx = sin(t * 70) * k * k * 1.4, jy = Math.Abs(sin(t * 53)) * k * k * 0.8;
                drawBarrel(p, C, jx, -jy, k);
                p.glow(0, -BH, 10 + 8 * k, F[4], 0.25 + 0.35 * k * k * (0.6 + 0.4 * sin(t * 40)));
            }
            else
            {
                double u = t - BLOW, k = u / 0.45;
                if (k < 1) band(p, 0, 0.5, 100 * ease.outCubic(k), 0.16, Math.Max(1, 4.5 * (1 - k)), 1.15 - k, RING, NearHalf);
            }
            drawPs(p, ps, "front", FR);
            foreach (var b in staves.list) stave(p, b, C, FR);
            if (lid.on) drawLid(p, C, lid, Math.Min(1, (META.duration - t) / 0.4));
            if (blown)
            {
                var u = t - BLOW;
                if (u < 0.08)
                {
                    double k2 = 1 - u / 0.08, r = 18 * (0.85 + 0.15 * k2), y = -BH * 0.5;
                    p.circle(0, y, r + 1.4, F[2]);
                    p.circle(0, y, r, k2 > 0.45 ? F[6] : F[5]);
                    p.circle(0, y, r * 0.6, k2 > 0.45 ? WHITE : F[6]);
                }
                if (u < 0.22) flare(p, 0, -BH * 0.5, 54 * pow(1 - u / 0.22, 1.4), 1 - u / 0.22, F);
                // the burning fuel lights the floor
                pool(p, 0, 1, 90, 14, F[3], 0.5 * Math.Max(0, 1 - u / 0.7) + 0.22 * (1 - smooth(1.6, 3.4, u)));
            }
            lights.draw(p);
        }

        // a steel drum standing on the floor at x: red, two ribs, a lit left side, a dark right side, an outline, a pale
        // band; the lid bulges with k
        private static void drawBarrel(Painter p, int[] C, double x, double y, double k)
        {
            var bulge = round(k * k * 2);
            p.shade(x - BW - 1, y - BH - 3, x + BW + 1, y + 0.5, (px, py, out_) =>
            {
                double dx = (px - x) / BW, v = (y - py) / BH; // dx -1..1 across, v 0 at the floor .. 1 at the top
                if (Math.Abs(dx) > 1.1 || v < 0 || v > 1.05) return 0;
                var edge = Math.Abs(dx) > 0.92 || v > 0.97 || v < 0.04;
                if (edge) return OUTLINE;
                bool rib = Math.Abs(v - 0.33) < 0.035 || Math.Abs(v - 0.67) < 0.035, ribLit = Math.Abs(v - 0.31) < 0.03 || Math.Abs(v - 0.65) < 0.03;
                var bandv = v > 0.44 && v < 0.56;
                var lit = -dx; // light from the left
                var i = lit > 0.55 ? 5 : lit > 0.15 ? 4 : lit > -0.35 ? 3 : lit > -0.75 ? 2 : 1;
                if (bandv) return lit > 0.3 ? BAND_LIT : lit > -0.4 ? BAND_MID : BAND_DARK;
                if (rib) i = Math.Max(1, i - 2);
                else if (ribLit) i = Math.Min(5, i + 1);
                return C[i];
            });
            // the lid: a dark ellipse with a lit rim, pushed up as the drum swells
            p.ellipse(x, y - BH - bulge * 0.5, BW - 0.5, 2.2 + bulge * 0.4, colorFn((d, a) => d > 0.7 ? (sin(a) < 0 ? C[4] : C[2]) : C[1]));
        }

        // a stave: a curved plate torn from the drum, its painted face and its dark inside showing as it turns; hot edges glow
        private static void stave(Painter p, Bit b, int[] C, int[] FR)
        {
            double fade = Math.Min(1, b.life / 0.5), ca = cos(b.a), sa = sin(b.a), L = b.s;
            var face = cos(b.a * 1.7) > 0;
            for (var d = -L / 2; d <= L / 2; d += 0.5)
            {
                double bow = (1 - pow(2 * d / L, 2)) * 1.2, x = b.x + ca * d - sa * bow, y = b.y + sa * d + ca * bow;
                var hot = b.heat > 0.3 && Math.Abs(d) > L / 2 - 1;
                p.dot(x + sa, y - ca, OUTLINE, fade);
                p.dot(x, y, hot ? FR[b.heat > 0.6 ? 3 : 5] : face ? C[4] : C[1], fade);
                p.dot(x - sa, y + ca, face ? C[2] : OUTLINE, fade);
            }
            if (b.heat > 0.3) p.glow(b.x, b.y, 6, FR[4], 0.25 * b.heat * fade);
        }

        // the lid: a disc turning as it flies (an ellipse whose width follows its spin), lying flat once it lands
        private static void drawLid(Painter p, int[] C, Lid lid, double a)
        {
            double w = Math.Max(0.8, Math.Abs(cos(lid.a)) * 7.5), h = Math.Max(1.2, Math.Abs(sin(lid.a)) * 7.5);
            double rx = lid.rest ? 7.5 : w, ry = lid.rest ? 1.6 : h;
            p.ellipse(lid.x, lid.y - (lid.rest ? 0.5 : 0), rx + 0.8, ry + 0.8, OUTLINE, a);
            p.ellipse(lid.x, lid.y - (lid.rest ? 0.5 : 0), rx, ry, colorFn((d, an) => d > 0.65 ? (sin(an) < 0 ? C[4] : C[2]) : C[3]), a);
        }
    }
}
