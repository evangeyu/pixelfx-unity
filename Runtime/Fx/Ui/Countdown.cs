// port-of: src/fx/ui/countdown.js@6cb827c32e483e0d1eb69e428d59f48c0a43e64c
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.UiLib;

namespace PixelFx.Effects
{
    public sealed class Countdown : Effect
    {
        public const string ID = "ui/countdown";
        private static readonly Meta META = new Meta
        {
            name = "Countdown",
            desc = "3, 2, 1 slam into a timer ring that drains like a burning fuse, throwing sparks; then GO! bursts out as the ring blows into a shockwave with rays.",
            tags = new[] { "ui", "countdown", "start", "timer", "text", "one-shot" },
            size = new double[] { 152, 136 },
            origin = new double[] { 76, 68 },
            duration = 3.1,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#0a1030", "#142a66", "#1f4fae", "#2f86e6", "#5cc4ff", "#a8e8ff", "#e6fbff", "#ffffff" },
                ["go"] = new[] { "#0b2410", "#16501c", "#22882a", "#3cc23a", "#7ee84c", "#c4ff8a", "#f0ffd6", "#ffffff" },
                ["from"] = 3.0,
                ["word"] = "GO!",
                ["seed"] = 5.0,
            },
        };
        public override Meta meta => META;

        private const double STEP = 0.62, R = 30, TOP = -Math.PI / 2;

        private static double timer(Painter p, int[] C, double x, double y, double f, bool flash, double t)
        {
            p.ring(x, y, R + 4, 8, colorFn((double v) => v < 0.13 || v > 0.87 ? C[0] : C[1]));
            for (int j = 0; j < 40; j++)
            {
                double an = (j / 40.0) * TAU + t * 0.6;
                p.dot(x + cos(an) * (R - 6), y + sin(an) * (R - 6), j % 5 != 0 ? C[2] : C[4], 1);
            }
            double head = TOP + TAU * (1 - f);
            for (int i = 0; i < 12; i++)
            {
                double an = TOP + (i * TAU) / 12;
                bool lit = an >= head - 1e-6 || f >= 0.999, near = Math.Abs(an - head) < 0.2 && f < 0.999;
                double ca = cos(an), sa = sin(an);
                p.line(x + ca * (R + 6), y + sa * (R + 6), x + ca * (R + 8), y + sa * (R + 8), flash || near ? WHITE : lit ? C[5] : C[2]);
            }
            if (f <= 0.002) return head;
            p.arc(x, y, R + 2, 5, head, TOP + TAU, colorFn((double u, double v) =>
            {
                double d = u * TAU * f;
                if (flash || d < 0.1) return WHITE;
                if (d < 0.32) return v > 0.5 ? WHITE : C[6];
                return v > 0.75 ? C[6] : v > 0.4 ? C[5] : v > 0.15 ? C[4] : C[3];
            }));
            for (double an = head + 0.25; an < TOP + TAU; an += 0.55) p.glow(x + cos(an) * (R - 0.5), y + sin(an) * (R - 0.5), 9, C[4], 0.12);
            double hx = x + cos(head) * (R - 0.5), hy = y + sin(head) * (R - 0.5);
            p.glow(hx, hy, 14, C[5], 0.5);
            if (!flash) sparkle(p, hx, hy, 2 + 1.5 * (0.5 + 0.5 * sin(t * 40)), C[6], C[5], 0.4);
            return head;
        }

        private int[] C, G;
        private Rng Rg;
        private Particles ps, gs;
        private Lights lights;
        private int n, beat;
        private double seed, GO, OUT, t;
        private SpellResult[] digits;
        private SpellResult word;
        private (double a, double L)[] rays;
        private bool went, popped;
        private readonly double end = META.duration - 0.05;

