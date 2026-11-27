// The lumpy cloud (puffs that drift off their push, rise, swell from small to large and thin out, lit caps,
// motes with light) is adapted from Sprite Fusion's open-source poison cloud (https://www.spritefusion.com/pixel-art-vfx/poison),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/nature/spore-burst.js@38e27a8cd8d09e0a5b7b12510d1300d51c4dfaea
using System;
using static PixelFx.Px;
using static PixelFx.Effects.NatureLib;

namespace PixelFx.Effects
{
    public sealed class SporeBurst : Effect
    {
        public const string ID = "nature/spore-burst";

        private static readonly Meta META = new Meta
        {
            name = "Spore burst",
            desc = "A toadstool pushes up, swells and trembles as its gills glow, then squashes and puffs a lumpy cloud of glowing spores that billows up and drifts down twinkling.",
            tags = new[] { "nature", "mushroom", "spores", "poison", "cloud", "ground", "one-shot" },
            size = new double[] { 212, 132 },
            origin = new double[] { 106, 118 },
            duration = 3.2,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#06141c", "#0c2a34", "#11484e", "#17706a", "#22a08a", "#4cd0a8", "#a8f4d0", "#f0fff6" },
                ["cap"] = new[] { "#1a0c1e", "#3a1438", "#62204e", "#8e3462", "#bc5276", "#e88a96" },
                ["stem"] = new[] { "#2a2230", "#5a4e5e", "#9a8e98", "#d8ccd0", "#f6eeee" },
                ["seed"] = 9.0,
            },
        };

        public override Meta meta => META;

        private const double GROW = 0.32, PUFF = 0.8, SINK = 2.15;
        private static readonly double[][] SPOTS =
        {
            new[] { -0.45, 0.45, 1.4 }, new[] { 0.1, 0.72, 1.8 }, new[] { 0.55, 0.38, 1.2 },
            new[] { -0.12, 0.25, 1 }, new[] { 0.3, 0.12, 0.9 }, new[] { -0.7, 0.16, 0.8 },
        };

        // the toadstool at its current squash: a stem with a frilled ring, a domed cap lit from the upper left with
        // pale spots, glowing gills beneath it
        private static void toadstool(Painter p, int[] K, int[] Sm, int[] Cs, double g, double sx, double sy, double glow, double sink)
        {
            double H = 17 * g, cw = 17 * sx * g, ch = 13 * sy * g, bse = sink, top = bse - H;
            if (g < 0.05) return;
            // stem
            for (var y = Math.Floor(top); y <= Math.Min(0, bse); y++)
                for (var x = -4; x <= 4; x++)
                {
                    var w = 3 + ((y - top) / H) * 1;
                    if (Math.Abs(x + 0.5) > w) continue;
                    var q = (x + 0.5 + w) / (2 * w);
                    p.px(x, y, Math.Abs(x + 0.5) > w - 0.8 ? Sm[1] : q < 0.4 ? Sm[4] : q < 0.7 ? Sm[3] : Sm[2]);
                }
            var ring = top + H * 0.3;
            if (ring <= 0)
                for (var x = -5; x <= 5; x++) p.px(x, ring + (Math.Abs(x) > 3 ? 1 : 0), Math.Abs(x) > 4 ? Sm[1] : Sm[3]);
            // gills: a glowing underside
            var gy = top + 1;
            if (gy <= 0)
                for (var x = (int)Math.Floor(-cw); x <= Math.Ceiling(cw); x++)
                {
                    var d = Math.Abs(x + 0.5) / cw;
                    if (d > 0.95) continue;
                    p.px(x, gy, d < 0.3 ? Cs[0] : (x & 1) != 0 ? Sm[2] : Sm[3]);
                    if (glow > 0.05) p.px(x, gy, glow > 0.6 && (x & 1) != 0 ? K[7] : K[5]);
                }
            if (glow > 0.05) p.glow(0, gy + 2, cw * 1.5 + 6, K[5], 0.5 * glow);
            // the cap: a dome with a curled lip
            p.shade(-cw - 1, top - ch - 1, cw + 1, top + 1, (x, y, out_) =>
            {
                double dx = x / cw, dy = (top - y) / ch, d = dx * dx + dy * dy;
                if (dy < -0.12 || d > 1.12 || y > 0) return 0;
                if (d > 1) return out_.c = Cs[0];
                var i = dx < -0.35 && dy > 0.45 ? 5 : dx < 0.05 && dy > 0.3 ? 4 : dy < 0.18 ? 2 : dx > 0.55 ? 2 : 3;
                foreach (var sp in SPOTS)
                {
                    double ex = (dx - sp[0]) * cw, ey = (dy - sp[1]) * ch;
                    if (ex * ex + ey * ey * 1.6 < sp[2] * sp[2] * g * g) i = ex < 0 && ey > 0 ? 9 : 8;
                }
                out_.c = i == 9 ? Sm[4] : i == 8 ? Sm[3] : Cs[i];
                return 0;
            });
            p.px(-cw * 0.45, top - ch * 0.8, Cs[5]);
        }

