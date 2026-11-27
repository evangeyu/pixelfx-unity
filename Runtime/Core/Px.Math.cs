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
        public static double bump(double t, double t0, double t1) => t <= t0 || t >= t1 ? 0 : sin(Math.PI * seg(t, t0, t1));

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

        // fdlibm's acos/asin coefficients (e_acos.c, e_asin.c), from their bit patterns
        private static readonly double AS_pi = dbl(0x400921FB54442D18L), AS_pio2_hi = dbl(0x3FF921FB54442D18L), AS_pio2_lo = dbl(0x3C91A62633145C07L), AS_pio4_hi = dbl(0x3FE921FB54442D18L);
        private static readonly double AS_pS0 = dbl(0x3FC5555555555555L), AS_pS1 = dbl(unchecked((long)0xBFD4D61203EB6F7DUL)), AS_pS2 = dbl(0x3FC9C1550E884455L);
        private static readonly double AS_pS3 = dbl(unchecked((long)0xBFA48228B5688F3BUL)), AS_pS4 = dbl(0x3F49EFE07501B288L), AS_pS5 = dbl(0x3F023DE10DFDF709L);
        private static readonly double AS_qS1 = dbl(unchecked((long)0xC0033A271C8A2D4BUL)), AS_qS2 = dbl(0x40002AE59C598AC8L), AS_qS3 = dbl(unchecked((long)0xBFE6066C1B8D0159UL)), AS_qS4 = dbl(0x3FB3B8C5B12E9282L);

        private static double asR(double z) => z * (AS_pS0 + z * (AS_pS1 + z * (AS_pS2 + z * (AS_pS3 + z * (AS_pS4 + z * AS_pS5)))));
        private static double asQ(double z) => 1.0 + z * (AS_qS1 + z * (AS_qS2 + z * (AS_qS3 + z * AS_qS4)));
        private static double hiOnly(double x) => dbl(bits(x) & unchecked((long)0xFFFFFFFF00000000UL));

        /// <summary>
        /// JS Math.acos, bit for bit: fdlibm's acos as V8 has it (src/base/ieee754.cc). Math.Acos is the C library's and
        /// differs in the last bit for about one input in fifteen.
        /// </summary>
        public static double acos(double x)
        {
            var xb = bits(x);
            var hx = unchecked((int)(xb >> 32));
            var ix = hx & 0x7fffffff;
            if (ix >= 0x3ff00000)
            {
                if (((ix - 0x3ff00000) | (int)(xb & 0xFFFFFFFFL)) == 0) return hx > 0 ? 0.0 : AS_pi + 2.0 * AS_pio2_lo;
                return double.NaN;
            }
            if (ix < 0x3fe00000)
            {
                if (ix <= 0x3c600000) return AS_pio2_hi + AS_pio2_lo;
                var z = x * x;
                var r = asR(z) / asQ(z);
                return AS_pio2_hi - (x - (AS_pio2_lo - x * r));
            }
            if (hx < 0)
            {
                var z = (1.0 + x) * 0.5;
                double p = asR(z), q = asQ(z), s = Math.Sqrt(z), r = p / q, w = r * s - AS_pio2_lo;
                return AS_pi - 2.0 * (s + w);
            }
            else
            {
                var z = (1.0 - x) * 0.5;
                var s = Math.Sqrt(z);
                var df = hiOnly(s);
                var c = (z - df * df) / (s + df);
                double p = asR(z), q = asQ(z), r = p / q, w = r * s + c;
                return 2.0 * (df + w);
            }
        }

        /// <summary>JS Math.asin, bit for bit: fdlibm's asin as V8 has it. Math.Asin differs in the last bit now and then.</summary>
        public static double asin(double x)
        {
            var xb = bits(x);
            var hx = unchecked((int)(xb >> 32));
            var ix = hx & 0x7fffffff;
            if (ix >= 0x3ff00000)
            {
                if (((ix - 0x3ff00000) | (int)(xb & 0xFFFFFFFFL)) == 0) return x * AS_pio2_hi + x * AS_pio2_lo;
                return double.NaN;
            }
            if (ix < 0x3fe00000)
            {
                if (ix < 0x3e400000) return x;
                var tt = x * x;
                var ww = asR(tt) / asQ(tt);
                return x + x * ww;
            }
            var w = 1.0 - Math.Abs(x);
            var t = w * 0.5;
            double p = asR(t), q = asQ(t), s = Math.Sqrt(t);
            if (ix >= 0x3FEF3333)
            {
                w = p / q;
                t = AS_pio2_hi - (2.0 * (s + s * w) - AS_pio2_lo);
            }
            else
            {
                w = hiOnly(s);
                var c = (t - w * w) / (s + w);
                var r = p / q;
                p = 2.0 * s * r - (AS_pio2_lo - 2.0 * c);
                q = AS_pio4_hi - 2.0 * w;
                t = AS_pio4_hi - (p - q);
            }
            return hx > 0 ? t : -t;
        }

        private static readonly double[] AT_hi = { dbl(0x3FDDAC670561BB4FL), dbl(0x3FE921FB54442D18L), dbl(0x3FEF730BD281F69BL), dbl(0x3FF921FB54442D18L) };
        private static readonly double[] AT_lo = { dbl(0x3C7A2B7F222F65E2L), dbl(0x3C81A62633145C07L), dbl(0x3C7007887AF0CBBDL), dbl(0x3C91A62633145C07L) };
        private static readonly double[] AT_T =
        {
            dbl(0x3FD555555555550DL), dbl(unchecked((long)0xBFC999999998EBC4UL)), dbl(0x3FC24924920083FFL), dbl(unchecked((long)0xBFBC71C6FE231671UL)),
            dbl(0x3FB745CDC54C206EL), dbl(unchecked((long)0xBFB3B0F2AF749A6DUL)), dbl(0x3FB10D66A0D03D51L), dbl(unchecked((long)0xBFADDE2D52DEFD9AUL)),
            dbl(0x3FA97B4B24760DEBL), dbl(unchecked((long)0xBFA2B4442C6A6C2FUL)), dbl(0x3F90AD3AE322DA11L),
        };

        /// <summary>
        /// JS Math.atan, bit for bit: fdlibm's atan as V8 has it (src/base/ieee754.cc). Math.Atan is the C library's and
        /// differs in the last bit for a few inputs in a hundred.
        /// </summary>
        public static double atan(double x)
        {
            var hx = unchecked((int)(bits(x) >> 32));
            var ix = hx & 0x7fffffff;
            int id;
            if (ix >= 0x44100000)
            {
                if (double.IsNaN(x)) return x + x;
                return hx > 0 ? AT_hi[3] + AT_lo[3] : -AT_hi[3] - AT_lo[3];
            }
            if (ix < 0x3fdc0000)
            {
                if (ix < 0x3e400000) return x;
                id = -1;
            }
            else
            {
                x = Math.Abs(x);
                if (ix < 0x3ff30000)
                {
                    if (ix < 0x3fe60000)
                    {
                        id = 0;
                        x = (2.0 * x - 1.0) / (2.0 + x);
                    }
                    else
                    {
                        id = 1;
                        x = (x - 1.0) / (x + 1.0);
                    }
                }
                else if (ix < 0x40038000)
                {
                    id = 2;
                    x = (x - 1.5) / (1.0 + 1.5 * x);
                }
                else
                {
                    id = 3;
                    x = -1.0 / x;
                }
            }
            double z = x * x, w = z * z;
            var s1 = z * (AT_T[0] + w * (AT_T[2] + w * (AT_T[4] + w * (AT_T[6] + w * (AT_T[8] + w * AT_T[10])))));
            var s2 = w * (AT_T[1] + w * (AT_T[3] + w * (AT_T[5] + w * (AT_T[7] + w * AT_T[9]))));
            if (id < 0) return x - x * (s1 + s2);
            z = AT_hi[id] - ((x * (s1 + s2) - AT_lo[id]) - x);
            return hx < 0 ? -z : z;
        }

        private static readonly double[] TN_T =
        {
            3.33333333333334091986e-01, 1.33333333333201242699e-01, 5.39682539762260521377e-02, 2.18694882948595424599e-02,
            8.86323982359930005737e-03, 3.59207910759131235356e-03, 1.45620945432529025516e-03, 5.88041240820264096874e-04,
            2.46463134818469906812e-04, 7.81794442939557092300e-05, 7.14072491382608190305e-05, -1.85586374855275456654e-05,
            2.59073051863633712884e-05,
        };
        private const double TN_pio4 = 7.85398163397448278999e-01, TN_pio4lo = 3.06161699786838301793e-17;
        private const double RP_invpio2 = 6.36619772367581382433e-01, RP_pio2_1 = 1.57079632673412561417e+00, RP_pio2_1t = 6.07710050650619224932e-11;
        private const double RP_pio2_2 = 6.07710050630396597660e-11, RP_pio2_2t = 2.02226624879595063154e-21;
        private const double RP_pio2_3 = 2.02226624871116645580e-21, RP_pio2_3t = 8.47842766036889956997e-32;

        // fdlibm's __kernel_tan: tan(x + y) for |x| <= pi/4 (iy 1), or -1/tan(x + y) (iy -1)
        private static double kernelTan(double x, double y, int iy)
        {
            var hx = unchecked((int)(bits(x) >> 32));
            var ix = hx & 0x7fffffff;
            double z, r, v, w, s;
            if (ix < 0x3e300000 && (int)x == 0)
            {
                var low = unchecked((int)(bits(x) & 0xFFFFFFFFL));
                if (((ix | low) | (iy + 1)) == 0) return 1.0 / Math.Abs(x);
                if (iy == 1) return x;
                w = x + y;
                z = hiOnly(w);
                v = y - (z - x);
                double a0 = -1.0 / w, t0 = hiOnly(a0);
                s = 1.0 + t0 * z;
                return t0 + a0 * (s + t0 * v);
            }
            if (ix >= 0x3FE59428)
            {
                if (hx < 0)
                {
                    x = -x;
                    y = -y;
                }
                z = TN_pio4 - x;
                w = TN_pio4lo - y;
                x = z + w;
                y = 0.0;
            }
            var T = TN_T;
            z = x * x;
            w = z * z;
            r = T[1] + w * (T[3] + w * (T[5] + w * (T[7] + w * (T[9] + w * T[11]))));
            v = z * (T[2] + w * (T[4] + w * (T[6] + w * (T[8] + w * (T[10] + w * T[12])))));
            s = z * x;
            r = y + z * (s * (r + v) + y);
            r += T[0] * s;
            w = x + r;
            if (ix >= 0x3FE59428)
            {
                v = iy;
                return (1 - ((hx >> 30) & 2)) * (v - 2.0 * (x - (w * w / (w + v) - r)));
            }
            if (iy == 1) return w;
            z = hiOnly(w);
            v = r - (z - x);
            double a = -1.0 / w, t = hiOnly(a);
            s = 1.0 + t * z;
            return t + a * (s + t * v);
        }

        // fdlibm's __ieee754_rem_pio2 for |x| up to 2^19 * pi/2: x - n * pi/2 as y0 + y1, and n. Larger: n = int.MinValue.
        private static int remPio2(double x, out double y0, out double y1)
        {
            var hx = unchecked((int)(bits(x) >> 32));
            var ix = hx & 0x7fffffff;
            if (ix < 0x4002d97c)
            {
                double z;
                if (hx > 0)
                {
                    z = x - RP_pio2_1;
                    if (ix != 0x3ff921fb)
                    {
                        y0 = z - RP_pio2_1t;
                        y1 = (z - y0) - RP_pio2_1t;
                    }
                    else
                    {
                        z -= RP_pio2_2;
                        y0 = z - RP_pio2_2t;
                        y1 = (z - y0) - RP_pio2_2t;
                    }
                    return 1;
                }
                z = x + RP_pio2_1;
                if (ix != 0x3ff921fb)
                {
                    y0 = z + RP_pio2_1t;
                    y1 = (z - y0) + RP_pio2_1t;
                }
                else
                {
                    z += RP_pio2_2;
                    y0 = z + RP_pio2_2t;
                    y1 = (z - y0) + RP_pio2_2t;
                }
                return -1;
            }
            if (ix <= 0x413921fb)
            {
                var t = Math.Abs(x);
                var n = (int)(t * RP_invpio2 + 0.5);
                double fn = n, r = t - fn * RP_pio2_1, w = fn * RP_pio2_1t;
                var j = ix >> 20;
                y0 = r - w;
                var i = j - (int)(((uint)(bits(y0) >> 32) >> 20) & 0x7ff);
                if (i > 16)
                {
                    t = r;
                    w = fn * RP_pio2_2;
                    r = t - w;
                    w = fn * RP_pio2_2t - ((t - r) - w);
                    y0 = r - w;
                    i = j - (int)(((uint)(bits(y0) >> 32) >> 20) & 0x7ff);
                    if (i > 49)
                    {
                        t = r;
                        w = fn * RP_pio2_3;
                        r = t - w;
                        w = fn * RP_pio2_3t - ((t - r) - w);
                        y0 = r - w;
                    }
                }
                y1 = (r - y0) - w;
                if (hx < 0)
                {
                    y0 = -y0;
                    y1 = -y1;
                    return -n;
                }
                return n;
            }
            y0 = y1 = 0;
            return int.MinValue;
        }

        /// <summary>
        /// JS Math.tan, bit for bit: fdlibm's tan as V8 has it (src/base/ieee754.cc). Math.Tan is the C library's and
        /// differs in the last bit for a few inputs in a hundred. Past 2^19 * pi/2 (never in an effect) it falls back to Math.Tan.
        /// </summary>
        public static double tan(double x)
        {
            var ix = unchecked((int)(bits(x) >> 32)) & 0x7fffffff;
            if (ix <= 0x3fe921fb) return kernelTan(x, 0.0, 1);
            if (ix >= 0x7ff00000) return x - x;
            var n = remPio2(x, out var y0, out var y1);
            if (n == int.MinValue) return Math.Tan(x);
            return kernelTan(y0, y1, 1 - ((n & 1) << 1));
        }

        private static readonly double SC_S1 = dbl(unchecked((long)0xBFC5555555555549UL)), SC_S2 = dbl(0x3F8111111110F8A6L),
            SC_S3 = dbl(unchecked((long)0xBF2A01A019C161D5UL)), SC_S4 = dbl(0x3EC71DE357B1FE7DL),
            SC_S5 = dbl(unchecked((long)0xBE5AE5E68A2B9CEBUL)), SC_S6 = dbl(0x3DE5D93A5ACFD57CL);
        private static readonly double SC_C1 = dbl(0x3FA555555555554CL), SC_C2 = dbl(unchecked((long)0xBF56C16C16C15177UL)),
            SC_C3 = dbl(0x3EFA01A019CB1590L), SC_C4 = dbl(unchecked((long)0xBE927E4F809C52ADUL)),
            SC_C5 = dbl(0x3E21EE9EBDB4B1C4L), SC_C6 = dbl(unchecked((long)0xBDA8FAE9BE8838D4UL));

        // fdlibm's __kernel_sin: sin(x + y) for |x| <= pi/4 (iy == 0 if y == 0)
        private static double kernelSin(double x, double y, int iy)
        {
            var ix = unchecked((int)(bits(x) >> 32)) & 0x7fffffff;
            if (ix < 0x3e400000 && (int)x == 0) return x;
            double z = x * x, v = z * x;
            var r = SC_S2 + z * (SC_S3 + z * (SC_S4 + z * (SC_S5 + z * SC_S6)));
            if (iy == 0) return x + v * (SC_S1 + z * r);
            return x - ((z * (0.5 * y - v * r) - y) - v * SC_S1);
        }

        // fdlibm's __kernel_cos: cos(x + y) for |x| <= pi/4
        private static double kernelCos(double x, double y)
        {
            var ix = unchecked((int)(bits(x) >> 32)) & 0x7fffffff;
            if (ix < 0x3e400000 && (int)x == 0) return 1.0;
            var z = x * x;
            var r = z * (SC_C1 + z * (SC_C2 + z * (SC_C3 + z * (SC_C4 + z * (SC_C5 + z * SC_C6)))));
            if (ix < 0x3FD33333) return 1.0 - (0.5 * z - (z * r - x * y));
            double qx = ix > 0x3fe90000 ? 0.28125 : dbl((long)(ix - 0x00200000) << 32);
            double hz = 0.5 * z - qx, a = 1.0 - qx;
            return a - (hz - (z * r - x * y));
        }

        /// <summary>
        /// JS Math.sin, bit for bit: fdlibm's sin as V8 has it (src/base/ieee754.cc). Math.Sin is the C library's and
        /// differs in the last bit on glibc 2.28+ (and Windows/macOS). Past 2^19 * pi/2 (never in an effect) falls back to Math.Sin.
        /// </summary>
        public static double sin(double x)
        {
            var ix = unchecked((int)(bits(x) >> 32)) & 0x7fffffff;
            if (ix <= 0x3fe921fb) return kernelSin(x, 0.0, 0);
            if (ix >= 0x7ff00000) return x - x;
            var n = remPio2(x, out var y0, out var y1);
            if (n == int.MinValue) return Math.Sin(x);
            return (n & 3) switch
            {
                0 => kernelSin(y0, y1, 1),
                1 => kernelCos(y0, y1),
                2 => -kernelSin(y0, y1, 1),
                _ => -kernelCos(y0, y1),
            };
        }

        /// <summary>
        /// JS Math.cos, bit for bit: fdlibm's cos as V8 has it (src/base/ieee754.cc). Math.Cos is the C library's and
        /// differs in the last bit on glibc 2.28+ (and Windows/macOS). Past 2^19 * pi/2 (never in an effect) falls back to Math.Cos.
        /// </summary>
        public static double cos(double x)
        {
            var ix = unchecked((int)(bits(x) >> 32)) & 0x7fffffff;
            if (ix <= 0x3fe921fb) return kernelCos(x, 0.0);
            if (ix >= 0x7ff00000) return x - x;
            var n = remPio2(x, out var y0, out var y1);
            if (n == int.MinValue) return Math.Cos(x);
            return (n & 3) switch
            {
                0 => kernelCos(y0, y1),
                1 => -kernelSin(y0, y1, 1),
                2 => -kernelCos(y0, y1),
                _ => kernelSin(y0, y1, 1),
            };
        }

        /// <summary>
        /// JS Math.pow / `a ** b` as Node 24 (V8's use_std_math_pow) computes it on Linux: special-cases y == 2 as x * x
        /// and y == 0.5 as sqrt (glibc 2.41's libm.pow(x, 2) can differ from x * x by 1 ulp), else Math.Pow.
        /// </summary>
        public static double pow(double x, double y)
        {
            if (double.IsNaN(y) || (double.IsInfinity(y) && Math.Abs(x) == 1)) return double.NaN;
            if (y == 2) return x * x;
            if (y == 0.5) return double.IsInfinity(x) ? double.PositiveInfinity : (x + 0.0 >= 0 ? Math.Sqrt(x + 0.0) : double.NaN);
            return Math.Pow(x, y);
        }

        private static readonly double LG_ln2_hi = dbl(0x3FE62E42FEE00000L), LG_ln2_lo = dbl(0x3DEA39EF35793C76L), LG_two54 = dbl(0x4350000000000000L);
        private static readonly double LG_1 = dbl(0x3FE5555555555593L), LG_2 = dbl(0x3FD999999997FA04L), LG_3 = dbl(0x3FD2492494229359L), LG_4 = dbl(0x3FCC71C51D8E78AFL);
        private static readonly double LG_5 = dbl(0x3FC7466496CB03DEL), LG_6 = dbl(0x3FC39A09D078C69FL), LG_7 = dbl(0x3FC2F112DF3E5244L);

        /// <summary>
        /// JS Math.log, bit for bit: fdlibm's log as V8 has it (src/base/ieee754.cc). Math.Log is the C library's and
        /// differs in the last bit for a few inputs in a hundred.
        /// </summary>
        public static double log(double x)
        {
            var b = bits(x);
            int hx = unchecked((int)(b >> 32)), lx = unchecked((int)b), k = 0;
            if (hx < 0x00100000)
            {
                if (((hx & 0x7fffffff) | lx) == 0) return double.NegativeInfinity; // log(+-0)
                if (hx < 0) return double.NaN; // log(-x)
                // subnormal: scale up x
                k -= 54;
                x *= LG_two54;
                hx = unchecked((int)(bits(x) >> 32));
            }
            if (hx >= 0x7ff00000) return x + x;
            k += (hx >> 20) - 1023;
            hx &= 0x000fffff;
            var i = (hx + 0x95f64) & 0x100000;
            // normalize x or x/2
            x = dbl(((long)(hx | (i ^ 0x3ff00000)) << 32) | (bits(x) & 0xFFFFFFFFL));
            k += i >> 20;
            var f = x - 1.0;
            double dk, R;
            if ((0x000fffff & (2 + hx)) < 3)
            {
                // -2^-20 <= f < 2^-20
                if (f == 0)
                {
                    if (k == 0) return 0;
                    dk = k;
                    return dk * LG_ln2_hi + dk * LG_ln2_lo;
                }
                R = f * f * (0.5 - 0.33333333333333333 * f);
                if (k == 0) return f - R;
                dk = k;
                return dk * LG_ln2_hi - ((R - dk * LG_ln2_lo) - f);
            }
            var s = f / (2.0 + f);
            dk = k;
            var z = s * s;
            i = hx - 0x6147a;
            var w = z * z;
            var j = 0x6b851 - hx;
            double t1 = w * (LG_2 + w * (LG_4 + w * LG_6)), t2 = z * (LG_1 + w * (LG_3 + w * (LG_5 + w * LG_7)));
            i |= j;
            R = t2 + t1;
            if (i > 0)
            {
                var hfsq = 0.5 * f * f;
                if (k == 0) return f - (hfsq - s * (hfsq + R));
                return dk * LG_ln2_hi - ((hfsq - (s * (hfsq + R) + dk * LG_ln2_lo)) - f);
            }
            if (k == 0) return f - s * (f - R);
            return dk * LG_ln2_hi - ((s * (f - R) - dk * LG_ln2_lo) - f);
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
            return noise2(cos(a) * radius + 50, sin(a) * radius + 50, seed);
        }
    }
}
