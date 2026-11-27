// The flare, the twinkling glitter and the crackle are adapted from Sprite Fusion's open-source sparkle
// (https://www.spritefusion.com/pixel-art-vfx/sparkle), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/explosions/firework-rocket.js@6e11a9b0ea200b9e36d80d5e2889f9138cc5f3ec
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ExplosionsLib;

namespace PixelFx.Effects
{
    public sealed class FireworkRocket : Effect
    {
        public const string ID = "explosions/firework-rocket";

        private static readonly Meta META = new Meta
        {
            name = "Firework rocket",
            desc = "A rocket fizzes off the ground on a sparkling gold trail, coasts, and bursts into a palm: heavy gold fronds arc out, droop on glittering trails and crackle at the tips.",
            tags = new[] { "firework", "rocket", "celebration", "sparkle", "sky", "one-shot" },
            size = new double[] { 300, 300 },
            origin = new double[] { 150, 288 },
            duration = 3.8,
            loop = false,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#2a1406", "#6a3a0c", "#b8701a", "#f0a830", "#ffd860", "#fff2b0", "#ffffff" },
                ["tips"] = new[] { "#0c2a3a", "#1a5a78", "#36a2c8", "#7cd8f0", "#c8f4ff", "#ffffff" },
                ["seed"] = 12.0,
            },
        };

        public override Meta meta => META;

        private const double FLY = 1.05, HIGH = 192, DRAG = 1.35, G = 105, TRAIL = 1.15;
        private static readonly int HAZE = hex("#4a4458"), PUFF = hex("#5a5468"), STICK = hex("#5a4030"), TUBE = hex("#b8303a"), TUBE_LIT = hex("#e86070"), CAP = hex("#d8d0c0");
        private static readonly double[][] TIPX = { new double[] { -1, 0 }, new double[] { 2, 0 }, new double[] { 0, -1 }, new double[] { 0, 2 } };

        private sealed class Frond
        {
            public double x, y, vx, vy, age, life;
            // x, y, t for each point laid
            public List<double> pts;
            public double acc, seed;
        }

        private sealed class Pop
        {
            public double x, y, t0, life;
            public int c;
        }

        private int[] C, T;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private readonly List<Frond> fronds = new List<Frond>();
        private readonly List<Pop> pops = new List<Pop>();
        private double t, bx, by, acc;
        private bool burst;

