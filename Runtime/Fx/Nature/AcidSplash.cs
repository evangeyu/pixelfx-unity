// The drops that splat where they land are adapted from Sprite Fusion's open-source blood
// (https://www.spritefusion.com/pixel-art-vfx/blood), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/nature/acid-splash.js@7ba1254a8ccb99ff43b8d82266f7c906bf635eca
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.NatureLib;

namespace PixelFx.Effects
{
    public sealed class AcidSplash : Effect
    {
        public const string ID = "nature/acid-splash";

        private static readonly Meta META = new Meta
        {
            name = "Acid splash",
            desc = "A gob of acid bursts into a crown and spatters; it eats a glowing, smoking pit into the floor and boils down into it, spitting bright beads, pale steam curling off.",
            tags = new[] { "nature", "acid", "poison", "splash", "liquid", "ground", "one-shot" },
            size = new double[] { 184, 116 },
            origin = new double[] { 92, 100 },
            duration = 2.8,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#0e140a", "#1c3010", "#2c5214", "#457e18", "#6aae1c", "#a0dc2a", "#dcff6a", "#f8ffd0" },
                ["seed"] = 6.0,
            },
        };

        public override Meta meta => META;

        private const double HIT = 0.3, Y0 = -62, V0 = 60, SPREAD = 0.4, DRY = 0.7, GONE = 2.2, W = 30, PIT = 5;
        private static readonly int[][] DIRS = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, -1 } };

        private sealed class Spike
        {
            public double a, h, r;
            public bool shed;
        }

        private sealed class Stain
        {
            public double x, t0, w;
        }

        private sealed class Wisp
        {
            public double x, y, t0, life, rise, len, amp, k, ph, drift;
        }

        private sealed class Pop
        {
            public double x, y, t0;
        }

        // a curl of steam: thin, pale, quick, fading as it goes
        private static void wisp(Painter p, Wisp q, double t, int col)
        {
            double age = t - q.t0, u = age / q.life;
            if (u < 0 || u >= 1) return;
            double head = q.rise * age, tail = Math.Max(0, head - q.len), fade = smooth(0, 0.15, u) * (1 - smooth(0.4, 1, u));
            for (var h = tail; h <= head; h += 0.5)
            {
                double s = (h - tail) / Math.Max(1, head - tail), x = q.x + q.amp * sin(h * q.k + q.ph) * (0.2 + s) + q.drift * age;
                p.blend(x, q.y - h, col, fade * sin(Math.PI * s) * 0.42);
            }
        }

        private int[] C;
        private int SCORCH, BURNT, STEAM;
        private Rng R;
        private Particles ps;
        private NatureLib.Drops drops;
        private Lights lights;
        private List<Stain> stains;
        private List<Wisp> wisps;
        private List<Pop> pops;
        private Spike[] spikes;
        private double[] rag;
        private double t;
        private bool hit;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            var S = o.num("seed");
            R = new Rng(S);
            SCORCH = mix(C[0], hex("#140f0c"), 0.6);
            BURNT = mix(C[1], hex("#2a1a10"), 0.6);
            STEAM = mix(C[7], hex("#e8ece6"), 0.75);
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { C[7], C[6], C[5], C[4] } });
            drops = new NatureLib.Drops(_ => 0);
            lights = new Lights();
            stains = new List<Stain>();
            wisps = new List<Wisp>();
            pops = new List<Pop>();
            spikes = new Spike[13];
            for (var i = 0; i < 13; i++)
                spikes[i] = new Spike { a = (i / 13.0) * TAU + R.range(-0.18, 0.18), h = R.range(4, 10), r = R.range(0.85, 1.12), shed = false };
            rag = new double[80];
            for (var i = 0; i < 80; i++) rag[i] = rand(i, S, 5) - 0.5;
            t = 0;
            hit = false;
        }

        // the pit it etches: wider as it spreads, deeper as it eats; the acid's level sinks into it as it boils away
        private double pw() => W * ease.outCubic(clamp((t - HIT) / SPREAD)) * 1.02;
        private double pitD() => PIT * ease.outCubic(clamp((t - HIT) / 1.1));

        private double depth(double x)
        {
            double w = pw(), d = Math.Abs(x) / Math.Max(1, w);
            return d >= 1 ? -1 : pitD() * Math.Sqrt(1 - d * d) + rag[(roundi(x) + 200) % 80] * 0.9;
        }

        private double level() => t < HIT ? 0 : -1.6 + (PIT + 1.6) * ease.inQuad(smooth(DRY, GONE, t));

        private double width()
        {
            double L = level(), w = pw();
            return L <= 0 ? w : w * Math.Sqrt(Math.Max(0, 1 - pow(L / Math.Max(0.1, pitD()), 2)));
        }

        private double heat() => smooth(HIT, HIT + 0.3, t) * (1 - smooth(GONE - 0.3, GONE + 0.25, t));
        private double gobY() => Y0 + V0 * t + 0.5 * 950 * t * t;
        private double crownR() => 4 + 11 * ease.outCubic(clamp((t - HIT) / 0.16));
        private double crownH() => 5 * sin(Math.PI * clamp((t - HIT) / 0.26));

        private double spikeK()
        {
            var u = clamp((t - HIT - 0.015) / 0.26);
            return sin(Math.PI * pow(u, 0.6));
        }

        private (double bx, double by, double tx, double ty) tipOf(Spike s)
        {
            double r = crownR() * s.r, h = crownH(), sn = sin(s.a), sh = s.h * spikeK();
            double bx = cos(s.a) * r, by = sn * r * 0.3 - h * (0.75 + 0.25 * Math.Abs(sn));
            return (bx, by, bx + cos(s.a) * sh * 0.55, by - sh);
        }

        private void steam(double x, double y, bool big)
        {
            wisps.Add(new Wisp
            {
                x = x,
                y = y,
                t0 = t,
                life = Math.Min(R.range(0.5, 0.9) * (big ? 1.3 : 1), META.duration - 0.05 - t),
                rise = R.range(22, 32),
                len = R.range(5, 10) * (big ? 1.4 : 1),
                amp = R.range(1, 2.5),
                k = R.range(0.35, 0.6),
                ph = R.range(0, TAU),
                drift = R.range(-4, 4),
            });
        }

        // the crown: a thin cup wall rising round the impact, a bright rim, spikes off the rim with beads on their tips
        private void crown(Painter p, bool back)
        {
            if (t < HIT || t > HIT + 0.27) return;
            double r = crownR(), h = crownH(), ry = r * 0.3;
            for (var x = (int)Math.Floor(-r); x <= Math.Ceiling(r); x++)
            {
                var c = (x + 0.5) / r;
                if (Math.Abs(c) > 1) continue;
                double e = Math.Sqrt(1 - c * c), yb = (back ? -ry : ry) * e, hh = h * (0.75 + 0.25 * e);
                for (var y = (int)Math.Floor(yb - hh); y <= roundi(yb); y++)
                {
                    var rim = y == (int)Math.Floor(yb - hh);
                    if (rim) p.px(x, y, back ? C[5] : c < 0.1 ? C[7] : C[6]);
                    else p.blend(x, y, C[(c < -0.25 ? 5 : c > 0.45 ? 3 : 4) - (back ? 1 : 0)], back ? 0.55 : 0.7);
                }
            }
            foreach (var s in spikes)
            {
                if (sin(s.a) < 0 != back) continue;
                var (bx, by, tx, ty) = tipOf(s);
                p.line(bx, by, tx, ty, back ? C[4] : C[6]);
                p.line(bx + 1, by, (bx + tx) / 2 + 0.5, (by + ty) / 2, back ? C[3] : C[5]);
                if (!s.shed)
                {
                    p.px(tx, ty - 1, back ? C[5] : C[7]);
                    p.px(tx + 1, ty - 1, C[5]);
                }
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            double f = Math.Min(1, dt * 120), w = width();
            if (!hit && t >= HIT)
            {
                hit = true;
                lights.add(0, -4, 28, WHITE, 0.6, 0.08);
                lights.add(0, -10, 56, C[5], 0.5, 0.6);
                for (var i = 0; i < 26; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.35, 1.35), sp = R.range(60, 250);
                    drops.add(R.range(-3, 3), -2, cos(a) * sp, sin(a) * sp, R.chance(0.3) ? 2 : 1);
                }
                for (var i = 0; i < 10; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.2, 1.2), sp = R.range(120, 260);
                    ps.spawn(P.SPARK, 0, -2, cos(a) * sp, sin(a) * sp, R.range(0.12, 0.3));
                }
                for (var i = 0; i < 5; i++) steam(R.range(-10, 10), -R.range(2, 6), true);
            }
            // beads break off the crown's spikes as they peak
            if (hit)
                foreach (var s in spikes)
                    if (!s.shed && t > HIT + 0.09)
                    {
                        s.shed = true;
                        var (_, _, tx, ty) = tipOf(s);
                        drops.add(tx, ty - 1, cos(s.a) * R.range(30, 80), -R.range(50, 130), R.chance(0.4) ? 2 : 1);
                    }
            drops.update(dt, (d, _) =>
            {
                // a drop that lands eats a little spot into the floor and hisses
                if (Math.Abs(d.x) > pw()) stains.Add(new Stain { x = d.x, t0 = t, w = d.s * 0.8 + R.range(0.3, 1.2) });
                if (t < GONE) steam(d.x, -1, false);
            });
            // the acid sizzles: tiny bright beads spit off it, pops flash on its surface, steam curls off it and the pit
            double lv = level(), w2 = width();
            if (t > HIT + 0.15 && t < GONE && w2 > 2)
            {
                if (R.chance(0.3 * f))
                {
                    double x = R.range(-0.85, 0.85) * w2, y = Math.Min(lv, depth(x)) - 1;
                    pops.Add(new Pop { x = x, y = y, t0 = t });
                    for (var j = 0; j < R.Int(1, 3); j++) drops.add(x, Math.Min(y - 1, -1), R.range(-40, 40), -R.range(50, 110), 1);
                }
                if (R.chance(0.14 * f)) steam(R.range(-0.9, 0.9) * w2, Math.Min(lv, 0) - 1, R.chance(0.25));
            }
            // the pit keeps smoking a while after the acid is gone
            if (t > GONE - 0.2 && t < META.duration - 0.5 && R.chance(0.08 * f)) steam(R.range(-0.7, 0.7) * pw(), 0, false);
            for (var i = pops.Count - 1; i >= 0; i--)
                if (t - pops[i].t0 > 0.1) pops.RemoveAt(i);
            for (var i = wisps.Count - 1; i >= 0; i--)
                if (t - wisps[i].t0 > wisps[i].life) wisps.RemoveAt(i);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            double fade = 1 - smooth(META.duration - 0.6, META.duration - 0.08, t), hk = heat(), w = pw(), lv = level();
            // spatter spots etched round it
            foreach (var s in stains)
            {
                double age = t - s.t0, k = 1 - smooth(1, 1.8, age);
                var c = age < 0.15 ? C[7] : age < 0.5 ? C[6] : age < 0.9 ? C[4] : BURNT;
                for (var x = (int)Math.Floor(s.x - s.w); x <= Math.Ceiling(s.x + s.w); x++)
                    p.dot(x, 0, Math.Abs(x - s.x) < s.w * 0.5 ? SCORCH : c, k * fade);
                if (age < 0.5) p.glow(s.x, -1, 5, C[5], 0.3 * (1 - age / 0.5));
            }
            crown(p, true);
            if (t > HIT && w > 1)
            {
                // the pit: an etched bowl in the floor, its edge glowing where the acid is still eating, cooling to a burnt lip
                for (var x = (int)Math.Floor(-w) - 1; x <= Math.Ceiling(w) + 1; x++)
                {
                    var dp = depth(x + 0.5);
                    if (dp < 0) continue;
                    var bottom = Math.Max(0, roundi(dp));
                    var edge = Math.Abs(x + 0.5) / w > 0.88;
                    for (var y = 0; y <= bottom; y++)
                        p.dot(x, y, y == bottom ? (hk > 0.5 ? C[6] : hk > 0.15 ? C[4] : BURNT) : SCORCH, fade);
                    p.dot(x, bottom + 1, hk > 0.5 ? C[5] : hk > 0.15 ? C[3] : SCORCH, fade * 0.8);
                    if (edge) p.dot(x, -1, hk > 0.4 ? C[7] : hk > 0.1 ? C[5] : BURNT, fade);
                }
                foreach (var sd in new[] { -1, 1 }) p.glow(sd * w, -1, 8, C[6], 0.45 * hk);
                // the acid in it: a bright skin shimmering on top, darker as it deepens, sinking as it boils off
                if (t < GONE)
                    for (var x = (int)Math.Floor(-w); x <= Math.Ceiling(w); x++)
                    {
                        var dp = depth(x + 0.5);
                        if (dp < 0) continue;
                        double d = Math.Abs(x + 0.5) / w;
                        int dome = lv < 0 ? roundi(lv * Math.Sqrt(Math.Max(0, 1 - d * d))) : roundi(lv), bottom = roundi(dp);
                        if (dome > bottom) continue;
                        var n = noise(x * 0.25 - t * 2.4, 3) + noise(x * 0.1 + t * 1.4, 5) * 0.6;
                        for (var y = dome; y <= bottom; y++)
                            p.px(x, y, y == dome ? (n > 0.7 ? C[7] : C[6]) : y == dome + 1 ? (n > 0.2 ? C[5] : C[4]) : y >= bottom ? C[3] : C[4]);
                    }
                p.glow(0, -6, w * 1.4 + 10, C[4], 0.3 * hk * (0.85 + 0.15 * sin(t * 9)));
                p.glow(0, 1, w * 0.9, C[6], 0.2 * hk);
            }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            // the gob: a teardrop stretched by its fall, lit on its upper left, a trail of droplets above it
            if (t < HIT)
            {
                double y = gobY(), v = V0 + 950 * t, st = 1 + v * 0.0022, rx = 2.6 / Math.Sqrt(st), ry = 2.8 * st;
                p.shade(-rx - 1, y - ry - 4, rx + 1, y + ry + 1, (x, yy, out_) =>
                {
                    double dx = x / rx, dy = (yy - y) / ry;
                    var tail = dy < 0 && Math.Abs(x) < rx * (1 + dy * 0.9) + 0.4 && dy > -1.7;
                    var d = dx * dx + dy * dy;
                    if (d > 1.25 && !tail) return 0;
                    out_.c = d > 1 && !tail ? C[2] : dx < -0.2 && dy < -0.1 ? C[7] : dy > 0.45 ? C[4] : C[5];
                    return 0;
                });
                p.px(-1, y - ry * 0.3, WHITE);
                for (var i = 1; i <= 3; i++) p.dot(0, y - ry - 2 - i * 4, C[5], 1 - i * 0.25);
                p.glow(0, y, 10, C[5], 0.45);
            }
            crown(p, false);
            // the hero frame: a white burst where it lands
            var e = t - HIT;
            if (e >= 0 && e < 0.07)
            {
                var k = 1 - e / 0.07;
                p.ellipse(0, -2, 6 + 6 * (1 - k), 2.5, k > 0.5 ? WHITE : C[7]);
                sparkle(p, 0, -4, 8 * k, C[7], C[6], 0.6);
            }
            // sizzle: tiny star flashes where beads spit off the surface
            foreach (var q in pops)
            {
                var k = (t - q.t0) / 0.1;
                p.px(q.x, q.y, WHITE);
                foreach (var dd in DIRS) p.dot(q.x + dd[0] * (1 + k * 2), q.y + dd[1] * (1 + k * 2), C[7], 1 - k);
                p.glow(q.x, q.y, 4, C[6], 0.4 * (1 - k));
            }
            foreach (var q in wisps) wisp(p, q, t, STEAM);
            drops.draw(p, C);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
