// Numbers, easing, randomness and noise. Everything here is pure and deterministic,
// so an effect drawn at time t always looks the same.
//
// port-of: src/core/math.js@90356680e4696072b6fc8faedcc9ac15ef42ae9d
//
// The names are the JS names on purpose: an effect file starts with `using static PixelFx.Px;` and then reads like
// its JS original (clamp(x), rand(i, seed), ease.outExpo(t)). Numbers follow JavaScript exactly where it matters for
// identical pixels: Math.round is round(), Math.hypot is hypot(), `x | 0` is i32(x), `x >>> 0` is u32(x).
using System;
using System.Runtime.CompilerServices;

namespace PixelFx
{
    public static partial class Px
    {
        public const double TAU = Math.PI * 2;
        public const double PI = Math.PI;

        /// <summary>JS truthiness of a number: 0 and NaN are false.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool truthy(double x) => x != 0 && !double.IsNaN(x);

        public static double clamp(double x, double a = 0, double b = 1) => x < a ? a : x > b ? b : x;
        public static double lerp(double a, double b, double t) => a + (b - a) * t;
        public static double invLerp(double a, double b, double x) => b == a ? 0 : (x - a) / (b - a);
        public static double remap(double x, double a0, double a1, double b0, double b1) => lerp(b0, b1, invLerp(a0, a1, x));
        public static double fract(double x) => x - Math.Floor(x);

        /// <summary>JS ((x % m) + m) % m; C# % on doubles is the same truncated remainder as JS.</summary>
        public static double wrap(double x, double m) => ((x % m) + m) % m;

        /// <summary>Progress 0..1 of t through the window [t0, t1]: 0 before it, 1 after it.</summary>
        public static double seg(double t, double t0, double t1) => clamp((t - t0) / (t1 - t0));

        /// <summary>Hermite smoothstep of x between e0 and e1.</summary>
        public static double smooth(double e0, double e1, double x)
        {
            var t = seg(x, e0, e1);
            return t * t * (3 - 2 * t);
        }

        /// <summary>0 -> 1 -> 0 over the window [t0, t1] (sine bump).</summary>
        public static double bump(double t, double t0, double t1) => t <= t0 || t >= t1 ? 0 : Math.Sin(Math.PI * seg(t, t0, t1));

        public static double pingpong(double x) => 1 - Math.Abs(wrap(x, 2) - 1);
        public static double dist(double x0, double y0, double x1, double y1) => hypot(x1 - x0, y1 - y0);
        public static double angleTo(double x0, double y0, double x1, double y1) => Math.Atan2(y1 - y0, x1 - x0);

        // ------------------------------------------------------------------------------------------------ JS numbers

        /// <summary>JS Math.round: halves go up (towards +infinity). C#'s Math.Round rounds halves to even.</summary>
        public static double round(double x)
        {
            var r = Math.Ceiling(x);
            if (r - 0.5 > x) r -= 1;
            return r;
        }

        /// <summary>JS Math.round as an int, for indices.</summary>
        public static int roundi(double x) => (int)round(x);

        /// <summary>JS Math.sign (0 stays 0, NaN stays NaN).</summary>
        public static double sign(double x) => x > 0 ? 1 : x < 0 ? -1 : x;

        /// <summary>JS Math.log2 (C library log, so it may differ from V8 in the last bit).</summary>
        public static double log2(double x) => Math.Log(x) / Math.Log(2);

        /// <summary>JS ToUint32 (<c>x &gt;&gt;&gt; 0</c>): truncate, wrap into 0..2^32-1. NaN and infinities give 0.</summary>
        public static uint u32(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return 0;
            if (Math.Abs(v) < 9.0e18) return unchecked((uint)(long)v);
            var f = Math.Truncate(v) % 4294967296.0;
            if (f < 0) f += 4294967296.0;
            return (uint)f;
        }

        /// <summary>JS ToInt32 (<c>x | 0</c>): truncate, wrap to a signed 32-bit int.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int i32(double v) => unchecked((int)u32(v));

        /// <summary>JS Math.imul, as a signed 32-bit int like JS.</summary>
        public static int imul(double a, double b) => unchecked((int)(u32(a) * u32(b)));