        private static double sizeAt(double u, double b, double big) => b + big * Math.Exp(-u * 26) * cos(u * 38);
        private static double reach(double v, double d) => v <= d * 2.2 ? 9 : -log(1 - (d * 2.2) / v) / 2.2;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            G = fit(o.colors("go"), 8);
            seed = o.num("seed", 5);
            Rg = new Rng(seed);
            n = (int)clamp(round(o.num("from", 3)), 1, 3);
            ps = new Particles(new ParticlesOpts { rng = Rg, sparks = new[] { C[7], C[6], C[5], C[3] } });
            gs = new Particles(new ParticlesOpts { rng = Rg, sparks = new[] { G[7], G[6], G[5], G[3] } });
            lights = new Lights();
            GO = n * STEP;
            OUT = GO + 0.78;
            digits = new SpellResult[n];
            for (int i = 0; i < n; i++) digits[i] = spell((n - i).ToString());
            word = spell(o.str("word", "GO!"));
            rays = new (double, double)[18];
            for (int i = 0; i < 18; i++) rays[i] = ((i / 18.0) * TAU + Rg.range(-0.06, 0.06), (i & 1) != 0 ? Rg.range(10, 16) : Rg.range(22, 30));
            t = 0; beat = -1; went = false; popped = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            int i = (int)Math.Floor(t / STEP);
            if (t < GO && i != beat)
            {
                beat = i;
                lights.add(0, 0, 54, C[5], 0.6, 0.35);
                for (int j = 0; j < 14; j++)
                {
                    double an = (j / 14.0) * TAU + Rg.range(-0.1, 0.1), sp = Rg.range(90, 200);
                    ps.spawn(P.SPARK, cos(an) * (R + 2), sin(an) * (R + 2), cos(an) * sp, sin(an) * sp, Math.Min(Rg.range(0.12, 0.3), reach(sp, 26)));
                }
            }
            if (t < GO)
            {
                double k = (t % STEP) / STEP, f = 1 - seg(k, 0.06, 0.97), head = TOP + TAU * (1 - f);
                if (f > 0.01 && f < 0.99 && Rg.chance(0.7))
                {
                    double hx = cos(head) * R, hy = sin(head) * R, tx = -sin(head), ty = cos(head), @out = Rg.range(-0.4, 1), sp = Rg.range(60, 150);
                    ps.spawn(P.SPARK, hx, hy, (-tx * 0.8 + cos(head) * @out) * sp, (-ty * 0.8 + sin(head) * @out) * sp - 20, Rg.range(0.12, 0.28));
                    if (Rg.chance(0.15)) ps.spawn(P.EMBER, hx, hy, cos(head) * Rg.range(5, 20), sin(head) * Rg.range(5, 20), Rg.range(0.4, 0.8), C[5], 1);
                }
            }
            if (!went && t >= GO)
            {
                went = true;
                lights.add(0, 0, 70, WHITE, 0.9, 0.18);
                lights.add(0, 0, 64, G[5], 0.7, 0.8);
                for (int j = 0; j < 36; j++)
                {
                    double an = Rg.range(0, TAU), sp = Rg.range(120, 300);
                    gs.spawn(P.SPARK, cos(an) * R, sin(an) * R, cos(an) * sp, sin(an) * sp - 40, Math.Min(Rg.range(0.18, 0.36), reach(sp, 24)));
                }
                var gc = new[] { G[7], G[6], G[5] };
                for (int j = 0; j < 18; j++)
                {
                    double an = Rg.range(0, TAU), sp = Rg.range(30, 80), r = Rg.range(10, 28);
                    gs.spawn(P.STAR, cos(an) * r, sin(an) * r, cos(an) * sp, sin(an) * sp - 10, Rg.range(0.5, 1), Rg.pick(gc), Rg.chance(0.4) ? Rg.range(1.5, 2.5) : 0.6);
                }
            }
            if (t > GO + 0.2 && t < OUT - 0.1 && Rg.chance(0.12))
            {
                double an = Rg.range(0, TAU), r = Rg.range(30, 46);
                gs.spawn(P.STAR, cos(an) * r, sin(an) * r * 0.8, 0, -Rg.range(4, 12), Rg.range(0.3, 0.6), Rg.pick(new[] { G[7], G[6] }), Rg.chance(0.3) ? 1.6 : 0.6);
            }
            if (!popped && t >= OUT + 0.05)
            {
                popped = true;
                lights.add(0, 0, 40, G[6], 0.6, 0.25);
                var gc = new[] { G[7], G[6], G[5] };
                for (int j = 0; j < 14; j++)
                {
                    double an = (j / 14.0) * TAU + Rg.range(-0.15, 0.15), sp = Rg.range(60, 130);
                    gs.spawn(P.STAR, cos(an) * 12, sin(an) * 8, cos(an) * sp, sin(an) * sp * 0.8 - 10, Math.Min(Rg.range(0.3, 0.45), end - t), Rg.pick(gc), j % 3 != 0 ? 0.6 : Rg.range(1.3, 2));
                }
            }
            ps.update(dt);
            gs.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            if (t < GO)
            {
                int i = (int)Math.Floor(t / STEP);
                double u = t - i * STEP, k = u / STEP;
                var (sx, sy) = shake(t, 3, i * STEP, 0.22, seed + i);
                double f = 1 - seg(k, 0.06, 0.97);
                bool flash = u < 0.07;
                double rk = u / 0.3;
                if (rk < 1) p.ring(sx, sy, R + 6 + 22 * ease.outCubic(rk), 1.5 * (1 - rk) + 1, rk < 0.3 ? WHITE : C[5], 1.3 * (1 - rk));
                timer(p, C, sx, sy, f, flash, t);
                if (u < 0.035) p.circle(sx, sy, R - 3, WHITE);
                else if (u < 0.07) p.ring(sx, sy, R - 3, 3, C[6]);
                double s = sizeAt(u, 5, 2);
                var d = digits[i];
                double W = d.w * s, H = 7 * s, x0 = sx - W / 2, y0 = sy - H / 2;
                double itemFlash = u < 0.035 ? 1 : u < 0.07 ? 0.4 : 0;
                var items = new List<WordItem>();
                foreach (var L in d.letters) if (L.g != null) items.Add(new WordItem { g = L.g, x = x0 + L.x * s, y = y0, sx = s, sy = s, flash = itemFlash });
                drawWord(p, items, new WordStyle { fill = new[] { C[4], C[5], C[6], C[7] }, edge = WHITE, under = C[3], outline = C[0], ow = 2, shadow = scale(C[0], 0.5) });
                p.glow(sx, sy, 30, C[4], 0.22 + (u < 0.12 ? 0.6 * (1 - u / 0.12) : 0));
                p.glow(sx, sy, R + 8, C[3], 0.2 * (1 - k) + 0.08);
            }
            else
            {
                double u = t - GO;
                var (sx, sy) = shake(t, 4, GO, 0.3, seed + 9);
                double bk = u / 0.4;
                if (bk < 1)
                {
                    double r = R + 4 + 30 * ease.outCubic(bk), w = Math.Max(1, 7 * (1 - bk));
                    p.ring(0, 0, r, w, colorFn((double v) => bk < 0.2 || v > 0.6 ? WHITE : G[6]), 1.4 * (1 - bk));
                    p.glowRing(0, 0, r - w / 2, 8, G[5], 0.5 * (1 - bk));
                }
                double ik = (u - 0.05) / 0.3;
                if (ik > 0 && ik < 1) p.ring(0, 0, R + 22 * ease.outCubic(ik), 1, G[5], 1.2 * (1 - ik));
                double rk = ease.outExpo(clamp(u / 0.18)) * (1 - ease.inQuad(seg(t, OUT - 0.25, OUT + 0.05)));
                foreach (var ry in rays)
                {
                    if (rk <= 0.02) break;
                    double an = ry.a + u * 0.35, ca = cos(an), sa = sin(an);
                    double c40 = ca / 40, s23 = sa / 23;
                    double r0 = 1 / Math.Sqrt(c40 * c40 + s23 * s23) + 3 * rk, r1 = r0 + ry.L * 0.7 * rk;
                    p.line(ca * r0, sa * r0, ca * r1, sa * r1,
                        colorFn((double q) => q < 0.3 ? WHITE : q < 0.65 ? G[6] : G[5]),
                        alphaFn((double q) => q < 0.6 ? 1.3 : (1.3 * (1 - q)) / 0.4));
                }
                double pu = (t - OUT) / 0.06;
                if (pu < 1)
                {
                    double s = sizeAt(u, 5, 3.5), flash = u < 0.035 ? 1 : u < 0.07 ? 0.4 : 0;
                    double throb = Math.Max(0, sin((u - 0.25) * 9)) * smooth(0.25, 0.35, u);
                    if (pu > 0) { s = 5 * (1 + 0.25 * pu); flash = 1; }
                    double W = word.w * s, H = 7 * s, x0 = sx - W / 2, y0 = sy - H / 2;
                    var items = new List<WordItem>();
                    foreach (var L in word.letters) if (L.g != null) items.Add(new WordItem { g = L.g, x = x0 + L.x * s, y = y0, sx = s, sy = s, slant = 1, flash = flash });
                    double sh = seg(u, 0.32, 0.56);
                    double? shine = sh > 0 && sh < 1 ? x0 - 8 + (W + 22) * ease.inOutSine(sh) : null;
                    drawWord(p, items, new WordStyle { fill = new[] { G[4], G[5], G[6], G[7] }, edge = WHITE, under = G[3], outline = G[0], ow = 2, shadow = scale(G[0], 0.5), shine = shine, shineY = y0, glint = G[6] });
                    p.glow(sx, sy, 46, G[5], 0.25 + 0.15 * throb + (u < 0.12 ? 0.7 * (1 - u / 0.12) : 0));
                }
                else
                {
                    double k = (t - OUT - 0.06) / 0.22;
                    if (k > 0 && k < 1) p.ring(0, 0, 8 + 26 * ease.outCubic(k), 1, k < 0.4 ? WHITE : G[6], 1.3 * (1 - k));
                }
            }
            ps.draw(p);
            gs.draw(p);
            lights.draw(p);
        }
    }
}
