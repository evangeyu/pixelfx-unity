// A pose, as JS has it: a plain object whose keys are optional (see poses.js for what they mean). Numbers move between
// keys of an act, everything else (weapon names, flags) changes at the later key, and a number and a flag are not the
// same thing there (`ghost: 1` carries over, `ghost: true` doesn't), so a Pose keeps JS's value kinds: numbers are
// stored as double, flags as bool, names as string. A missing key, or one set to null, is JS undefined.
//   new Pose { ["crouch"] = 3, ["fx"] = 11, ["weapon"] = "sword", ["two"] = true }
//   Pose.of("crouch", 3, "fx", 11)
// port-of: src/core/poses.js@c6a9daa3b945405b53d7d49ff072bb0a8499f1e8 (READY)
using System;
using System.Collections;
using System.Collections.Generic;

namespace PixelFx
{
    public sealed class Pose : IEnumerable<KeyValuePair<string, object>>
    {
        // .NET's Dictionary keeps insertion order while nothing is removed, and nothing is: like a JS object's keys
        private readonly Dictionary<string, object> _d = new Dictionary<string, object>();

        public Pose() { }

        /// <summary>A pose from key, value pairs: Pose.of("fx", 11, "fy", -21).</summary>
        public static Pose of(params object[] kv)
        {
            var p = new Pose();
            for (var i = 0; i + 1 < kv.Length; i += 2) p[(string)kv[i]] = kv[i + 1];
            return p;
        }

        private static object norm(object v) => v switch
        {
            int i => (double)i,
            float f => (double)f,
            long l => (double)l,
            short s => (double)s,
            _ => v,
        };

        /// <summary>p[k]: a double, bool, string, or null (undefined).</summary>
        public object this[string k]
        {
            get => _d.TryGetValue(k, out var v) ? v : null;
            set => _d[k] = norm(value);
        }

        public void Add(string k, object v) => this[k] = v;

        public IEnumerable<string> Keys => _d.Keys;
        public int Count => _d.Count;

        /// <summary>Not undefined.</summary>
        public bool has(string k) => _d.TryGetValue(k, out var v) && v != null;

        /// <summary>typeof p[k] === "number".</summary>
        public bool isNum(string k) => _d.TryGetValue(k, out var v) && v is double;

        /// <summary>p[k] in arithmetic: undefined (and a name) is NaN, a flag 0 or 1.</summary>
        public double num(string k) => _d.TryGetValue(k, out var v) ? toNum(v) : double.NaN;

        /// <summary>p[k] ?? def, in arithmetic.</summary>
        public double num(string k, double def) => _d.TryGetValue(k, out var v) && v != null ? toNum(v) : def;

        internal static double toNum(object v) => v switch
        {
            double d => d,
            bool b => b ? 1 : 0,
            null => double.NaN,
            string s => double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : (s.Trim().Length == 0 ? 0 : double.NaN),
            _ => double.NaN,
        };

        /// <summary>Truthiness of p[k].</summary>
        public bool flag(string k) => Px.truthyObj(this[k]);

        public string str(string k) => this[k] as string;

        /// <summary>{ ...this }.</summary>
        public Pose copy()
        {
            var p = new Pose();
            foreach (var kv in _d) p._d[kv.Key] = kv.Value;
            return p;
        }

        /// <summary>{ ...this, ...b }.</summary>
        public Pose with(Pose b)
        {
            var p = copy();
            if (b != null)
                foreach (var kv in b._d) p._d[kv.Key] = kv.Value;
            return p;
        }

        public IEnumerator<KeyValuePair<string, object>> GetEnumerator() => _d.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _d.GetEnumerator();
    }

    public static partial class Px
    {
        /// <summary>The stance acts start from (poses.js).</summary>
        public static readonly Pose READY = Pose.of("crouch", 3, "fx", 11, "fy", -21, "bx", 9, "by", -21, "ffx", 7, "fbx", -7);
    }
}
