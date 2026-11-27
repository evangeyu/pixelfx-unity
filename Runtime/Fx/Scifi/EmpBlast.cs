// The pop (a white disc, a fast ring, sparks bursting, short arcs crawling the area as it dies away) follows
// Sprite Fusion's open-source lightning impact (https://www.spritefusion.com/pixel-art-vfx/lightning),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/scifi/emp-blast.js@77abd6a70a1981082d5bb7da665563fae4756128
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ScifiLib;

namespace PixelFx.Effects
{
    public sealed class EmpBlast : Effect
    {
        public const string ID = "scifi/emp-blast";

        private static readonly Meta META = new Meta
        {
            name = "EMP blast",
            desc = "A disc charge ticks, pops white, and a bubble of rolling scanlines swells out with arcs crawling its skin; it strobes, tears and shorts out into falling dead pixels.",
            tags = new[] { "scifi", "emp", "pulse", "shockwave", "electric", "grenade", "glitch", "one-shot" },
            size = new double[] { 152, 116 },
            origin = new double[] { 76, 84 },
            duration = 3.2,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#0d0820", "#1c1658", "#2d2aa0", "#3f55e8", "#5a8eff", "#9cc4ff", "#dceaff", "#ffffff" },
                ["fringe"] = "#ff5ad8",
                ["radius"] = 56.0,
                ["seed"] = 33.0,
            },
        };

        public override Meta meta => META;

        private const double POP = 0.42, GROW = 0.32, STROBE = 1.25, BREAK = 1.58;

        private sealed class ArcItem
        {
            public double t, life;
            public List<double[]> pts;
        }

        private sealed class DeadPx
        {
            public double x, y, vx, vy, life, max, ph;
            public int s, c;
        }

        private int[] C;
        private int F;
        private double RM, seed, t, nextArc;
        private int starAt;
        private bool popped, broke;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private List<ArcItem> arcs;
        private List<DeadPx> dead;
        private List<List<double[]>> star;

        private double radius() => t < POP ? 0 : RM * (0.12 + 0.88 * ease.outExpo(clamp((t - POP) / GROW))) * (1 + 0.04 * clamp((t - POP - GROW) / 0.8));
        private bool off() => t > STROBE && t < BREAK && rand(seed, Math.Floor(t * 30)) < 0.2 + 0.5 * ((t - STROBE) / (BREAK - STROBE));

        private void charge(Painter p)
        {
            if (t >= POP) return;
            double k = t / POP, r = 1 + 3.2 * k * k;
            bool tick = sin(TAU * (2 * t + 10 * t * t)) > 0;
            p.circle(0, -7, r + 1, C[4]);
            p.circle(0, -7, r, tick ? WHITE : C[6]);
            int f = (int)Math.Floor(t * 30);
            var rr = new Rng(seed * 97 + f);
            for (var i = 0; i < 1 + (int)Math.Floor(k * 3); i++)
            {
                double a = rr.range(0, TAU), l = r + 2 + rr.range(2, 6) * k;
                strokeArc(p, bolt(rr, cos(a) * r, -7 + sin(a) * r, cos(a) * l, -7 + sin(a) * l, jag: 0.4, depth: 2), C[2], C[5], C[4], 0.7, 0.5);
            }
            p.glow(0, -7, 8 + 16 * k, C[4], 0.4 + 0.5 * k * (tick ? 1 : 0.6));
        }

