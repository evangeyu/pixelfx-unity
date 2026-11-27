// port-of: src/fx/ui/quest-complete.js@7d83738756ff4ee17a7d4e80e9fd28fff9246e41
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.UiLib;

namespace PixelFx.Effects
{
    public sealed class QuestComplete : Effect
    {
        public const string ID = "ui/quest-complete";
        private static readonly Meta META = new Meta
        {
            name = "Quest complete",
            desc = "A stitched ribbon unrolls from the middle, QUEST COMPLETE types on letter by letter, a gold seal stamps down and ticks, stars pop; then it all rolls away.",
            tags = new[] { "ui", "quest", "banner", "reward", "text", "one-shot" },
            size = new double[] { 204, 92 },
            origin = new double[] { 102, 46 },
            duration = 2.6,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#2a1405", "#5c3008", "#9a5a0e", "#d48e18", "#f5b92c", "#ffde5e", "#fff4bc", "#ffffff" },
                ["ribbon"] = new[] { "#1e0608", "#45101a", "#7a1a26", "#ad2632", "#d8433f", "#f27a5e", "#ffb79a" },
                ["text"] = "QUEST COMPLETE",
                ["seed"] = 8.0,
            },
        };
        public override Meta meta => META;

        private const double L = 66, BH = 8, OPEN = 0.32, TYPE = 0.2, STEP = 0.036, STAMP = 0.95, SX = 64, SY = 4, POPSEAL = 2.0, ROLL = 2.08;

        private static void ribbon(Painter p, int[] Rb, int[] G, double l, double tails, double t)
        {
            if (l < 1) return;
            if (tails > 0.02)
                foreach (int s in new[] { -1, 1 })
                {
                    double drop = 6 * tails, x0 = s * (l - 8), x1 = s * (l + 16 * tails);
                    p.shade(Math.Min(x0, x1) - 1, -BH + drop - 1, Math.Max(x0, x1) + 1, BH + drop + 1, (x, y, _) =>
                    {
                        double u = (x - x0) / (x1 - x0), v = y - drop;
                        if (u < 0 || u > 1 || Math.Abs(v) > BH) return 0;
                        if (u > 1 - (0.3 * (BH - Math.Abs(v))) / BH) return 0;
                        double e = Math.Min(BH - Math.Abs(v), (1 - u) * (x1 - x0) * s);
                        if (e < 1 || u < 0.02) return Rb[0];
                        return v < -BH + 2 ? Rb[3] : v < 0 ? Rb[2] : Rb[1];
                    });
                    p.tri(s * (l - 8), BH, s * (l - 1), BH, s * (l - 8), BH + drop, Rb[0]);
                }
            p.shade(-l - 1, -BH - 1, l + 1, BH + 1, (x, y, _) =>
            {
                double ax = Math.Abs(x), v = y;
                if (ax > l || Math.Abs(v) > BH) return 0;
                double e = Math.Min(l - ax, BH - Math.Abs(v));
                if (e < 1) return Rb[0];
                if (v < -BH + 2) return Rb[5];
                if (v > BH - 2) return Rb[1];
                if ((Math.Abs(v + BH - 2.5) < 0.5 || Math.Abs(v - BH + 3.5) < 0.5) && (((int)Math.Floor(x + 0.5) % 3) + 3) % 3 != 0 && ax < l - 3) return G[3];
                return v < -1 ? Rb[4] : Rb[3];
            });
            if (tails < 0.02)
                foreach (int s in new[] { -1, 1 })
                {
                    double rx = round(s * l);
                    p.rect(rx - 2, -BH - 2, 4, BH * 2 + 4, Rb[0]);
                    p.rect(rx - 1, -BH - 1, 1, BH * 2 + 2, Rb[4]);
                    p.rect(rx, -BH - 1, 1, BH * 2 + 2, Rb[2]);
                    p.px(rx - 1, -BH - 1, Rb[6]);
                }
        }

