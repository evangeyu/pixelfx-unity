// Check effects for the mistakes eyes miss: bad meta, drawing outside the canvas, one-shots that don't end clean, loops
// with a seam, randomness that isn't seeded, slow frames, act errors. The C# twin of pixelfx's `node tools/check.mjs`,
// rule for rule. errors fail an effect; notes are warnings worth a look.
// port-of: tools/check.mjs@2fbcfdc715e34f6f19284b9cd47860396e657df5
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using static PixelFx.Px;

namespace PixelFx
{
    public sealed class CheckReport
    {
        public string id;
        public readonly List<string> errors = new List<string>();
        public readonly List<string> notes = new List<string>();
        public bool ok => errors.Count == 0;

        public override string ToString()
        {
            var tag = errors.Count > 0 ? "FAIL" : notes.Count > 0 ? "warn" : "ok  ";
            var s = $"{tag}  {id}";
            foreach (var e in errors) s += "\n      " + e;
            foreach (var n in notes) s += "\n      " + n;
            return s;
        }
    }

    public static class Check
    {
        private const int M = 24; // margin around the canvas, to catch pixels drawn outside it
        private static readonly HashSet<string> POSE_KEYS = new HashSet<string>("x y crouch lean twist turn yaw hx hy fx fy fz bx by bz ffx ffy fbx fby fzz bzz weapon sa two offWeapon sb armsFront toeF toeB face ghost wl wz pull nocked".Split(' '));
        private static readonly string[] RESERVED = { "x", "y", "flip", "angle", "light" };
        private static readonly Regex UNSEEDED = new Regex(@"\bnew\s+(System\.)?Random\s*\(|UnityEngine\.Random\b|\bRandom\.(Range|value|insideUnitCircle|onUnitSphere)\b|Guid\.NewGuid|DateTime\.Now|Environment\.TickCount");

        /// <summary>Whether the effect is a simulation (JS: it exports create): it overrides create or update.</summary>
        public static bool simulated(Effect e)
        {
            var t = e.GetType();
            return t.GetMethod(nameof(Effect.create)).DeclaringType != typeof(Effect) || t.GetMethod(nameof(Effect.update)).DeclaringType != typeof(Effect);
        }

        private static double[] hands(Pose q) => new[] { q.num("fx", 7), q.num("fy", -14), q.num("bx", -8), q.num("by", -14) };

