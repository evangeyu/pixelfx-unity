// port-of: src/fx/ui/combo-counter.js@2aaf9f4d38a5d88e4eddd76a317b23399b34299e
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.UiLib;

namespace PixelFx.Effects
{
    public sealed class ComboCounter : Effect
    {
        public const string ID = "ui/combo-counter";
        private static readonly Meta META = new Meta
        {
            name = "Combo counter",
            desc = "x5 COMBO rockets in on streaming speed lines, smearing, and slams to a stop: a white flash, a ring, sparks; it pulses while a timer bar drains, then whooshes out.",
            tags = new[] { "ui", "combo", "counter", "combat", "text", "one-shot" },
            size = new double[] { 208, 100 },
            origin = new double[] { 104, 50 },
            duration = 1.45,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#1a0516", "#3d0a33", "#701560", "#b0228f", "#f53cd1", "#ff86e6", "#ffd2f6", "#ffffff" },
                ["count"] = 5.0,
                ["label"] = "COMBO",
                ["seed"] = 6.0,
            },
        };
        public override Meta meta => META;

        private const double HIT = 0.1, BEAT = 0.5, OUT = 1.1;
        private const int BS = 4, LS = 2, BASE = 12;

        private static void speedLines(Painter p, int[] C, double t, double k, int dir)
        {
            if (k <= 0.02) return;
            double f = Math.Floor(t * 30);
            for (int i = 0; i < 18; i++)
            {
                if (rand(f, i, 3) > k) continue;
                double y = round((rand(f, i, 1) - 0.5) * 60), L = 16 + rand(f, i, 2) * 50, x = (rand(f, i, 4) - 0.5) * 190;
                double x0 = Math.Max(-100, x - L / 2), x1 = Math.Min(100, x + L / 2);
                p.line(x0, y, x1, y,
                    colorFn((double u) => { double v = dir > 0 ? u : 1 - u; return v > 0.75 ? WHITE : v > 0.35 ? C[6] : C[4]; }),
                    alphaFn((double u) => (dir > 0 ? u : 1 - u) < 0.25 ? 0.6 : 1));
            }
        }

        private int[] C;
        private int SHADOW;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private SpellResult big, lab;
        private double W, X0, seed, t;
        private (double a, double L)[] spikes;
        private bool hit, wentOut;

