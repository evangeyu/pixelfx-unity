// JSON written the way JS's JSON.stringify(value, null, indent) writes it, numbers included, so a C# bake gives the very
// file the JS bake (hgame tools/pixelfx/bake.mjs) does.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PixelFx
{
    /// <summary>A JSON object that keeps its keys in the order they were added, like a JS object literal.</summary>
    public sealed class JsonObj : IEnumerable<KeyValuePair<string, object>>
    {
        private readonly List<KeyValuePair<string, object>> _kv = new List<KeyValuePair<string, object>>();

        public void Add(string k, object v)
        {
            for (var i = 0; i < _kv.Count; i++)
                if (_kv[i].Key == k)
                {
                    _kv[i] = new KeyValuePair<string, object>(k, v);
                    return;
                }
            _kv.Add(new KeyValuePair<string, object>(k, v));
        }

        public object this[string k]
        {
            set => Add(k, value);
        }

        public int Count => _kv.Count;
        public IEnumerator<KeyValuePair<string, object>> GetEnumerator() => _kv.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => _kv.GetEnumerator();
    }

    public static class Json
    {
        /// <summary>JSON.stringify(v, null, indent).</summary>
        public static string stringify(object v, int indent = 0)
        {
            var sb = new StringBuilder();
            write(sb, v, indent, 0);
            return sb.ToString();
        }

        /// <summary>A JS number as String(n) writes it: the shortest digits that read back the same.</summary>
        public static string num(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            if (v == 0) return "0";
            string s = null;
            for (var p = 1; p <= 17; p++)
            {
                s = v.ToString("E" + (p - 1), CultureInfo.InvariantCulture);
                if (double.Parse(s, CultureInfo.InvariantCulture) == v) break;
            }
            // s is d.dddE+xxx: digits and a decimal exponent
            var neg = s[0] == '-';
            if (neg) s = s.Substring(1);
            var ei = s.IndexOf('E');
            var mant = s.Substring(0, ei).Replace(".", "").TrimEnd('0');
            if (mant.Length == 0) mant = "0";
            var exp = int.Parse(s.Substring(ei + 1), CultureInfo.InvariantCulture);
            var k = mant.Length;
            var n = exp + 1; // the decimal point sits after n digits
            string o;
            if (k <= n && n <= 21) o = mant + new string('0', n - k);
            else if (0 < n && n <= 21) o = mant.Substring(0, n) + "." + mant.Substring(n);
            else if (-6 < n && n <= 0) o = "0." + new string('0', -n) + mant;
            else
            {
                var e = n - 1;
                var es = (e >= 0 ? "+" : "-") + Math.Abs(e).ToString(CultureInfo.InvariantCulture);
                o = k == 1 ? mant + "e" + es : mant.Substring(0, 1) + "." + mant.Substring(1) + "e" + es;
            }
            return neg ? "-" + o : o;
        }

        private static void str(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        private static void newline(StringBuilder sb, int indent, int depth)
        {
            if (indent <= 0) return;
            sb.Append('\n').Append(' ', indent * depth);
        }

        private static void write(StringBuilder sb, object v, int indent, int depth)
        {
            switch (v)
            {
                case null: sb.Append("null"); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case string s: str(sb, s); return;
                case double d: sb.Append(num(d)); return;
                case float f: sb.Append(num(f)); return;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); return;
                case long l: sb.Append(num(l)); return;
                case short sh: sb.Append(sh.ToString(CultureInfo.InvariantCulture)); return;
                case JsonObj jo:
                    writeObj(sb, jo, indent, depth);
                    return;
                case IDictionary<string, object> dict:
                {
                    var o = new JsonObj();
                    foreach (var kv in dict) o.Add(kv.Key, kv.Value);
                    writeObj(sb, o, indent, depth);
                    return;
                }
                case IEnumerable list:
                {
                    var items = new List<object>();
                    foreach (var x in list) items.Add(x);
                    if (items.Count == 0)
                    {
                        sb.Append("[]");
                        return;
                    }
                    sb.Append('[');
                    for (var i = 0; i < items.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        newline(sb, indent, depth + 1);
                        write(sb, items[i], indent, depth + 1);
                    }
                    newline(sb, indent, depth);
                    sb.Append(']');
                    return;
                }
                default: str(sb, v.ToString()); return;
            }
        }

        private static void writeObj(StringBuilder sb, JsonObj o, int indent, int depth)
        {
            var first = true;
            sb.Append('{');
            foreach (var kv in o)
            {
                // JSON.stringify leaves out undefined; a C# null is written as null
                if (!first) sb.Append(',');
                first = false;
                newline(sb, indent, depth + 1);
                str(sb, kv.Key);
                sb.Append(indent > 0 ? ": " : ":");
                write(sb, kv.Value, indent, depth + 1);
            }
            if (!first) newline(sb, indent, depth);
            sb.Append('}');
        }
    }
}
