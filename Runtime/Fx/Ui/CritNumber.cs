// port-of: src/fx/ui/crit-number.js@4c6978bf8a288cb492c58d0680ace623d9d8d567
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.UiLib;

namespace PixelFx.Effects
{
    public sealed class CritNumber : Effect
    {
        public const string ID = "ui/crit-number";
        private static readonly Meta META = new Meta
        {
            name = "Crit number",
            desc = "CRIT 128! slams in huge and white over a jagged starburst with a hard shake and speed lines, cools to fire, holds with a shine, then pops into sparks.",
            tags = new[] { "ui", "critical", "damage", "number", "combat", "text", "one-shot" },
            size = new double[] { 152, 120 },
            origin = new double[] { 76, 60 },
            duration = 1.5,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#2a0710", "#5e0f16", "#a3191c", "#e0401c", "#ff7b22", "#ffb93b", "#ffe68a", "#ffffff" },
                ["text"] = "128!",
                ["label"] = "CRIT",
                ["seed"] = 3.0,
            },
        };
        public override Meta meta => META;

        private const double FOLD = 0.92, TAGOUT = 0.98, POP = 1.06, SX = 1.3;
        private const int NS = 4, NY = 5;

        private static void starburst(Painter p, int[] C, double cx, double cy, double R, double rot, (double len, double dip)[] tips, double heat, double boil, double a = 1)
        {
            if (R < 2 || a <= 0) return;
            int n = tips.Length;
            var V = new (double x, double y)[n * 2];
            for (int i = 0; i < n * 2; i++)
            {
                double an = rot + (i * Math.PI) / n;
                double r = R * ((i & 1) != 0 ? 0.6 + tips[i >> 1].dip : tips[i >> 1].len * (1 + 0.14 * (rand(boil, i) - 0.5)));
                V[i] = (cos(an) * r, sin(an) * r);
            }
            double step = Math.PI / n;
            double edge(double dx, double dy)
            {
                double ang = Math.Atan2(dy, dx) - rot;
                ang -= Math.Floor(ang / TAU) * TAU;
                int i = Math.Min(V.Length - 1, (int)Math.Floor(ang / step));
                var (x0, y0) = V[i];
                var (x1, y1) = V[(i + 1) % V.Length];
                double ex = x1 - x0, ey = y1 - y0, den = dx * ey - dy * ex;
                return Math.Abs(den) < 1e-9 ? hypot(x0, y0) : (x0 * ey - y0 * ex) / den;
            }
            double M = R * 1.15 + 2;
            int[] coolCols = { WHITE, C[6], C[5], C[4], C[3], C[2] };
            p.shade(cx - M * SX, cy - M, cx + M * SX, cy + M, (x, y, @out) =>
            {
                double dx = (x - cx) / SX, dy = y - cy, d = hypot(dx, dy);
                if (d < 0.01) return WHITE;
                double L = edge(dx / d, dy / d), gap = (L - d) * (1 + 0.3 * Math.Abs(dx / d)), q = d / L;
                if (gap < 0) return 0;
                @out.a = a;
                if (heat > 0.85) return gap < 1 ? C[6] : WHITE;
                if (gap < 1) return C[1];
                if (gap < 2.2) return heat > 0.3 ? WHITE : C[6];
                if (gap < 3.4) return heat > 0.3 ? C[6] : C[5];
                if (gap >= 6 && gap < 7) return heat > 0.5 ? WHITE : C[4];
                double an = Math.Atan2(dy, dx) - rot;
                double sp = Math.Abs(((an / TAU) * n + 0.5) % 1 - 0.5) * (TAU / n) * d;
                if (sp < 0.6 && q > 0.25) return heat > 0.5 ? WHITE : q > 0.6 ? C[5] : C[4];
                int idx = (int)round((q > 0.72 ? 3 : q > 0.45 ? 4 : 5) - heat * 5);
                return idx <= 0 ? WHITE : coolCols[idx];
            });
        }

