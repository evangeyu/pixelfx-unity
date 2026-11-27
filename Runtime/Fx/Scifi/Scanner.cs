// port-of: src/fx/scifi/scanner.js@84d1d0e2cd5ca81e15025dcea84db441cadab3cc
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;
using static PixelFx.Effects.ScifiLib;

namespace PixelFx.Effects
{
    public sealed class Scanner : Effect
    {
        public const string ID = "scifi/scanner";

        private static readonly Meta META = new Meta
        {
            name = "Scanner",
            desc = "Brackets snap onto the hero, a scan line sweeps head to toe leaving a cooling outline, and a readout counts up to OK before it all lets go.",
            tags = new[] { "scifi", "scan", "target", "hud", "tech", "status", "ui", "loop" },
            size = new double[] { 112, 78 },
            origin = new double[] { 42, 58 },
            duration = 3.2,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#03140a", "#06301a", "#0c5a2c", "#16893e", "#2cc256", "#7cf08c", "#d0ffd4", "#ffffff" }, ["seed"] = 22.0 },
        };

        public override Meta meta => META;

        private static readonly Pose STIFF = Pose.of("turn", 0.9, "crouch", -1, "fx", -7, "fy", -14, "bx", 8, "by", -14, "ffx", -3, "fbx", 4);
        private static readonly Pose OK_ = Pose.of("turn", 0.9, "fx", -9, "fy", -37, "bx", 8, "by", -15, "ffx", -3, "fbx", 4);
        private static readonly Pose EMPTY = new Pose();

        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, EMPTY),
                new Key(0.3, STIFF, "snap"),
                new Key(1.75, STIFF),
                new Key(1.85, OK_, "snap"),
                new Key(2.5, OK_),
                new Key(2.8, EMPTY),
                new Key(3.2, EMPTY),
            },
        };

        public override Act act => ACT;

        private const double D = 3.2, LOCK = 0.3, SCAN0 = 0.42, SCAN1 = 1.6, DONE = 1.75, LET = 2.5;

        private sealed class BodyInfo
        {
            public List<(int x, int y)> edge;
            public Dictionary<int, (int minX, int maxX)> rows;
        }

        [ThreadStatic] private static ConditionalWeakTable<Actor, BodyInfo> _bodies;
        private static ConditionalWeakTable<Actor, BodyInfo> bodies => _bodies ??= new ConditionalWeakTable<Actor, BodyInfo>();
        [ThreadStatic] private static ConditionalWeakTable<Actor, Dictionary<string, Ghosts>> _ghostCache;
        private static ConditionalWeakTable<Actor, Dictionary<string, Ghosts>> ghostCache => _ghostCache ??= new ConditionalWeakTable<Actor, Dictionary<string, Ghosts>>();

        private static BodyInfo body(Actor A)
        {
            if (bodies.TryGetValue(A, out var b)) return b;
            var m = A.mask;
            bool on(int x, int y) => x >= 0 && y >= 0 && x < m.w && y < m.h && m.data[y * m.w + x] != 0;
            var edge = new List<(int, int)>();
            var rows = new Dictionary<int, (int minX, int maxX)>();
            int ax = (int)A.x, ay = (int)A.y;
            for (var y = -1; y <= m.h; y++)
                for (var x = -1; x <= m.w; x++)
                {
                    if (on(x, y))
                    {
                        int ry = ay + y, rx = ax + x;
                        rows[ry] = rows.TryGetValue(ry, out var r) ? (Math.Min(r.minX, rx), Math.Max(r.maxX, rx)) : (rx, rx);
                    }
                    else if (on(x - 1, y) || on(x + 1, y) || on(x, y - 1) || on(x, y + 1)) edge.Add((ax + x, ay + y));
                }
            b = new BodyInfo { edge = edge, rows = rows };
            bodies.Add(A, b);
            return b;
        }

        private static double scanY(double t, Actor A) => lerp(A.y - 3, 1, ease.inOutSine(clamp((t - SCAN0) / (SCAN1 - SCAN0))));
        private static double scanT(double y, Actor A) => SCAN0 + ((SCAN1 - SCAN0) * Math.Acos(1 - 2 * clamp((y + 0.5 - (A.y - 3)) / (4 - A.y)))) / PI;

        private static void bracket(Painter p, double x, double y, int sx, int sy, int L, int c, int hot, double a)
        {
            p.line(x, y, x + sx * L, y, c, a);
            p.line(x, y, x, y + sy * L, c, a);
            p.line(x + sx, y + sy, x + sx * 3, y + sy, c, a * 0.6);
            p.dot(x, y, hot, a);
        }

        private static Ghosts ghosts(double seed, Actor A, int[] C)
        {
            var byActor = ghostCache.GetOrCreateValue(A);
            string key = $"{seed}:{string.Join(",", C)}:{Rng.traceOn}";
            if (byActor.TryGetValue(key, out var g)) return g;
            var rows = body(A).rows;
            g = new Ghosts(D, ground: _ => 0, box: new double[] { -40, -58, 68, 9 });
            for (var y = (int)A.y; y < 0; y += 3)
            {
                if (!rows.TryGetValue(y, out var r)) continue;
                foreach (var (x, s) in new[] { (r.minX - 1, -1), (r.maxX + 1, 1) })
                    if (rand(seed, y, s) < 0.6)
                        g.add(scanT(y, A), P.MOTE, x, y, s * (30 + 50 * rand(y, s, 3)), -10 + 20 * rand(y, s, 4), 0.2 + 0.15 * rand(y, s, 5), rand(y, s, 6) < 0.4 ? WHITE : C[5], 0.6);
            }
            byActor[key] = g;
            return g;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var A = o.as_<Actor>("actor");
            double seed = o.num("seed", 22);
            var b = body(A);
            var edge = b.edge;
            var rows = b.rows;
            double bx0 = A.x - 4, bx1 = A.x + A.w + 3, by0 = A.y - 4, by1 = 3;
            double @lock = ease.outBack(clamp(t / LOCK), 2.2), @out = ease.inCubic(clamp((t - LET) / 0.45)), spread = (1 - @lock) * 14 + @out * 12;
            bool gone = t > LET + 0.45 || (t > LET + 0.25 && ((int)Math.Floor((t - LET) * 20)) % 2 == 1);
            double vis = gone ? 0 : 1;
            bool flash = (t > LOCK && t < LOCK + 0.07) || (t > DONE && t < DONE + 0.05) || (t > DONE + 0.12 && t < DONE + 0.17);
            int bc = flash ? WHITE : C[5];
            const int L = 7;
            if (vis > 0)
                foreach (var (x, y, sx, sy) in new[] { (bx0 - spread, by0 - spread, 1, 1), (bx1 + spread, by0 - spread, -1, 1), (bx0 - spread, by1 + spread, 1, -1), (bx1 + spread, by1 + spread, -1, -1) })
                {
                    bracket(p, x, y, sx, sy, L, bc, WHITE, vis);
                    p.glow(x, y, 6, C[4], 0.35 * vis);
                }
            double lk = (t - LOCK) / 0.3;
            if (lk >= 0 && lk < 1)
            {
                double e = 3 + 10 * ease.outCubic(lk);
                int c = lk < 0.25 ? WHITE : lk < 0.5 ? C[6] : lk < 0.75 ? C[5] : C[3];
                p.line(bx0 - e, by0 - e, bx1 + e, by0 - e, c);
                p.line(bx0 - e, by1 + e, bx1 + e, by1 + e, c);
                p.line(bx0 - e, by0 - e, bx0 - e, by1 + e, c);
                p.line(bx1 + e, by0 - e, bx1 + e, by1 + e, c);
            }
            double pulse = since(t, DONE, D) < 0.3 ? 1 - since(t, DONE, D) / 0.3 : 0, offY = lerp(A.y - 2, 2, clamp((t - LET) / 0.4));
            if (t > SCAN0)
                foreach (var (x, y) in edge)
                {
                    double a = t - scanT(y, A);
                    if (a < 0 || (t > LET && y < offY)) continue;
                    int c = pulse > 0.4 ? WHITE : a < 0.07 ? WHITE : a < 0.25 ? C[6] : a < 0.6 ? C[5] : t > LET - 0.3 ? C[3] : C[4];
                    p.px(x, y, c);
                }
            if (t > SCAN0 && t < SCAN1)
            {
                int y = (int)Math.Floor(scanY(t, A)), mw = A.mask.w, ax = (int)A.x, ay = (int)A.y;
                for (var k = 1; k <= 5; k++)
                {
                    if (rows.TryGetValue(y - k, out var rk))
                        for (var x = rk.minX; x <= rk.maxX; x++)
                            if (A.mask.data[(y - k - ay) * mw + x - ax] != 0)
                                p.blend(x + 0.5, y - k + 0.5, k < 2 ? C[6] : C[5], 0.55 - k * 0.09);
                }
                rows.TryGetValue(y, out var ry);
                bool hasRow = rows.ContainsKey(y);
                for (var x = (int)bx0 - 2; x <= bx1 + 2; x++)
                {
                    bool inside = hasRow && x >= ry.minX && x <= ry.maxX;
                    p.px(x, y, inside ? WHITE : C[6]);
                    p.blend(x + 0.5, y - 0.5, C[5], 0.35);
                }
                p.glowLine(bx0, y, bx1, y, 6, C[5], 0.45);
                if (hasRow)
                    foreach (var x in new[] { ry.minX - 0.5, ry.maxX + 1.5 })
                        sparkle(p, x, y + 0.5, 2, C[6], C[5], 0.3);
            }
            double lead = clamp((t - LOCK) / 0.1);
            if (vis > 0 && lead > 0)
            {
                double px = bx1 + spread + 6, py = by0 - spread + 2, k = clamp((t - SCAN0) / (SCAN1 - SCAN0));
                bool ok = t > DONE;
                p.line(bx1 + spread, by0 - spread, lerp(bx1 + spread, px - 1, lead), lerp(by0 - spread, py + 4, lead), C[3]);
                if (lead < 1) { ghosts(seed, A, C).at(t).draw(p); return; }
                p.line(px - 1, py + 4, px + 1, py + 4, C[3]);
                double del = clamp((t - LET) / 0.25);
                string full = ok ? "OK" : $"{(int)Math.Floor(k * 100)}%";
                string label = full.Substring(0, (int)Math.Ceiling(full.Length * (1 - del)));
                bool blinkOk = ok && ((int)Math.Floor((t - DONE) * 8)) % 2 == 0 && t < DONE + 0.5;
                if (label.Length > 0) p.text(label, px + 2, py, blinkOk ? WHITE : C[6], new TextOpts { font = "mini", scale = 2, shadow = C[1] });
                for (var i = 0; i < 10; i++)
                {
                    if (i >= 10 * (1 - del)) break;
                    bool on = (i + 1) / 10.0 <= k + 1e-6 || ok;
                    p.rect(px + 2 + i * 3, py + 13, 2, 3, on ? (ok ? C[6] : C[5]) : C[2]);
                }
                p.glow(px + 16, py + 6, 18, C[4], 0.2 * vis);
            }
            ghosts(seed, A, C).at(t).draw(p);
        }
    }
}
