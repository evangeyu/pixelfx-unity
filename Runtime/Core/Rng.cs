// Seeded random generator (mulberry32), bit-for-bit the same stream as the JS Rng in src/core/math.js.
// port-of: src/core/math.js@90356680e4696072b6fc8faedcc9ac15ef42ae9d (class Rng)
using System;
using System.Collections.Generic;

namespace PixelFx
{
    public sealed class Rng
    {
        /// <summary>Parity tracing for every Rng on the current rendering thread.</summary>
        [ThreadStatic]
        public static bool traceOn;
        [ThreadStatic]
        public static long traceN;
        [ThreadStatic]
        public static uint traceX;

        /// <summary>The state, like the JS <c>s</c> field (some effects read or reseed it).</summary>
        public uint s;

        public Rng(double seed = 1)
        {
            s = Px.u32(seed);
            if (s == 0) s = 1;
        }

        public double next()
        {
            unchecked
            {
                s += 0x6d2b79f5u;
                var t = s;
                t = (t ^ (t >> 15)) * (t | 1);
                t ^= t + (t ^ (t >> 7)) * (t | 61);
                var r = t ^ (t >> 14);
                if (traceOn)
                {
                    traceN++;
                    traceX ^= r;
                }
                return r / 4294967296.0;
            }
        }

        public double range(double a, double b) => a + (b - a) * next();

        /// <summary>JS Rng.int(a, b): a whole number in a..b (<c>int</c> is a C# keyword).</summary>
        public int Int(double a, double b) => (int)Math.Floor(range(a, b + 1));

        public bool chance(double p) => next() < p;

        public int sign() => next() < 0.5 ? -1 : 1;

        /// <summary>A random element; like JS, an empty list still draws a number (and gives the default).</summary>
        public T pick<T>(IReadOnlyList<T> list)
        {
            var i = (int)Math.Floor(next() * list.Count);
            return i < list.Count ? list[i] : default;
        }

        /// <summary>Roughly normal, mean 0, sd 1.</summary>
        public double gauss() => (next() + next() + next() + next() - 2) * 1.732;
    }
}
