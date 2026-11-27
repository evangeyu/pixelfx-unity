// The spark and streak recipes are adapted from Sprite Fusion's open-source impact ricochet
// (https://www.spritefusion.com/pixel-art-vfx/impact), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/projectiles/bullet-tracer.js@75f195d979ad43f1ec19046297fe7e5af1e77f47
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ProjectilesLib;

namespace PixelFx.Effects
{
    public sealed class BulletTracer : Effect
    {
        public const string ID = "projectiles/bullet-tracer";

        private static readonly Meta META = new Meta
        {
            name = "Bullet tracer",
            desc = "A white-hot slug tearing along, its tracer burning behind it in a long streak that sputters and cools from white through gold to red, shedding sparks and a thread of smoke.",
            tags = new[] { "projectile", "bullet", "tracer", "gun", "directional", "loop" },
            size = new double[] { 200, 40 },
            origin = new double[] { 184, 18 },
            duration = 0.6,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["smoke"] = new[] { "#2e2a36", "#46404f", "#625b6b", "#817a8a", "#a39caa" },
                ["length"] = 120.0,
                ["speed"] = 520.0,
                ["seed"] = 4.0,
            },
        };

        public override Meta meta => META;

        private static readonly string[] SLUG = { "..oyyp..", ".ypwwwwp", "ywwwwwww", ".ypwwwwp", "..oyyp.." };

        public override void draw(Painter p, double t, Opts o)
        {
            int[] F = fit(o.colors("palette"), 9), SM = fit(o.colors("smoke"), 5);
            double S = o.num("seed"), D = META.duration, L = o.num("length"), V = o.num("speed");
            double fr = Math.Floor(t * 30 + 1e-6), ph = (TAU * t) / D, left = -META.origin[0] + 2;

            // a thread of smoke off the cool end of the trace, wavering as it thins
            var puffs = new List<CloudPuff>();
            beat(t, D, 18, S + 7, r => r.range(0.5, 0.7), (age, life, r, _) =>
            {
                var k = age / life;
                double x = -L * r.range(0.45, 0.8) - age * 90, y = 0.5 + sin(age * 6 + r.range(0, TAU)) * age * 3 - age * age * 8;
                if (x < left + 6) return;
                puffs.Add(new CloudPuff { x = x, y = y, r = 1.2 + age * 4, a = 0.55 * (1 - k) * Math.Min(1, age * 8) * smooth(left, left + 30, x), b = 0.95 - k * 0.4, w = 0 });
            });
            cloud(p, puffs, SM, SM, dens: 1.2, max: 0.6);

            // the trace: a tapering body of burning gas near the slug, banded white core, gold, an orange rim; past it a one-pixel
            // line cooling to red. The compound sputters, so brightness ripples back along it, and the cold end breaks into dashes
            double heat(double d) => 1 - pow(d / L, 0.8) + noise(d * 0.12 - t * 40, S) * 0.12 + 0.08 * sin(d * 0.35 - ph * 9);
            double yAt(double d) => 0.5 + sin(d * 0.09 + ph * 2) * (d / L) * 0.8;
            var HOT = L * 0.32;
            p.shade(-HOT - 1, -4, 1, 5, (x, y, out_) =>
            {
                double d = -x, u = d / HOT;
                if (u < 0 || u > 1) return 0;
                double w = 0.7 + 2.3 * pow(1 - u, 1.4) * (0.9 + 0.1 * sin(d * 0.8 - ph * 12)), v = Math.Abs(y - yAt(d)) / w;
                if (v > 1) return 0;
                var h = heat(d);
                return v < 0.38 ? (h > 0.8 ? WHITE : F[7]) : v < 0.7 ? (h > 0.75 ? F[7] : h > 0.6 ? F[6] : F[5]) : u < 0.5 ? F[5] : F[4];
            });
            for (var d = HOT; d <= L; d += 0.5)
            {
                double u = d / L, h = heat(d);
                if (u > 0.55 && rand(Math.Floor(d / 3), fr, S) < (u - 0.55) * 1.6) continue;
                var c = h > 0.55 ? F[6] : h > 0.42 ? F[5] : h > 0.3 ? F[4] : h > 0.18 ? F[3] : h > 0.08 ? F[2] : F[1];
                p.dot(-d, yAt(d), c, u < 0.85 ? 1 : (1 - u) / 0.15);
            }
            p.glowLine(-2, 1, -L * 0.45, 1, 6, F[4], 0.35);
            p.glowLine(-2, 1, -L * 0.2, 1, 3, F[7], 0.3);

            // sparks of burning compound shed off the trace, dropping and cooling as they fall behind
            var SP = new[] { F[7], F[6], F[4], F[3] };
            beat(t, D, 16, S + 2, r => r.range(0.1, 0.28), (age, life, r, _) =>
            {
                var (x, y, vx, vy) = wake(-r.range(4, L * 0.5), 0.5 + r.range(-0.5, 1), -r.range(10, 80), r.range(-60, 50), age, V * 0.35, 3, 260);
                if (x > left + 8) spark(p, x, y, vx, vy, 1 - age / life, SP, 0.45, 0.012, 6);
            });

            // the slug: a white-hot pointed round, pale-rimmed, its nose a point of light
            p.sprite(SLUG, new Dictionary<char, int> { ['w'] = WHITE, ['p'] = F[7], ['y'] = F[6], ['o'] = F[5] }, -1, -1);
            p.glow(2, 1, 24, F[4], 0.5);
            p.glow(3, 1, 8, WHITE, 0.55);
        }
    }
}
