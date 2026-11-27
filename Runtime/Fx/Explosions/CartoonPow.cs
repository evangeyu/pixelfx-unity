// port-of: src/fx/explosions/cartoon-pow.js@69d44c838179847dea45c527d62156cbc682fcbd
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ExplosionsLib;

namespace PixelFx.Effects
{
    public sealed class CartoonPow : Effect
    {
        public const string ID = "explosions/cartoon-pow";

        private static readonly Meta META = new Meta
        {
            name = "Cartoon POW",
            desc = "A comic-book hit: a jagged two-tone burst star slams in with a shake and boiling edges, POW! drops in letter by letter, action lines fly, then it all snaps away.",
            tags = new[] { "cartoon", "comic", "pow", "hit", "impact", "text", "one-shot" },
            size = new double[] { 184, 144 },
            origin = new double[] { 92, 72 },
            duration = 1.05,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts { ["palette"] = new[] { "#1a0e14", "#6e1a12", "#c8361a", "#f47a24", "#ffc23c", "#fff07a", "#ffffff" }, ["text"] = "POW!", ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private const int N = 14;
        private const double IN = 0.05, GO = 0.66, END = 0.8;
        private static readonly double[][] OUTL = { new double[] { -2, 0 }, new double[] { 2, 0 }, new double[] { 0, -2 }, new double[] { 0, 2 }, new double[] { -1, -1 }, new double[] { 1, -1 }, new double[] { -1, 1 }, new double[] { 1, 1 } };

        private sealed class Spk
        {
            public double r, j;
        }

        private sealed class ActionLine
        {
            public double a, r, L, t0;
        }

        private int[] C;
        private int INK;
        private Rng R;
        private Particles ps;
        private Spk[] spikes;
        private ActionLine[] lines;
        private string text;
        private double t;
        private bool popped, burst;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            R = new Rng(o.num("seed"));
            INK = C[0];
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[6], C[5], C[4], C[3] } });
            // the star's spikes: long and short in turn, each its own length, boiling a little every few frames
            spikes = new Spk[N * 2];
            for (var i = 0; i < N * 2; i++) spikes[i] = new Spk { r = i % 2 != 0 ? R.range(0.5, 0.6) : R.range(0.85, 1.05), j = R.next() * 100 };
            lines = new ActionLine[16];
            for (var i = 0; i < 16; i++) lines[i] = new ActionLine { a = ((i + R.range(0.2, 0.8)) / 16) * TAU, r = R.range(0.92, 1.08), L = R.range(10, 17), t0 = R.range(0, 0.06) };
            text = o.str("text") ?? "POW!";
            t = 0;
            popped = false;
            burst = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!burst && t >= IN)
            {
                burst = true;
                for (var i = 0; i < 22; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(180, 360);
                    ps.spawn(P.SPARK, cos(a) * 14, sin(a) * 10, cos(a) * sp, sin(a) * sp, R.range(0.12, 0.3));
                }
            }
            // it snaps away into a scatter of little stars
            if (!popped && t >= GO)
            {
                popped = true;
                for (var i = 0; i < 14; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(60, 150);
                    ps.spawn(P.STAR, cos(a) * 26, sin(a) * 18, cos(a) * sp, sin(a) * sp, R.range(0.25, 0.42), R.pick(new[] { C[6], C[5], C[4] }), R.range(1.2, 2.4));
                }
            }
            ps.update(dt);
            cull(ps, -META.origin[0] + 3, -META.origin[1] + 3, META.size[0] - META.origin[0] - 3, META.size[1] - META.origin[1] - 3);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var k = clamp(t / IN);
            // the slam: it punches in past full size, shudders and settles; then it squeezes and snaps away
            var s = t < IN ? 0.25 + 0.95 * ease.outCubic(k) : t < GO ? 1 + 0.18 * exp(-(t - IN) * 18) * cos((t - IN) * 40) : 1 - ease.inBack(clamp((t - GO) / (END - GO)), 2);
            double shake = t < 0.3 ? (1 - t / 0.3) * 2.2 : 0, sx = round(sin(t * 97) * shake), sy = round(cos(t * 83) * shake);
            if (s > 0.02)
            {
                // the burst star, in one pass: its edge at each angle runs straight from spike tip to notch. An inked edge, a
                // yellow body with halftone dots on its shaded side, an inked orange heart and a yellow core
                double boil = Math.Floor(t * 12), outer = 50 * s, rot = -0.1 + (t > GO ? (t - GO) * 3 : 0);
                const int M = N * 2;
                var rad = new double[M];
                for (var i = 0; i < M; i++) rad[i] = spikes[i].r * (1 + (rand(i, boil, 7) - 0.5) * 0.08);
                p.shade(sx - outer - 4, sy - outer - 4, sx + outer + 4, sy + outer + 4, (x, y, out_) =>
                {
                    double dx = x - sx, dy = (y - sy) / 0.82, d = hypot(dx, dy);
                    var u = (((Math.Atan2(dy, dx) - rot) / TAU) % 1 + 1) % 1 * M;
                    var i = (int)Math.Floor(u) % M;
                    double f = u - Math.Floor(u), r = rad[i] + (rad[(i + 1) % M] - rad[i]) * f, e = d / r;
                    if (e > outer + 2.5) return 0;
                    if (e > outer) return INK;
                    if (e > outer * 0.66 + 2) return dx * 0.6 + dy * 0.8 > outer * 0.25 && (Math.Floor(x) + Math.Floor(y) * 2) % 4 == 0 && Math.Floor(y) % 2 == 0 ? C[4] : C[5];
                    if (e > outer * 0.66) return INK;
                    return e > outer * 0.44 ? C[3] : C[4];
                });
                p.glow(sx, sy, outer * 1.3, C[5], 0.3 * Math.Min(1, s));
            }
            // action lines flying out, and a ring of impact
            foreach (var q in lines)
            {
                var u = (t - IN - q.t0) / 0.32;
                if (u <= 0 || u >= 1) continue;
                double r0 = (46 + 22 * ease.outCubic(u)) * q.r, L = q.L * 0.7 * (1 - u), ca = cos(q.a), sa = sin(q.a) * 0.82;
                p.line(ca * r0, sa * r0, ca * (r0 + L), sa * (r0 + L), colorFn(v => v < 0.5 ? WHITE : C[5]));
            }
            var ru = (t - IN) / 0.24;
            if (ru > 0 && ru < 1) p.ring(0, 0, 30 + 34 * ease.outCubic(ru), Math.Max(1, 2.5 * (1 - ru)), ru < 0.4 ? WHITE : C[5], 1.1 - ru);
            // the word: letters dropping in one after another, inked, with a deep red extrusion, then a squash as it goes
            var word = text;
            const double SC = 3;
            var widths = new double[word.Length];
            for (var i = 0; i < word.Length; i++) widths[i] = p.measure(word[i].ToString(), new TextOpts { font = "big", scale = SC })[0];
            double tot = -SC;
            foreach (var w in widths) tot = tot + w + SC;
            var x0 = -tot / 2;
            for (var i = 0; i < word.Length; i++)
            {
                var ch = word[i].ToString();
                double u = (t - IN - 0.04 - i * 0.05) / 0.12, away = clamp((t - GO) / (END - GO - 0.04));
                if (u > 0 && away < 1)
                {
                    double drop = (1 - ease.outBack(clamp(u), 2.4)) * -14, y = round(-11 + drop - i * 1.5 + sy + away * 6);
                    double lx = round(x0 + sx), a = 1 - away;
                    // a thick ink edge, a deep red extrusion, a white face going warm toward its foot
                    for (var d = 4; d >= 1; d--) p.text(ch, lx + d, y + d, d >= 3 ? INK : C[1], new TextOpts { font = "big", scale = SC, a = a, outline = d == 4 ? INK : (int?)null });
                    foreach (var oo in OUTL) p.text(ch, lx + oo[0], y + oo[1], INK, new TextOpts { font = "big", scale = SC, a = a });
                    p.text(ch, lx, y, colorFn((gx, gy) => gy < 4 ? C[6] : gy < 6 ? C[5] : C[4]), new TextOpts { font = "big", scale = SC, a = a });
                }
                x0 += widths[i] + SC;
            }
            ps.draw(p);
            if (t > IN && t < IN + 0.12) sparkle(p, sx + 34, sy - 22, 6 * (1 - (t - IN) / 0.12), C[6], C[5], 0.6);
        }
    }
}
