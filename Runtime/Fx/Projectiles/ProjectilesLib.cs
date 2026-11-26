// Shared by the projectile effects: a steady emitter for loops, motion in a projectile's own frame, speed-stretched sparks.
// The spark streak is adapted from Sprite Fusion's open-source muzzle-flash and explosion
// (https://www.spritefusion.com/pixel-art-vfx/muzzle-flash), MIT License, Copyright (c) 2026 Hugo Duprez.
// Ported so far: beat, wake, spark. Not yet: puff, cloud, Smoke, flashShape, flash, casing, drawCasing, turnSprite, pixelShape.
// port-of: src/fx/projectiles/_lib.js@eaef81554766de64940d45946d5c07fe59d20ab7
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public static class ProjectilesLib
    {
        /// <summary>
        /// Like cycle(), but particle i is born exactly at i * period / n: an emitter with a steady beat, so a trail has no
        /// clumps or gaps. fn(age, life, r, i), r the same rng every period.
        /// </summary>
        public static void beat(double t, double period, int n, double seed, Func<Rng, double> life, Action<double, double, Rng, int> fn)
        {
            for (var i = 0; i < n; i++)
            {
                var L = life(rng(seed, i, 911));
                for (var age = wrap(t - (i * period) / n + 1e-7, period); age < L; age += period) fn(age, L, rng(seed, i), i);
            }
        }

        public static void beat(double t, double period, int n, double seed, double life, Action<double, double, Rng, int> fn)
        {
            for (var i = 0; i < n; i++)
                for (var age = wrap(t - (i * period) / n + 1e-7, period); age < life; age += period) fn(age, life, rng(seed, i), i);
        }

        /// <summary>
        /// Where something is after `age` seconds in the frame of a projectile that flies right at V px/s, launched from (x, y)
        /// at (vx, vy) relative to the still air, slowed toward the air by drag k (1/s), pulled by g: (x, y, vx, vy) on screen.
        /// </summary>
        public static (double x, double y, double vx, double vy) wake(double x, double y, double vx, double vy, double age, double V, double k, double g = 0)
        {
            double e = exp(-k * age), f = (1 - e) / k, vt = g / k;
            return (x + vx * f - V * age, y + vt * age + (vy - vt) * f, vx * e - V, vt + (vy - vt) * e);
        }

        /// <summary>A spark: a streak stretched along its velocity, colors S [hot, warm, cool, tail], and a point of light.</summary>
        public static void spark(Painter p, double x, double y, double vx, double vy, double k, IReadOnlyList<int> S, double glow = 0.45, double stretch = 0.022, double max = 9)
        {
            double sp = orOne(hypot(vx, vy)), ux = vx / sp, uy = vy / sp, len = Math.Min(max, 1 + sp * stretch);
            var head = k > 0.6 ? S[0] : k > 0.3 ? S[1] : S[2];
            p.line(x - ux * len, y - uy * len, x - ux * len * 0.4, y - uy * len * 0.4, k > 0.5 ? head : S[3]);
            p.line(x - ux * len * 0.45, y - uy * len * 0.45, x, y, head);
            p.glow(x, y, 3, head, glow * k);
        }
    }
}
