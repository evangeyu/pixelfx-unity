// Particles without a simulation: each one's position is a closed-form function of its age, so an effect
// can be drawn at any time t, scrubbed, looped and rendered to a sprite sheet frame by frame.
// fly() and flyV() return tuples: `var (x, y) = fly(...)` is JS's `const [x, y] = fly(...)`.
// particles.js's own Particles class is not ported: index.js exports sim.js's Particles in its place.
// port-of: src/core/particles.js@345c67fbea7cfa5f03e1591bb428a18abdd0263b
using System;

namespace PixelFx
{
    public static partial class Px
    {
        /// <summary>
        /// Where a particle is after t seconds, launched from (x, y) at (vx, vy) px/s, under gravity g (px/s²,
        /// positive is down) and linear drag (1/s). Returns (x, y).
        /// </summary>
        public static (double x, double y) fly(double x, double y, double vx, double vy, double t, double g = 0, double drag = 0)
        {
            if (drag <= 0) return (x + vx * t, y + vy * t + 0.5 * g * t * t);
            double f = (1 - exp(-drag * t)) / drag, vt = g / drag;
            return (x + vx * f, y + vt * t + (vy - vt) * f);
        }

        /// <summary>Its velocity at t, for streaks that point along the motion. Returns (vx, vy).</summary>
        public static (double vx, double vy) flyV(double vx, double vy, double t, double g = 0, double drag = 0)
        {
            if (drag <= 0) return (vx, vy + g * t);
            double e = exp(-drag * t), vt = g / drag;
            return (vx * e, vt + (vy - vt) * e);
        }

        /// <summary>n one-shot particles: fn(r, i) with a repeatable rng per particle (the same numbers every frame).</summary>
        public static void burst(double n, double seed, Action<Rng, int> fn)
        {
            for (var i = 0; i < n; i++) fn(rng(seed, i), i);
        }

        /// <summary>
        /// Particles that repeat every `period` seconds, for loops with no seam. Particle i is born at its own
        /// phase in the period and lives `life` seconds. For every live copy, fn(age, life, r, i) is called; r is a
        /// fresh rng for particle i, the same each period.
        /// </summary>
        public static void cycle(double t, double period, double count, double seed, double life, Action<double, double, Rng, int> fn) =>
            cycle(t, period, count, seed, null, life, fn);

        /// <summary>cycle() with a life drawn per particle: life(g) with g that particle's own rng.</summary>
        public static void cycle(double t, double period, double count, double seed, Func<Rng, double> life, Action<double, double, Rng, int> fn) =>
            cycle(t, period, count, seed, life, 0, fn);

        private static void cycle(double t, double period, double count, double seed, Func<Rng, double> lifeFn, double life, Action<double, double, Rng, int> fn)
        {
            for (var i = 0; i < count; i++)
            {
                var g = rng(seed, i, 911);
                var born = g.next() * period;
                var L = lifeFn != null ? lifeFn(g) : life;
                var age = (((t - born) % period) + period) % period;
                for (; age < L; age += period) fn(age, L, rng(seed, i), i);
            }
        }

        /// <summary>
        /// Particles born at a steady rate between t0 and t1 (an emitter that stops): fn(age, life, r, i) for every
        /// particle alive at t. rate is particles per second.
        /// </summary>
        public static void stream(double t, double t0, double t1, double rate, double seed, double life, Action<double, double, Rng, int> fn) =>
            stream(t, t0, t1, rate, seed, null, life, fn);

        public static void stream(double t, double t0, double t1, double rate, double seed, Func<Rng, double> life, Action<double, double, Rng, int> fn) =>
            stream(t, t0, t1, rate, seed, life, 0, fn);

        private static void stream(double t, double t0, double t1, double rate, double seed, Func<Rng, double> lifeFn, double life, Action<double, double, Rng, int> fn)
        {
            var n = Math.Floor((Math.Min(t, t1) - t0) * rate);
            for (var i = 0; i <= n; i++)
            {
                double born = t0 + i / rate;
                var g = rng(seed, i, 911);
                var L = lifeFn != null ? lifeFn(g) : life;
                var age = t - born;
                if (age >= 0 && age < L) fn(age, L, rng(seed, i), i);
            }
        }
    }
}
