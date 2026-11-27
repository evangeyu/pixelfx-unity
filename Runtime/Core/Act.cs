// An act: an effect performed. The character winds up, lets go and recovers, a target takes the hit, and everything
// freezes for a moment on contact. Effects describe it as data (`act`), so a game with its own character
// can read the same timing. The freeze, the shake, the springy target and poses held on 12 fps steps are how Hollow Crown
// plays its skills (https://github.com/rehan-remade/hollow-crown), MIT License, Copyright (c) 2026 rehan-remade.
//
// C#: an effect's `export const act = { poses, hits, dust, target(s), ghost, onBody, follow }` is an Act, its keys
// [t, pose, how] are Keys. Hit and Dust fields left unset keep the JS defaults.
// port-of: src/core/act.js@731e56c89512650bb56dcc9318e495a2b14dd85e
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx
{
    /// <summary>A key of a pose track: at t, this pose, arriving `how` ("out", "in", "line", "snap"; null is smooth).</summary>
    public sealed class Key
    {
        public double t;
        public Pose pose;
        public string how;

        public Key(double t, Pose pose, string how = null)
        {
            this.t = t;
            this.pose = pose;
            this.how = how;
        }
    }

    /// <summary>A contact: when, the freeze (stop), the shake, and what the target does.</summary>
    public sealed class Hit
    {
        public double t;
        /// <summary>Seconds everything freezes.</summary>
        public double stop;
        /// <summary>Seconds the picture shakes, and by how much (null: 2 px in an act, 0 in actTiming).</summary>
        public double shake;
        public double? amp;
        /// <summary>false: the target ignores it.</summary>
        public bool target = true;
        /// <summary>Only this target (by index), or all.</summary>
        public int? at;
        public double push = 1.2;
        public double straw = 8;
        public double flash = 0.05;
        /// <summary>A SKINS name it leaves on the target (null leaves the skin as it is).</summary>
        public string skin;
        /// <summary>JS `skin: null` (not left out): takes the skin off the target.</summary>
        public bool clearSkin;
        public double shiver;
        public double y = -26;

        public Hit copy() => (Hit)MemberwiseClone();
    }

    /// <summary>A kick of dust off the floor at x: n specks, dir -1 / 1 (null: random each), c a color (null: the dust ramp).</summary>
    public sealed class Dust
    {
        public double t;
        public double x;
        public double n = 6;
        public double? dir;
        public string c;
    }

    public sealed class TargetSpec
    {
        public double? x;
    }

    public sealed class Act
    {
        public List<Key> poses;
        public List<Hit> hits;
        public List<Dust> dust;
        public TargetSpec target;
        public List<TargetSpec> targets;
        /// <summary>The after-images' color (a hex string or a color number); null takes it from the palette.</summary>
        public object ghost;
        public bool onBody;
        public double? follow;

        internal List<TargetSpec> targetList() => targets ?? (target != null ? new List<TargetSpec> { target } : new List<TargetSpec>());
    }

    public sealed class Straw
    {
        public double x, y, vx, vy, age, life;
        public bool big;
    }

    /// <summary>A straw target on a spring: it sways, flashes, takes a skin, shivers and sheds straw. x: the floor under it, local space.</summary>
    public sealed class Target
    {
        internal const int TW = 38, TH = 52;

        public double x, theta, omega, flashT, skinFade, shiver, clock;
        public string skin;
        public readonly Rng R;
        public List<Straw> straw = new List<Straw>();

        public Target(double x, double seed = 5)
        {
            this.x = x;
            R = new Rng(seed);
        }

        public void hit(Hit h = null)
        {
            h ??= new Hit();
            omega += h.push;
            flashT = Math.Max(flashT, h.flash);
            if (h.skin != null || h.clearSkin) skin = h.skin;
            if (truthy(h.shiver)) shiver = h.shiver;
            for (var k = 0; k < h.straw; k++)
            {
                var back = R.next() < 0.3;
                straw.Add(new Straw { x = x + R.range(-3, 3), y = h.y + R.range(-3, 3), vx = back ? R.range(-60, -5) : R.range(10, 130), vy = R.range(-120, -5), age = 0, life = R.range(1.2, 2.2), big = R.next() < 0.5 });
            }
        }

        public void step(double dt)
        {
            clock += dt;
            omega += (-60 * theta - 3.4 * omega) * dt;
            theta = clamp(theta + omega * dt, -0.4, 0.42);
            if (flashT > 0) flashT -= dt;
            if (shiver > 0) shiver -= dt;
            foreach (var s in straw)
            {
                s.age += dt;
                s.vy += 210 * dt;
                s.x += s.vx * dt;
                s.y += s.vy * dt;
                if (s.y >= 0)
                {
                    s.y = 0;
                    s.vx *= 0.2;
                    s.vy = 0;
                }
            }
            straw.RemoveAll(s => !(s.age < s.life));
        }

        public void draw(int[] C, int W, int H, double X, double Y, bool flip)
        {
            var tan = Px.tan(theta);
            var sv = shiver > 0 ? ((i32(Math.Floor(clock * 30)) & 1) != 0 ? 1 : -1) : 0;
            var name = flashT > 0 ? "flash" : skin;
            (int c, double k) sk = default;
            var hasSk = !string.IsNullOrEmpty(name) && ActData.SKINS.TryGetValue(name, out sk);
            var base_ = X + (flip ? -x - 1 : x);
            for (var r = 0; r < TH; r++)
            {
                var o = round((TH - 1 - r) * tan * 0.8) + sv;
                for (var xx = 0; xx < TW; xx++)
                {
                    var c = ActData.DUMMY[r * TW + xx];
                    if (c == 0) continue;
                    double px = base_ + (flip ? -(xx - 19 + o) - 1 : xx - 19 + o), py = Y - TH + r;
                    var i = ActData.cell(px, py, W, H);
                    if (i >= 0) C[i] = hasSk ? mix(c, sk.c, sk.k) : c;
                }
            }
        }

        public void drawStraw(int[] C, int W, int H, double X, double Y, bool flip)
        {
            foreach (var s in straw)
            {
                var c = ActData.STRAW[(int)Math.Min(4, Math.Floor((s.age / s.life) * 5))];
                double lx = round(s.x), ly = round(s.y) - 1;
                for (var i = 0; i < (s.big ? 2 : 1); i++)
                {
                    double px = X + (flip ? -(lx + i) - 1 : lx + i), py = Y + ly;
                    var j = ActData.cell(px, py, W, H);
                    if (j >= 0) C[j] = c;
                }
            }
        }
    }

    /// <summary>act.js's module data: the target's sprite, its skins, the standing body's cells.</summary>
    public static class ActData
    {
        internal static readonly Dictionary<string, int> TP = makeTP();

        private static Dictionary<string, int> makeTP()
        {
            var src = new[]
            {
                "ink", "#0b0a1a", "wood", "#724c2e", "woodL", "#a0703a", "woodD", "#4e331f", "straw", "#d2aa55", "strawL", "#f0d98a",
                "burlapD", "#86643a", "burlap", "#b38b57", "burlapL", "#c9a26c", "red", "#9a2f3c", "redL", "#c4434f", "white", "#ffffff",
            };
            var o = new Dictionary<string, int>();
            for (var i = 0; i < src.Length; i += 2) o[src[i]] = hex(src[i + 1]);
            return o;
        }

        internal static readonly int[] DUST = ramp(new[] { "#efe7dc", "#c9bfb8", "#8f8693", "#5a5468" });
        internal static readonly int[] DUMMY = buildDummy();

        /// <summary>What a hit can leave on the target: color, how much of it.</summary>
        public static readonly Dictionary<string, (int c, double k)> SKINS = new Dictionary<string, (int c, double k)>
        {
            ["flash"] = (TP["white"], 1), ["char"] = (hex("#1a0c0e"), 0.72), ["ice"] = (hex("#a8e8ff"), 0.72), ["shadow"] = (hex("#3a1a70"), 0.5),
            ["holy"] = (hex("#fff4c0"), 0.5), ["red"] = (hex("#ff2040"), 0.45), ["shock"] = (hex("#8fd6ff"), 0.6), ["poison"] = (hex("#58c43a"), 0.5),
        };

        internal static readonly int[] STRAW = { TP["strawL"], TP["straw"], TP["straw"], TP["burlapD"], TP["burlapD"] };

        /// <summary>The index of a frame pixel, or -1: off the frame, or not a whole pixel (JS writes nothing there).</summary>
        internal static int cell(double px, double py, int W, int H)
        {
            if (!(px >= 0 && py >= 0 && px < W && py < H)) return -1;
            var i = py * W + px;
            return Math.Floor(i) == i ? (int)i : -1;
        }

        private static int[] buildDummy()
        {
            const int TW = Target.TW, TH = Target.TH;
            var D = new int[TW * TH];
            void px(int x, int y, int c)
            {
                if (x >= 0 && y >= 0 && x < TW && y < TH) D[y * TW + x] = c;
            }
            void R(int x, int y, int w, int h, int c)
            {
                for (var j = 0; j < h; j++)
                    for (var i = 0; i < w; i++) px(x + i, y + j, c);
            }
            // the post and the crossbar
            R(15, 38, 8, 14, TP["ink"]); R(16, 34, 6, 18, TP["wood"]); R(16, 34, 2, 18, TP["woodL"]); R(20, 34, 2, 18, TP["woodD"]);
            R(1, 18, 36, 1, TP["ink"]); R(1, 23, 36, 1, TP["ink"]); R(1, 19, 36, 4, TP["wood"]); R(1, 19, 36, 1, TP["woodL"]); R(1, 22, 36, 1, TP["woodD"]);
            // straw bursting out of the ends of the arms
            foreach (var (bx, s) in new[] { (0, -1), (33, 1) })
            {
                R(bx, 17, 5, 8, TP["straw"]);
                foreach (var (dx, dy, c) in new[] { (2, 16, TP["straw"]), (3, 15, TP["strawL"]), (1, 17, TP["strawL"]), (2, 25, TP["straw"]), (1, 26, TP["strawL"]), (3, 25, TP["burlapD"]), (2, 19, TP["strawL"]), (3, 21, TP["strawL"]), (1, 22, TP["burlapD"]), (2, 23, TP["strawL"]) })
                    px(bx + dx, dy, c);
                px(s < 0 ? bx - 1 : bx + 5, 19, TP["straw"]);
                px(s < 0 ? bx - 1 : bx + 5, 22, TP["strawL"]);
            }
            void sack(int x, int y, int w, int h)
            {
                R(x + 1, y, w - 2, 1, TP["ink"]); R(x + 1, y + h - 1, w - 2, 1, TP["ink"]);
                R(x, y + 1, 1, h - 2, TP["ink"]); R(x + w - 1, y + 1, 1, h - 2, TP["ink"]);
                R(x + 1, y + 1, w - 2, h - 2, TP["burlap"]);
                R(x + w - 4, y + 1, 3, h - 2, TP["burlapD"]);
                R(x + 1, y + h - 3, w - 2, 2, TP["burlapD"]);
                R(x + 1, y + 1, 1, h - 4, TP["burlapL"]); R(x + 1, y + 1, w - 6, 1, TP["burlapL"]);
                // the weave
                for (var j = y + 2; j < y + h - 2; j += 3)
                    for (var i = x + 3 + (j % 2); i < x + w - 4; i += 4) px(i, j, TP["burlapD"]);
            }
            sack(9, 17, 20, 24);
            // the rings on its chest
            for (var y = 19; y < 36; y++)
                for (var x = 11; x < 27; x++)
                {
                    var d = hypot(x - 18.5, y - 27);
                    if ((d > 4 && d < 5.4) || d < 1.9) px(x, y, x + y < 45 ? TP["redL"] : TP["red"]);
                }
            // the rope belt, and straw coming out under it
            for (var x = 10; x < 28; x++)
            {
                px(x, 36, (x & 1) != 0 ? TP["woodL"] : TP["straw"]);
                px(x, 37, (x & 1) != 0 ? TP["woodD"] : TP["wood"]);
            }
            foreach (var (x, y, c) in new[] { (11, 41, TP["straw"]), (12, 42, TP["strawL"]), (14, 41, TP["strawL"]), (15, 42, TP["straw"]), (23, 41, TP["straw"]), (24, 42, TP["strawL"]), (26, 41, TP["straw"]), (13, 43, TP["straw"]), (25, 43, TP["straw"]) })
                px(x, y, c);
            sack(10, 1, 18, 16);
            // X for eyes and a stitched mouth
            foreach (var ex in new[] { 14, 23 })
                for (var d = -2; d <= 2; d++)
                {
                    px(ex + d, 7 + d, TP["ink"]);
                    px(ex - d, 7 + d, TP["ink"]);
                }
            for (var x = 14; x < 24; x++) px(x, 12, (x & 1) != 0 ? TP["ink"] : TP["burlapD"]);
            foreach (var x in new[] { 15, 18, 21 })
            {
                px(x, 11, TP["ink"]);
                px(x, 13, TP["ink"]);
            }
            // the rope at its neck, and straw for hair
            for (var x = 12; x < 26; x++)
            {
                px(x, 16, (x & 1) != 0 ? TP["woodL"] : TP["straw"]);
                px(x, 17, (x & 1) != 0 ? TP["wood"] : TP["woodD"]);
            }
            foreach (var (x, y, c) in new[] { (13, 0, TP["straw"]), (15, 0, TP["strawL"]), (18, 0, TP["straw"]), (21, 0, TP["strawL"]), (24, 0, TP["straw"]), (9, 4, TP["straw"]), (28, 6, TP["straw"]), (8, 7, TP["strawL"]), (29, 3, TP["strawL"]) })
                px(x, y, c);
            return D;
        }

        // ---- the standing body
        internal static readonly byte[] REST_MASK = new byte[24 * 38];
        internal static readonly int[] REST_PX = new int[24 * 38];
        internal static readonly short[] NEAREST = buildRest();

        private static short[] buildRest()
        {
            for (var r = 0; r < HERO2.Length; r++)
                for (var c = 0; c < HERO2[r].Length; c++)
                {
                    var ch = HERO2[r][c];
                    if (ch == '.') continue;
                    REST_MASK[r * 24 + c] = 1;
                    REST_PX[r * 24 + c] = hex(DUMMY_PAL[ch]);
                }
            // every cell of the standing sprite, mapped to the nearest cell that's on the body
            var near = new short[24 * 38];
            for (var i = 0; i < near.Length; i++) near[i] = -1;
            for (var r = 0; r < 38; r++)
                for (var c = 0; c < 24; c++)
                {
                    int best = -1, bd = 1000000000;
                    for (var y = Math.Max(0, r - 7); y < Math.Min(38, r + 8); y++)
                        for (var x = Math.Max(0, c - 7); x < Math.Min(24, c + 8); x++)
                        {
                            var d = (x - c) * (x - c) + (y - r) * (y - r);
                            if (REST_MASK[y * 24 + x] != 0 && d < bd)
                            {
                                bd = d;
                                best = y * 24 + x;
                            }
                        }
                    near[r * 24 + c] = (short)best;
                }
            return near;
        }

        internal static double lum(int c) => (0.3 * (c & 255) + 0.59 * ((c >> 8) & 255) + 0.11 * ((c >> 16) & 255)) / 255;

        // an effect's color over the standing body, moved onto a pixel of the pose: its color, at this pixel's own light and shade
        internal static int carry(int v, int rest, int own)
        {
            var lv = lum(v);
            if (lv > 0.9 || ((uint)v >> 24) < 255) return v;
            var k = Math.Max(0.45, Math.Min(1.5, lum(own) / Math.Max(0.08, lum(rest))));
            int ch(int n) => (int)Math.Min(255, round(((v >> n) & 255) * k));
            return unchecked((255 << 24) | (ch(16) << 16) | (ch(8) << 8) | ch(0));
        }
    }

    public sealed class ActTimingHit
    {
        public double t, freeze, shake, amp, push;
        public string skin;
        /// <summary>JS `skin: null`: the hit takes the skin off the target.</summary>
        public bool clearSkin;
        public int? at;
    }

    public sealed class ActTimingPose
    {
        public double t;
        public string how;
        public Pose pose;
    }

    /// <summary>An act as plain data, for a game with its own character (see actTiming).</summary>
    public sealed class ActTiming
    {
        public double windup, recovery;
        public bool onBody;
        public double[] targets;
        public List<ActTimingHit> hits;
        public List<ActTimingPose> poses;
    }

    /// <summary>An effect performed: update(dt), draw(frame, body, target), shake, done(). t runs from the first pose to the last.</summary>
    public sealed class ActInstance
    {
        private const double GHOST_LIFE = 0.16;

        private sealed class Speck
        {
            public double x, y, vx, vy, age, life;
            public bool big;
            public int c;
        }

        private sealed class Ghost
        {
            public Pose q;
            public double age;
        }

        public readonly FxInstance fx;
        public readonly Meta meta;
        public readonly Act act;
        public readonly List<Target> targets;
        /// <summary>Called on every hit as it lands.</summary>
        public Action<Hit> onHit;

        private readonly Effect _mod;
        private readonly double D;
        private readonly bool flip;
        private readonly List<Key> track;
        private readonly (double from, double to) span;
        private readonly double X, Y;
        private readonly List<Hit> hits;
        private readonly List<Dust> dust;
        private readonly Rng R;
        private readonly List<Speck> specks = new List<Speck>();
        private readonly List<Ghost> ghosts = new List<Ghost>();
        private readonly int gc;
        private double _t, _stop, shakeT, shake0, amp, loopN, gAcc;
        private bool stopped;
        private int nh, nd;
        private Pose last;
        private Frame scratchA, scratchB;

        internal ActInstance(Effect mod, Opts o)
        {
            _mod = mod;
            var a = mod.act ?? new Act();
            meta = mod.meta ?? new Meta();
            act = a;
            D = meta.duration;
            flip = o.flag("flip");
            var seed = o.has("seed") ? o.num("seed") : meta.options != null && meta.options.has("seed") ? meta.options.num("seed") : 1;
            fx = createFx(mod, o);
            track = a.poses ?? new List<Key> { new Key(0, STAND.copy()) };
            span = actSpan(mod);
            X = o.num("x");
            Y = o.num("y");
            var specs = a.targetList();
            targets = new List<Target>();
            for (var i = 0; i < specs.Count; i++) targets.Add(new Target(specs[i].x ?? 66, seed + 4 + i));
            hits = new List<Hit>();
            if (a.hits != null)
                foreach (var h in a.hits) hits.Add(h.copy());
            sort(hits, (p, q) => p.t - q.t);
            dust = a.dust != null ? new List<Dust>(a.dust) : new List<Dust>();
            R = new Rng(seed + 9);
            // after-images take the effect's own color unless the act names one
            var ramp_ = o.get("palette") ?? meta.options?.get("palette");
            object g = a.ghost;
            if (g == null && ramp_ is System.Collections.IList list && list.Count > 0) g = list[(int)Math.Floor(list.Count * 0.7)];
            gc = g switch
            {
                null => hex("#8fb4ff"),
                string s => hex(s),
                int c => c,
                double d => i32(d),
                _ => hex("#8fb4ff"),
            };
            poseNow();
        }

        public double t => _t;

        /// <summary>How far the whole picture is thrown right now, in px.</summary>
        public (double x, double y) shake
        {
            get
            {
                if (shakeT <= 0) return (0, 0);
                double k = amp * (shakeT / shake0), f = Math.Floor(shakeT * 60);
                return (round(sin(f * 2.4) * k), round(cos(f * 3.7) * k * 0.7));
            }
        }

        public bool frozen => _stop > 0;

        /// <summary>The pose he's in right now.</summary>
        public Pose pose => last;

        private Pose poseNow()
        {
            var tt = _t;
            if (meta.loop && _t >= D) tt = _t % D;
            var q = poseAt(track, tt);
            // nothing is asked of him: he breathes
            if (!meta.loop && isHeld(track, tt))
            {
                var up = i32(Math.Floor(tt * 3)) & 1;
                q = STAND.with(q);
                q["crouch"] = q.num("crouch", 0) + up;
                q["fy"] = q.num("fy", STAND.num("fy")) + up;
                q["by"] = q.num("by", STAND.num("by")) + up;
            }
            last = q;
            return q;
        }

        public void update(double dt)
        {
            if (shakeT > 0) shakeT -= dt;
            if (_stop > 0)
            {
                _stop -= dt;
                return;
            }
            var t0 = _t;
            _t += dt;
            if (_t >= 0) fx.update(t0 < 0 ? _t : dt);
            if (meta.loop && _t >= D)
            {
                var n = Math.Floor(_t / D);
                if (n != loopN)
                {
                    loopN = n;
                    nh = 0;
                    nd = 0;
                }
            }
            var tt = meta.loop && _t >= D ? _t % D : _t;
            for (; nh < hits.Count && hits[nh].t <= tt; nh++)
            {
                var h = hits[nh];
                if (truthy(h.stop)) _stop = Math.Max(_stop, h.stop);
                if (truthy(h.shake))
                {
                    shakeT = shake0 = h.shake;
                    amp = h.amp ?? 2;
                }
                if (h.target)
                    for (var i = 0; i < targets.Count; i++)
                        if (h.at == null || h.at == i) targets[i].hit(h);
                onHit?.Invoke(h);
            }
            for (; nd < dust.Count && dust[nd].t <= tt; nd++)
            {
                var d = dust[nd];
                var n = d.n;
                for (var i = 0; i < n; i++)
                {
                    var dir = d.dir ?? (R.next() < 0.5 ? -1 : 1);
                    specks.Add(new Speck { x = d.x + R.range(-3, 3), y = -1 - R.range(0, 2), vx = dir * R.range(22, 90), vy = R.range(-34, -6), age = 0, life = R.range(0.16, 0.4), big = R.next() < 0.45, c = !string.IsNullOrEmpty(d.c) ? hex(d.c) : 0 });
                }
            }
            foreach (var k in specks)
            {
                k.age += dt;
                k.vx *= 1 - 5 * dt;
                k.vy += 110 * dt;
                k.x += k.vx * dt;
                k.y = Math.Min(-1, k.y + k.vy * dt);
            }
            for (var i = specks.Count - 1; i >= 0; i--)
                if (specks[i].age >= specks[i].life) specks.RemoveAt(i);
            var q = poseNow();
            foreach (var g in targets) g.step(dt);
            // after-images while a key asks for them
            gAcc += dt;
            if (q.flag("ghost") && gAcc >= 1.0 / 30)
            {
                gAcc = 0;
                ghosts.Add(new Ghost { q = q, age = 0 });
                if (ghosts.Count > 7) ghosts.RemoveAt(0);
            }
            foreach (var g in ghosts) g.age += dt;
            while (ghosts.Count > 0 && ghosts[0].age > GHOST_LIFE) ghosts.RemoveAt(0);
        }

        /// <summary>Paint it. body: false leaves the character out, target: false the target.</summary>
        public void draw(Frame frame, bool body = true, bool target = true)
        {
            int W = frame.w, H = frame.h;
            var q = last ?? poseNow();
            var active = _t >= 0;
            var tgt = target ? targets : new List<Target>();
            double FX = X - frame.ox, FY = Y - frame.oy;
            void drawTargets()
            {
                foreach (var g in tgt) g.draw(frame.color, W, H, FX, FY, flip);
            }
            void drawStraw()
            {
                foreach (var g in tgt) g.drawStraw(frame.color, W, H, FX, FY, flip);
            }
            void drawDust()
            {
                foreach (var k in specks)
                {
                    var c = k.c != 0 ? k.c : ActData.DUST[(int)Math.Min(3, Math.Floor((k.age / k.life) * 4))];
                    double lx = round(k.x), py = FY + round(k.y);
                    for (var i = 0; i < (k.big ? 2 : 1); i++)
                    {
                        var px = flip ? FX - lx - i - 1 : FX + lx + i;
                        var j = ActData.cell(px, py, W, H);
                        if (j >= 0) frame.color[j] = c;
                    }
                }
            }
            if (!body)
            {
                if (active) fx.draw(frame, "back");
                drawTargets();
                if (active) fx.draw(frame, "front");
                drawStraw();
                return;
            }
            double rx = round(q.num("x", 0)), ry = round(q.num("y", 0)), BX = FX + (flip ? -rx : rx), BY = FY + ry;
            var r = posed(q);
            var mirror = flip;
            void paint(int i, int color)
            {
                double px = mirror ? BX - r.xs[i] - 1 : BX + r.xs[i], py = BY + r.ys[i];
                var j = ActData.cell(px, py, W, H);
                if (j < 0) return;
                frame.color[j] = color;
                // he stays crisp in front of his own after-images
                if (ghosts.Count > 0) frame.light[j] = 0;
            }
            void drawGhosts()
            {
                foreach (var g in ghosts)
                {
                    // after-images are light, not paint: they brighten what's behind them and leave nothing muddy
                    var gr = posed(g.q);
                    double gx = FX + (flip ? -round(g.q.num("x", 0)) : round(g.q.num("x", 0))), gy = FY + round(g.q.num("y", 0)), k = 0.5 * (1 - g.age / GHOST_LIFE);
                    var gm = flip;
                    double r0 = (gc & 255) * k, g0 = ((gc >> 8) & 255) * k, b0 = ((gc >> 16) & 255) * k;
                    for (var i = 0; i < gr.n; i++)
                    {
                        double px = gm ? gx - gr.xs[i] - 1 : gx + gr.xs[i], py = gy + gr.ys[i];
                        var j = ActData.cell(px, py, W, H);
                        if (j < 0) continue;
                        var d = frame.light[j];
                        frame.light[j] = unchecked((255 << 24) | (i32(Math.Min(255, ((d >> 16) & 255) + b0)) << 16) | (i32(Math.Min(255, ((d >> 8) & 255) + g0)) << 8) | i32(Math.Min(255, (d & 255) + r0)));
                    }
                }
            }
            void shadow()
            {
                double sy = FY, cx = FX + (flip ? -rx : rx);
                var hw = 10 + (i32(Math.Abs(q.num("ffx") - q.num("fbx"))) >> 1) - Math.Min(8, i32(Math.Abs(ry)) >> 1);
                if (sy < 0 || sy >= H) return;
                for (var dy = 0; dy < 2; dy++)
                    for (var x = -hw + dy * 2; x <= hw - dy * 2; x++)
                    {
                        var px = cx + x;
                        if (px < 0 || px >= W || sy + dy >= H) continue;
                        var j = ActData.cell(px, sy + dy, W, H);
                        if (j < 0) continue;
                        var c = frame.color[j];
                        frame.color[j] = (c & 0xffffff) | (Math.Max((int)((uint)c >> 24), 110) << 24);
                    }
            }
            if (!act.onBody)
            {
                // the effect doesn't care about the body: back, body, front
                if (active) fx.draw(frame, "back");
                drawTargets();
                shadow();
                drawGhosts();
                for (var i = 0; i < r.n; i++) paint(i, r.color[i]);
                if (active) fx.draw(frame, "front");
                drawStraw();
                drawDust();
                return;
            }
            // the effect paints the standing body: draw it there, then carry each body pixel to where the pose put it
            if (scratchA == null || scratchA.w != frame.w || scratchA.h != frame.h)
            {
                scratchA = createFrame(frame.w, frame.h, frame.ox, frame.oy);
                scratchB = createFrame(frame.w, frame.h, frame.ox, frame.oy);
            }
            Frame A = scratchA, B = scratchB;
            clearFrame(A);
            clearFrame(B);
            if (active) fx.draw(A, "back");
            Array.Copy(A.color, B.color, A.color.Length);
            Array.Copy(A.light, B.light, A.light.Length);
            var tt = meta.loop ? (_t < 0 ? 0 : _t % D) : clamp(_t, 0, D);
            var alpha = active ? actorAlphaOf(_mod, tt, fx.options) : 1;
            drawActor(painterFor(B).place(FX, FY, flip), fx.options.get("actor") as Actor ?? stockActor(2), alpha);
            if (active) fx.draw(B, "front");
            var follow = act.follow ?? 1;
            double lean = q.num("lean", 0) * follow, cr = q.num("crouch", 0) * follow;
            // what's up on the body goes with it; what's on the floor stays on the floor
            (double, double) shiftOf(double ly)
            {
                double k = clamp((-11 - ly) / 7, 0, 1), f = clamp((-1 - ly) / 6, 0, 1);
                return (round(lean * k + rx * f), round(cr * k + ry * f));
            }
            bool rest(int sx, int sy)
            {
                double c = (flip ? FX - sx - 1 : sx - FX) + 12, r0 = sy - FY + 38;
                return c >= 0 && r0 >= 0 && c < 24 && r0 < 38 && Math.Floor(c) == c && Math.Floor(r0) == r0 && ActData.REST_MASK[(int)(r0 * 24 + c)] == 1;
            }
            int[] C = frame.color, Ls = frame.light;
            void copy(bool light, int sx, int sy, int s)
            {
                var (dx, dy) = shiftOf(sy - FY);
                double px = sx + (flip ? -dx : dx), py = sy + dy;
                var i = ActData.cell(px, py, W, H);
                if (i < 0) return;
                if (light)
                {
                    var d = Ls[i];
                    Ls[i] = unchecked((255 << 24) | (Math.Min(255, ((d >> 16) & 255) + ((s >> 16) & 255)) << 16) | (Math.Min(255, ((d >> 8) & 255) + ((s >> 8) & 255)) << 8) | Math.Min(255, (d & 255) + (s & 255)));
                }
                else if (((uint)s >> 24) == 255 || C[i] == 0) C[i] = s;
                else
                {
                    double k = ((uint)s >> 24) / 255.0;
                    var d = C[i];
                    int ch(int n) => (int)round(((s >> n) & 255) * k + ((d >> n) & 255) * (1 - k));
                    C[i] = (int)(Math.Max((uint)s >> 24, (uint)d >> 24) << 24) | (ch(16) << 16) | (ch(8) << 8) | ch(0);
                }
            }
            drawTargets();
            shadow();
            for (var sy = 0; sy < H; sy++)
                for (var sx = 0; sx < W; sx++)
                {
                    var c = A.color[sy * W + sx];
                    if (c != 0) copy(false, sx, sy, c);
                }
            drawGhosts();
            int restIndex(int s)
            {
                int c = s % 24, r0 = s / 24;
                double sx = flip ? FX - (c - 12) - 1 : FX + c - 12, sy = FY + r0 - 38;
                return ActData.cell(sx, sy, W, H);
            }
            for (var i = 0; i < r.n; i++)
            {
                int s = r.src[i] >= 0 ? ActData.NEAREST[r.src[i]] : -1;
                if (s < 0)
                {
                    if (alpha > 0.5) paint(i, r.color[i]);
                    continue;
                }
                var j = restIndex(s);
                var v = j >= 0 ? B.color[j] : ActData.REST_PX[s];
                if (v == 0) continue;
                // the effect left this bit of body alone, or changed it: carry the change, on top of this pixel's own shading
                paint(i, v == ActData.REST_PX[s] ? r.color[i] : ActData.carry(v, ActData.REST_PX[s], r.color[i]));
            }
            for (var sy = 0; sy < H; sy++)
                for (var sx = 0; sx < W; sx++)
                {
                    var j = sy * W + sx;
                    if (B.color[j] != 0 && B.color[j] != A.color[j] && !rest(sx, sy)) copy(false, sx, sy, B.color[j]);
                    if ((B.light[j] & 0xffffff) != 0) copy(true, sx, sy, B.light[j]);
                }
            drawStraw();
            drawDust();
        }

        /// <summary>Let a loop end: it fades out and done() goes true.</summary>
        public void stop()
        {
            fx.stop();
            stopped = true;
        }

        /// <summary>One-shots end when the last pose is over.</summary>
        public bool done() => stopped ? fx.done() : _t >= span.to && _stop <= 0;
    }

    public static partial class Px
    {
        private static double lerp_(double a, double b, double u) => a + (b - a) * u;
        private static readonly string[] EASE_BACK = { "hx", "hy", "lean", "crouch" };

        /// <summary>Between two poses: numbers move, everything else changes at the later key.</summary>
        public static Pose lerpPose(Pose a, Pose b, double u)
        {
            var o = STAND.with(a);
            var B = STAND.with(b);
            foreach (var kv in B)
            {
                var k = kv.Key;
                var v = kv.Value;
                if (v is double dv && o[k] is double ov) o[k] = lerp_(ov, dv, u);
                else if (o[k] == null && v is double dv2) o[k] = dv2;
            }
            // what the later pose doesn't mention eases back to its default
            foreach (var k in EASE_BACK)
                if (B[k] == null && o[k] is double ov) o[k] = lerp_(ov, 0, u);
            if (B["wl"] == null && o["wl"] is double wl) o["wl"] = lerp_(wl, 1, u);
            return o;
        }

        private static double easeOf(string how, double u) => how switch
        {
            "out" => 1 - (1 - u) * (1 - u),
            "in" => u * u,
            "line" => u,
            _ => u * u * (3 - 2 * u),
        };

        /// <summary>
        /// The pose at time t on a track of keys: `how` says how the pose arrives: smoothly by default, "out" fast then
        /// settling, "in" slowly then fast, "snap" holding the last pose and jumping on the key. Limbs move in whole 12 fps
        /// steps counted from each key, so they read as held drawings; the feet's position over the floor (x, y) stays smooth.
        /// </summary>
        public static Pose poseAt(IReadOnlyList<Key> track, double t)
        {
            if (t <= track[0].t) return track[0].pose;
            for (var i = 0; i < track.Count - 1; i++)
            {
                double t0 = track[i].t, t1 = track[i + 1].t;
                Pose a = track[i].pose, b = track[i + 1].pose;
                var how = track[i + 1].how;
                if (t >= t1) continue;
                if (how == "snap") return a;
                var stepped = t0 + Math.Floor((t - t0) * 12 + 1e-6) / 12;
                var o = lerpPose(a, b, easeOf(how, (stepped - t0) / (t1 - t0)));
                var u = easeOf(how, (t - t0) / (t1 - t0));
                o["x"] = lerp_(a.num("x", 0), b.num("x", 0), u);
                o["y"] = lerp_(a.num("y", 0), b.num("y", 0), u);
                return o;
            }
            return track[track.Count - 1].pose;
        }

        private static readonly string[] HELD_KEYS = { "fx", "fy", "bx", "by", "crouch", "lean", "x", "y" };

        /// <summary>Is the body between keys that hardly differ, or past the last?</summary>
        internal static bool isHeld(IReadOnlyList<Key> track, double t)
        {
            if (t >= track[track.Count - 1].t || t < track[0].t) return true;
            for (var i = 0; i < track.Count - 1; i++)
            {
                if (t >= track[i + 1].t) continue;
                Pose a = STAND.with(track[i].pose), b = STAND.with(track[i + 1].pose);
                if (!(track[i + 1].t - track[i].t > 0.4)) return false;
                foreach (var k in HELD_KEYS)
                    if (!(Math.Abs(a.num(k, 0) - b.num(k, 0)) < 1.5)) return false;
                return true;
            }
            return true;
        }

        /// <summary>When an act's poses begin and end, in effect time (a loop ends when it's told to).</summary>
        public static (double from, double to) actSpan(Effect mod)
        {
            var a = mod.act;
            var meta = mod.meta;
            var D = meta?.duration ?? 1;
            var k = a?.poses;
            var first = k != null && k.Count > 0 ? k[0].t : 0;
            var lastT = k != null && k.Count > 0 ? k[k.Count - 1].t : 0;
            return (Math.Min(0, first), meta != null && meta.loop ? double.PositiveInfinity : Math.Max(D, lastT));
        }

        /// <summary>
        /// An effect performed. t runs from the first pose (before the effect's own t = 0) to the last. update() holds
        /// everything still during a freeze; draw() paints the effect, the character and the target together. o: the
        /// effect's options, with x, y placing the feet. Without an act, it just plays. mod: a fresh Effect object.
        /// </summary>
        public static ActInstance createAct(Effect mod, Opts o = null) => new ActInstance(mod, o ?? new Opts());

        /// <summary>
        /// An act as plain data, for a game with its own character: how long the wind-up and recovery are, when to freeze and
        /// shake, what a target should do, and the poses themselves. Times are in the effect's own seconds: start the effect at 0.
        /// </summary>
        public static ActTiming actTiming(Effect mod)
        {
            var a = mod.act;
            if (a == null) return null;
            var (from, to) = actSpan(mod);
            var D = mod.meta?.duration ?? 1;
            var specs = a.targetList();
            var targets = new double[specs.Count];
            for (var i = 0; i < targets.Length; i++) targets[i] = specs[i].x ?? 66;
            var hits = new List<ActTimingHit>();
            if (a.hits != null)
                foreach (var h in a.hits)
                    hits.Add(new ActTimingHit { t = h.t, freeze = h.stop, shake = h.shake, amp = h.amp ?? 0, push = h.target ? h.push : 0, skin = h.skin, clearSkin = h.clearSkin, at = h.at });
            var poses = new List<ActTimingPose>();
            if (a.poses != null)
                foreach (var k in a.poses) poses.Add(new ActTimingPose { t = k.t, how = k.how ?? "smooth", pose = k.pose });
            return new ActTiming
            {
                windup = -from,
                recovery = mod.meta != null && mod.meta.loop ? 0 : Math.Max(0, to - D),
                onBody = a.onBody,
                targets = targets,
                hits = hits,
                poses = poses,
            };
        }

        /// <summary>The box an act needs in local space, so nothing gets cut off: (x0, y0, x1, y1), sampled over its poses.</summary>
        public static (double x0, double y0, double x1, double y1) actBounds(Effect mod)
        {
            var a = mod.act;
            double w = mod.meta.size[0], h = mod.meta.size[1], ox = mod.meta.origin[0], oy = mod.meta.origin[1];
            double x0 = -ox, y0 = -oy, x1 = w - ox, y1 = h - oy;
            void see(Pose p)
            {
                var r = posed(p);
                double X = round(p.num("x", 0)), Y = round(p.num("y", 0)), ra = r.x0, rb = r.x1;
                x0 = Math.Min(x0, ra + X - 1); x1 = Math.Max(x1, rb + X + 1); y0 = Math.Min(y0, r.y0 + Y - 1); y1 = Math.Max(y1, r.y1 + Y + 1);
            }
            var k = a?.poses;
            if (k != null)
            {
                for (var t = k[0].t; t <= k[k.Count - 1].t; t += 1.0 / 12) see(poseAt(k, t));
                foreach (var key in k) see(key.pose);
            }
            else see(STAND);
            if (a != null)
                foreach (var g in a.targetList())
                {
                    var tx = g.x ?? 66;
                    x0 = Math.Min(x0, tx - 30); x1 = Math.Max(x1, tx + 36); y0 = Math.Min(y0, -56);
                }
            return (x0, y0, x1, y1);
        }
    }
}