        private static void tag(Painter p, int c0, int c2, int c3, int c4, double x, double y, double w, double h, double lean)
        {
            p.shade(x - 1, y - 1, x + w + lean + 1, y + h + 1, (px, py, _) =>
            {
                double lx = px - x - lean * ((y + h - py) / h);
                if (py < y || py > y + h || lx < 0 || lx > w) return 0;
                if (lx < 1 || lx > w - 1 || py < y + 1 || py > y + h - 1) return c0;
                return py < y + 2 ? c4 : py < y + h * 0.55 ? c3 : c2;
            });
        }

        private static void speedLines(Painter p, int[] C, double t, (double a, double r, double len)[] lines)
        {
            double k = t / 0.24;
            if (k <= 0 || k >= 1) return;
            foreach (var l in lines)
            {
                double r0 = l.r * (1 + 0.5 * ease.outExpo(k)), r1 = r0 + l.len * (1 - k) + 2, ca = cos(l.a) * 1.2, sa = sin(l.a) * 0.92;
                p.line(ca * r0, sa * r0, ca * r1, sa * r1, colorFn((double u) => u > 0.5 || k < 0.3 ? WHITE : C[6]));
            }
        }

        private int[] C;
        private int SHADOW;
        private double seed, t;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private SpellResult num, lab;
        private (double len, double dip)[] tips;
        private (double a, double r, double len)[] lines;
        private bool slammed, stamped, popped, tagGone;
        private readonly double end = META.duration - 0.05;