        private static void checkAct(Func<Effect> make, Effect mod, Meta meta, CheckReport rep)
        {
            var a = mod.act;
            var k = a.poses;
            if (k == null || k.Count == 0)
            {
                rep.errors.Add("act.poses is empty");
                return;
            }
            for (var i = 0; i < k.Count; i++)
            {
                var t = k[i].t;
                if (double.IsNaN(t)) rep.errors.Add($"act key {i}: no time");
                if (i > 0 && t < k[i - 1].t) rep.errors.Add($"act keys out of order at {t}");
                foreach (var n in k[i].pose.Keys)
                    if (!POSE_KEYS.Contains(n)) rep.errors.Add($"act key at {t}: unknown pose field \"{n}\"");
            }
            // arms don't stretch: a hand asked to go further than it can falls short of where the effect needs it
            foreach (var key in k)
            {
                var sh = Rig.shortfall(key.pose);
                if (sh > 3.5)
                {
                    rep.notes.Add($"act: at t = {key.t} a hand falls {sh:0} px short of where the pose wants it: step the body in");
                    break;
                }
            }
            double first = k[0].t, last = k[k.Count - 1].t, D = meta.duration;
            if (a.hits != null)
                foreach (var h in a.hits)
                {
                    if (!(h.t >= first && h.t <= Math.Max(last, D))) rep.errors.Add($"act hit at {h.t} is outside the act");
                    if (h.stop > 0.3) rep.notes.Add($"act hit at {h.t} freezes for {h.stop} s: past 0.3 s it reads as a stall");
                }
            if (meta.loop)
            {
                if (last != D) rep.errors.Add($"a loop's poses end at its duration ({D}), not {last}");
                var from = k.FindIndex(x => x.t >= 0);
                if (from < 0 || k[from].t != 0) rep.errors.Add("a loop's poses need a key at t = 0");
                else
                {
                    Pose A = poseAt(k, 0), B = poseAt(k, D);
                    double[] ha = hands(A), hb = hands(B);
                    double seam = Math.Abs(A.num("crouch", 0) - B.num("crouch", 0));
                    seam = Math.Max(seam, Math.Abs(A.num("x", 0) - B.num("x", 0)));
                    for (var i = 0; i < 4; i++) seam = Math.Max(seam, Math.Abs(ha[i] - hb[i]));
                    if (seam > 2) rep.notes.Add($"act's loop has a seam: the body jumps {seam:0} px from its last pose to its first");
                }
            }
            else if (last < D - 1e-3 && last < 0) rep.errors.Add("an act's poses end before the effect starts");
            // the smooth stretches: a hand moving more than this in one 12 fps step is a pop nobody asked for
            for (var i = 1; i < k.Count; i++)
            {
                double t0 = k[i - 1].t, t1 = k[i].t;
                if (k[i].how == "snap" || t1 - t0 < 1.0 / 12) continue;
                var popped = false;
                for (var t = t0; t < t1 - 1.0 / 12; t += 1.0 / 12)
                {
                    double[] p = hands(poseAt(k, t)), q = hands(poseAt(k, t + 1.0 / 12));
                    var d = Math.Max(hypot(p[0] - q[0], p[1] - q[1]), hypot(p[2] - q[2], p[3] - q[3]));
                    if (d > 30)
                    {
                        rep.notes.Add($"act: a hand jumps {d:0} px in one step at t = {t:0.00}: add a key or mark it \"snap\"");
                        popped = true;
                        break;
                    }
                }
                if (popped) break;
            }
            // it runs, ends and doesn't throw
            var inst = createAct(make(), new Opts { ["x"] = 100.0, ["y"] = 100.0 });
            var f = createFrame(400, 300);
            for (var i = 0; i < 900 && !inst.done(); i++)
            {
                inst.update(1.0 / 30);
                if (i % 3 == 0) inst.draw(clearFrame(f));
            }
            if (!meta.loop && !inst.done()) rep.errors.Add("the act never ends");
        }

        private static int count(int[] buf, Func<int, int, bool> test)
        {
            var n = 0;
            for (var i = 0; i < buf.Length; i++)
                if (test(buf[i], i)) n++;
            return n;
        }

        private static bool lit(int c) => (c & 255) + ((c >> 8) & 255) + ((c >> 16) & 255) > 90;

        /// <summary>
        /// Check one effect. make: a fresh effect (FxRegistry.all[id]); source: the effect's C# source, if you have it, for the
        /// unseeded-randomness check (the determinism checks catch most of it anyway).
        /// </summary>
        public static CheckReport run(string id, Func<Effect> make, string source = null)
        {
            var rep = new CheckReport { id = id };
            try
            {
                runChecks(id, make, source, rep);
            }
            catch (Exception e)
            {
                rep.errors.Add($"{e.GetType().Name}: {e.Message.Split('\n')[0]}");
            }
            return rep;
        }

