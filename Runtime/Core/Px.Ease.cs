// Easing curves: input 0..1, output 0..1 (back and elastic overshoot). JS `ease.outExpo(t)` is `ease.outExpo(t)`.
// port-of: src/core/math.js@90356680e4696072b6fc8faedcc9ac15ef42ae9d (ease)
using System;
using System.Collections.Generic;

namespace PixelFx
{
    public static partial class Px
    {
        public static class ease
        {
            public static double linear(double t) => t;
            public static double inQuad(double t) => t * t;
            public static double outQuad(double t) => 1 - (1 - t) * (1 - t);
            public static double inOutQuad(double t) => t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
            public static double inCubic(double t) => t * t * t;
            public static double outCubic(double t) => 1 - Math.Pow(1 - t, 3);
            public static double inOutCubic(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
            public static double inQuart(double t) => t * t * t * t;
            public static double outQuart(double t) => 1 - Math.Pow(1 - t, 4);
            public static double inExpo(double t) => t <= 0 ? 0 : Math.Pow(2, 10 * t - 10);
            public static double outExpo(double t) => t >= 1 ? 1 : 1 - Math.Pow(2, -10 * t);
            public static double inSine(double t) => 1 - Math.Cos((t * Math.PI) / 2);
            public static double outSine(double t) => Math.Sin((t * Math.PI) / 2);
            public static double inOutSine(double t) => -(Math.Cos(Math.PI * t) - 1) / 2;
            public static double inBack(double t, double s = 1.70158) => t <= 0 ? 0 : t >= 1 ? 1 : (s + 1) * t * t * t - s * t * t;
            public static double outBack(double t, double s = 1.70158) => t <= 0 ? 0 : t >= 1 ? 1 : 1 + (s + 1) * Math.Pow(t - 1, 3) + s * Math.Pow(t - 1, 2);
            public static double outElastic(double t) => t <= 0 ? 0 : t >= 1 ? 1 : Math.Pow(2, -10 * t) * Math.Sin((t * 10 - 0.75) * ((2 * Math.PI) / 3)) + 1;

            public static double outBounce(double t)
            {
                const double n = 7.5625, d = 2.75;
                if (t < 1 / d) return n * t * t;
                if (t < 2 / d) return n * (t -= 1.5 / d) * t + 0.75;
                if (t < 2.5 / d) return n * (t -= 2.25 / d) * t + 0.9375;
                return n * (t -= 2.625 / d) * t + 0.984375;
            }

            /// <summary>The curves by name, in the JS object's order (for options that name an easing, and for tests).</summary>
            public static readonly IReadOnlyDictionary<string, Func<double, double>> byName = new Dictionary<string, Func<double, double>>
            {
                ["linear"] = linear,
                ["inQuad"] = inQuad,
                ["outQuad"] = outQuad,
                ["inOutQuad"] = inOutQuad,
                ["inCubic"] = inCubic,
                ["outCubic"] = outCubic,
                ["inOutCubic"] = inOutCubic,
                ["inQuart"] = inQuart,
                ["outQuart"] = outQuart,
                ["inExpo"] = inExpo,
                ["outExpo"] = outExpo,
                ["inSine"] = inSine,
                ["outSine"] = outSine,
                ["inOutSine"] = inOutSine,
                ["inBack"] = t => inBack(t),
                ["outBack"] = t => outBack(t),
                ["outElastic"] = outElastic,
                ["outBounce"] = outBounce,
            };
        }
    }
}
