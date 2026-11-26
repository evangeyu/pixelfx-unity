// Where JS takes "a number or a function" for a color or an alpha, C# takes an Ink (color) or an Amount (alpha,
// light amount, width). A plain value converts implicitly; a function is wrapped with colorFn(...) / alphaFn(...),
// because C# can't turn a lambda into a struct by itself. A function may take one argument or two; like JS, a
// one-argument function simply ignores the second.
//   p.circle(0, 0, 9, hex("#ff4020"));
//   p.circle(0, 0, 9, colorFn(d => at(R, 1 - d)), alphaFn((d, ang) => 1 - d * 0.6));
// Not a JS file: the C# shape of painter.js's `call(v, ...args)`.
using System;

namespace PixelFx
{
    /// <summary>A color, or a function of the shape's own coordinates giving one (0 draws nothing).</summary>
    public readonly struct Ink
    {
        public readonly int c;
        private readonly Func<double, int> _f1;
        private readonly Func<double, double, int> _f2;

        public Ink(int c) { this.c = c; _f1 = null; _f2 = null; }
        public Ink(Func<double, int> f) { c = 0; _f1 = f; _f2 = null; }
        public Ink(Func<double, double, int> f) { c = 0; _f1 = null; _f2 = f; }

        public bool isFn => _f1 != null || _f2 != null;

        /// <summary>JS call(c, u): a two-argument function gets NaN (JS undefined) for the second.</summary>
        public int At(double u) => _f1 != null ? _f1(u) : _f2 != null ? _f2(u, double.NaN) : c;

        /// <summary>JS call(c, u, v).</summary>
        public int At(double u, double v) => _f2 != null ? _f2(u, v) : _f1 != null ? _f1(u) : c;

        public static implicit operator Ink(int c) => new Ink(c);
        public static implicit operator Ink(Func<double, int> f) => new Ink(f);
        public static implicit operator Ink(Func<double, double, int> f) => new Ink(f);
    }

    /// <summary>An alpha (or light amount, or width), or a function giving one. default(Amount) is 1, the JS default.</summary>
    public readonly struct Amount
    {
        private readonly double _v;
        private readonly bool _set;
        private readonly Func<double, double> _f1;
        private readonly Func<double, double, double> _f2;

        public Amount(double v) { _v = v; _set = true; _f1 = null; _f2 = null; }
        public Amount(Func<double, double> f) { _v = 0; _set = true; _f1 = f; _f2 = null; }
        public Amount(Func<double, double, double> f) { _v = 0; _set = true; _f1 = null; _f2 = f; }

        public bool isFn => _f1 != null || _f2 != null;
        public double value => _set ? _v : 1;

        public double At(double u) => _f1 != null ? _f1(u) : _f2 != null ? _f2(u, double.NaN) : value;
        public double At(double u, double v) => _f2 != null ? _f2(u, v) : _f1 != null ? _f1(u) : value;

        public static implicit operator Amount(double v) => new Amount(v);
        public static implicit operator Amount(Func<double, double> f) => new Amount(f);
        public static implicit operator Amount(Func<double, double, double> f) => new Amount(f);
    }

    public static partial class Px
    {
        /// <summary>A color function of one coordinate (u, d, v ...).</summary>
        public static Ink colorFn(Func<double, int> f) => new Ink(f);
        /// <summary>A color function of two coordinates ((d, angle), (u, v), (x, y) ...).</summary>
        public static Ink colorFn(Func<double, double, int> f) => new Ink(f);
        /// <summary>An alpha (or width) function of one coordinate.</summary>
        public static Amount alphaFn(Func<double, double> f) => new Amount(f);
        /// <summary>An alpha function of two coordinates.</summary>
        public static Amount alphaFn(Func<double, double, double> f) => new Amount(f);

        /// <summary>JS `x || 1` for a number.</summary>
        public static double orOne(double x) => truthy(x) ? x : 1;
    }
}
