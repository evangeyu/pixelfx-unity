// Frames and live effect instances.
//
// An effect is a class deriving from Effect (the JS module): `meta` is the JS `export const meta`, draw() the JS
// draw(p, t, o), drawBack() the JS drawBack. A simulated effect (JS `create(o)` returning { update, draw, drawBack })
// keeps what the JS closure captured as fields, sets them up in create(o) and steps them in update(dt, o); its draw
// and drawBack get the same (p, t, o) arguments. createFx(new MyEffect(), o) makes a live instance: one Effect
// object per instance.
// Options are a JS object here too (Opts: string keys, values double / bool / string / string[] / int[] / ...);
// read them with o.num("radius"), o.flag("flip"), o.color("tint"), o.colors("palette").
// port-of: src/core/fx.js@1acacba6e8cf7c7ded76c5cfc8b02c128f8f1fc7
using System;
using System.Collections;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx
{
    /// <summary>An effect's options: a JS object. Missing keys read as JS undefined (null).</summary>
    public sealed class Opts : Dictionary<string, object>
    {
        public Opts() { }
        public Opts(IDictionary<string, object> d) : base(d) { }

        /// <summary>o[k], or null (JS undefined).</summary>
        public object get(string k) => TryGetValue(k, out var v) ? v : null;
        public bool has(string k) => TryGetValue(k, out var v) && v != null;

        /// <summary>JS `o[k] ?? def` for a number.</summary>
        public double num(string k, double def = 0)
        {
            var v = get(k);
            return v switch
            {
                null => def,
                double d => d,
                float f => f,
                int i => i,
                long l => l,
                bool b => b ? 1 : 0,
                _ => Convert.ToDouble(v),
            };
        }

        /// <summary>JS truthiness of o[k] (`!!o[k]`).</summary>
        public bool flag(string k) => truthyObj(get(k));

        public string str(string k, string def = null) => get(k) as string ?? def;

        /// <summary>hex(o[k]): a "#rrggbb" string or a color number.</summary>
        public int color(string k, int def = 0)
        {
            var v = get(k);
            return v switch
            {
                null => def,
                string s => hex(s),
                int c => c,
                uint u => unchecked((int)u),
                double d => i32(d),
                _ => def,
            };
        }

        /// <summary>o[k] as a list of colors (hex strings or numbers, as JS ramps are), or null.</summary>
        public int[] colors(string k) => colorList(get(k));

        public T as_<T>(string k) where T : class => get(k) as T;

        public Opts clone() => new Opts(this);
    }

    /// <summary>An effect's `meta`, with the defaults the tools assume.</summary>
    public sealed class Meta
    {
        public string name = "";
        public string desc = "";
        public string[] tags = Array.Empty<string>();
        /// <summary>[w, h] of the canvas the effect is drawn on.</summary>
        public double[] size = { 64, 64 };
        /// <summary>[x, y] of its origin in that canvas.</summary>
        public double[] origin = { 32, 32 };
        public double duration = 1;
        public bool loop;
        public double fps = 30;
        public string bg = "dark";
        /// <summary>0: no actor, 1 or 2: a stock actor is passed in o["actor"] unless the caller gives one.</summary>
        public int actor;
        public Opts options = new Opts();
    }

    /// <summary>
    /// An effect module. Pure effects override draw (and drawBack); simulated ones also create and update. The base
    /// update and drawBack do nothing, which is what JS does when the module has none.
    /// </summary>
    public abstract class Effect
    {
        public abstract Meta meta { get; }

        /// <summary>The body of the JS create(o): set up state. Called once by createFx.</summary>
        public virtual void create(Opts o) { }

        /// <summary>One simulation step (createFx calls it at 120 Hz or finer).</summary>
        public virtual void update(double dt, Opts o) { }

        /// <summary>What goes in front of a character, at time t.</summary>
        public abstract void draw(Painter p, double t, Opts o);

        /// <summary>What goes behind a character.</summary>
        public virtual void drawBack(Painter p, double t, Opts o) { }

        /// <summary>The JS `export const act`: the effect performed (see Act.cs), or null.</summary>
        public virtual Act act => null;

        /// <summary>The JS `export function actorAlpha(t, o)`: how visible the stand-in character is at t.</summary>
        public virtual double actorAlpha(double t, Opts o) => 1;
    }

    /// <summary>A live instance of an effect: update(dt), draw(frame, layer), stop(), done().</summary>
    public sealed class FxInstance
    {
        private const double FADE = 0.3;

        public readonly Meta meta;
        public readonly Opts options;
        public readonly Effect impl;
        private readonly double D;
        private double _t;
        private double _stopAt = double.PositiveInfinity;

        public double t => _t;

        internal FxInstance(Effect mod, Opts o)
        {
            meta = mod.meta ?? new Meta();
            options = resolveOptions(meta, o);
            impl = mod;
            impl.create(options);
            D = meta.duration;
        }

        public void update(double dt)
        {
            _t += dt;
            // simulations step at 120 Hz or finer whatever the caller's frame rate, so they look the same everywhere
            var n = Math.Max(1, Math.Ceiling(dt * 120 - 1e-9));
            for (var i = 0; i < n; i++) impl.update(dt / n, options);
        }

        /// <summary>draw(frame, "back") draws what goes behind a character, "front" what goes in front, null both.</summary>
        public void draw(Frame frame, string layer = null)
        {
            var p = painterFor(frame);
            p.place(options.num("x"), options.num("y"), options.flag("flip"), options.num("angle"));
            p.fade = double.IsPositiveInfinity(_stopAt) ? 1 : clamp(1 - (_t - _stopAt) / FADE);
            p.lightK = options.num("light", 1);
            var tt = meta.loop ? _t % D : Math.Min(_t, D);
            if (layer != "front")
            {
                p.layer = "back";
                impl.drawBack(p, tt, options);
            }
            if (layer != "back")
            {
                p.layer = "front";
                impl.draw(p, tt, options);
            }
        }

        /// <summary>Let it end: loops fade out, one-shots cut short.</summary>
        public void stop()
        {
            if (double.IsPositiveInfinity(_stopAt)) _stopAt = _t;
        }

        public bool done() => _t - _stopAt >= FADE || (!meta.loop && _t >= D);
    }

    public static partial class Px
    {
        /// <summary>JS truthiness of any value.</summary>
        public static bool truthyObj(object v) => v switch
        {
            null => false,
            bool b => b,
            double d => truthy(d),
            float f => truthy(f),
            int i => i != 0,
            long l => l != 0,
            uint u => u != 0,
            string s => s.Length > 0,
            _ => true,
        };

        private static bool isHexColor(string s)
        {
            if (s.Length < 4 || s.Length > 9 || s[0] != '#') return false;
            for (var i = 1; i < s.Length; i++)
            {
                var c = s[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return false;
            }
            return true;
        }

        private static bool isRamp(object v)
        {
            if (!(v is IList list) || v is string || list.Count == 0) return false;
            foreach (var c in list)
            {
                if (c is double || c is int || c is float || c is long || c is uint) continue;
                if (c is string s && isHexColor(s)) continue;
                return false;
            }
            return true;
        }

        /// <summary>A list of hex strings or color numbers as colors (null if v isn't a list).</summary>
        public static int[] colorList(object v)
        {
            if (v is int[] ints) return ints;
            if (!(v is IList list) || v is string) return null;
            var o = new int[list.Count];
            for (var i = 0; i < o.Length; i++)
            {
                var c = list[i];
                o[i] = c switch
                {
                    string s => hex(s),
                    int n => n,
                    uint u => unchecked((int)u),
                    double d => i32(d),
                    _ => 0,
                };
            }
            return o;
        }

        /// <summary>
        /// An effect's options: its defaults with the caller's on top. Any color ramp (palette, or another ramp option
        /// like dust or smoke) of a different length than its default is resampled to the default's length, so effects
        /// can index steps by number whatever a caller passes.
        /// </summary>
        public static Opts resolveOptions(Meta meta, Opts o = null)
        {
            o ??= new Opts();
            var defs = meta.options ?? new Opts();
            var opts = new Opts(defs);
            foreach (var kv in o) opts[kv.Key] = kv.Value;
            foreach (var kv in defs)
            {
                var ov = o.get(kv.Key);
                if (isRamp(kv.Value) && isRamp(ov) && ((IList)ov).Count != ((IList)kv.Value).Count)
                {
                    var fitted = fit(colorList(ov), ((IList)kv.Value).Count);
                    var hexes = new string[fitted.Length];
                    for (var i = 0; i < hexes.Length; i++) hexes[i] = toHex(fitted[i]);
                    opts[kv.Key] = hexes;
                }
            }
            if (meta.actor != 0 && !truthyObj(opts.get("actor"))) opts["actor"] = stockActor(meta.actor == 2 ? 2 : 1);
            return opts;
        }

        /// <summary>
        /// A live instance of an effect. mod: a fresh Effect object (it holds this instance's state).
        /// o: { x, y, flip, angle, seed, palette, light (glow strength), actor, ...the effect's own options }.
        /// </summary>
        public static FxInstance createFx(Effect mod, Opts o = null) => new FxInstance(mod, o);

        /// <summary>
        /// Color over a background, plus light, into RGBA bytes (w * h * 4), stored like a Uint8ClampedArray.
        /// bg: a color number, an int[] of the frame's size, or null (an int[] null) for transparent:
        /// JS composite(f, out, null, 2) is composite(f, out, null, 2) here too. Over transparency, light
        /// becomes color with alpha (its brightest channel), which reads as additive over dark backgrounds.
        /// </summary>
        public static byte[] composite(Frame f, byte[] out_) => compositeOf(f, out_, true, false, 0, null, 1);

        public static byte[] composite(Frame f, byte[] out_, int bg, double lightK = 1) => compositeOf(f, out_, false, true, bg, null, lightK);

        public static byte[] composite(Frame f, byte[] out_, int[] bg, double lightK = 1) =>
            bg == null ? compositeOf(f, out_, true, false, 0, null, lightK) : compositeOf(f, out_, false, false, 0, bg, lightK);

        private static byte[] compositeOf(Frame f, byte[] out_, bool none, bool flat, int flatBg, int[] bgs, double lightK)
        {
            var n = f.w * f.h;
            out_ ??= new byte[n * 4];
            int[] C = f.color, L = f.light;
            for (var i = 0; i < n; i++)
            {
                int c = C[i], l = L[i] & 0xffffff;
                double r, g, b, a;
                var ca = (int)((uint)c >> 24);
                if (ca == 255)
                {
                    r = c & 255; g = (c >> 8) & 255; b = (c >> 16) & 255; a = 255;
                }
                else if (none)
                {
                    // translucent color over nothing keeps its alpha
                    r = c & 255; g = (c >> 8) & 255; b = (c >> 16) & 255; a = ca;
                }
                else
                {
                    int k = flat ? flatBg : bgs[i];
                    double fa = ca / 255.0;
                    r = (c & 255) * fa + (k & 255) * (1 - fa); g = ((c >> 8) & 255) * fa + ((k >> 8) & 255) * (1 - fa);
                    b = ((c >> 16) & 255) * fa + ((k >> 16) & 255) * (1 - fa); a = 255;
                }
                if (l != 0)
                {
                    double lr = (l & 255) * lightK, lg = ((l >> 8) & 255) * lightK, lb = ((l >> 16) & 255) * lightK;
                    if (a < 255)
                    {
                        // over transparency: premultiply what's there, add the light, divide by the new alpha
                        double pa = a / 255, pr = r * pa + lr, pg = g * pa + lg, pb = b * pa + lb;
                        var na = Math.Min(1, Math.Max(pa, jsMax(lr, lg, lb) / 255));
                        if (na > 0) { r = Math.Min(255, pr / na); g = Math.Min(255, pg / na); b = Math.Min(255, pb / na); a = na * 255; }
                    }
                    else
                    {
                        r = Math.Min(255, r + lr); g = Math.Min(255, g + lg); b = Math.Min(255, b + lb);
                    }
                }
                var j = i * 4;
                out_[j] = u8(r); out_[j + 1] = u8(g); out_[j + 2] = u8(b); out_[j + 3] = u8(a);
            }
            return out_;
        }

        private static double jsMax(double a, double b, double c) => Math.Max(Math.Max(a, b), c);

        /// <summary>A Uint8ClampedArray store: clamp to 0..255, round half to even, NaN to 0.</summary>
        public static byte u8(double x)
        {
            if (double.IsNaN(x) || x <= 0) return 0;
            if (x >= 255) return 255;
            var f = Math.Floor(x);
            var r = x - f;
            if (r > 0.5 || (r == 0.5 && ((int)f & 1) != 0)) f += 1;
            return (byte)f;
        }
    }
}