        private static void seal(Painter p, int[] G, double x, double y, double r, double sx, double sy, bool white, double k)
        {
            double M = r * 1.25 + 2;
            p.shade(x - M * sx, y - M * sy, x + M * sx, y + M * sy, (px, py, _) =>
            {
                double dx = (px - x) / sx, dy = (py - y) / sy, d = hypot(dx, dy), an = Math.Atan2(dy, dx), edge = r * (1 + 0.09 * cos(an * 14));
                if (d > edge) return 0;
                if (white) return edge - d < 1 ? G[5] : WHITE;
                if (edge - d < 1) return G[0];
                double l = -(dx * 0.6 + dy * 0.8) / r;
                if (edge - d < 3) return l > 0.3 ? G[6] : l > -0.3 ? G[5] : G[3];
                if (Math.Abs(d - r * 0.66) < 0.5) return l > 0 ? G[3] : G[2];
                return l > 0.45 ? G[7] : l > 0.1 ? G[6] : l > -0.35 ? G[5] : G[4];
            });
            if (white || k <= 0) return;
            double[] p0 = { x - 5 * sx, y + 0 * sy }, p1 = { x - 1.5 * sx, y + 3.5 * sy }, p2 = { x + 5.5 * sx, y - 4.5 * sy };
            double len1 = hypot(p1[0] - p0[0], p1[1] - p0[1]), len2 = hypot(p2[0] - p1[0], p2[1] - p1[1]);
            double done = k * (len1 + len2);
            var segs = new[] { (p0, p1, Math.Min(1, done / len1)), (p1, p2, clamp((done - len1) / len2)) };
            foreach (var (w, c) in new[] { (4.2, G[0]), (2.4, WHITE) })
                foreach (var (a, b, u) in segs) if (u > 0) p.beam(a[0], a[1], a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u, w, c);
        }

        private struct Sat { public double x, y, t0, dur, L; }

        private int[] G, Rb;
        private double seed, TW, TX, t;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private List<Letter> glyphs;
        private Sat[] sats;
        private bool stamped, popped;
        private readonly double end = META.duration - 0.05;
        private const int TS = 2;
        private const double TY = -5;

