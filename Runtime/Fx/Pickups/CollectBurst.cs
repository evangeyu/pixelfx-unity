// The pop (a white flash, a ring snapping out, star sparks with short trails) follows Sprite Fusion's
// open-source pickup (https://www.spritefusion.com/pixel-art-vfx/pickup), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/pickups/collect-burst.js@8c5771f6c5125f133a103c4643cc0d1d6af5fbee
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.PickupsLib;

namespace PixelFx.Effects
{
    public sealed class CollectBurst : Effect
    {
        public const string ID = "pickups/collect-burst";

        private static readonly Meta META = new Meta
        {
            name = "Collect burst",
            desc = "The moment of pickup: a white flash and a cross of light, a thin ring snapping out ahead of a softer one, twinkles thrown wide on curving paths that brake, hang and wink out.",
            tags = new[] { "pickup", "collect", "burst", "sparkle", "reward", "one-shot" },
            size = new double[] { 112, 108 },
            origin = new double[] { 56, 94 },
            duration = 1.35,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = new[] { "#1a0516", "#3d0a33", "#701560", "#b0228f", "#f53cd1", "#ff86e6", "#ffd2f6", "#ffffff" }, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double CY = -30;
        private static readonly double[][] ARMS =
        {
            new[] { 1.0, 0.0, 1.0 },
            new[] { -1.0, 0.0, 1.0 },
            new[] { 0.0, 1.0, 0.6 },
            new[] { 0.0, -1.0, 0.6 },
        };

        private sealed class StarSpark
        {
            public double x, y, a, sp, turn, life, age, size, ph;
            public int c;
            public readonly List<(double x, double y)> tr = new List<(double, double)>(5);
        }

        private sealed class Mote
        {
            public double x, y, vy, life, d, w;
        }

        private int[] C;
        private Lights lights;
        private List<StarSpark> stars;
        private List<Mote> motes;
        private double t;

        public override void create(Opts o)
        {
            C = PickupsLib.fit(o.colors("palette"), 8);
            var R = new Rng(o.num("seed", 3));
            lights = new Lights();
            lights.add(0, CY, 36, C[5], 0.85, 0.32);
            lights.add(0, CY, 14, WHITE, 0.75, 0.08);
            stars = new List<StarSpark>(14);
            for (var i = 0; i < 14; i++)
            {
                double a = (i / 14.0) * TAU + R.range(-0.2, 0.2), sp = R.range(145, 225) * (i % 3 == 0 ? 1.12 : 0.85);
                stars.Add(new StarSpark
                {
                    x = 0,
                    y = CY,
                    a = a,
                    sp = sp,
                    turn = (i % 2 != 0 ? 1 : -1) * R.range(2.5, 5),
                    life = R.range(0.75, 1.15),
                    age = 0,
                    size = i % 3 == 0 ? 2.6 : R.range(1.2, 2),
                    c = i % 4 == 0 ? WHITE : i % 2 != 0 ? C[6] : C[5],
                    ph = R.range(0, TAU),
                });
            }
            motes = new List<Mote>(7);
            for (var i = 0; i < 7; i++)
                motes.Add(new Mote { x = R.range(-8, 8), y = CY + R.range(-4, 6), vy = -R.range(12, 30), life = R.range(0.5, 0.9), d = R.range(0.05, 0.25), w = R.range(0, TAU) });
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            foreach (var s in stars)
            {
                if (s.age > s.life) continue;
                s.age += dt;
                s.tr.Insert(0, (s.x, s.y));
                if (s.tr.Count > 4) s.tr.RemoveAt(s.tr.Count - 1);
                s.a += s.turn * dt * Math.Max(0, 1 - s.age * 1.5);
                s.sp -= s.sp * 4.3 * dt;
                s.x += cos(s.a) * s.sp * dt;
                s.y += sin(s.a) * s.sp * dt + 6 * s.age * dt;
                if (s.y > -2)
                {
                    s.y = -2;
                    s.a = -Math.Abs(s.a);
                    s.sp *= 0.5;
                }
            }
            lights.update(dt);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            if (t < 0.07) p.circle(0, CY, 5.5 * (1 - t / 0.07) + 1, WHITE);
            if (t < 0.16)
            {
                double k = 1 - t / 0.16, L = 26 * ease.outCubic(Math.Min(1, t / 0.03 + 0.4)) * k;
                foreach (var arm in ARMS)
                {
                    double dx = arm[0], dy = arm[1], l = arm[2];
                    p.line(0, CY, dx * L * l, CY + dy * L * l, colorFn((double u) => u < 0.3 ? WHITE : u < 0.65 ? C[6] : C[5]), alphaFn((double u) => (u < 0.5 ? 1 : (1 - u) * 2) * (0.5 + k)));
                }
                p.glow(0, CY, 20 * k + 4, C[5], 0.6 * k);
            }
            double u1 = t / 0.32;
            if (u1 < 1)
            {
                double r = 3 + 23 * ease.outExpo(u1);
                p.ring(0, CY, r, 1, u1 < 0.3 ? WHITE : C[6], 1.3 - u1 * 1.2);
                p.glowRing(0, CY, r, 4, C[5], 0.4 * (1 - u1));
            }
            double u2 = (t - 0.04) / 0.5;
            if (u2 > 0 && u2 < 1)
            {
                double r = 2 + 16 * ease.outCubic(u2);
                p.ring(0, CY, r, Math.Max(1, 2.6 * (1 - u2)), C[5], 1 - u2);
            }
            foreach (var s in stars)
            {
                if (s.age > s.life) continue;
                double k = 1 - s.age / s.life, tw = 0.65 + 0.35 * sin(s.age * 26 + s.ph);
                for (var i = 1; i < s.tr.Count; i++)
                    p.dot(s.tr[i].x, s.tr[i].y, i < 2 ? C[5] : C[4], (1 - i / 4.0) * k * 1.4);
                if (k < 0.3 && sin(s.age * 40 + s.ph) < 0) continue;
                glint(p, s.x, s.y, round(s.size * tw * Math.Min(1, k * 2.5)), s.c, 0.45 * k);
            }
            foreach (var m in motes)
            {
                double a = t - m.d;
                if (a < 0 || a > m.life) continue;
                double k = 1 - a / m.life, x = m.x + sin(a * 6 + m.w) * 1.5, y = m.y + m.vy * a;
                p.dot(x, y, k > 0.5 ? C[6] : C[5], k * 1.5);
                p.glow(x + 0.5, y + 0.5, 3, C[5], 0.3 * k);
            }
            lights.draw(p);
        }
    }
}
