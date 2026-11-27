// Soft puffs drawn as a body, a denser core and a lit cap, and streaks with a hot head and a cool tail, follow
// the recipes in Sprite Fusion's open-source pixel art VFX (https://www.spritefusion.com/pixel-art-vfx),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ice/frost-breath.js@0afac88eb09d5e236e07158bedae7b180c9cb55e
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class FrostBreath : Effect
    {
        public const string ID = "ice/frost-breath";

        private static readonly Meta META = new Meta
        {
            name = "Frost breath",
            desc = "A cone of icy wind blowing right: frost puffs billow out, swell and sink, wind streaks race through, ice crystals tumble and glint off a white-hot mouth.",
            tags = new[] { "ice", "breath", "frost", "cone", "wind", "directional", "loop" },
            size = new double[] { 184, 104 },
            origin = new double[] { 12, 50 },
            duration = 1.2,
            loop = true,
            fps = 30,
            bg = "dark",
            options = new Opts { ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" }, ["spread"] = 0.21, ["power"] = 1.0, ["seed"] = 11.0 },
        };

        public override Meta meta => META;

        private const double SINK = 9; // cold air is heavy: it sags a little as it slows
        private static readonly double[][] CROSS = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, 1 }, new double[] { 0, -1 } };

        // a puff of frost: a soft body, a denser core sitting low, a lit cap while it's young, a cold haze of light
        private static void puff(Painter p, int[] C, double x, double y, double r, double a, double k, bool front)
        {
            int body = front ? C[5] : C[4], cap = front ? C[7] : C[6];
            Amount soft(double q) => alphaFn(d => q * (1 - d * d));
            p.disc(x, y, r, body, soft(a * 0.6));
            p.disc(x + r * 0.06, y + r * 0.12, r * 0.68, mix(body, C[3], 0.3), soft(a * 0.5));
            if (k < 0.55) p.disc(x - r * 0.25, y - r * 0.3, r * 0.5, cap, soft(a * 0.7 * (1 - k / 0.55)));
            p.glow(x, y, r * 1.7, C[4], 0.1 * a);
        }

        // the body of the gust: a cone of turbulent, translucent cold air streaming right, brightest at its heart.
        // The noise scrolls exactly one tile per loop, so it never seams.
        private static void gust(Painter p, int[] C, double t, Opts o)
        {
            double ph = t / META.duration, sp = tan(o.num("spread")) * 1.08, S = o.num("seed");
            p.each(2, -46, 170, 46, (x, y, sx, sy) =>
            {
                double u = x / 170, hw = 2.5 + x * sp, yc = 7 * u * u, v = (y - yc) / hw;
                if (v * v >= 1 || u >= 1) return;
                double n = tileFbm(x * 0.055 - ph * 10, (y - yc) * 0.15 + 7, 10, 0, S, 2), edge = (1 - v * v) * (u < 0.08 ? u / 0.08 : 1) * pow(1 - u, 0.8);
                // denser and brighter down its heart near the mouth
                var d = clamp(0.5 + n * 1.3 + (1 - Math.Abs(v)) * 0.35 * pow(1 - u, 1.5)) * edge;
                if (d < 0.08) return;
                p.blendPx(sx, sy, d > 0.72 ? C[7] : d > 0.52 ? C[6] : d > 0.32 ? C[5] : C[4], Math.Min(0.78, d * 0.95) * clamp((d - 0.08) / 0.3));
                if (d > 0.3) p.add(sx, sy, d > 0.6 ? C[6] : C[5], 0.2 * d);
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double D = META.duration, S = o.num("seed"), sp = o.num("spread"), power = o.num("power");
            gust(p, C, t, o);
            // the big slow billows behind
            cycle(t, D, 12, S, g => g.range(1, 1.25), (age, life, r, _) =>
            {
                double th = r.range(-sp, sp), v = r.range(170, 230) * power;
                var (x, y) = fly(3, r.range(-1, 1), v * cos(th), v * sin(th), age, SINK, 1.4);
                double k = age / life, rad = 2 + 12 * pow(k, 0.75);
                puff(p, C, x, Math.Min(y, 40 - rad), rad, 0.75 * pow(1 - k, 1.2) * Math.Min(1, age / 0.08), k, false);
            });
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double D = META.duration, S = o.num("seed"), sp = o.num("spread"), ph = t / D, power = o.num("power");
            // light down the cone
            p.glowLine(4, 0, 120, 6, 24, C[4], 0.26);
            p.glowLine(2, 0, 50, 1, 9, C[6], 0.3);
            p.glow(60, 4, 44, C[3], 0.16);
            // brighter puffs in front, smaller and quicker
            cycle(t, D, 10, S + 1, g => g.range(0.7, 0.95), (age, life, r, _) =>
            {
                double th = r.range(-sp * 0.8, sp * 0.8), v = r.range(190, 260) * power;
                var (x, y) = fly(3, r.range(-1, 1), v * cos(th), v * sin(th), age, SINK, 1.6);
                double k = age / life, rad = 1.5 + 8 * pow(k, 0.7);
                puff(p, C, x, Math.Min(y, 40 - rad), rad, 0.85 * pow(1 - k, 1.3) * Math.Min(1, age / 0.06), k, true);
            });
            // snow carried along, swaying
            cycle(t, D, 18, S + 2, g => g.range(0.8, 1.1), (age, life, r, _) =>
            {
                double th = r.range(-sp * 1.1, sp * 1.1), v = r.range(120, 190);
                var (x, y) = fly(4, 0, v * cos(th), v * sin(th), age, SINK * 1.4, 1.5);
                double k = age / life, sw = sin(age * 9 + r.range(0, TAU)) * 1.5;
                if (k < 0.85 || (age * 30) % 2 < 1) p.px(x, y + sw, r.chance(0.5) ? WHITE : C[6]);
            });
            // wind streaks: a white head, a pale body, a cool tail
            cycle(t, D, 26, S + 3, g => g.range(0.22, 0.36), (age, life, r, _) =>
            {
                double th = r.range(-sp * 0.9, sp * 0.9), v = r.range(280, 380);
                var (x, y) = fly(6, r.range(-2, 2), v * cos(th), v * sin(th), age, 0, 0.9);
                var (vx, vy) = flyV(v * cos(th), v * sin(th), age, 0, 0.9);
                double s = hypot(vx, vy), L = 4 + s * 0.03, ux = vx / s, uy = vy / s, k = age / life;
                p.line(x - ux * L, y - uy * L, x, y, colorFn(u => u > 0.8 ? WHITE : u > 0.4 ? C[6] : C[4]), alphaFn(u => (u > 0.35 ? 1 : u / 0.35) * (k < 0.75 ? 1 : (1 - k) / 0.25)));
                p.glow(x, y, 3, C[5], 0.3 * (1 - k));
            });
            // ice crystals tumbling through: a short shard with a white edge, glinting as it turns
            cycle(t, D, 9, S + 4, g => g.range(0.65, 0.9), (age, life, r, _) =>
            {
                double th = r.range(-sp, sp), v = r.range(150, 230);
                var (x, y) = fly(5, 0, v * cos(th), v * sin(th), age, SINK, 1.1);
                double k = age / life, a = r.range(0, TAU) + age * r.range(9, 15) * r.sign(), L = r.range(1.5, 2.6), ca = cos(a), sa = sin(a);
                if (k > 0.85 && (age * 30) % 2 < 1) return;
                p.line(x - ca * L, y - sa * L, x + ca * L, y + sa * L, C[5]);
                p.px(x + ca * L, y + sa * L, WHITE);
                var gl = cos(a * 2);
                if (gl > 0.92)
                {
                    foreach (var dd in CROSS) p.px(x + dd[0], y + dd[1], C[6]);
                    p.px(x, y, WHITE);
                    p.glow(x, y, 6, C[5], 0.5);
                }
                else p.glow(x, y, 3, C[5], 0.2);
            });
            // the mouth: a white-hot core, a flickering jet of cold
            for (var i = 0; i < 3; i++)
            {
                double L = 9 + 6 * loopNoise(ph, 1.2, S + i * 7), dy = (i - 1) * 1.4;
                p.line(2, dy * 0.5, 2 + L, dy, colorFn(u => u < 0.5 ? WHITE : C[6]), alphaFn(u => u < 0.6 ? 1 : 1 - (u - 0.6) / 0.4));
            }
            p.ellipse(2.5, 0, 4.6, 3, C[6]);
            p.ellipse(2, 0, 3, 1.8, WHITE);
            var fl = 0.85 + 0.15 * sin(ph * TAU * 3);
            p.glow(2, 0, 24, C[5], 0.7 * fl);
            p.glow(2, 0, 9, WHITE, 0.5 * fl);
        }
    }
}
