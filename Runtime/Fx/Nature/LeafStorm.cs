// The leaves' tumble (turning as they go, flipping over through edge-on, palettes of autumn and green) is adapted
// from Sprite Fusion's open-source falling leaves (https://www.spritefusion.com/pixel-art-vfx/falling-leaves),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/nature/leaf-storm.js@1921a4a3e6c544d875655b2d1b84281e9c93e370
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.NatureLib;

namespace PixelFx.Effects
{
    public sealed class LeafStorm : Effect
    {
        public const string ID = "nature/leaf-storm";

        private static readonly Meta META = new Meta
        {
            name = "Leaf storm",
            desc = "Leaves tumble up a rising spiral round the character, passing behind and in front, turning and flipping, wrapped in bright bands of wind; litter swirls at their feet.",
            tags = new[] { "nature", "wind", "leaves", "buff", "aura", "actor", "loop" },
            size = new double[] { 112, 104 },
            origin = new double[] { 56, 92 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#1a2420", "#2e4038", "#4a6656", "#7a9a84", "#b4d0b8", "#eef8e8" },
                ["leaves"] = new[] { "#123818", "#2f7a2a", "#6cb83a", "#c8f070", "#4a2a08", "#a8701c", "#e8b42e", "#fff09a", "#3a1010", "#9a2e1c", "#e0642a", "#ffb070" },
                ["seed"] = 5.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose UP = Pose.of("turn", 1.1, "crouch", 0, "fx", -13, "fy", -37, "bx", 13, "by", -37, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            poses = new List<Key>
            {
                new Key(0, UP),
                new Key(0.6, UP.with(Pose.of("lean", 2, "fy", -40, "by", -33))),
                new Key(1.2, UP.with(Pose.of("crouch", -1))),
                new Key(1.8, UP.with(Pose.of("lean", -2, "fy", -33, "by", -40))),
                new Key(2.4, UP),
            },
        };

        public override Act act => ACT;

        private const double SY = 0.3, TOP = 64;
        private static double ringR(double y) => 15 + 9 * clamp(-y / TOP);

        // leaves riding the spiral: up from the floor, round two turns or so, flung out off the top
        private static void leaves(Painter p, int[] L, double t, double seed, bool back)
        {
            cycle(t, META.duration, 28, seed, g => g.range(1.5, 2.3), (age, life, R, _) =>
            {
                double k = age / life, turns = R.range(1.4, 2.2), th = R.range(0, TAU) + turns * TAU * k, sn = sin(th);
                if (sn > 0 == back) return;
                double y = -lerp(1, TOP, pow(k, 0.9)) - R.range(0, 6), fling = smooth(0.75, 1, k), rr = ringR(y) * R.range(0.85, 1.15) + fling * 22;
                double x = cos(th) * rr, yy = y + sn * rr * SY;
                double a = Math.Min(1, k * 7) * (1 - smooth(0.85, 1, k)), spin = R.range(-9, 9) * age + th, fl = age * R.range(5, 11);
                var o = R.Int(0, 2) * 4;
                var pal = back ? new[] { L[o], L[o], L[o + 1], L[o + 2] } : new[] { L[o], L[o + 1], L[o + 2], L[o + 3] };
                drawLeaf(p, x, yy, R.range(6.5, 9), R.range(2.4, 3.3), spin, fl, pal, a);
                // a glint as it turns face on to the light
                if (!back && Math.Abs(cos(fl)) > 0.97)
                {
                    p.px(x, yy, WHITE);
                    p.glow(x, yy, 5, L[o + 3], 0.35 * a);
                }
            });
        }

        // wind bands: 1 px streaks on tilted rings round the character, bright at the head, fading behind, the far
        // halves dimmer and behind it
        private static void wind(Painter p, int[] C, double t, double seed, bool back)
        {
            for (var j = 0; j < 16; j++)
            {
                var R = rng(seed, j);
                double y0 = -R.range(4, TOP - 4), r = ringR(y0) * R.range(1.0, 1.25);
                var K = R.Int(2, 3);
                double span = R.range(1.1, 2.4), head = R.range(0, TAU) + (TAU * K * t) / META.duration, rise = R.range(-0.18, 0.18);
                for (double s = 0; s <= span; s += 0.45 / r)
                {
                    double th = head - s, sn = sin(th);
                    if (sn > 0 == back) continue;
                    double k = s / span, x = cos(th) * r, y = y0 + sn * r * SY + (th - head) * rise * 4;
                    var c = back ? (k < 0.3 ? C[3] : C[2]) : k < 0.06 && R.next() < 2 ? WHITE : k < 0.15 ? C[5] : k < 0.4 ? C[4] : C[3];
                    if (k < 0.45) p.dot(x, y, c);
                    else p.blend(x, y, c, 1.6 * (1 - k));
                }
                if (!back && sin(head) > 0) p.glow(cos(head) * r, y0 + sin(head) * r * SY, 5, C[4], 0.25);
            }
        }

        // at the feet: litter and dust swept round on the floor
        private static void swirl(Painter p, int[] C, int[] L, double t, double seed, bool back)
        {
            cycle(t, META.duration, 14, seed, g => g.range(0.6, 1.1), (age, life, R, _) =>
            {
                double k = age / life, th = R.range(0, TAU) + R.range(6, 9) * age, sn = sin(th);
                if (sn > 0 == back) return;
                double rr = R.range(10, 22) + k * 8, x = cos(th) * rr, y = -1 - k * R.range(2, 8) + sn * rr * 0.25, s = R.range(2, 3.5) * (0.6 + k);
                p.disc(x, y, s, back ? C[2] : C[3], (1 - k) * Math.Min(1, k * 6) * 0.3);
            });
            for (var j = 0; j < 6; j++)
            {
                var R = rng(seed + 9, j);
                double rr = R.range(12, 24), th0 = R.range(0, TAU) + (TAU * 3 * t) / META.duration, span = R.range(0.5, 1);
                for (double s = 0; s < span; s += 0.6 / rr)
                {
                    var th = th0 - s;
                    if (sin(th) > 0 == back) continue;
                    p.dot(cos(th) * rr, 0.5 + rr * 0.2 * sin(th), s < span * 0.4 ? C[3] : C[2], 1 - s / span);
                }
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            int[] C = fit(o.colors("palette"), 6), L = fit(o.colors("leaves"), 12);
            var S = o.num("seed");
            p.glow(0, -30, 46, C[4], 0.12);
            p.glow(0, -2, 26, L[2], 0.12);
            swirl(p, C, L, t, S * 3 + 1, true);
            wind(p, C, t, S * 5 + 2, true);
            leaves(p, L, t, S * 7 + 3, true);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            int[] C = fit(o.colors("palette"), 6), L = fit(o.colors("leaves"), 12);
            var S = o.num("seed");
            swirl(p, C, L, t, S * 3 + 1, false);
            wind(p, C, t, S * 5 + 2, false);
            leaves(p, L, t, S * 7 + 3, false);
        }
    }
}