        private static double reach(double v, double d) => v <= d * 2.2 ? 9 : -log(1 - (d * 2.2) / v) / 2.2;
        private static double sizeAt(double t) => NS + 3 * Math.Exp(-t * 26) * cos(t * 38);

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            seed = o.num("seed", 3);
            R = new Rng(seed);
            SHADOW = scale(C[0], 0.5);
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[7], C[6], C[5], C[3] } });
            bits = new Bits();
            lights = new Lights();
            num = spell(o.str("text", "128!"));
            lab = spell(o.str("label", "CRIT"), "mini");
            tips = new (double, double)[13];
            for (int i = 0; i < 13; i++) tips[i] = (R.range(0.86, 1.12), R.range(-0.06, 0.06));
            lines = new (double, double, double)[18];
            for (int i = 0; i < 18; i++) lines[i] = ((i / 18.0) * TAU + R.range(-0.1, 0.1), R.range(31, 34), R.range(8, 15));
            t = 0; slammed = false; stamped = false; popped = false; tagGone = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!slammed)
            {
                slammed = true;
                lights.add(0, 0, 70, WHITE, 0.9, 0.16);
                lights.add(0, 0, 60, C[4], 0.45, 0.5);
                for (int i = 0; i < 30; i++)
                {
                    double an = R.range(0, TAU), sp = R.range(140, 300);
                    ps.spawn(P.SPARK, cos(an) * 8, sin(an) * 6, cos(an) * sp * 1.15, sin(an) * sp - 40, Math.Min(R.range(0.12, 0.32), reach(sp * 1.15, 40)));
                }
                var shardC = new[] { C[7], C[6], C[5] };
                for (int i = 0; i < 10; i++)
                {
                    double an = R.range(0, TAU), sp = R.range(90, 170);
                    bits.add(new Bit
                    {
                        kind = B.SHARD, x = cos(an) * 10, y = sin(an) * 7, vx = cos(an) * sp * 1.15, vy = sin(an) * sp - 60,
                        g = 0.35, drag = 1.6, life = Math.Min(R.range(0.3, 0.5), end - t), a = R.range(0, TAU), va = R.range(-24, 24), s = R.range(2, 3.5), c = R.pick(shardC),
                    });
                }
            }
            if (!stamped && t >= 0.09)
            {
                stamped = true;
                lights.add(-4, -20, 30, C[6], 0.5, 0.2);
                for (int i = 0; i < 6; i++)
                    ps.spawn(P.STAR, -4 + R.range(-16, 16), -20 + R.range(-4, 4), R.range(-40, 40), R.range(-30, 10), R.range(0.2, 0.4), C[6], R.range(0.5, 1.4));
            }
            if (!tagGone && t >= TAGOUT)
            {
                tagGone = true;
                var tc = new[] { C[7], C[6] };
                for (int i = 0; i < 6; i++)
                    ps.spawn(P.STAR, -10 + R.range(-16, 16), -14 + R.range(-5, 5), R.range(-50, 50), -R.range(10, 60), Math.Min(R.range(0.25, 0.4), end - t), R.pick(tc), i != 0 ? 0.6 : 1.6);
            }
            if (t > 0.3 && t < FOLD - 0.1 && R.chance(0.07))
            {
                double an = R.range(0, TAU), sp = R.range(70, 150);
                ps.spawn(P.SPARK, cos(an) * 30 * SX, sin(an) * 30, cos(an) * sp, sin(an) * sp - 30, Math.Min(R.range(0.12, 0.26), reach(sp, 14)));
            }
            if (t > 0.12 && t < FOLD && R.chance(0.16))
            {
                double an = R.range(0, TAU), r = R.range(14, 28);
                ps.spawn(P.EMBER, cos(an) * r * SX, sin(an) * r, R.range(-10, 10), -R.range(15, 40), Math.Min(R.range(0.5, 0.9), end - t), C[5], R.range(1, 2));
            }
            if (!popped && t >= POP + 0.05)
            {
                popped = true;
                lights.add(0, 0, 44, C[6], 0.7, 0.25);
                var sc = new[] { C[7], C[6], C[5] };
                for (int i = 0; i < 14; i++)
                {
                    double an = (i / 14.0) * TAU + R.range(-0.15, 0.15), sp = R.range(60, 130);
                    ps.spawn(P.STAR, cos(an) * 10 * SX, sin(an) * 7, cos(an) * sp * SX, sin(an) * sp - 10, Math.Min(R.range(0.3, 0.42), end - t), R.pick(sc), i % 3 != 0 ? 0.6 : R.range(1.3, 2.2));
                }
                for (int i = 0; i < 8; i++)
                {
                    double an = R.range(0, TAU), sp = R.range(120, 240);
                    ps.spawn(P.SPARK, cos(an) * 6, sin(an) * 4, cos(an) * sp, sin(an) * sp - 30, Math.Min(Math.Min(R.range(0.15, 0.3), end - t), reach(sp, 40)));
                }
            }
            ps.update(dt);
            bits.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            var (sx, sy) = shake(t, 4, 0, 0.32, seed);
            var (lx, ly) = shake(t, 2, 0.09, 0.15, seed + 3);
            double grow = t < 0.04 ? 1.25 : 1 + 0.1 * Math.Exp(-(t - 0.04) * 14), fold = 1 - ease.inBack(seg(t, FOLD - 0.12, FOLD), 2.4);
            double heat = t < 0.035 ? 1 : clamp(1 - (t - 0.035) / 0.12), breathe = 1 + 0.04 * sin(t * 16);
            if (fold > 0.02) starburst(p, C, sx, sy, 31 * grow * fold * breathe, -Math.PI / 2 + 0.25 * t, tips, heat, t < 0.2 ? 0 : Math.Floor(t * 10));
            speedLines(p, C, t, lines);
            double rk = t / 0.26, rr = 30 + 22 * ease.outCubic(rk);
            if (rk > 0 && rk < 1) p.ellipse(0, 0, rr * SX, rr, rk < 0.35 ? WHITE : C[6], alphaFn((double d) => d > 1 - 1.6 / rr ? 1.2 - rk : 0));
            bits.draw(p);
            ps.draw(p);
            double s = sizeAt(t), sxN = s, syN = s, flash = t < 0.035 ? 1 : t < 0.07 ? 0.5 : 0;
            double pu = (t - POP) / 0.05;
            if (pu >= 1)
            {
                double k = (t - POP - 0.05) / 0.22, rk2 = 6 + 22 * ease.outCubic(k);
                if (k > 0 && k < 1) p.ellipse(0, 0, rk2 * SX, rk2, k < 0.4 ? WHITE : C[6], alphaFn((double d) => d > 1 - 1.5 / rk2 ? 1.3 - k : 0));
            }
            else
            {
                double sq = seg(t, POP - 0.07, POP);
                if (sq > 0 && pu <= 0) { sxN = NS * (1 + 0.14 * sq); syN = NS * (1 - 0.12 * sq); }
                if (pu > 0) { sxN = syN = NS * (1 + 0.25 * pu); flash = 1; }
                double W = num.w * sxN, H = 7 * syN, x0 = sx - W / 2 - 3, y0 = sy + NY - H / 2 - 3 * smooth(0.15, FOLD, t);
                var items = new List<WordItem>();
                foreach (var L in num.letters) if (L.g != null) items.Add(new WordItem { g = L.g, x = x0 + L.x * sxN, y = y0, sx = sxN, sy = syN, slant = 1, flash = flash });
                double sh = seg(t, 0.36, 0.6);
                double? shine = sh > 0 && sh < 1 ? x0 - 10 + (W + 26) * ease.inOutSine(sh) : null;
                drawWord(p, items, new WordStyle { fill = new[] { C[5], C[6], C[6], C[7] }, edge = WHITE, under = C[4], outline = C[0], ow = 2, shadow = SHADOW, shine = shine, shineY = y0, glint = C[5] });
                if (shine.HasValue && shine.Value > x0 && shine.Value < x0 + W) p.glowLine(shine.Value, y0, shine.Value + 0.6 * H, y0 + H, 8, C[6], 0.3);
                double lk = t - 0.06, lo = seg(t, TAGOUT - 0.05, TAGOUT);
                if (lk > 0 && t < TAGOUT)
                {
                    double ls = lk < 0.035 ? 3 : lk < 0.07 ? 1.8 : 2 * (1 + 0.15 * lo), LW = lab.w * ls, lh = 5 * ls;
                    double lxo = sx + lx - 8 - LW / 2, lyo = y0 - 3 - lh + ly - 2 * lo;
                    if (lo > 0.5) tag(p, WHITE, WHITE, WHITE, WHITE, lxo - 4, lyo - 3, LW + 8, lh + 5, 3);
                    else tag(p, C[0], C[2], C[3], C[4], lxo - 4, lyo - 3, LW + 8, lh + 5, 3);
                    var lit = new List<WordItem>();
                    double lFlash = lk < 0.035 ? 1 : 0;
                    foreach (var L in lab.letters) if (L.g != null) lit.Add(new WordItem { g = L.g, x = lxo + 1 + L.x * ls, y = lyo, sx = ls, sy = ls, slant = 0.5, flash = lFlash });
                    drawWord(p, lit, new WordStyle { fill = new[] { C[6], C[7], C[7] }, edge = WHITE, under = C[5], outline = 0, shadow = C[1] });
                }
                double g = (t - 0.6) / 0.24;
                if (g > 0 && g < 1) sparkle(p, x0 + W - 2, y0 + 1, 6 * sin(g * Math.PI), C[6], C[5], 0.6);
            }
            double hold = smooth(0, 0.1, t) * (1 - smooth(FOLD - 0.1, POP + 0.1, t));
            p.glow(sx, sy, 56, C[4], 0.14 * hold * (1 + 0.2 * sin(t * 16)));
            if (t < 0.12) p.glow(0, 0, 64, WHITE, 0.8 * (1 - t / 0.12));
            lights.draw(p);
        }
    }
}
