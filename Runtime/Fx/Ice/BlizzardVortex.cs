// Particles and bands that pass behind and in front of a centre (dim far half drawn back, bright near half
// drawn front) follow the recipe in Sprite Fusion's open-source black hole
// (https://www.spritefusion.com/pixel-art-vfx/black-hole), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/ice/blizzard-vortex.js@bd397bfc79222dfb4c2ecc5268e8a019e175544f
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class BlizzardVortex : Effect
    {
        public const string ID = "ice/blizzard-vortex";

        private static readonly Meta META = new Meta
        {
            name = "Blizzard vortex",
            desc = "A swirling snow tornado: wind bands spin up a leaning funnel, flakes and ice crystals orbit in front and behind, snow boils at its foot and cold light fills its throat.",
            tags = new[] { "ice", "snow", "blizzard", "tornado", "vortex", "wind", "loop" },
            size = new double[] { 128, 116 },
            origin = new double[] { 64, 102 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" }, ["height"] = 80.0, ["seed"] = 17.0 },
        };

        public override Meta meta => META;

        private const double TILT = 0.24; // how flat the funnel's rings look
        private static readonly double[][] CROSS = { new double[] { 1, 0 }, new double[] { -1, 0 }, new double[] { 0, 1 }, new double[] { 0, -1 } };

        // the funnel: radius by height (narrow foot, wide mouth) and an axis that sways (one full sway a loop)
        private static double radius(double h, double H) => 4 + 28 * pow(clamp(h / H), 1.35);
        private static double axis(double h, double H, double ph) => (5 * sin(TAU * ph + h * 0.05) + 1.5 * sin(TAU * ph * 2 - h * 0.11)) * (h / H) - 2 * (h / H);

        // wind streaks: arcs of snow-laden air swirling round the funnel and climbing it, a bright head and a fading
        // tail, faster low down; the far half of each arc goes behind, the near half in front
        private static void streaks(Painter p, int[] C, double t, Opts o, bool front)
        {
            double D = META.duration, H = o.num("height"), ph = t / D;
            cycle(t, D, 58, o.num("seed") + 9, g => g.range(0.5, 0.9), (age, life, r, _) =>
            {
                double h0 = r.range(2, H), w = r.range(8, 12) * (1.45 - h0 / H), th = r.range(0, TAU) + age * w, k = age / life;
                double fade = Math.Min(1, age / 0.08) * (k > 0.7 ? (1 - k) / 0.3 : 1), L = r.range(0.7, 1.5), m = Math.Ceiling(L / 0.07);
                for (var j = 0; j <= m; j++)
                {
                    double a = th - j * 0.07, s = sin(a);
                    if ((s >= 0) != front) continue;
                    double h = Math.Min(H + 4, h0 + age * 16 - j * 0.25), R = radius(Math.Min(h, H), H) * (1 + Math.Min(0.3, Math.Max(0, h - H * 0.84) * 0.03)), u = j / m;
                    double x = axis(Math.Min(h, H), H, ph) + cos(a) * R, y = -h + s * R * TILT;
                    var c = front ? (u < 0.15 ? WHITE : u < 0.5 ? C[6] : C[5]) : u < 0.3 ? C[5] : u < 0.6 ? C[4] : C[3];
                    p.dot(x, y, c, fade * (u < 0.6 ? 1 : 1.5 - u * 1.2) * (front ? 1 : 0.85));
                }
            });
        }

        // the body: a translucent column of snow-filled air, densest at the edges where you look through more of it
        private static void body(Painter p, int[] C, double ph, double H)
        {
            p.each(-44, -H - 6, 44, 2, (x, y, sx, sy) =>
            {
                var h = -y;
                if (h < 0 || h > H + 4) return;
                double R = radius(h, H), dx = x - axis(h, H, ph), u = dx / R;
                if (u * u >= 1) return;
                double k = h / H, rim = pow(Math.Abs(u), 3), swirl = sin(asin(u) * 3 - TAU * ph * 2 + h * 0.2) * 0.5 + 0.5;
                var a = (0.07 + 0.24 * rim + 0.12 * swirl) * clamp((1 - Math.Abs(u)) / 0.18) * (k > 0.7 ? Math.Max(0, (1 - k) / 0.3) : 1) * (h < 4 ? h / 4 : 1);
                if (a < 0.03) return;
                p.blendPx(sx, sy, rim > 0.5 ? C[6] : swirl > 0.6 ? C[5] : C[4], a);
                if (rim > 0.3 || swirl > 0.75) p.add(sx, sy, C[5], 0.16 * Math.Max(rim, swirl - 0.5) * (1 - k * 0.5));
            });
        }

        // snow and ice carried round: rising on a spiral, faster low down, flung out at the top
        private static void orbiters(Painter p, int[] C, double t, Opts o, bool front)
        {
            double D = META.duration, H = o.num("height"), ph = t / D;
            cycle(t, D, 76, o.num("seed"), g => g.range(0.9, 1.6), (age, life, r, i) =>
            {
                double h0 = r.range(0, H * 0.6), h = h0 + age * r.range(14, 30), k = age / life;
                if (h > H + 8) return;
                double w = r.range(7, 11) * (1.5 - h / H), th = r.range(0, TAU) + age * w, outv = 1 + r.range(0.05, 0.3) + Math.Min(0.35, Math.Max(0, h - H * 0.82) * 0.04);
                double R = radius(Math.Min(h, H), H) * outv, s = sin(th);
                if ((s >= 0) != front) return;
                double x = axis(Math.Min(h, H), H, ph) + cos(th) * R, y = -h + s * R * TILT;
                var big = i % 5 == 0;
                var fade = Math.Min(1, age / 0.1) * (k > 0.8 ? (1 - k) / 0.2 : 1);
                if (fade <= 0) return;
                // a streak back along its path, a bright head
                double th2 = th - 0.25, x2 = axis(Math.Min(h, H), H, ph) + cos(th2) * R, y2 = -h + 2 + sin(th2) * R * TILT;
                if (front)
                {
                    p.line(x2, y2, x, y, colorFn(u => u > 0.6 ? C[6] : C[4]), alphaFn(u => u * fade));
                    p.dot(x, y, big ? WHITE : r.chance(0.5) ? WHITE : C[6], fade);
                    if (big)
                    {
                        foreach (var dd in CROSS) p.dot(x + dd[0], y + dd[1], C[6], fade);
                        p.glow(x, y, 5, C[5], 0.35 * fade);
                    }
                }
                else
                {
                    p.line(x2, y2, x, y, C[3], alphaFn(u => u * fade * 0.8));
                    p.dot(x, y, big ? C[5] : C[4], fade);
                }
            });
        }

        // snow boiling at the foot: soft puffs spinning round the base, lit on top
        private static void foot(Painter p, int[] C, double t, Opts o, bool front)
        {
            double D = META.duration, ph = t / D;
            cycle(t, D, 12, o.num("seed") + 5, g => g.range(0.8, 1.2), (age, life, r, _) =>
            {
                double th = r.range(0, TAU) + age * r.range(4, 6), R = 9 + age * r.range(8, 16), s = sin(th), k = age / life;
                if ((s >= 0) != front) return;
                double x = axis(0, 1, ph) + cos(th) * R, y = -2 - age * r.range(4, 10) + s * R * 0.2, rad = 2 + 4 * k, a = 0.5 * pow(1 - k, 1.2) * Math.Min(1, age / 0.1);
                p.disc(x, y, rad, front ? C[6] : C[5], alphaFn(d => a * (1 - d * d)));
                p.disc(x - rad * 0.25, y - rad * 0.3, rad * 0.5, WHITE, alphaFn(d => a * 0.5 * (1 - d * d) * (1 - k)));
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            // a snow drift on the floor, swept round
            for (var x = -30; x <= 30; x++)
            {
                var d = Math.Abs(x) / 30.0;
                var hgt = round((1 - d * d) * (1.5 + rand(x, 3) * 1.5));
                for (var j = 0; j < hgt; j++) p.px(x, -j, j == hgt - 1 ? WHITE : C[5]);
                p.dot(x, 0, C[6], 1 - d * 0.5);
                p.dot(x, 1, C[4], 0.8 - d * 0.6);
            }
            p.glow(0, -2, 40, C[4], 0.22);
            foot(p, C, t, o, false);
            streaks(p, C, t, o, false);
            orbiters(p, C, t, o, false);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double H = o.num("height"), ph = t / META.duration;
            body(p, C, ph, H);
            // cold light in its throat
            p.glow(axis(H * 0.45, H, ph), -H * 0.45, 40, C[4], 0.3);
            p.glow(axis(H * 0.15, H, ph), -H * 0.15, 18, C[5], 0.4 + 0.1 * sin(TAU * ph * 4));
            p.glow(axis(H * 0.05, H, ph), -3, 10, WHITE, 0.3);
            streaks(p, C, t, o, true);
            orbiters(p, C, t, o, true);
            foot(p, C, t, o, true);
            // snow thrown off the mouth, spreading into a thin cloud
            cycle(t, META.duration, 10, o.num("seed") + 3, g => g.range(0.9, 1.3), (age, life, r, _) =>
            {
                double th = r.range(0, TAU), R = radius(H, H) * (0.6 + age * 0.9), k = age / life, rad = 3 + 6 * k;
                double Rc = Math.Min(R, 36), x = axis(H, H, ph) + cos(th) * Rc, y = -H - 2 - age * 4 + sin(th) * Rc * TILT, a = 0.24 * (1 - k) * Math.Min(1, age / 0.15);
                p.disc(x, y, rad * 0.8, C[6], alphaFn(d => a * (1 - d * d)));
                p.glow(x, y, rad * 1.5, C[4], 0.08 * (1 - k));
            });
        }
    }
}
