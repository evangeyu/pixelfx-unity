// port-of: src/fx/ui/damage-number.js@3f026840a40959e48e9ca9a8d1da59734157a1f6
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.UiLib;

namespace PixelFx.Effects
{
    public sealed class DamageNumber : Effect
    {
        public const string ID = "ui/damage-number";
        private static readonly Meta META = new Meta
        {
            name = "Damage number",
            desc = "A red -27 punches out of a hit spark, white for a frame, arcs up, lands with a squash and a little hop, then fades as it lifts away.",
            tags = new[] { "ui", "damage", "number", "combat", "text", "hit", "one-shot" },
            size = new double[] { 76, 68 },
            origin = new double[] { 30, 52 },
            duration = 1.05,
            loop = false,
            fps = 30,
            bg = "dark",
            options = new Opts
            {
                ["palette"] = new[] { "#1a0508", "#4a0b12", "#8c1420", "#d42a2e", "#ff5a4a", "#ff9a86", "#ffd8cc", "#ffffff" },
                ["text"] = "-27",
                ["seed"] = 2.0,
            },
        };
        public override Meta meta => META;

        private const double LAND = -8, FADE = 0.84;

        private int[] C;
        private Rng R;
        private SpellResult word;
        private Particles ps;
        private Lights lights;
        private double nx, ny, nvx, nvy, nsq, t;
        private int nhops;
        private (double a, double L)[] spikes;
        private bool hit;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed", 2));
            word = spell(o.str("text", "-27"));
            ps = new Particles(new ParticlesOpts { rng = R, sparks = new[] { C[7], C[6], C[4], C[2] } });
            lights = new Lights();
            nx = 0; ny = LAND; nvx = 34; nvy = -175; nsq = 0; nhops = 0;
            spikes = new (double, double)[9];
            for (int i = 0; i < 9; i++) spikes[i] = ((i / 9.0) * TAU + R.range(-0.2, 0.2), R.range(8, 14));
            t = 0; hit = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (!hit)
            {
                hit = true;
                lights.add(0, -4, 30, C[5], 0.7, 0.25);
                lights.add(0, -4, 14, WHITE, 0.6, 0.08);
                for (int i = 0; i < 9; i++)
                {
                    double an = R.range(-Math.PI * 0.95, -0.05) + ((i & 1) != 0 ? Math.PI * 0.08 : 0), sp = R.range(90, 200);
                    ps.spawn(P.SPARK, 0, -4, cos(an) * sp, sin(an) * sp, R.range(0.1, 0.25));
                }
            }
            if (nhops < 2)
            {
                nvy += 900 * dt;
                nvx -= nvx * 2 * dt;
                nx += nvx * dt;
                ny += nvy * dt;
                if (ny >= LAND && nvy > 0)
                {
                    ny = LAND;
                    nsq = 1;
                    nhops++;
                    nvy = nhops < 2 ? -nvy * 0.36 : 0;
                    if (nhops == 1)
                        foreach (int s in new[] { -1, 1 })
                            ps.spawn(P.STAR, nx + s * 14, LAND + R.range(-2, 1), s * R.range(15, 35), -R.range(5, 20), R.range(0.2, 0.35), C[6], R.range(0.5, 1.2));
                }
            }
            nsq = Math.Max(0, nsq - dt / 0.09);
            ps.update(dt);
            lights.update(dt);
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            if (t < 0.07)
            {
                bool big = t < 0.035;
                for (int i = 0; i < spikes.Length; i++)
                {
                    var (an, L) = spikes[i];
                    double l = L * (big ? 1 : 1.3), ca = cos(an), sa = sin(an);
                    if (big)
                    {
                        p.line(-sa, -4 + ca, ca * l * 0.7 - sa, -4 + sa * l * 0.7 + ca, C[4]);
                        p.line(sa, -4 - ca, ca * l * 0.7 + sa, -4 + sa * l * 0.7 - ca, C[4]);
                    }
                    p.line(ca * (big ? 0 : l * 0.45), -4 + sa * (big ? 0 : l * 0.45), ca * l, -4 + sa * l, big ? WHITE : (i & 1) != 0 ? C[6] : C[5]);
                }
                if (big) p.circle(0, -4, 3.2, WHITE);
            }
            else if (t < 0.16) sparkle(p, 0, -4, 5 * (1 - (t - 0.07) / 0.09), WHITE, C[5], 0.6);
            double rk = t / 0.22;
            if (rk < 1) p.ring(0, -4, 3 + 10 * ease.outCubic(rk), Math.Max(1, 2 * (1 - rk)), rk < 0.4 ? WHITE : C[5], 1.2 - rk);
            ps.draw(p);
            double @out = seg(t, FADE, META.duration - 0.04);
            if (@out < 1)
            {
                double s = 2 + 1.4 * Math.Exp(-t * 22) * cos(t * 30), sx = s, sy = s;
                if (nsq > 0) { sx = s * (1 + 0.18 * nsq); sy = s * (1 - 0.2 * nsq); }
                else if (nhops < 2 && Math.Abs(nvy) > 120) { sx = s * 0.92; sy = s * 1.1; }
                double W = word.w * sx, H = 7 * sy, x0 = nx - W / 2, y0 = ny - H - 6 * ease.inQuad(@out);
                double flash = t < 0.035 ? 1 : t < 0.07 ? 0.4 : 0;
                var items = new List<WordItem>();
                foreach (var L in word.letters) if (L.g != null) items.Add(new WordItem { g = L.g, x = x0 + L.x * sx, y = y0, sx = sx, sy = sy, flash = flash, a = 1 - @out });
                drawWord(p, items, new WordStyle { fill = new[] { C[3], C[3], C[4], C[5] }, edge = C[6], under = C[2], outline = C[0], shadow = scale(C[0], 0.5) });
                p.glow(nx, y0 + H / 2, 18, C[4], 0.3 * (1 - @out) + (t < 0.1 ? 0.4 * (1 - t / 0.1) : 0));
            }
            lights.draw(p);
        }
    }
}