        private static double xAt(double t)
        {
            t = Math.Max(0, t);
            if (t < HIT) { double k = 1 - t / HIT; return -32 * k * k; }
            if (t < OUT) return 7 * Math.Exp(-(t - HIT) * 18) * sin((t - HIT) * 34);
            double u = seg(t, OUT, OUT + 0.2);
            return u < 0.3 ? -4 * ease.outQuad(u / 0.3) : -4 + 24 * ease.inQuad((u - 0.3) / 0.7);
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            seed = o.num("seed", 6);
            R = new Rng(seed);
            SHADOW = scale(C[0], 0.5);
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[7], C[6], C[5], C[3] } });
            lights = new Lights();
            big = spell("x" + round(o.num("count", 5)));
            lab = spell(o.str("label", "COMBO"));
            W = big.w * BS + 4 + lab.w * LS;
            X0 = -W / 2;
            spikes = new (double, double)[10];
            for (int i = 0; i < 10; i++) spikes[i] = ((i / 10.0) * TAU + R.range(-0.15, 0.15), R.range(14, 24));
            t = 0; hit = false; wentOut = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!hit && t >= HIT)
            {
                hit = true;
                lights.add(0, 0, 70, C[5], 0.7, 0.4);
                lights.add(-20, 0, 34, WHITE, 0.8, 0.1);
                for (int i = 0; i < 26; i++)
                {
                    double an = R.range(-1.2, 1.2) + (R.chance(0.3) ? Math.PI : 0), sp = R.range(120, 300);
                    ps.spawn(P.SPARK, R.range(-20, 20), R.range(-8, 8), cos(an) * sp, sin(an) * sp * 0.6 - 20, R.range(0.12, 0.3));
                }
            }
            if (t > BEAT && t < OUT && R.chance(0.1))
            {
                double x = X0 + R.range(0, big.w * BS), y = BASE - R.range(0, 30);
                ps.spawn(P.STAR, x, y, R.range(-10, 10), -R.range(5, 20), R.range(0.25, 0.45), R.pick(new[] { C[7], C[6] }), R.chance(0.3) ? 1.6 : 0.6);
            }
            if (!wentOut && t >= OUT + 0.06)
            {
                wentOut = true;
                var moteCols = new[] { C[7], C[6] };
                for (int i = 0; i < 10; i++)
                    ps.spawn(P.MOTE, R.range(-50, 30), R.range(-14, 10), R.range(220, 320), R.range(-10, 10), R.range(0.06, 0.14), R.pick(moteCols), 1);
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            var (sx, sy) = shake(t, 3, HIT, 0.25, seed);
            double slk = t < HIT ? 1 : t < OUT ? Math.Max(0, 1 - (t - HIT) / 0.35) * 0.9 : seg(t, OUT + 0.04, OUT + 0.12) * (1 - seg(t, OUT + 0.18, OUT + 0.3));
            speedLines(p, C, t, slk, t >= OUT ? -1 : 1);
            double hk = t - HIT;
            if (hk >= 0 && hk < 0.07)
            {
                double cx = X0 + (big.w * BS) / 2.0, k = hk < 0.035 ? 1 : 1.3;
                foreach (var (an, L) in spikes)
                {
                    double ca = cos(an) * 1.4, sa = sin(an);
                    if (k == 1) p.beam(cx, 0, cx + ca * L, sa * L, 3, colorFn((double u) => u < 0.5 ? WHITE : C[6]));
                    else p.line(cx + ca * L * 0.5, sa * L * 0.5, cx + ca * L * k, sa * L * k, C[5]);
                }
            }
            double rk = (t - HIT) / 0.32;
            if (rk > 0 && rk < 1)
            {
                double r = 20 + 34 * ease.outCubic(rk);
                p.ellipse(sx, sy, r * 1.5, r * 0.75, rk < 0.3 ? WHITE : C[5], alphaFn((double d) => d > 1 - 1.5 / (r * 0.75) ? 1.25 - rk : 0));
            }
            ps.draw(p);
            double x = xAt(t);
            bool moving = t < HIT || t > OUT + 0.06;
            double stretch = moving ? (t < HIT ? 1.22 : 1.12) : 1;
            double dp = (t - BEAT) / 0.05, pulse = Math.Exp(-(dp * dp));
            double flash = (t >= HIT && t < HIT + 0.07) || pulse > 0.6 ? 1 : 0;
            double a = t > OUT ? 1 - seg(t, OUT + 0.08, OUT + 0.2) : t < 0.035 ? 0.5 : 1;
            List<WordItem> layout(double dx, double dy, double itemFlash)
            {
                double bs = BS * (1 + 0.12 * pulse);
                var items = new List<WordItem>();
                double bx = X0 + dx - (big.w * BS * (stretch - 1)) / 2, by = BASE - 7 * bs + dy;
                foreach (var L in big.letters)
                    if (L.g != null) items.Add(new WordItem { g = L.g, x = bx + L.x * BS * stretch, y = by, sx = BS * stretch, sy = bs, slant = 1, flash = itemFlash, a = a });
                double lx = X0 + dx + big.w * BS * stretch + 4;
                foreach (var L in lab.letters)
                    if (L.g != null) items.Add(new WordItem { g = L.g, x = lx + L.x * LS * stretch, y = BASE - 7 * LS + dy, sx = LS * stretch, sy = LS, slant = 0.5, flash = itemFlash, a = a });
                return items;
            }
            if (moving && a > 0)
            {
                var lags = new[] { (0.03, C[2]), (0.015, C[3]) };
                foreach (var (lag, c) in lags)
                {
                    var items = layout(xAt(t - (t < HIT ? lag : -lag)) + sx, 0, 0);
                    drawWord(p, items, new WordStyle { fill = new[] { c }, edge = c, under = c, outline = 0, shadow = 0 });
                }
            }
            if (a > 0)
            {
                double sh = seg(t, 0.62, 0.86);
                var items = layout(x + sx, sy, flash);
                drawWord(p, items, new WordStyle
                {
                    fill = new[] { C[4], C[5], C[6], C[7] }, edge = WHITE, under = C[3], outline = C[0], ow = 2, shadow = SHADOW,
                    shine = sh > 0 && sh < 1 ? X0 - 10 + (W + 24) * sh : null, shineY = BASE - 28, glint = C[6],
                });
                double bk = seg(t, HIT + 0.1, HIT + 0.2) * (t > OUT ? 0 : 1);
                if (bk > 0)
                {
                    double bw = W * bk, left = 1 - seg(t, HIT + 0.2, OUT), bx = X0 + x + sx, by = BASE + 5 + sy;
                    p.rect(bx - 1, by - 1, bw + 2, 4, C[0]);
                    p.rect(bx, by, bw, 2, C[1]);
                    if (left > 0) { p.rect(bx, by, bw * left, 2, C[5]); p.rect(bx, by, bw * left, 1, C[6]); p.px(bx + bw * left - 1, by, WHITE); }
                }
            }
            p.glow(sx - 20, 0, 60, C[4], 0.2 * a + (t >= HIT && t < HIT + 0.15 ? 0.5 * (1 - (t - HIT) / 0.15) : 0) + 0.25 * pulse);
            double g = (t - 0.86) / 0.22;
            if (g > 0 && g < 1) sparkle(p, X0 + W - 2, BASE - 14, 6 * sin(g * Math.PI), C[7], C[5], 0.5);
            lights.draw(p);
        }
    }
}
