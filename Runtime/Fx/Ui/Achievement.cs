// port-of: src/fx/ui/achievement.js@982a080f01c33b3ad2d543e779f6412e1caa87a1
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.UiLib;

namespace PixelFx.Effects
{
    public sealed class Achievement : Effect
    {
        public const string ID = "ui/achievement";
        private static readonly Meta META = new Meta
        {
            name = "Achievement",
            desc = "A toast slides in on speed lines and settles; a gold medal pops onto it in a burst of sparkles, a shine sweeps the whole toast, then it slides away.",
            tags = new[] { "ui", "achievement", "toast", "medal", "reward", "text", "one-shot" },
            size = new double[] { 220, 72 },
            origin = new double[] { 110, 36 },
            duration = 2.4,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#2a1405", "#5c3008", "#9a5a0e", "#d48e18", "#f5b92c", "#ffde5e", "#fff4bc", "#ffffff" },
                ["ribbon"] = new[] { "#0c1430", "#1f3a7a", "#2f66c4", "#5aa0f0", "#a6d4ff" },
                ["title"] = "ACHIEVEMENT",
                ["text"] = "UNLOCKED",
                ["seed"] = 9.0,
            },
        };
        public override Meta meta => META;

        private const double PW = 130, PH = 34, PX = -PW / 2, PY = -PH / 2, IN = 0.2, MEDAL = 0.26, SHINE = 0.95, OUT = 1.92;
        private const double MX = PX + 17, MY = 2;
        private static readonly PanelColors INK = new PanelColors { outline = hex("#0d0a14"), rim = hex("#5a4f74"), top = hex("#2a2338"), body = hex("#211b2d"), low = hex("#15111c") };
        private static readonly int[] SUB_FILL = { hex("#9a94b0"), hex("#d8d4e6"), WHITE };
        private static readonly int SUB_UNDER = hex("#6e6886");

        private static void medal(Painter p, int[] G, int[] B, double x, double y, double s, bool white, double? shine)
        {
            double r = 10 * s;
            int[] sides = { -1, 1 };
            foreach (int sd in sides)
            {
                var strap = new List<double[]>
                {
                    new[] { x + sd * 2 * s, y - r + 2 },
                    new[] { x + sd * 7 * s, y - r + 2 },
                    new[] { x + sd * 9 * s, PY + 1 },
                    new[] { x + sd * 4 * s, PY + 1 },
                };
                p.poly(strap, colorFn((double px, double _) => Math.Abs(px - x) < 4.5 * s ? B[2] : B[3]));
                p.line(x + sd * 2 * s, y - r + 2, x + sd * 4 * s, PY + 1, B[0]);
                p.line(x + sd * 7 * s, y - r + 2, x + sd * 9 * s, PY + 1, B[0]);
            }
            var st = star(x, y + 0.5, 2.8 * s, 6.5 * s, 5);
            bool inStar(double px, double py)
            {
                bool inside = false;
                for (int i = 0, j = st.Length - 1; i < st.Length; j = i++)
                {
                    double xi = st[i][0], yi = st[i][1], xj = st[j][0], yj = st[j][1];
                    if ((yi > py) != (yj > py) && px < ((xj - xi) * (py - yi)) / (yj - yi) + xi) inside = !inside;
                }
                return inside;
            }
            p.shade(x - r - 1, y - r - 1, x + r + 1, y + r + 1, (px, py, _) =>
            {
                double dx = px - x, dy = py - y, d = hypot(dx, dy);
                if (d > r) return 0;
                if (white) return r - d < 1 ? G[6] : WHITE;
                if (r - d < 1) return G[0];
                double l = -(dx * 0.6 + dy * 0.8) / r;
                if (shine.HasValue && Math.Abs(dx - dy * 0.6 - shine.Value) < 1.2) return WHITE;
                if (r - d < 2.5) return l > 0.2 ? G[6] : l > -0.3 ? G[4] : G[3];
                if (inStar(px, py)) return !inStar(px + 1, py) || !inStar(px - 1, py) || !inStar(px, py + 1) || !inStar(px, py - 1) ? G[2] : dx + dy < 0 ? G[7] : G[6];
                return l > 0.4 ? G[5] : l > -0.2 ? G[4] : G[3];
            });
        }

        private int[] G, B;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private SpellResult title, sub;
        private double TX, t;
        private bool popped;
        private readonly double end = META.duration - 0.05;

        private static double xAt(double t)
        {
            if (t < IN) { double k = 1 - t / IN; return 30 * k * k * k; }
            if (t < OUT) return -3 * Math.Exp(-(t - IN) * 12) * sin((t - IN) * 30);
            double s1 = seg(t, OUT, OUT + 0.06);
            return s1 < 1 ? -3 * s1 : -3 + 33 * ease.inQuad(seg(t, OUT + 0.06, OUT + 0.24));
        }

