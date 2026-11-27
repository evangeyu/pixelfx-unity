// The beam (banded across, pulses running down it, sine strands that brighten in front, a source flare with
// spinning rays, an end flare spraying rays and sparks) is adapted from Sprite Fusion's open-source energy beam
// (https://www.spritefusion.com/pixel-art-vfx/energy), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/arcane-beam.js@7ac65ffe9f01a05aba85be08dc31c2c836f0cd33
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ArcaneLib;

namespace PixelFx.Effects
{
    public sealed class ArcaneBeam : Effect
    {
        public const string ID = "arcane/arcane-beam";

        private static readonly Meta META = new Meta
        {
            name = "Arcane beam",
            desc = "A beam fires right from the hand: a white core, strands twisting round it, pulses running down it, a flaring source and an end that sprays sparks.",
            tags = new[] { "arcane", "beam", "laser", "ray", "magic", "directional", "loop" },
            size = new double[] { 264, 100 },
            origin = new double[] { 26, 84 },
            duration = D,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = PAL.arcane, ["seed"] = 10.0 },
        };

        public override Meta meta => META;

        private const double D = 1.2, HX = 15, HY = -24, L = 168, W = 6;

        private static readonly Pose AIM = READY.with(Pose.of("x", -3, "crouch", 4, "lean", 4, "fx", 18, "fy", -24, "bx", 13, "by", -20, "ffx", 11, "fbx", -9, "toeB", true));
        private static readonly Pose PULL = READY.with(Pose.of("x", -3, "crouch", 4, "lean", -3, "fx", 1, "fy", -20, "bx", 4, "by", -22, "ffx", 9, "fbx", -7));
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 186 },
            poses = new List<Key>
            {
                new Key(-0.62, READY.with(Pose.of("x", -3))),
                new Key(-0.3, PULL),
                new Key(-0.04, PULL.with(Pose.of("crouch", 5, "lean", -4))),
                new Key(0, AIM.with(Pose.of("crouch", 3)), "snap"),
                new Key(0.3, AIM),
                new Key(0.6, AIM.with(Pose.of("crouch", 5, "lean", 3))),
                new Key(0.9, AIM),
                new Key(1.2, AIM.with(Pose.of("crouch", 3))),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.1, push = 0.5, straw = 3, flash = 0.02, y = -24 },
                new Hit { t = 0.7, push = 0.5, straw = 3, flash = 0.02, y = -24 },
            },
            dust = new List<Dust> { new Dust { t = 0, x = -10, n = 5, dir = -1 } },
        };

        public override Act act => ACT;

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double ph = t / D, S = o.num("seed"), EX = HX + L;
            // the body, built across from a white core out to a dithered violet edge, wobbling and pulsing as it goes
            int[] LV = { WHITE, C[6], C[5], C[4], C[3], C[2] };
            for (double d = 0; d <= L; d += 0.5)
            {
                double x = HX + d, w = W * (1 + 0.12 * sin(d * 0.35 - ph * TAU * 8)) * Math.Min(1, (d + 3) / 7);
                var pulse = fract(d * 0.025 - ph * 4) < 0.07 ? 1 : 0;
                for (var q0 = -w * 1.3; q0 <= w * 1.3; q0 += 0.5)
                {
                    double q = Math.Abs(q0) / w, y = HY + q0;
                    var lv = q < 0.2 ? 0 : q < 0.4 ? 1 : q < 0.62 ? 2 : q < 0.85 ? 3 : q < 1 ? 4 : 5;
                    lv = Math.Max(0, lv - pulse);
                    if (lv == 5 && bayer(x, y) > (1.3 - q) / 0.3) continue;
                    p.px(x, y, LV[lv]);
                }
                // three strands twisting round it: bright on the near side, gone behind
                for (var s = 0; s < 3; s++)
                {
                    double a = d * 0.17 - ph * TAU * 6 + ((double)s * TAU) / 3, off = sin(a) * w * 1.05;
                    if (cos(a) > -0.15) p.dot(x, HY + off, cos(a) > 0.55 ? WHITE : C[6]);
                }
                if ((roundi(d * 2) & 11) == 0) p.glow(x, HY, w * 2.2 + 4, C[5], 0.2);
            }

            // the source: a flickering flare with spinning rays at the hand
            var fr = 4.2 + sin(ph * TAU * 10) * 0.6;
            for (var i = 0; i < 4; i++)
            {
                double a = ph * TAU * 2.5 + ((double)i * TAU) / 4, l = 7 + 3 * sin(ph * TAU * 6 + i);
                p.line(HX, HY, HX + cos(a) * l, HY + sin(a) * l, colorFn(u => u < 0.5 ? WHITE : C[6]), alphaFn(u => u < 0.6 ? 1 : 1.6 - u));
            }
            p.circle(HX, HY, fr + 1.5, C[4]);
            p.circle(HX, HY, fr, C[6]);
            p.circle(HX, HY, fr * 0.6, WHITE);
            p.glow(HX, HY, 32, C[5], 0.8);
            // energy drawn into the hand
            cycle(t, D, 10, S * 3 + 1, _ => 0.18, (age, life, r, _) =>
            {
                double a = r.range(0, TAU), dd = 16 * (1 - age / life) + 3, x = HX + cos(a) * dd, y = HY + sin(a) * dd;
                p.dot(x, y, age / life > 0.6 ? WHITE : C[6]);
            });

            // the end: a hot flare spraying rays, rings shocking out, sparks thrown back and falling
            var ir = 5 + sin(ph * TAU * 12) * 0.8;
            for (var i = 0; i < 7; i++)
            {
                var idx = i;
                double a = Math.PI + (i - 3) * 0.36, l = 8 + 8 * Math.Abs(loopNoise(ph, 4, S * 7 + i));
                p.line(EX, HY, EX + cos(a) * l, HY + sin(a) * l, colorFn(u => u < 0.4 ? WHITE : idx % 2 != 0 ? C[5] : C[6]), alphaFn(u => u < 0.6 ? 1 : 1.6 - u));
            }
            for (var k = 0; k < 3; k++)
            {
                var q = fract(ph * 3 + k / 3.0);
                p.ring(EX, HY, 3 + 15 * ease.outCubic(q), Math.Max(1, 2 * (1 - q)), q < 0.25 ? WHITE : C[5], 1.1 - q);
            }
            p.circle(EX, HY, ir + 1.5, C[4]);
            p.circle(EX, HY, ir, C[6]);
            p.circle(EX, HY, ir * 0.55, WHITE);
            p.glow(EX, HY, 40, C[5], 0.9);
            p.glow(EX, HY, 12, WHITE, 0.6);
            // a fountain of sparks thrown up and back off the end, arcing down
            cycle(t, D, 220, S * 3 + 2, g => g.range(0.18, 0.5), (age, life, r, _) =>
            {
                double a = Math.PI * 1.5 + r.range(-1.7, 0.45), sp = r.range(70, 260), vx = cos(a) * sp, vy = sin(a) * sp - 30;
                var (x, y) = fly(EX, HY, vx, vy, age, 480, 2.2);
                var (ux, uy) = flyV(vx, vy, age, 480, 2.2);
                var k = 1 - age / life;
                if (y > -1) return;
                int head = k > 0.6 ? WHITE : k > 0.3 ? C[6] : C[5];
                double sp2 = orOne(hypot(ux, uy)), len = Math.Min(8, 1 + sp2 * 0.022);
                p.line(x - (ux / sp2) * len, y - (uy / sp2) * len, x, y, colorFn(u => u > 0.5 ? head : C[4]));
                p.glow(x, y, 3, head, 0.45 * k);
            });
            cycle(t, D, 6, S * 3 + 3, _ => 0.3, (age, life, r, _) =>
            {
                var k = sin((age / life) * Math.PI);
                sparkle(p, EX + r.range(-12, 4), HY + r.range(-12, 12), 1 + 2.5 * k, C[6], C[5], 0.4 * k);
            });
            // violet vapour lifting off the end
            cycle(t, D, 7, S * 3 + 5, g => g.range(0.8, 1.2), (age, life, r, _) =>
            {
                double q = age / life, x = EX + r.range(-8, 4) - q * 6, y = HY - 4 - q * r.range(14, 24), rad = r.range(3, 5) * (0.7 + 0.8 * q);
                p.disc(x, y, rad, C[4], alphaFn(dd => 0.28 * sin(q * Math.PI) * (1 - dd * dd)));
            });
            // motes shed along the beam
            cycle(t, D, 16, S * 3 + 4, g => g.range(0.3, 0.6), (age, life, r, _) =>
            {
                double q = age / life, x = HX + r.range(10, L - 10) + q * 20, y = HY + r.sign() * (W + 1 + q * r.range(4, 10));
                mote(p, x, y, 40, (y - HY) * 1.5, r.chance(0.5) ? C[6] : C[5], 0.6, 1 - q, 0.3);
            });
            // the floor beneath catches the light
            p.glow(EX, -1, 30, C[5], 0.25);
            p.glow(HX + L / 2, -1, 60, C[4], 0.12);
        }
    }
}