        private void bubble(Painter p, bool near)
        {
            double r = radius();
            if (r <= 1 || t >= BREAK || off()) return;
            double age = t - POP, slot = Math.Floor(t * 30), roll = age * 40, ry = r * 0.16;
            var tears = new Dictionary<int, int>();
            for (var i = 0; i < 2 + (t > STROBE ? 4 : 0); i++)
                tears[(int)Math.Floor(-rand(seed, slot, i) * r)] = (rand(seed, slot, i, 1) < 0.5 ? -1 : 1) * (2 + (int)Math.Floor(rand(seed, slot, i, 2) * 4));
            for (var y = (int)Math.Floor(-r); y <= Math.Ceiling(ry); y++)
            {
                int shift = tears.TryGetValue(y, out var sv) ? sv : 0;
                for (var x = (int)Math.Floor(-r); x <= Math.Ceiling(r); x++)
                {
                    double sx = x - shift, d = hypot(sx + 0.5, y < 0 ? y + 0.5 : 0) / r;
                    if (d > 1)
                    {
                        if (near && y < 0 && d < 1 + 1.4 / r && (((x + y) % 2) + 2) % 2 == 0) p.px(x, y, F);
                        continue;
                    }
                    if (y >= 0)
                    {
                        double e = hypot((sx + 0.5) / r, (y + 0.5) / ry);
                        if (e > 1 || e < 0.92 || (y > 0) != near) continue;
                        p.px(x, y, e > 0.97 ? C[6] : C[4]);
                        continue;
                    }
                    if (!near) continue;
                    double rim = pow(d, 6);
                    bool line = ((((y - roll) % 4) + 4) % 4) < 1, bandOn = ((((y - roll * 0.5) % 22) + 22) % 22) < 4;
                    if (d > 0.965) p.px(x, y, shift != 0 ? WHITE : -y > r * 0.55 && sx < 0 ? WHITE : C[6]);
                    else if (d > 0.93) p.px(x, y, C[4]);
                    else if (shift != 0) p.px(x, y, Math.Abs(sx) > r * 0.8 ? F : (x & 1) != 0 ? C[6] : C[5]);
                    else p.blend(x + 0.5, y + 0.5, line && bandOn ? C[6] : line ? C[5] : bandOn ? C[4] : C[3], 0.06 + 0.42 * rim + (line ? 0.14 + 0.24 * rim : 0) + (bandOn ? 0.16 : 0));
                }
                if (shift != 0 && near) p.glowLine(-r, y, r, y, 4, C[5], 0.3);
            }
            if (near)
            {
                for (double a = 0.15; a < PI - 0.1; a += 0.35) p.glow(cos(a) * r, -sin(a) * r, 8, C[4], 0.12);
                for (var i = 0; i < 3; i++)
                {
                    double k = rand(seed, slot, i, 7);
                    if (k > 0.5) continue;
                    double a = rand(seed, slot, i, 8) * PI, d = rand(seed, slot, i, 9) * r * 0.85;
                    int bx = roundi(cos(a) * d), by = roundi(-sin(a) * d);
                    p.rect(bx, by, 2 + (int)Math.Floor(k * 8), 1 + (int)Math.Floor(k * 4), k < 0.2 ? WHITE : C[5]);
                }
            }
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            F = o.color("fringe", hex("#ff5ad8"));
            RM = o.num("radius", 56);
            seed = o.num("seed", 33);
            R = new Rng(seed);
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] }, haze = C[5] });
            lights = new Lights();
            arcs = new List<ArcItem>();
            dead = new List<DeadPx>();
            star = new List<List<double[]>>();
            t = 0; popped = false; broke = false; nextArc = 0; starAt = -1;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < POP - 0.05 && R.chance(0.6))
            {
                double a = R.range(-PI, 0), D = R.range(16, 40), T = R.range(0.14, 0.22), v = (D * 3) / (exp(3 * T) - 1);
                ps.spawn(P.STREAK, cos(a) * D, -5 + sin(a) * D * 0.7, -cos(a) * v, -sin(a) * v * 0.7, T, R.chance(0.5) ? C[6] : C[5]);
            }
            double sa = t - POP;
            int sf = (int)Math.Floor(t * 30);
            if (sa >= 0 && sa < 0.26 && sf != starAt)
            {
                starAt = sf;
                double len = sa < 0.05 ? ease.outBack(sa / 0.05, 2) : 1 - (sa - 0.05) / 0.26;
                star.Clear();
                for (var i = 0; i < 7; i++)
                {
                    double a = -PI + (i / 6.0) * PI + rand(seed, i, 3) * 0.3 - 0.15 + R.range(-0.1, 0.1), L = (20 + 16 * rand(seed, i, 5)) * Math.Max(0.15, len);
                    star.Add(bolt(R, 0, -7, cos(a) * L, Math.Min(-1, -7 + sin(a) * L), jag: 0.28, depth: 4));
                }
            }
            if (sa >= 0.26) star.Clear();
            if (t >= POP && !popped)
            {
                popped = true;
                for (var i = 0; i < 16; i++)
                {
                    double a = R.range(-PI, 0), sp = R.range(50, 150);
                    ps.spawn(P.MOTE, 0, -7, cos(a) * sp, sin(a) * sp, R.range(0.3, 0.6), R.pick(new[] { WHITE, C[6], C[5] }), 0.8);
                }
                lights.add(0, -20, 72, C[4], 0.9, 0.5);
                lights.add(0, -7, 30, WHITE, 0.9, 0.12);
                for (var i = 0; i < 60; i++)
                {
                    double a = R.range(-PI, 0), sp = R.range(90, 220);
                    ps.spawn(P.SPARK, 0, -7, cos(a) * sp, sin(a) * sp, R.range(0.2, 0.6));
                }
                for (var i = 0; i < 6; i++)
                    ps.spawn(P.SMOKE, R.range(-3, 3), -4, R.range(-12, 12), -R.range(10, 24), R.range(1, 1.6), hex("#3c3a52"), R.range(2.5, 4), R.range(0.05, 0.3));
            }
            if (popped && !broke && t >= nextArc)
            {
                nextArc = t + (t > STROBE ? R.range(0.02, 0.05) : R.range(0.05, 0.11));
                double r = radius(), a0 = R.range(0.1, PI - 0.1), a1 = a0 + R.sign() * R.range(0.25, 0.6), rr = r * R.range(0.92, 1);
                arcs.Add(new ArcItem { t = t, pts = bolt(R, cos(a0) * rr, -sin(a0) * rr, cos(a1) * rr, -Math.Max(0.05, sin(a1)) * rr, jag: 0.3, depth: 4), life = R.range(0.05, 0.1) });
                if (R.chance(0.35)) ps.spawn(P.SPARK, cos(a1) * rr, -Math.Max(0.05, sin(a1)) * rr, R.range(-80, 80), R.range(-90, 10), R.range(0.15, 0.3));
            }
            if (t >= BREAK && !broke)
            {
                broke = true;
                double r = radius();
                lights.add(0, -r * 0.4, r * 1.3, C[5], 0.8, 0.3);
                for (var i = 0; i < 70; i++)
                {
                    double a = R.range(0.05, PI - 0.05), d = r * R.range(0.6, 1);
                    dead.Add(new DeadPx
                    {
                        x = cos(a) * d,
                        y = -sin(a) * d,
                        vx = cos(a) * R.range(5, 25),
                        vy = -R.range(0, 20),
                        life = R.range(0.4, 1),
                        max = 1,
                        s = R.chance(0.3) ? 2 : 1,
                        c = R.pick(new[] { WHITE, C[6], C[5], C[4] }),
                        ph = R.range(0, 9),
                    });
                }
                for (var i = 0; i < 6; i++)
                {
                    double a0 = R.range(0.1, PI - 0.1), a1 = a0 + R.range(-0.5, 0.5);
                    arcs.Add(new ArcItem { t = t, pts = bolt(R, cos(a0) * r, -sin(a0) * r, cos(a1) * r * 0.6, -Math.Max(0.05, sin(a1)) * r * 0.6, jag: 0.35, depth: 4), life = 0.1 });
                }
                for (var i = 0; i < 8; i++)
                    ps.spawn(P.SMOKE, R.range(-3, 3), -4, R.range(-6, 6), -R.range(8, 18), R.range(0.8, 1.2), hex("#2f2c3c"), R.range(2, 3.4), R.range(0, 0.35));
            }
            if (broke && t < META.duration - 0.8 && R.chance(0.05))
                ps.spawn(P.SPARK, R.range(-3, 3), -3, R.range(-60, 60), -R.range(40, 120), R.range(0.15, 0.3));
            for (var i = arcs.Count - 1; i >= 0; i--) if (t - arcs[i].t > arcs[i].life) arcs.RemoveAt(i);
            for (var i = dead.Count - 1; i >= 0; i--)
            {
                var d = dead[i];
                if ((d.life -= dt) <= 0) { dead.RemoveAt(i); continue; }
                d.vy += 60 * dt;
                d.x += d.vx * dt;
                d.y = Math.Min(-1, d.y + d.vy * dt);
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            bubble(p, false);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            charge(p);
            bubble(p, true);
            double a = t - POP;
            if (a >= 0 && a < 0.06)
            {
                p.circle(0, -7, 12 * (1 - a / 0.06) + 3, C[6]);
                p.circle(0, -7, 9 * (1 - a / 0.06) + 1, WHITE);
            }
            if (a >= 0 && a < 0.4)
            {
                double k = a / 0.4, rr = 6 + (RM + 14) * ease.outCubic(k);
                band(p, 0, 0, rr, 0.16, Math.Max(1, 3 * (1 - k)), 1.2 - k, new[] { C[3], C[5], C[6], WHITE }, _ => true, k < 0.3);
            }
            if (a >= 0 && a < 0.16) sparkle(p, 0, -7, 10 * (1 - a / 0.16), C[6], C[5], 0.6);
            foreach (var b in star) strokeArc(p, b, C[3], C[6], C[5], 1 - (t - POP) / 0.3, 1.3);
            foreach (var c in arcs) strokeArc(p, c.pts, C[2], C[5], C[4], 1 - (t - c.t) / (c.life + 0.03), 0.8);
            foreach (var d in dead)
            {
                if (sin(t * 40 + d.ph) < -0.3 && d.life < 0.6) continue;
                p.rect(d.x, d.y, d.s, d.s, d.life > 0.5 ? d.c : C[3]);
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