        public override void create(Opts o)
        {
            G = fit(o.colors("palette"), 8);
            B = fit(o.colors("ribbon"), 5);
            R = new Rng(o.num("seed", 9));
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { G[7], G[6], G[5], G[3] } });
            lights = new Lights();
            title = spell(o.str("title", "ACHIEVEMENT"), "mini");
            sub = spell(o.str("text", "UNLOCKED"), "mini");
            TX = PX + 34;
            t = 0; popped = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!popped && t >= MEDAL + 0.06)
            {
                popped = true;
                lights.add(MX, MY, 36, G[5], 0.7, 0.4);
                var starCols = new[] { G[7], G[6], G[5] };
                for (int i = 0; i < 12; i++)
                {
                    double an = (i / 12.0) * TAU + R.range(-0.2, 0.2), sp = R.range(40, 90);
                    ps.spawn(P.STAR, MX + cos(an) * 9, MY + sin(an) * 9, cos(an) * sp, sin(an) * sp * 0.6, R.range(0.25, 0.45), R.pick(starCols), i % 3 != 0 ? 0.6 : R.range(1.2, 1.8));
                }
            }
            if (t > 0.5 && t < OUT && R.chance(0.05))
                ps.spawn(P.STAR, MX + R.range(-11, 11), MY + R.range(-11, 9), 0, -R.range(4, 10), Math.Min(R.range(0.3, 0.5), end - t), G[6], R.chance(0.3) ? 1.4 : 0.6);
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            double x = xAt(t);
            bool @out = t > OUT + 0.06;
            double a = t < 0.05 ? 0.5 : @out ? 1 - seg(t, OUT + 0.12, OUT + 0.24) : 1;
            if (a <= 0) return;
            bool moving = t < IN * 0.8 || @out;
            if (moving)
            {
                double fr = Math.Floor(t * 30);
                for (int i = 0; i < 8; i++)
                {
                    double y = PY + 3 + rand(fr, i, 1) * (PH - 6), L = 10 + rand(fr, i, 2) * 26, x0 = x + PW / 2 + 2 + rand(i, 3) * 6;
                    p.line(x0, y, Math.Min(106, x0 + L), y, colorFn((double u) => u < 0.3 ? WHITE : u < 0.6 ? G[6] : G[4]), alphaFn((double u) => a * (1.1 - u)));
                }
            }
            double sh = seg(t, SHINE, SHINE + 0.36);
            double? shine = sh > 0 && sh < 1 ? PX - 12 + (PW + 30) * ease.inOutSine(sh) : null;
            panel(p, PX + x, PY, PW, PH, INK, r: 4, a: a, shine: shine.HasValue ? shine.Value + x : null);
            p.line(PX + x + 4, PY + 1, PX + x + PW - 5, PY + 1, G[4], a);
            p.px(PX + x + 3, PY + 1, G[2]);
            var ti = new List<WordItem>();
            foreach (var L in title.letters) if (L.g != null) ti.Add(new WordItem { g = L.g, x = TX + x + L.x * 2, y = PY + 5, sx = 2, sy = 2, a = a });
            drawWord(p, ti, new WordStyle { fill = new[] { G[4], G[5], G[6] }, edge = G[7], under = G[3], outline = INK.outline, shadow = 0, shine = shine.HasValue ? shine.Value + x : null, shineY = PY, glint = G[7] });
            var si = new List<WordItem>();
            foreach (var L in sub.letters) if (L.g != null) si.Add(new WordItem { g = L.g, x = TX + x + L.x * 2, y = PY + 19, sx = 2, sy = 2, a = a });
            drawWord(p, si, new WordStyle { fill = SUB_FILL, edge = WHITE, under = SUB_UNDER, outline = INK.outline, shadow = 0, shine = shine.HasValue ? shine.Value + x : null, shineY = PY });
            double mk = t - MEDAL;
            if (mk > 0)
            {
                double s = mk < 0.035 ? 1.5 : 1 + 0.35 * Math.Exp(-mk * 16) * cos(mk * 28);
                medal(p, G, B, MX + x, MY, s, mk < 0.07, shine.HasValue ? shine.Value - MX + 4 : null);
                p.glow(MX + x, MY, 20, G[5], 0.3 * a + (mk < 0.15 ? 0.5 * (1 - mk / 0.15) : 0));
                double g = ((t - 1.5) % 0.9) / 0.9;
                if (t > 1.5 && g < 0.25) sparkle(p, MX + x - 4, MY - 4, 4 * sin((g / 0.25) * Math.PI), G[7], G[6], 0.5);
            }
            ps.draw(p);
            lights.draw(p);
        }
    }
}