        public override void create(Opts o)
        {
            G = fit(o.colors("palette"), 8);
            Rb = fit(o.colors("ribbon"), 7);
            seed = o.num("seed", 8);
            R = new Rng(seed);
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { G[7], G[6], G[5], G[3] } });
            lights = new Lights();
            var word = spell(o.str("text", "QUEST COMPLETE"), "mini");
            TW = word.w * TS;
            TX = -TW / 2 - 4;
            glyphs = new List<Letter>();
            foreach (var Lt in word.letters) if (Lt.g != null) glyphs.Add(Lt);
            sats = new Sat[7];
            for (int i = 0; i < 7; i++)
                sats[i] = new Sat
                {
                    x = (i / 6.0 - 0.5) * 140 + R.range(-6, 6),
                    y = ((i & 1) != 0 ? 1 : -1) * R.range(15, 22),
                    t0 = STAMP + 0.12 + i * 0.12 + R.range(0, 0.04),
                    dur = R.range(0.3, 0.45), L = R.range(3, 6),
                };
            t = 0; stamped = false; popped = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!stamped && t >= STAMP)
            {
                stamped = true;
                lights.add(SX, SY, 40, G[5], 0.7, 0.35);
                lights.add(SX, SY, 18, WHITE, 0.7, 0.1);
                var sc = new[] { G[7], G[6], G[5] };
                for (int i = 0; i < 12; i++)
                {
                    double an = (i / 12.0) * TAU + R.range(-0.2, 0.2), sp = R.range(40, 80) * (cos(an) > 0 ? 0.6 : 1);
                    ps.spawn(P.STAR, SX + cos(an) * 11, SY + sin(an) * 11, cos(an) * sp, sin(an) * sp * 0.7, R.range(0.25, 0.45), R.pick(sc), i % 3 != 0 ? 0.6 : R.range(1.2, 1.8));
                }
            }
            if (t > STAMP && t < POPSEAL && R.chance(0.08))
                ps.spawn(P.STAR, R.range(-L, L), R.range(-BH, BH), R.range(-5, 5), -R.range(8, 20), Math.Min(R.range(0.4, 0.8), end - t), R.pick(new[] { G[6], G[5] }), 0.6);
            if (!popped && t >= POPSEAL + 0.05)
            {
                popped = true;
                lights.add(SX, SY, 30, G[6], 0.6, 0.2);
                var sc = new[] { G[7], G[6] };
                for (int i = 0; i < 8; i++)
                {
                    double an = R.range(0, TAU), sp = R.range(40, 90);
                    ps.spawn(P.STAR, SX + cos(an) * 6, SY + sin(an) * 6, cos(an) * sp, sin(an) * sp, Math.Min(R.range(0.25, 0.4), end - t), R.pick(sc), (i & 1) != 0 ? 0.6 : 1.5);
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            var (jx, jy) = shake(t, 2, STAMP, 0.18, seed);
            double l = L * (t < ROLL ? ease.outCubic(seg(t, 0, OPEN)) : 1 - ease.inCubic(seg(t, ROLL, ROLL + 0.26)));
            double tails = seg(t, OPEN - 0.02, OPEN + 0.12) * (t < ROLL ? 1 : 0);
            double sh = seg(t, 1.2, 1.5);
            double? shine = sh > 0 && sh < 1 ? -L - 10 + (2 * L + 20) * sh : null;
            ribbon(p, Rb, G, l, ease.outBack(tails, 2), t);
            if (shine.HasValue)
                for (int y = (int)(-BH + 1); y < BH; y++)
                {
                    double x = shine.Value + (y + BH) * 0.6;
                    if (Math.Abs(x) < l - 2) { p.px(x, y, Rb[6]); p.px(x + 1, y, Rb[5]); }
                }
            var items = new List<WordItem>();
            for (int i = 0; i < glyphs.Count; i++)
            {
                var Lt = glyphs[i];
                double u = t - (TYPE + i * STEP), x = TX + Lt.x * TS + jx;
                if (u < 0 || Math.Abs(x + Lt.w) > l - 3) continue;
                double s = u < 0.035 ? 2.6 : TS;
                items.Add(new WordItem { g = Lt.g, x = x - ((s - TS) * Lt.w) / 2, y = TY + jy - ((s - TS) * 5) / 2, sx = s, sy = s, flash = u < 0.07 ? 1 : 0 });
            }
            drawWord(p, items, new WordStyle { fill = new[] { G[4], G[5], G[6], G[7] }, edge = WHITE, under = G[3], outline = Rb[0], shadow = Rb[1] });
            double dk = seg(t, STAMP - 0.12, STAMP), pk = t - POPSEAL;
            if (dk > 0 && pk < 0.08)
            {
                double fall = 1 - ease.inQuad(dk), sq = Math.Exp(-(t - STAMP) * 30) * (t >= STAMP ? 1 : 0);
                double s = 1 + 0.8 * fall, sx = s * (1 + 0.2 * sq), sy = s * (1 - 0.2 * sq);
                if (pk > 0) sx = sy = 1 + 0.3 * (pk / 0.08);
                bool white = (t >= STAMP && t < STAMP + 0.05) || pk > 0;
                if (dk < 1) p.ellipse(SX, SY + 12, 10 * (1 - 0.3 * fall), 2, Rb[0], 0.5 * dk);
                seal(p, G, SX + jx, SY - 14 * fall + jy, 11, sx, sy, white, seg(t, STAMP + 0.08, STAMP + 0.24));
                p.glow(SX, SY, 22, G[5], 0.3 + (white ? 0.4 : 0));
            }
            double rk = (t - STAMP) / 0.3, rr = 12 + 13 * ease.outCubic(rk);
            if (rk > 0 && rk < 1) p.ellipse(SX, SY, rr * 1.15, rr, rk < 0.3 ? WHITE : G[5], alphaFn((double d) => d > 1 - 1.4 / rr ? 1.2 - rk : 0));
            foreach (var s in sats)
            {
                double u = (t - s.t0) / s.dur;
                if (u > 0 && u < 1) sparkle(p, s.x, s.y, s.L * pow(sin(u * Math.PI), 0.7), G[6], G[5], 0.5);
            }
            ps.draw(p);
            p.glow(0, 0, 76, G[4], 0.2 * seg(t, 0.2, 0.5) * (1 - seg(t, ROLL, ROLL + 0.2)));
            lights.draw(p);
        }
    }
}
