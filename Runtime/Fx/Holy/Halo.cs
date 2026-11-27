// port-of: src/fx/holy/halo.js@cd89a1b1703a0a88a94bd76d18577d657bff8c50
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.HolyLib;

namespace PixelFx.Effects
{
    public sealed class Halo : Effect
    {
        public const string ID = "holy/halo";

        private static readonly Meta META = new Meta
        {
            name = "Halo",
            desc = "A ring of gold light floats over the head with a glint running round it; fine dust sifts down from it and the head catches its light.",
            tags = new[] { "holy", "halo", "saint", "buff", "glow", "character", "loop" },
            size = new double[] { 56, 80 },
            origin = new double[] { 28, 70 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = GOLD, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private static readonly Pose PRAY = Pose.of("turn", 1.1, "fx", -1, "fy", -26, "bx", 2, "by", -26, "armsFront", true, "hy", 1, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, PRAY),
                new Key(0.5, PRAY.with(Pose.of("crouch", 1))),
                new Key(1, PRAY.with(Pose.of("crouch", 1, "hy", 2))),
                new Key(1.5, PRAY.with(Pose.of("crouch", 1))),
                new Key(2, PRAY),
            },
        };

        public override Act act => ACT;

        private const double HY = -46, RX = 9.5, RY = 2.6;
        // how far apart two angles are (0..π)
        private static double apart(double a, double b) => Math.Abs((((a - b + Math.PI) % TAU + TAU) % TAU) - Math.PI);

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double T = META.duration, ph = (t / T) * TAU;
            var A = o.get("actor") as Actor;
            double y0 = HY + (sin(ph) > 0.55 ? -1 : 0), gl = Math.PI / 2 + ph;
            // the hair under it catches the light
            if (A != null)
            {
                // a warm rim on the top edge of each column of the head, and light falling off below it
                var m = A.mask;
                for (var i = 0; i < m.w; i++)
                    for (var j = 0; j < Math.Min(m.h, 9); j++)
                    {
                        var c = A.pixels[j * m.w + i];
                        // skip empty space and the dark outline, light the first pixel of hair under it
                        if (c == 0 || luma(c) < 0.15) continue;
                        double x = A.x + i, y = A.y + j;
                        p.px(x, y, mix(c, C[6], 0.45));
                        var c2 = A.pixels[(j + 1) * m.w + i];
                        if (c2 != 0 && luma(c2) >= 0.15) p.px(x, y + 1, mix(c2, C[5], 0.18));
                        for (var d = 0; d <= 4; d++) p.light(x, y + d, C[4], 0.3 * (1 - d / 5.0));
                        break;
                    }
            }
            // the ring: a thick bright near side, a thin far side, a slow shimmer running round, the glint
            for (int j = 0, n = 92; j < n; j++)
            {
                double g = ((double)j / n) * TAU, x = cos(g) * RX, y = y0 + sin(g) * RY;
                var near = sin(g) >= 0;
                bool shimmer = sin(g * 3 - ph * 2) > 0.7, hot = apart(g, gl) < 0.3;
                if (near)
                {
                    p.px(x, y, hot ? WHITE : shimmer ? WHITE : C[6]);
                    p.px(x, y + 1, hot ? C[6] : C[4]);
                }
                else p.dot(x, y, hot ? WHITE : shimmer ? C[6] : C[5], 0.9);
            }
            p.glow(0, y0, 20, C[4], 0.4);
            p.glow(0, y0 + 1, 9, WHITE, 0.16);
            double gx = cos(gl) * RX, gy = y0 + sin(gl) * RY;
            if (sin(gl) > -0.2) sparkle(p, gx, gy + 0.5, 1.5 + 2.5 * Math.Max(0, sin(gl)), WHITE, C[6], 0.45);
            else p.glow(gx, gy, 5, C[6], 0.3);
            // light falls from it onto the head
            p.glowLine(0, y0 + 2, 0, y0 + 9, 9, C[4], 0.16);
            // little stars wink on and off about the ring
            cycle(t, T, 6, o.num("seed") + 3, g => g.range(0.3, 0.5), (age, life, R, _) =>
            {
                double g = R.range(0, TAU), d = R.range(1.1, 1.5), k = sin((age / life) * Math.PI);
                sparkle(p, cos(g) * RX * d, y0 + sin(g) * RY * d - R.range(1, 4), 1 + 2 * k, WHITE, C[6], 0.4 * k);
            });
            // dust sifting down off the ring
            cycle(t, T, 16, o.num("seed"), g => g.range(0.8, 1.5), (age, life, R, _) =>
            {
                double g = R.range(0, TAU), u = age / life, x = cos(g) * RX * R.range(0.8, 1) + sin(u * 5 + g) * 1.2, y = y0 + sin(g) * RY + 1 + u * R.range(7, 14);
                double tw = 0.6 + 0.4 * sin(age * 18 + g * 7), k = sin(u * Math.PI) * tw;
                p.dot(x, y, tw > 0.85 ? WHITE : C[6], Math.Min(1, k * 1.5));
                p.light(x, y, C[5], 0.5 * k);
            });
        }
    }
}