        private static void runChecks(string id, Func<Effect> make, string source, CheckReport rep)
        {
            var mod = make();
            var meta = mod.meta;
            // meta
            if (string.IsNullOrEmpty(meta.name)) rep.errors.Add("meta.name missing");
            if (meta.desc == null || meta.desc.Length < 12) rep.errors.Add("meta.desc missing or too short");
            if (meta.desc != null && meta.desc.Length > 180) rep.notes.Add($"desc is {meta.desc.Length} chars (keep it under 180)");
            if (meta.tags == null || meta.tags.Length == 0) rep.errors.Add("meta.tags missing");
            if (meta.size == null || meta.size.Length != 2 || Array.Exists(meta.size, v => Math.Floor(v) != v || v < 8 || v > 480)) rep.errors.Add("meta.size must be [w, h], whole pixels 8..480");
            if (meta.origin == null || meta.origin.Length != 2) rep.errors.Add("meta.origin must be [x, y]");
            if (!(meta.duration > 0 && meta.duration <= 12)) rep.errors.Add("meta.duration must be 0..12 s");
            if (Array.IndexOf(BACKDROPS, meta.bg) < 0) rep.errors.Add($"meta.bg must be one of {string.Join(", ", BACKDROPS)}");
            var taken = new List<string>();
            foreach (var k in RESERVED)
                if (meta.options != null && meta.options.ContainsKey(k)) taken.Add(k);
            if (taken.Count > 0) rep.errors.Add($"option {string.Join(", ", taken)} is reserved for placement and glow: rename it");
            if (source != null && UNSEEDED.IsMatch(source)) rep.errors.Add("uses unseeded randomness (System.Random, UnityEngine.Random, time): use rng/rand/burst/cycle so frames repeat");
            if (mod.act != null) checkAct(make, mod, meta, rep);
            if (rep.errors.Count > 0) return;

            int W = (int)meta.size[0], H = (int)meta.size[1];
            var frame = createFrame(W + M * 2, H + M * 2, -M, -M);
            var fw = frame.w;
            bool inside(int i)
            {
                int x = i % fw - M, y = i / fw - M;
                return x >= 0 && y >= 0 && x < W && y < H;
            }
            var opts = resolveOptions(meta, new Opts { ["seed"] = meta.options != null && meta.options.has("seed") ? meta.options.num("seed") : 1.0 });
            var n = (int)Math.Max(2, round(meta.duration * meta.fps));
            int maxPx = 0, spill = 0, spillLight = 0;
            double bx0 = double.PositiveInfinity, by0 = double.PositiveInfinity, bx1 = double.NegativeInfinity, by1 = double.NegativeInfinity;
            var ms = new List<double>();
            var sw = new Stopwatch();
            void bounds()
            {
                for (var j = 0; j < frame.color.Length; j++)
                {
                    if (((uint)frame.color[j] >> 24) == 0) continue;
                    int x = j % fw - M, y = j / fw - M;
                    bx0 = Math.Min(bx0, x); bx1 = Math.Max(bx1, x); by0 = Math.Min(by0, y); by1 = Math.Max(by1, y);
                }
            }
            int drawnIn(int[] c) => count(c, (v, j) => ((uint)v >> 24) != 0 && inside(j));
            int drawnOut(int[] c) => count(c, (v, j) => ((uint)v >> 24) != 0 && !inside(j));
            void measure()
            {
                maxPx = Math.Max(maxPx, Math.Max(drawnIn(frame.color), count(frame.light, (v, j) => (v & 0xffffff) != 0 && inside(j))));
                var sp = drawnOut(frame.color);
                if (sp > spill)
                {
                    spill = sp;
                    bounds();
                }
                spillLight = Math.Max(spillLight, count(frame.light, (v, j) => lit(v) && !inside(j)));
            }
            string spillNote() => $"{spill} px drawn outside the {W}x{H} canvas (drawing spans x {bx0}..{bx1}, y {by0}..{by1}): grow size or move origin";

            if (!simulated(mod))
            {
                // a pure effect: drawn from t alone, as JS's drawAt
                var pure = make();
                void drawAt(double t, Opts o)
                {
                    var p = painterFor(clearFrame(frame));
                    p.place(meta.origin[0], meta.origin[1]);
                    pure.drawBack(p, t, o);
                    pure.draw(p, t, o);
                }
                double tAt(int i) => meta.loop ? ((double)(i % n) / n) * meta.duration : ((double)i / n) * meta.duration;
                for (var i = 0; i <= n; i++)
                {
                    sw.Restart();
                    drawAt(tAt(i), opts);
                    ms.Add(sw.Elapsed.TotalMilliseconds);
                    measure();
                }
                // other seeds can throw particles further: look for spills with a few more
                foreach (var seed in new[] { 2.0, 3, 7 })
                {
                    var o2 = opts.clone();
                    o2["seed"] = seed;
                    for (var i = 0; i <= n; i += 2)
                    {
                        drawAt(tAt(i), o2);
                        var sp = drawnOut(frame.color);
                        if (sp > spill)
                        {
                            spill = sp;
                            bounds();
                        }
                    }
                }
                if (maxPx == 0) rep.errors.Add("draws nothing");
                if (spill > 0) rep.notes.Add(spillNote());
                if (spillLight > 60) rep.notes.Add($"glow spills {spillLight} px past the canvas");
                // one-shots end clean
                if (!meta.loop)
                {
                    drawAt(meta.duration, opts);
                    var left = drawnIn(frame.color);
                    if (left > 0) rep.notes.Add($"{left} px still drawn at t = duration: one-shots should end empty");
                }
                // loops have no seam: stepping from the last frame back to the first changes no more than a normal step
                if (meta.loop)
                {
                    var shots = new List<int[]>();
                    for (var i = 0; i < n; i++)
                    {
                        drawAt(((double)i / n) * meta.duration, opts);
                        shots.Add((int[])frame.color.Clone());
                    }
                    int step(int[] a, int[] b) => count(a, (c, j) => c != b[j]);
                    var diffs = new List<int>();
                    for (var i = 0; i < shots.Count - 1; i++) diffs.Add(step(shots[i], shots[i + 1]));
                    diffs.Sort();
                    var typical = diffs.Count > 0 ? diffs[Math.Min(diffs.Count - 1, (int)Math.Floor(diffs.Count * 0.9))] : 0;
                    var seam = step(shots[n - 1], shots[0]);
                    if (seam > Math.Max(typical * 2, 12)) rep.notes.Add($"loop seam: {seam} px change from the last frame to the first (a normal step is {typical})");
                }
                // any palette works: a short one (resampled by resolveOptions, as createFx does) leaves no holes
                try
                {
                    var shortPal = resolveOptions(meta, new Opts { ["palette"] = new[] { "#141024", "#5a3c8c", "#c8a0f0", "#ffffff" } });
                    for (var i = 0; i <= 8; i++) drawAt((i / 8.0) * meta.duration * (meta.loop ? 0.999 : 1), shortPal);
                }
                catch (IndexOutOfRangeException)
                {
                    rep.errors.Add("indexes past the end of a 4-step palette: use fit(o.colors(\"palette\"), n)");
                }
                // deterministic: the same t twice gives the same frame
                var tt = meta.duration * 0.37;
                drawAt(tt, opts);
                var once = (int[])frame.color.Clone();
                drawAt(tt, opts);
                if (count(once, (c, j) => c != frame.color[j]) > 0) rep.errors.Add("not deterministic: the same t drew different frames");
            }
            else
            {
                // a simulation: step it in order, as a game would, and check every frame
                List<int[]> run(double seed)
                {
                    var o = new Opts { ["x"] = meta.origin[0], ["y"] = meta.origin[1] };
                    foreach (var kv in opts) o[kv.Key] = kv.Value;
                    o["seed"] = seed;
                    var inst = createFx(make(), o);
                    var shots = new List<int[]>();
                    for (var i = 0; i <= n; i++)
                    {
                        if (i > 0) inst.update(1 / meta.fps);
                        clearFrame(frame);
                        sw.Restart();
                        inst.draw(frame);
                        ms.Add(sw.Elapsed.TotalMilliseconds);
                        shots.Add((int[])frame.color.Clone());
                        measure();
                    }
                    return shots;
                }
                var s0 = opts.num("seed", 1);
                List<int[]> A = run(s0), B = run(s0);
                foreach (var seed in new[] { 2.0, 3, 7 }) run(seed);
                if (maxPx == 0) rep.errors.Add("draws nothing");
                if (spill > 0) rep.notes.Add(spillNote());
                if (spillLight > 60) rep.notes.Add($"glow spills {spillLight} px past the canvas");
                for (var i = 0; i < A.Count; i++)
                    if (count(A[i], (c, j) => c != B[i][j]) > 0)
                    {
                        rep.errors.Add("not deterministic: two runs with the same seed differ");
                        break;
                    }
                if (!meta.loop)
                {
                    var left = drawnIn(A[A.Count - 1]);
                    if (left > 0) rep.notes.Add($"{left} px still drawn at t = duration: one-shots should end empty");
                }
            }
            ms.Sort();
            var med = ms[ms.Count >> 1];
            if (med > 4) rep.notes.Add($"slow: {med:0.0} ms a frame");
        }
    }
}
