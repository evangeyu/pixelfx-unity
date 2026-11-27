// Arcs leaping between points of the silhouette's edge, re-struck every other frame, grounding to the floor, and
// the periodic jolt that throws sparks follow Sprite Fusion's open-source lightning crackle
// (https://www.spritefusion.com/pixel-art-vfx/lightning), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/lightning/electrified.js@e79222e69e8344f1fd0d3bb6f40afc4ab8757692
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static PixelFx.Px;
using static PixelFx.Effects.LightningLib;

namespace PixelFx.Effects
{
    public sealed class Electrified : Effect
    {
        public const string ID = "lightning/electrified";

        private static readonly Meta META = new Meta
        {
            name = "Electrified",
            desc = "Current runs through a character: arcs crawl over and leap across the body, sparks spit off, the body flares to an electric silhouette on each jolt, and the feet ground out.",
            tags = new[] { "lightning", "electric", "status", "shock", "stun", "actor", "loop" },
            size = new double[] { 108, 92 },
            origin = new double[] { 54, 76 },
            duration = 2,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = VOLT, ["sparks"] = PLASMA, ["seed"] = 5.0 },
        };

        public override Meta meta => META;

        private static readonly Pose TENSE = Pose.of("turn", 0.9, "crouch", 3, "fx", -8, "fy", -17, "bx", 9, "by", -17, "ffx", -3, "fbx", 4);
        private static readonly Pose JOLT_A = Pose.of("turn", 1.1, "crouch", 0, "y", -1, "fx", -13, "fy", -36, "bx", 13, "by", -17, "ffx", -4, "fbx", 5);
        private static readonly Pose JOLT_B = Pose.of("turn", 0.7, "crouch", 1, "y", -1, "fx", -13, "fy", -16, "bx", 13, "by", -36, "ffx", -4, "fbx", 5);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, TENSE),
                new Key(0.1, JOLT_A, "snap"),
                new Key(0.17, JOLT_B, "snap"),
                new Key(0.3, TENSE, "snap"),
                new Key(0.733, TENSE),
                new Key(0.733, JOLT_B, "snap"),
                new Key(0.8, JOLT_A, "snap"),
                new Key(0.93, TENSE, "snap"),
                new Key(1.367, TENSE),
                new Key(1.367, JOLT_A, "snap"),
                new Key(1.45, JOLT_B, "snap"),
                new Key(1.58, TENSE, "snap"),
                new Key(2, TENSE),
            },
        };

        public override Act act => ACT;

        // JS: const P = 2 (the period)
        private const double FPS = 30, PER = 2;
        private const int N = 60;
        private static readonly (int f0, double k)[] JOLTS = { (3, 1), (22, 0.7), (41, 0.9) };
        private static readonly double[] LIFT = { 1.1, 0.6, -0.2 };
        [ThreadStatic] private static ConditionalWeakTable<Mask, List<double[]>> _edges;
        private static ConditionalWeakTable<Mask, List<double[]>> edges => _edges ??= new ConditionalWeakTable<Mask, List<double[]>>();

        // the silhouette's edge pixels, in local space
        private static List<double[]> edgeOf(Actor A)
        {
            if (edges.TryGetValue(A.mask, out var e)) return e;
            var m = A.mask;
            bool on(int x, int y) => x >= 0 && y >= 0 && x < m.w && y < m.h && m.data[y * m.w + x] != 0;
            e = new List<double[]>();
            for (var y = 0; y < m.h; y++)
                for (var x = 0; x < m.w; x++)
                    if (on(x, y) && (!on(x - 1, y) || !on(x + 1, y) || !on(x, y - 1) || !on(x, y + 1))) e.Add(new[] { A.x + x + 0.5, A.y + y + 0.5 });
            edges.Add(A.mask, e);
            return e;
        }

        private static (int a, double k)? jolt(int f)
        {
            foreach (var (f0, k) in JOLTS)
                if (f >= f0 && f < f0 + 3) return (f - f0, k);
            return null;
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var A = o.get("actor") as Actor;
            var f = (int)(Math.Floor(t * FPS + 1e-6) % N);
            var j = jolt(f);
            var r = rng(o.num("seed"), 4, f);
            // a cold aura: a broken outline that flickers round the body, light pooling at the feet
            p.outline(A.mask, A.x, A.y, j.HasValue ? C[4] : r.next() < 0.5 ? C[2] : C[1]);
            p.glow(0, -18, 30, C[3], j.HasValue ? 0.55 * j.Value.k : 0.16 + 0.1 * r.next());
            p.glow(0, -2, 22, C[4], 0.18);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var S = o.colors("sparks");
            var seed = o.num("seed");
            var A = o.get("actor") as Actor;
            var E = edgeOf(A);
            var f = (int)(Math.Floor(t * FPS + 1e-6) % N);
            var j = jolt(f);
            // the jolt: the body flares to an electric silhouette, then fades back through its own shading
            if (j.HasValue)
            {
                var lift = LIFT[j.Value.a] * j.Value.k;
                var ramp = new[] { C[1], C[2], C[3], C[4], C[5], C[6], C[7] };
                int aw = (int)A.w, ah = (int)A.h;
                for (var y = 0; y < ah; y++)
                    for (var x = 0; x < aw; x++)
                    {
                        var c = A.pixels[y * aw + x];
                        if (c != 0) p.px(A.x + x, A.y + y, ramp[(int)clamp(round(0.4 + luma(c) * 6 + lift), 0, 6)]);
                    }
                p.glow(0, -19, 26, C[5], 0.5 * j.Value.k * (1 - j.Value.a / 3.0));
            }
            // arcs: two or three at a time, re-struck every other frame, leaping between nearby points of the edge
            var r = rng(seed, 7, f >> 1);
            var n = 2 + (j.HasValue ? 2 : r.Int(0, 1));
            for (var i = 0; i < n; i++)
            {
                var a = r.pick(E);
                double ang = r.range(0, TAU), d = r.range(6, 14);
                var b = new[] { a[0] + cos(ang) * d, a[1] + sin(ang) * d };
                for (var kk = 0; kk < 10; kk++)
                {
                    var c = r.pick(E);
                    if (hypot(c[0] - b[0], c[1] - b[1]) < 5 && hypot(c[0] - a[0], c[1] - a[1]) > 4) b = c;
                }
                var k = ((f & 1) != 0 ? 0.75 : 0.95) * r.range(0.6, 1);
                crackle(p, zigzag(rng(seed, 8, f, i), a[0], a[1], b[0], b[1], 0.42, 0.35), k, C, 0.4);
                // the edge catches the light where an arc touches it
                foreach (var e in E)
                    if (hypot(e[0] - a[0], e[1] - a[1]) < 3.5 || hypot(e[0] - b[0], e[1] - b[1]) < 3) p.px(e[0] - 0.5, e[1] - 0.5, C[5]);
            }
            // the feet ground out to the floor now and then
            if (r.next() < (j.HasValue ? 0.9 : 0.35))
            {
                var s = r.sign();
                var x0 = s * r.range(3, 8);
                crackle(p, zigzag(rng(seed, 9, f), x0, -1.5, x0 + s * r.range(5, 12), -0.5, 0.45, 0.3), 0.7, C, 0.35);
                p.glow(x0, -1, 10, C[5], 0.35);
            }
            // sparks: a spray off the edge with every jolt, and a few spat out between them
            foreach (var (f0, kj) in JOLTS)
            {
                var age = (((t - f0 / FPS) % PER) + PER) % PER;
                for (var i = 0; i < 9; i++)
                {
                    var q = rng(seed, 21, f0, i);
                    var life = q.range(0.18, 0.4);
                    if (age >= life) continue;
                    var e0 = E[(int)Math.Floor(q.next() * E.Count)];
                    double x0 = e0[0], y0 = e0[1], ang = Math.Atan2(y0 + 19, x0) + q.range(-0.7, 0.7), sp = q.range(60, 150) * kj;
                    var (x, y, vx, vy) = flight(x0, y0, cos(ang) * sp, sin(ang) * sp - 30, age, floor: 0);
                    spark(p, x, y, vx, vy, 1 - age / life, S);
                }
            }
            cycle(t, PER, 8, seed + 3, g => g.range(0.15, 0.3), (age, life, q, _) =>
            {
                var e0 = E[(int)Math.Floor(q.next() * E.Count)];
                double x0 = e0[0], y0 = e0[1], ang = Math.Atan2(y0 + 19, x0) + q.range(-0.6, 0.6), sp = q.range(50, 110);
                var (x, y, vx, vy) = flight(x0, y0, cos(ang) * sp, sin(ang) * sp - 20, age, floor: 0);
                spark(p, x, y, vx, vy, 1 - age / life, S);
            });
        }
    }
}
