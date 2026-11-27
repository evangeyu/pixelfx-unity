// The glints (a cross of rays with a white heart and soft light, little twinkling stars around it) are adapted from
// Sprite Fusion's open-source sparkle (https://www.spritefusion.com/pixel-art-vfx/sparkle), MIT License,
// Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/weather/shooting-stars.js@292d44454a83d069beb930edabd68c9f0ac0ef82
using System;
using static PixelFx.Px;
using static PixelFx.Effects.WeatherLib;

namespace PixelFx.Effects
{
    public sealed class ShootingStars : Effect
    {
        public const string ID = "weather/shooting-stars";

        private static readonly Meta META = new Meta
        {
            name = "Shooting stars",
            desc = "Meteors burn across a starry sky, white heads trailing gold and rose; the big ones flare and break up, and each leaves a glowing train that twists and fades.",
            tags = new[] { "weather", "meteor", "shooting star", "night", "sky", "stars", "ambient", "loop" },
            size = new double[] { 320, 180 },
            origin = new double[] { 160, 180 },
            duration = 10,
            loop = true,
            fps = 30,
            bg = "sky",
            options = new Opts
            {
                ["palette"] = new[] { "#3a1e5a", "#7a3a8a", "#e0607a", "#ffa86a", "#ffe6a8", "#ffffff" },
                ["sky"] = new[] { "#141428", "#2a2a4a", "#4c4c7c", "#8e8ec4", "#dcdcff" },
                ["seed"] = 4.0,
            },
        };

        public override Meta meta => META;

        private const double D = 10, TRAIN = 1.6;

        // the meteors: when, where they start, which way, how fast, how long they burn, how big; the last flares
        private sealed class Meteor
        {
            public double t0, x, y, a, v, life, s;
            public bool flare;
        }

        private static readonly Meteor[] METEORS =
        {
            new Meteor { t0 = 0.5, x = 60, y = -170, a = 2.45, v = 260, life = 0.55, s = 0.6 },
            new Meteor { t0 = 1.9, x = -40, y = -176, a = 2.2, v = 220, life = 0.7, s = 0.8 },
            new Meteor { t0 = 3.4, x = 150, y = -150, a = 2.62, v = 300, life = 0.45, s = 0.5 },
            new Meteor { t0 = 4.6, x = 130, y = -178, a = 2.35, v = 240, life = 1.05, s = 1.4, flare = true },
            new Meteor { t0 = 6.7, x = -90, y = -168, a = 2.05, v = 200, life = 0.6, s = 0.7 },
            new Meteor { t0 = 7.9, x = 20, y = -160, a = 2.5, v = 280, life = 0.5, s = 0.6 },
            new Meteor { t0 = 9.2, x = -10, y = -176, a = 2.28, v = 230, life = 0.8, s = 1, flare = true },
        };

        public override void draw(Painter p, double t, Opts o)
        {
            var q = clip(p, META);
            var S = o.num("seed");
            int[] C = fit(o.colors("palette"), 6), K = fit(o.colors("sky"), 5);
            sky(p, q, t, S, K);
            for (var i = 0; i < METEORS.Length; i++) meteor(q, wrap(t - METEORS[i].t0, D), METEORS[i], i, S, C);
        }

        // the starfield: a faint milky band across the sky, dim specks, steady stars, a few that twinkle with a glint
        private static void sky(Painter p, Painter q, double t, double S, int[] K)
        {
            rows(p, META, -180, -1, (y, R) =>
            {
                for (var i = 0; i < 320; i++)
                {
                    double x = i - 160 + 0.5, d = Math.Abs((y + 110) - (x * -0.32)) / 36;
                    if (d >= 1) continue;
                    var k = (1 - d) * (1 - d);
                    R.l[i] = K[2];
                    R.k[i] = (float)(0.1 * k);
                    if (rand(i, Math.Floor(y), S, 5) < 0.05 * k)
                    {
                        R.c[i] = K[2];
                        R.a[i] = 0.7f;
                    }
                }
            });
            for (var i = 0; i < 130; i++)
            {
                double x = -160 + rand(S, i, 1) * 320, y = -180 + rand(S, i, 2) * 178, r = rand(S, i, 3), c = 1 + Math.Floor(rand(S, i, 4) * 4);
                var tw = 0.5 + 0.5 * sin((TAU * c * t) / D + rand(S, i, 5) * TAU);
                if (r < 0.6) q.dot(x, y, K[3], 0.35 + 0.5 * tw);
                else if (r < 0.94)
                {
                    q.px(x, y, r < 0.8 ? K[4] : WHITE);
                    q.glow(x + 0.5, y + 0.5, 3, K[3], 0.22 * tw);
                }
                else sparkle(q, x, y, 1 + round(tw * 2), K[4], K[3], 0.3 * tw);
            }
        }