        private int[] K, Sm, Cs;
        private Rng R;
        private Particles ps;
        private NatureLib.Gas gas;
        private Lights lights;
        private double t;
        private bool puffed, grown;

        public override void create(Opts o)
        {
            K = fit(o.colors("palette"), 8);
            Cs = fit(o.colors("cap"), 6);
            Sm = fit(o.colors("stem"), 5);
            R = new Rng(o.num("seed"));
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { K[7], K[6], K[5], K[4] }, haze = K[5] });
            gas = new NatureLib.Gas();
            lights = new Lights();
            t = 0;
            puffed = false;
            grown = false;
        }

        private double g() => ease.outBack(clamp(t / GROW), 1.6) * (1 - ease.inCubic(clamp((t - SINK) / 0.45)));
        private double charge() => smooth(GROW, PUFF, t);

        // squash and stretch: it swells as it charges, squashes flat as it puffs, springs back
        private (double sx, double sy) shape()
        {
            if (t < PUFF)
            {
                double k = charge(), j = sin(t * 70) * 0.04 * k;
                return (1 + 0.28 * k + j, 1 + 0.22 * k - j);
            }
            double e = t - PUFF, sp = exp(-e * 7) * cos(e * 26);
            return (1 + 0.25 * sp, 1 - 0.35 * sp);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            var f = Math.Min(1, dt * 120);
            if (!grown)
            {
                grown = true;
                for (var i = 0; i < 10; i++) ps.spawn(P.GRIT, R.range(-4, 4), -1, R.range(-50, 50), -R.range(40, 120), R.range(0.5, 0.8), R.pick(new[] { Sm[1], Sm[2] }), 1);
                for (var i = 0; i < 4; i++) ps.spawn(P.DUST, R.range(-4, 4), -1, R.sign() * R.range(10, 40), -R.range(4, 12), R.range(0.4, 0.7), Sm[1], R.range(2, 3));
            }
            // charging: spores gather toward the gills
            if (t > GROW && t < PUFF - 0.05 && R.chance(0.25 * f))
            {
                double a = R.range(Math.PI * 1.05, Math.PI * 1.95), d = R.range(20, 38), x = cos(a) * d, y = -18 + sin(a) * d * 0.7;
                ps.spawn(P.STREAK, x, y, -x * 3, (-18 - y) * 3, R.range(0.2, 0.3), K[6]);
            }
            if (!puffed && t >= PUFF)
            {
                puffed = true;
                lights.add(0, -22, 30, WHITE, 0.6, 0.1);
                lights.add(0, -28, 70, K[5], 0.55, 0.9);
                // the cloud: lumps shoved up and out from under the cap, swelling as they go
                for (var i = 0; i < 30; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.1, 1.1), sp = R.range(15, 95);
                    gas.add(t, R.range(-8, 8), -20 + R.range(-3, 3), cos(a) * sp * 1.3, sin(a) * sp - 10, R.range(3, 5), R.range(8, 14), t + R.range(1.6, 2.2), R.range(5, 10));
                }
                for (var i = 0; i < 6; i++)
                {
                    var sd = R.sign();
                    gas.add(t, sd * R.range(6, 12), -5, sd * R.range(30, 70), -R.range(2, 14), R.range(2, 3), R.range(4, 6), t + R.range(0.8, 1.1), R.range(4, 8));
                }
                for (var i = 0; i < 40; i++)
                {
                    double a = -Math.PI / 2 + R.range(-1.4, 1.4), sp = R.range(40, 160);
                    var mote = R.chance(0.5);
                    var k = mote ? 0.35 : 0.7;
                    ps.spawn(mote ? P.MOTE : P.FLAKE, R.range(-5, 5), -20, cos(a) * sp * k, sin(a) * sp * k, R.range(1, 2), R.pick(new[] { K[7], K[6], K[6], K[5] }), R.range(0.6, 1.6));
                }
                for (var i = 0; i < 6; i++) ps.spawn(P.STAR, R.range(-20, 20), -R.range(12, 40), 0, -6, R.range(0.3, 0.6), K[7], R.range(1, 2.4), R.range(0.05, 0.4));
                for (var i = 0; i < 8; i++) ps.spawn(P.DUST, R.sign() * R.range(4, 10), -1, R.sign() * R.range(30, 90), -R.range(2, 10), R.range(0.5, 0.9), K[3], R.range(2, 3.5));
            }
            // after it: spores keep drifting down out of the cloud, twinkling
            if (puffed && t < 2.6 && R.chance(0.12 * f))
                ps.spawn(P.FLAKE, R.range(-40, 40), -R.range(30, 70), R.range(-8, 8), R.range(4, 14), Math.Min(R.range(0.9, 1.5), META.duration - 0.05 - t), R.chance(0.5) ? K[7] : K[6], R.range(0.6, 1.5));
            if (t > SINK && t < SINK + 0.4 && R.chance(0.15 * f))
                ps.spawn(P.DUST, R.range(-5, 5), -1, R.sign() * R.range(10, 30), -R.range(2, 8), R.range(0.3, 0.5), Sm[1], R.range(1.5, 2.5));
            gas.prune(t);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            // a ring of glow on the floor round it while it charges and puffs
            var k = charge() * (1 - smooth(PUFF + 0.2, PUFF + 1.2, t));
            if (k > 0) for (var x = -20; x <= 20; x++) p.dot(x, 0, Math.Abs(x) < 10 ? K[5] : K[4], k * (1 - Math.Abs(x) / 21.0));
            p.glow(0, -2, 30, K[4], 0.25 * k);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            var (sx, sy) = shape();
            var gl = t < PUFF ? charge() * (0.75 + 0.25 * sin(t * (20 + 30 * charge()))) : Math.Max(0, 1 - (t - PUFF) * 1.5);
            toadstool(p, K, Sm, Cs, g(), sx, sy, gl, ease.inCubic(clamp((t - SINK) / 0.45)) * 20);
            // the cloud: teal lumps lit along their tops, a cool light through them
            gas.draw(p, t, K[2], K[4], K[6], K[7], 0.62, K[6]);
            // the cloud glows from within: a soft light riding its middle
            if (gas.list.Count > 0)
            {
                double cx = 0, cy = 0, n = 0;
                foreach (var q in gas.list)
                {
                    var g2 = gas.at(q, t);
                    cx += g2.x * g2.a;
                    cy += g2.y * g2.a;
                    n += g2.a;
                }
                if (n > 0.2) p.glow(cx / n, cy / n, 46, K[5], Math.Min(0.32, 0.03 * n));
            }
            var e = t - PUFF;
            if (e > 0 && e < 0.1) sparkle(p, 0, -20, 10 * (1 - e / 0.1), K[7], K[6], 0.6);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
