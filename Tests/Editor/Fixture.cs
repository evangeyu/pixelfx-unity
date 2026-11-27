using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace PixelFx.Tests
{
    /// <summary>
    /// Reference data recorded from the JS core (Tests/Fixtures/core.json, written by Tools~/ref.mjs --fixtures until M4;
    /// frozen since, and partly retired in M5 with the V8-exact math). Golden data for effects and bakes is in Tests/Golden.
    /// Every non-integer number is stored as its exact bytes, <c>{ "$d": "&lt;little-endian hex&gt;" }</c>.
    /// </summary>
    internal static class Fixture
    {
        public const string PackageRoot = "Packages/com.pixelfx.unity";

        private static JObject _core;

        public static JObject Core => _core ??= Load("core.json");

        public static JObject Load(string name)
        {
            var path = Path.GetFullPath($"{PackageRoot}/Tests/Fixtures/{name}");
            if (!File.Exists(path)) Assert.Inconclusive($"fixture missing: {path}");
            return JObject.Parse(File.ReadAllText(path));
        }

        /// <summary>A number from the fixtures: an integer, or exact bytes.</summary>
        public static double D(JToken t)
        {
            if (t.Type == JTokenType.Object)
            {
                var hex = (string)t["$d"];
                var b = new byte[8];
                for (var i = 0; i < 8; i++) b[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
                return BitConverter.ToDouble(b, 0);
            }
            if (t.Type == JTokenType.Integer) return (long)t;
            if (t.Type == JTokenType.Boolean) return (bool)t ? 1 : 0;
            return (double)t;
        }

        public static int I(JToken t) => unchecked((int)(long)t);

        public static int[] Ints(JToken t)
        {
            var a = (JArray)t;
            var r = new int[a.Count];
            for (var i = 0; i < r.Length; i++) r[i] = I(a[i]);
            return r;
        }

        /// <summary>Exactly equal (0 equals -0; NaN equals NaN).</summary>
        public static bool Same(double a, double b) => a == b || (double.IsNaN(a) && double.IsNaN(b));

        /// <summary>Equal but for the last bits: sin/cos/pow come from the C library here and from V8's fdlibm there.</summary>
        public static bool Ulp(double a, double b) => Same(a, b) || Math.Abs(a - b) <= 4e-16 * Math.Max(1, Math.Abs(b));

        public static string Show(double v) => v.ToString("R");
    }

    /// <summary>Collects failures so one test reports every mismatch, not only the first.</summary>
    internal sealed class Checks
    {
        private readonly List<string> _fails = new();
        private int _count;

        public void That(bool ok, string what)
        {
            _count++;
            if (!ok) _fails.Add(what);
        }

        public void Done()
        {
            if (_fails.Count == 0) return;
            var shown = _fails.Count > 30 ? _fails.GetRange(0, 30) : _fails;
            Assert.Fail($"{_fails.Count} of {_count} checks failed:\n{string.Join("\n", shown)}");
        }
    }
}