        // one meteor, age seconds after it lights: a head that brightens and burns out, a trail cooling down the ramp
        // behind it, a flare and fragments for the big ones, and the train it leaves glowing and twisting as it fades
        private static void meteor(Painter q, double age, Meteor m, int i, double S, int[] C)
        {
            double ca = cos(m.a), sa = sin(m.a), end = m.life + (m.flare ? 0.5 : 0) + TRAIN;
            if (age > end) return;
            (double x, double y) pos(double tt) => (m.x + ca * m.v * tt, m.y + sa * m.v * tt);
            var burn = Math.Min(age, m.life);
            var (hx, hy) = pos(burn);
            // the train: the whole path it has burned, lingering, widening, drifting and twisting
            var trainK = age < m.life ? 1 : 1 - (age - m.life) / (TRAIN + (m.flare ? 0.5 : 0));
            if (trainK > 0)
            {
                double len = m.v * burn, nx = -sa, ny = ca;
                for (double d = 0; d < len; d += 1)
                {
                    var passed = age - d / m.v;
                    if (passed < 0.08) continue;
                    double g = trainK * Math.Min(1, (passed - 0.08) * 4) * (0.35 + 0.65 * sin((Math.PI * d) / len)) * m.s, tw = sin(d * 0.09 + passed * 1.7) * Math.Min(4, passed * 3);
                    double x = m.x + ca * d + nx * tw + passed * 4, y = m.y + sa * d + ny * tw;
                    q.dot(x, y, passed < 0.6 ? C[2] : C[1], g * 0.75);
                    if (d % 6 == 0) q.glow(x, y, 6 + passed * 4, C[1], 0.12 * g);
                }
            }
            if (age > m.life + (m.flare ? 0.5 : 0)) return;
            // the head brightens fast, holds, and burns out; the big ones flare as they go
            double u = age / m.life, k = age < m.life ? Math.Min(1, u * 6) * (u > 0.75 ? 1 - (u - 0.75) / 0.25 : 1) : 0;
            if (k > 0)
            {
                var tail = new[] { C[5], C[4], C[3], C[2], C[1] };
                var L = (24 + 40 * m.s) * Math.Min(1, u * 3);
                for (double d = 0; d <= L; d += 0.5)
                {
                    double v = d / L, x = hx - ca * d, y = hy - sa * d;
                    q.dot(x, y, v < 0.08 ? WHITE : at(tail, v * 0.95), k * (v < 0.6 ? 1 : (1 - v) / 0.4));
                    if (m.s > 0.9 && v < 0.4) q.dot(x - sa * 0.9, y + ca * 0.9, v < 0.15 ? C[4] : C[3], k * (1 - v / 0.4));
                }
                q.px(hx, hy, WHITE);
                if (m.s > 0.9)
                {
                    q.px(hx + 1, hy, WHITE);
                    q.px(hx, hy + 1, C[4]);
                }
                q.glow(hx, hy, 8 + 10 * m.s, C[4], 0.45 * k);
                q.glow(hx - ca * L * 0.3, hy - sa * L * 0.3, 10 + 8 * m.s, C[3], 0.2 * k);
            }
            if (!m.flare || age < m.life * 0.82) return;
            // the flare: a burst of light and rays, fragments carrying on and fading
            var f = (age - m.life * 0.82) / (m.life * 0.18 + 0.5);
            var (fx, fy) = pos(m.life * 0.86);
            if (f < 0.35)
            {
                sparkle(q, fx, fy, 9 * sin((Math.PI * f) / 0.35) + 2, C[4], C[3], 0.6);
                q.glow(fx, fy, 40, C[3], 0.5 * (1 - f / 0.35));
            }
            // little stars scattered round the burst, each twinkling once and gone
            for (var j = 0; j < 7; j++)
            {
                double ang = rand(S, i, j, 5) * TAU, r = 5 + rand(S, i, j, 6) * 16, d0 = rand(S, i, j, 7) * 0.3, g = (f - d0) / 0.45;
                if (g <= 0 || g >= 1) continue;
                double sx = fx + cos(ang) * r * (0.6 + g * 0.5), sy = fy + sin(ang) * r * (0.6 + g * 0.5) - g * 3, arm = round(2.5 * sin(Math.PI * g));
                if (arm >= 1) sparkle(q, sx, sy, arm, j % 3 != 0 ? C[4] : WHITE, C[3], 0.3 * (1 - g));
                else q.px(sx, sy, C[4]);
            }
            for (var j = 0; j < 4; j++)
            {
                double da = (rand(S, i, j, 1) - 0.5) * 0.5, sp = m.v * (0.5 + rand(S, i, j, 2) * 0.4), tt = f * (m.life * 0.18 + 0.5), g = 1 - f;
                double x = fx + cos(m.a + da) * sp * tt, y = fy + sin(m.a + da) * sp * tt;
                if (g <= 0) continue;
                q.line(x - cos(m.a + da) * 5 * g, y - sin(m.a + da) * 5 * g, x, y, C[3], g);
                q.px(x, y, g > 0.5 ? WHITE : C[4]);
                q.glow(x, y, 5, C[3], 0.35 * g);
            }
        }
    }
}