        /// <summary>JS Math.hypot of two numbers, V8's algorithm (normalised, Kahan-compensated): bit-identical.</summary>
        public static double hypot(double a, double b) => hypot3(a, b, 0, false);

        /// <summary>JS Math.hypot of three numbers.</summary>
        public static double hypot(double a, double b, double c) => hypot3(a, b, c, true);

        private static double hypot3(double a, double b, double c, bool three)
        {
            a = Math.Abs(a);
            b = Math.Abs(b);
            if (three) c = Math.Abs(c);
            if (double.IsNaN(a) || double.IsNaN(b) || (three && double.IsNaN(c)))
            {
                if (double.IsInfinity(a) || double.IsInfinity(b) || (three && double.IsInfinity(c))) return double.PositiveInfinity;
                return double.NaN;
            }
            var mx = a > b ? a : b;
            if (three && c > mx) mx = c;
            if (double.IsInfinity(mx)) return double.PositiveInfinity;
            if (mx == 0) return 0;
            double sum = 0, comp = 0;
            var n = a / mx;
            var summand = n * n - comp;
            var pre = sum + summand;
            comp = (pre - sum) - summand;
            sum = pre;
            n = b / mx;
            summand = n * n - comp;
            pre = sum + summand;
            comp = (pre - sum) - summand;
            sum = pre;
            if (three)
            {
                n = c / mx;
                summand = n * n - comp;
                pre = sum + summand;
                comp = (pre - sum) - summand;
                sum = pre;
            }
            return Math.Sqrt(sum) * mx;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long bits(double x) => BitConverter.DoubleToInt64Bits(x);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double dbl(long b) => BitConverter.Int64BitsToDouble(b);

        /// <summary>JS Math.cbrt, bit for bit: fdlibm's cbrt as V8 has it (src/base/ieee754.cc).</summary>
        public static double cbrt(double x)
        {
            const uint B1 = 715094163, B2 = 696219795;
            const double P0 = 1.87595182427177009643;
            const double P1 = -1.88497979543377169875;
            const double P2 = 1.621429720105354466140;
            const double P3 = -0.758397934778766047437;
            const double P4 = 0.145996192886612446982;
            var xb = bits(x);
            var hx = unchecked((uint)(xb >> 32));
            var low = unchecked((uint)xb);
            var sgn = hx & 0x80000000u;
            hx ^= sgn;
            if (hx >= 0x7ff00000u) return x + x;
            double t;
            if (hx < 0x00100000u)
            {
                if ((hx | low) == 0) return x;
                t = dbl(0x43500000L << 32);
                t *= x;
                var high = unchecked((uint)(bits(t) >> 32));
                t = dbl((long)(sgn | ((high & 0x7fffffffu) / 3 + B2)) << 32);
            }
            else
            {
                t = dbl((long)(sgn | (hx / 3 + B1)) << 32);
            }
            var r = (t * t) * (t / x);
            t = t * ((P0 + r * (P1 + r * P2)) + ((r * r) * r) * (P3 + r * P4));
            t = dbl(unchecked((bits(t) + 0x80000000L) & ~0x3fffffffL));
            var s = t * t;
            r = x / s;
            var w = t + t;
            r = (r - t) / (w + r);
            t = t + t * r;
            return t;
        }

        /// <summary>
        /// JS Math.exp, bit for bit: fdlibm's exp as V8 has it (src/base/ieee754.cc), for every result that isn't
        /// subnormal. Math.Exp is the C library's and differs in the last bit for a few inputs; use this where it matters.
        /// </summary>
        public static double exp(double x)
        {
            const double invln2 = 1.44269504088896338700e+00;
            const double P1 = 1.66666666666666019037e-01;
            const double P2 = -2.77777777770155933842e-03;
            const double P3 = 6.61375632143793436117e-05;
            const double P4 = -1.65339022054652515390e-06;
            const double P5 = 4.13813679705723846039e-08;
            const double ln2HI0 = 6.93147180369123816490e-01, ln2HI1 = -6.93147180369123816490e-01;
            const double ln2LO0 = 1.90821492927058770002e-10, ln2LO1 = -1.90821492927058770002e-10;
            var xbits = bits(x);
            var hx = unchecked((int)(xbits >> 32));
            var xsb = (hx >> 31) & 1;
            hx &= 0x7fffffff;
            double hi = 0, lo = 0;
            int k;
            if (hx >= 0x40862E42)
            {
                if (hx >= 0x7ff00000)
                {
                    if ((hx & 0xfffff) != 0 || (xbits & 0xFFFFFFFFL) != 0) return x + x;
                    return xsb == 0 ? x : 0.0;
                }
                if (x > 7.09782712893383973096e+02) return double.PositiveInfinity;
                if (x < -7.45133219101941108420e+02) return 0.0;
            }
            if (hx > 0x3fd62e42)
            {
                if (hx < 0x3FF0A2B2)
                {
                    if (x == 1.0) return 2.718281828459045;
                    hi = x - (xsb == 0 ? ln2HI0 : ln2HI1);
                    lo = xsb == 0 ? ln2LO0 : ln2LO1;
                    k = 1 - xsb - xsb;
                }
                else
                {
                    k = (int)(invln2 * x + (xsb == 0 ? 0.5 : -0.5));
                    double t = k;
                    hi = x - t * ln2HI0;
                    lo = t * ln2LO0;
                }
                x = hi - lo;
            }
            else if (hx < 0x3e300000)
            {
                return 1.0 + x;
            }
            else
            {
                k = 0;
            }
            var t2 = x * x;
            var twopk = k >= -1021 ? dbl((long)(0x3ff00000 + (k << 20)) << 32) : dbl((long)(0x3ff00000 + ((k + 1000) << 20)) << 32);
            var c = x - t2 * (P1 + t2 * (P2 + t2 * (P3 + t2 * (P4 + t2 * P5))));
            if (k == 0) return 1.0 - ((x * c) / (c - 2.0) - x);
            var y = 1.0 - ((lo - (x * c) / (2.0 - c)) - hi);
            if (k >= -1021)
            {
                if (k == 1024) return y * 2.0 * dbl(0x7fe00000L << 32);
                return y * twopk;
            }
            return y * twopk * dbl(0x01700000L << 32);
        }

        // ----------------------------------------------------------------------------------------- hash and rand

        private const uint HashSeed = 0x9e3779b9;
        private const double Inv32 = 1.0 / 4294967296.0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint mixHash(uint h, double n)
        {
            unchecked
            {
                h = (h ^ (uint)i32(n)) * 0x85ebca6bu;
                h ^= h >> 13;
                h *= 0xc2b2ae35u;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>32-bit integer hash of any number of numbers (each truncated to int32 first, like JS <c>n | 0</c>).</summary>
        public static uint hash(double a) => mixHash(HashSeed, a);
        public static uint hash(double a, double b) => mixHash(mixHash(HashSeed, a), b);
        public static uint hash(double a, double b, double c) => mixHash(mixHash(mixHash(HashSeed, a), b), c);
        public static uint hash(double a, double b, double c, double d) => mixHash(hash(a, b, c), d);
        public static uint hash(double a, double b, double c, double d, double e) => mixHash(hash(a, b, c, d), e);
        public static uint hash(double a, double b, double c, double d, double e, double f) => mixHash(hash(a, b, c, d, e), f);

        public static uint hash(params double[] ns)
        {
            var h = HashSeed;
            foreach (var n in ns) h = mixHash(h, n);
            return h;
        }

        /// <summary>Deterministic random number in [0, 1) from numbers (seed, particle index, which value...).</summary>
        public static double rand(double a) => hash(a) * Inv32;
        public static double rand(double a, double b) => hash(a, b) * Inv32;
        public static double rand(double a, double b, double c) => hash(a, b, c) * Inv32;
        public static double rand(double a, double b, double c, double d) => hash(a, b, c, d) * Inv32;
        public static double rand(double a, double b, double c, double d, double e) => hash(a, b, c, d, e) * Inv32;
        public static double rand(double a, double b, double c, double d, double e, double f) => hash(a, b, c, d, e, f) * Inv32;
        public static double rand(params double[] ns) => hash(ns) * Inv32;

        /// <summary>A generator for one particle: rng(seed, i) gives the same numbers every frame.</summary>
        public static Rng rng(double a) => new Rng(hash(a));
        public static Rng rng(double a, double b) => new Rng(hash(a, b));
        public static Rng rng(double a, double b, double c) => new Rng(hash(a, b, c));
        public static Rng rng(double a, double b, double c, double d) => new Rng(hash(a, b, c, d));
        public static Rng rng(double a, double b, double c, double d, double e) => new Rng(hash(a, b, c, d, e));
        public static Rng rng(double a, double b, double c, double d, double e, double f) => new Rng(hash(a, b, c, d, e, f));
        public static Rng rng(params double[] ns) => new Rng(hash(ns));

        // ------------------------------------------------------------------------------------------------- noise

        /// <summary>Smooth 1D value noise in [-1, 1].</summary>
        public static double noise(double x, double seed = 0)
        {
            var i = Math.Floor(x);
            var f = x - i;
            var u = f * f * (3 - 2 * f);
            return lerp(rand(i, seed), rand(i + 1, seed), u) * 2 - 1;
        }

        /// <summary>Smooth 2D value noise in [-1, 1].</summary>
        public static double noise2(double x, double y, double seed = 0)
        {
            var ix = Math.Floor(x);
            var iy = Math.Floor(y);
            var fx = x - ix;
            var fy = y - iy;
            var ux = fx * fx * (3 - 2 * fx);
            var uy = fy * fy * (3 - 2 * fy);
            var a = rand(ix, iy, seed);
            var b = rand(ix + 1, iy, seed);
            var c = rand(ix, iy + 1, seed);
            var d = rand(ix + 1, iy + 1, seed);
            return lerp(lerp(a, b, ux), lerp(c, d, ux), uy) * 2 - 1;
        }

        /// <summary>Fractal 2D noise in about [-1, 1].</summary>
        public static double fbm(double x, double y, double seed = 0, double octaves = 3)
        {
            double s = 0, a = 0.5, n = 0;
            for (double o = 0; o < octaves; o++)
            {
                s += noise2(x, y, seed + o * 101) * a;
                n += a;
                x *= 2.03;
                y *= 2.03;
                a *= 0.5;
            }
            return s / n;
        }

        /// <summary>
        /// 2D value noise whose lattice repeats every px cells in x and py cells in y (0: no repeat). Scroll it by
        /// exactly py cells over a loop and the loop has no seam: tileNoise(x, y + phase * py, 0, py).
        /// </summary>
        public static double tileNoise(double x, double y, double px = 0, double py = 0, double seed = 0)
        {
            var ix = Math.Floor(x);
            var iy = Math.Floor(y);
            var fx = x - ix;
            var fy = y - iy;
            var ux = fx * fx * (3 - 2 * fx);
            var uy = fy * fy * (3 - 2 * fy);
            var x0 = truthy(px) ? wrap(ix, px) : ix;
            var x1 = truthy(px) ? wrap(ix + 1, px) : ix + 1;
            var y0 = truthy(py) ? wrap(iy, py) : iy;
            var y1 = truthy(py) ? wrap(iy + 1, py) : iy + 1;
            var a = rand(x0, y0, seed);
            var b = rand(x1, y0, seed);
            var c = rand(x0, y1, seed);
            var d = rand(x1, y1, seed);
            return lerp(lerp(a, b, ux), lerp(c, d, ux), uy) * 2 - 1;
        }

        /// <summary>Fractal tileNoise: every octave keeps the repeat, so scrolled fields still loop.</summary>
        public static double tileFbm(double x, double y, double px = 0, double py = 0, double seed = 0, double octaves = 3)
        {
            double s = 0, a = 0.5, n = 0, k = 1;
            for (double o = 0; o < octaves; o++)
            {
                s += tileNoise(x * k, y * k, px * k, py * k, seed + o * 101) * a;
                n += a;
                a *= 0.5;
                k *= 2;
            }
            return s / n;
        }

        /// <summary>Noise that loops: the same value at phase 0 and phase 1 (for seamless loops).</summary>
        public static double loopNoise(double phase, double radius = 1, double seed = 0)
        {
            var a = phase * TAU;
            return noise2(Math.Cos(a) * radius + 50, Math.Sin(a) * radius + 50, seed);
        }
    }
}