        private static (double x, double y) at(double t) => (sin(t * 8) * 1.6 * (t / FLY), -8 - HIGH * ease.outQuad(clamp(t / FLY)));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            T = fit(o.colors("tips"), 6);
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[6], C[5], C[4], C[3] } });
            lights = new Lights();
            fronds.Clear();
            pops.Clear();
            t = 0;
            burst = false;
            bx = 0;
            by = 0;
            acc = 0;
            lights.add(0, -14, 24, C[4], 0.7, 0.35);
            // ignition: a puff of smoke and a spray of sparks off the ground
            for (var i = 0; i < 18; i++)
            {
                double a = -Math.PI / 2 + R.range(-1.2, 1.2), sp = R.range(60, 180);
                ps.spawn(P.SPARK, 0, -2, cos(a) * sp, sin(a) * sp * 0.6, R.range(0.15, 0.4));
            }
            for (var i = 0; i < 5; i++) ps.spawn(P.VAPOUR, R.range(-3, 3), -2, R.range(-20, 20), -R.range(2, 10), R.range(0.6, 1), PUFF, R.range(3, 5));
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < FLY)
            {
                // the climb: a hot tail spitting gold sparks, glitter left hanging, a thread of smoke
                var (x, y) = at(t);
                var (x2, y2) = at(Math.Max(0, t - 0.02));
                double vy = (y - y2) / 0.02, vx = (x - x2) / 0.02;
                for (acc += dt * 90; acc > 1; acc--)
                {
                    double a = Math.PI / 2 + R.range(-0.45, 0.45), sp = R.range(30, 110);
                    ps.spawn(P.SPARK, x, y + 4, cos(a) * sp + vx * 0.2, sin(a) * sp + vy * 0.15, R.range(0.15, 0.4));
                    if (R.chance(0.25)) ps.spawn(P.STAR, x + R.range(-1.5, 1.5), y + R.range(2, 6), R.range(-6, 6), R.range(5, 20), R.range(0.4, 0.9), R.chance(0.5) ? C[5] : WHITE, R.chance(0.15) ? 1.2 : 0.5);
                    if (R.chance(0.18)) ps.spawn(P.VAPOUR, x, y + 5, R.range(-4, 4), R.range(4, 12), R.range(0.6, 1.1), HAZE, R.range(1.2, 2.2));
                }
            }
            else if (!burst)
            {
                burst = true;
                (bx, by) = at(FLY);
                lights.add(bx, by, 82, C[4], 0.8, 1.6);
                lights.add(bx, by, 40, WHITE, 0.6, 0.08);
                // the palm: heavy comets thrown up and out, a few low ones to the sides
                for (var i = 0; i < 9; i++)
                {
                    double a = -Math.PI / 2 + ((i - 4) / 4.0) * 1.4 + R.range(-0.1, 0.1), sp = R.range(180, 210) * (1 - 0.12 * Math.Abs(i - 4) / 4.0);
                    fronds.Add(new Frond { x = bx, y = by, vx = cos(a) * sp, vy = sin(a) * sp, age = 0, life = R.range(1.8, 2.15), pts = new List<double>(), acc = R.next(), seed = R.range(0, 100) });
                }
                for (var i = 0; i < 6; i++) ps.spawn(P.VAPOUR, bx + R.range(-4, 4), by + R.range(-4, 4), R.range(-20, 20), R.range(-15, 15), R.range(1.8, 2.6), HAZE, R.range(6, 10));
                for (var i = 0; i < 30; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(40, 160);
                    ps.spawn(P.SPARK, bx, by, cos(a) * sp, sin(a) * sp, R.range(0.15, 0.35));
                }
            }
            for (var i = fronds.Count - 1; i >= 0; i--)
            {
                var f = fronds[i];
                f.age += dt;
                var k = f.age / f.life;
                if (k >= 1)
                {
                    for (var j = 0; j < 4; j++) pops.Add(new Pop { x = f.x + R.range(-5, 5), y = f.y + R.range(-5, 5), t0 = t + R.range(0, 0.2), life = R.range(0.06, 0.12), c = R.chance(0.5) ? WHITE : T[3] });
                    fronds.RemoveAt(i);
                    continue;
                }
                f.vx -= f.vx * DRAG * dt;
                f.vy -= f.vy * DRAG * dt - G * dt;
                f.x += f.vx * dt;
                f.y += f.vy * dt;
                f.pts.Add(f.x);
                f.pts.Add(f.y);
                f.pts.Add(t);
                while (f.pts.Count > 3 && t - f.pts[2] > TRAIL) f.pts.RemoveRange(0, 3);
                // glitter shed all along: specks that hang, twinkle and drift down
                for (f.acc += dt * 34; f.acc > 1; f.acc--) ps.spawn(P.STAR, f.x + R.range(-1, 1), f.y + R.range(-1, 1), f.vx * 0.1 + R.range(-5, 5), R.range(0, 14), R.range(0.5, 1.1), R.chance(0.6) ? C[5] : WHITE, R.chance(0.12) ? R.range(1, 1.5) : 0.5);
            }
            for (var i = pops.Count - 1; i >= 0; i--)
                if (t > pops[i].t0 + pops[i].life) pops.RemoveAt(i);
            ps.update(dt);
            cull(ps, -META.origin[0] + 2, -META.origin[1] + 2, META.size[0] - META.origin[0] - 2, META.size[1] - META.origin[1] - 2);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            if (t < FLY)
            {
                // the rocket: a little tube on a stick, a white-hot tail flickering under it
                var (x, y) = at(t);
                p.line(x, y + 4, x, y + 12, STICK);
                p.rect(x - 1, y - 3, 3, 7, TUBE);
                p.px(x - 1, y - 3, TUBE_LIT);
                p.px(x, y - 4, CAP);
                var fl = 2 + (sin(t * 70) > 0 ? 1 : 0);
                p.line(x, y + 4, x, y + 4 + fl, colorFn(u => u < 0.4 ? WHITE : C[5]));
                p.glow(x, y + 5, 9, C[4], 0.6);
            }
            foreach (var f in fronds)
            {
                var k = f.age / f.life;
                var P2 = f.pts;
                var n = P2.Count / 3;
                // the frond: a thick gold trail, hot near the head, cooling and dithering out behind
                for (var j = n - 1; j > 0; j--)
                {
                    var u = (t - P2[j * 3 + 2]) / TRAIL;
                    if (u >= 1) break;
                    var c = u < 0.08 ? C[6] : u < 0.25 ? C[5] : u < 0.5 ? C[4] : u < 0.75 ? C[3] : C[2];
                    var a = pow(1 - u, 0.6) * (1.25 - k * 0.45);
                    p.line(P2[j * 3], P2[j * 3 + 1], P2[j * 3 - 3], P2[j * 3 - 2], c, a);
                    if (u < 0.7) p.line(P2[j * 3] + 1, P2[j * 3 + 1], P2[j * 3 - 3] + 1, P2[j * 3 - 2], u < 0.25 ? C[5] : u < 0.5 ? C[3] : C[2], a * 0.85);
                    if (u < 0.35) p.line(P2[j * 3], P2[j * 3 + 1] + 1, P2[j * 3 - 3], P2[j * 3 - 2] + 1, C[3], a * 0.6);
                }
                if (k > 0.8 && sin(t * 55 + f.seed) < 0) continue;
                p.rect(f.x - 0.5, f.y - 0.5, 2, 2, k < 0.5 ? WHITE : C[6]);
                if (k < 0.6)
                    foreach (var dd in TIPX) p.px(f.x + dd[0], f.y + dd[1], C[5]);
                p.glow(f.x, f.y, 10, C[4], 0.6 * (1 - k * 0.5));
            }
            foreach (var q in pops)
            {
                var u = (t - q.t0) / q.life;
                if (u < 0 || u > 1) continue;
                sparkle(p, q.x, q.y, 2.8 * sin(Math.PI * u), q.c, T[2], 0.5);
            }
            // the burst: a white heart for two frames, a flare turning
            var b = t - FLY;
            if (b >= 0 && b < 0.26)
            {
                double u = b / 0.26, L = 30 * pow(1 - u, 1.3);
                for (var i = 0; i < 8; i++)
                {
                    var diag = i % 2 == 1;
                    double an = u * 0.5 + (i * TAU) / 8, len = diag ? L * 0.45 : L, ca = cos(an), sa = sin(an);
                    for (double d = 0; d <= len; d += 0.5)
                    {
                        var v = d / len;
                        p.dot(bx + ca * d, by + sa * d, v < 0.3 ? WHITE : v < 0.65 ? C[5] : C[4], v < 0.7 ? 1 : 1 - (v - 0.7) / 0.35);
                    }
                }
                if (b < 0.07) p.circle(bx, by, 2.5, WHITE);
                p.glow(bx, by, 4 + L * 1.2, C[4], 0.35);
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
