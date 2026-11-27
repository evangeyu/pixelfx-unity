// The bolt's forked shape, its halo-body-core inking and its flicker follow Sprite Fusion's open-source
// lightning (https://www.spritefusion.com/pixel-art-vfx/lightning), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/lightning/storm-cloud.js@ba598245265c83ec0ecaa46d0b3e6ec59e0aaebc
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.LightningLib;

namespace PixelFx.Effects
{
    public sealed class StormCloud : Effect
    {
        public const string ID = "lightning/storm-cloud";

        private static readonly Meta META = new Meta
        {
            name = "Storm cloud",
            desc = "A storm cloud boils overhead, billows lit from inside by flickering discharges, ragged scud under its flat dark base; rain slants down and once a loop a bolt cracks to the floor.",
            tags = new[] { "lightning", "storm", "weather", "cloud", "rain", "ambient", "loop" },
            size = new double[] { 168, 176 },
            origin = new double[] { 84, 164 },
            duration = 3,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = VOLT,
                ["sparks"] = PLASMA,
                ["cloud"] = new[] { "#09070f", "#120f1e", "#1b182e", "#252640", "#323758", "#464d78", "#646b9c" },
                ["rain"] = new[] { "#2b3250", "#46527a", "#6d7cab", "#a5b5e0" },
                ["seed"] = 8.0,
            },
        };

        public override Meta meta => META;

        // JS: const P = 3 (the period)
        private const double FPS = 30, PER = 3, BASE = -100, TOP = -156, TH = 0.35;
        private const int N = 90;
        private static readonly double VIS = Math.Sqrt(1 - Math.Sqrt(TH));
        // the billows: [x, y, visible radius, squash]; a tower leaning into a flat anvil sheared off to the right, big
        // billows of all sizes below it, smaller shoulders, a flat run along the base
        private static readonly double[][] BILLOWS =
        {
            new double[] { -6, -132, 17 }, new double[] { 18, -127, 14 }, new double[] { -28, -122, 12 }, new double[] { 38, -118, 10 }, new double[] { 0, -142, 12 },
            new double[] { 14, -149, 19, 0.38 }, new double[] { 40, -148, 14, 0.34 },
            new double[] { -48, -113, 10 }, new double[] { 55, -110, 9 }, new double[] { -17, -115, 13 }, new double[] { 22, -113, 12 },
            new double[] { -42, -104, 11 }, new double[] { -10, -104, 12 }, new double[] { 20, -104, 11 }, new double[] { 48, -103, 9 }, new double[] { -63, -104, 7 }, new double[] { 66, -103, 6 },
        };
        // discharges inside: [frame, billow, strength]; the bolt to the floor at frame BOLT, out of billow BOLT_B
        private static readonly (int f, int b, double k)[] FLASHES = { (7, 2, 0.8), (8, 9, 0.55), (29, 1, 0.75), (31, 10, 1), (33, 3, 0.5), (70, 0, 0.8), (71, 4, 0.55), (72, 5, 0.35) };
        private const int BOLT = 52, BOLT_B = 12;
        private static readonly double[] BK = { 1, 0.7, 0.3, 0.95, 0.5, 0.75, 0.2 };
        private const double W0 = -84, H0 = TOP - 6;
        private const int GW = 168, GH = (int)(BASE + 8 - H0);
        private sealed class RenderBuffers
        {
            public readonly double[] FIELD = new double[GW * GH], GXF = new double[GW * GH], GYF = new double[GW * GH], LIT = new double[GW * GH];
        }

        [ThreadStatic] private static RenderBuffers renderBuffers;
        private static readonly int[] SIDES = { -1, 1 };

        private sealed class Billow
        {
            public double sq, x, y, r;
        }

        // where each billow is this frame: drifting, breathing and boiling up on its own clock, all seamless over the loop
        private static Billow[] billows(double seed, double ph)
        {
            var output = new Billow[BILLOWS.Length];
            for (var i = 0; i < BILLOWS.Length; i++)
            {
                var bl = BILLOWS[i];
                double x = bl[0], y = bl[1], v = bl[2], sq = bl.Length > 3 ? bl[3] : 1;
                var top = y < -112 && sq == 1;
                var boil = 0.82 + 0.3 * pow(sin(Math.PI * ((ph + i * 0.37) % 1)), 2);
                output[i] = new Billow
                {
                    sq = sq,
                    x = x + 3.5 * loopNoise(ph, 0.7, seed + i) + (sq < 1 ? 4 * loopNoise(ph, 0.5, seed + i + 90) : 0),
                    y = y + 2 * loopNoise(ph, 0.7, seed + i + 30) - (top ? 4 * (boil - 0.97) : 0),
                    r = (v * (top ? boil : 1 + 0.08 * loopNoise(ph, 0.6, seed + i + 60))) / VIS,
                };
            }
            return output;
        }

        // the cloud as one field: billows summed so they fuse, clipped flat at the base, its edge ragged with drifting
        // noise; shaded as one mass (a lit top, a cool middle, a dark belly), discharges lighting whole billows from inside
        private static void cloud(Painter p, Billow[] B, double ph, double seed, int[] K, int[] C, List<(int b, double k)> flashes)
        {
            var buffers = renderBuffers ??= new RenderBuffers();
            Array.Clear(buffers.FIELD, 0, buffers.FIELD.Length);
            Array.Clear(buffers.GXF, 0, buffers.GXF.Length);
            Array.Clear(buffers.GYF, 0, buffers.GYF.Length);
            Array.Clear(buffers.LIT, 0, buffers.LIT.Length);
            for (var i = 0; i < B.Length; i++)
            {
                var b = B[i];
                double k = get(flashes, i), r2 = b.r * b.r, ry = b.r * b.sq;
                for (var y = (int)Math.Max(0, Math.Floor(b.y - ry - H0)); y < Math.Min(GH, Math.Ceiling(b.y + ry - H0)); y++)
                    for (var x = (int)Math.Max(0, Math.Floor(b.x - b.r - W0)); x < Math.Min(GW, Math.Ceiling(b.x + b.r - W0)); x++)
                    {
                        double dx = x + W0 + 0.5 - b.x, dy = (y + H0 + 0.5 - b.y) / b.sq, d2 = (dx * dx + dy * dy) / r2;
                        if (d2 >= 1) continue;
                        var j = y * GW + x;
                        double u = 1 - d2, c = u * u;
                        buffers.FIELD[j] = (buffers.FIELD[j] + c);
                        buffers.GXF[j] = (buffers.GXF[j] + (-4 * u * dx) / r2);
                        buffers.GYF[j] = (buffers.GYF[j] + (-4 * u * dy) / (r2 * b.sq));
                        if (k != 0) buffers.LIT[j] = (buffers.LIT[j] + k * (0.25 + 0.75 * c) * (d2 < 1 ? 1 : 0));
                    }
            }
            var ramp = new[] { K[0], K[1], K[2], K[3], K[4], K[5], K[6], C[3], C[4], C[5], C[6] };
            var n = K.Length;
            for (var y = 0; y < GH; y++)
            {
                var cy = y + H0 + 0.5;
                for (var x = 0; x < GW; x++)
                {
                    var j = y * GW + x;
                    if (buffers.FIELD[j] < TH - 0.06) continue;
                    double cx = x + W0 + 0.5, bse = BASE + 1.5 * tileNoise(cx * 0.12 + 9 * ph, 3, 9, 0, seed + 5);
                    var F = buffers.FIELD[j] * (1 - smooth(bse - 3, bse, cy)) + 0.05 * tileNoise(cx * 0.21 + 18 * ph, cy * 0.21, 18, 0, seed);
                    if (F < TH) continue;
                    // the field's slope rounds each billow's top; height does the rest: lit above, cool in the middle, dark below
                    double gl = orOne(hypot(buffers.GXF[j], buffers.GYF[j])), lam = -(buffers.GXF[j] * 0.42 + buffers.GYF[j] * 0.9) / gl, edge = Math.Min(1, gl * 5) * (F < TH + 0.08 ? 1 : 0.55);
                    var h = 1 - 2 * clamp((cy - TOP) / (BASE - TOP));
                    var i = 2.7 + 2.2 * h + 1.3 * lam * edge + 0.4 * tileNoise(cx * 0.16 + 12 * ph, cy * 0.16, 12, 0, seed + 9);
                    if (F < TH + 0.05 && lam > 0.3 && h > -0.5) i += 1;
                    if (cy > bse - 6) i -= 1;
                    i = clamp(round(i), 0, n - 1);
                    // lit from inside: brightest deep in the billow, breaking up through the cloud's own lumps toward its edges
                    var L = buffers.LIT[j] * (0.7 + 0.6 * tileNoise(cx * 0.2 - 14 * ph, cy * 0.2, 14, 0, seed + 3));
                    if (L > 0.12) i = Math.Min(ramp.Length - 1, i + round(L * 5.5));
                    p.px(cx, cy, ramp[(int)i]);
                }
            }
        }

        // scud: ragged wisps that form under the base, drift off on the wind and fray away
        private static void scud(Painter p, double ph, double seed, int[] K)
        {
            var r = rng(seed, 13);
            for (var w = 0; w < 6; w++)
            {
                double x0 = r.range(-60, 60), y0 = BASE + r.range(3, 9), rx = r.range(10, 20), ry = r.range(1.3, 2.2), off = r.next(), u = (ph + off) % 1, a = pow(sin(Math.PI * u), 0.8);
                var xc = x0 + 16 * (u - 0.5);
                for (var y = Math.Floor(y0 - ry - 1); y <= y0 + ry + 1; y++)
                    for (var x = Math.Floor(xc - rx - 1); x <= xc + rx + 1; x++)
                    {
                        double dx = (x + 0.5 - xc) / rx, dy = (y + 0.5 - y0) / ry, nz = tileNoise((x + 0.5) * 0.35 + 10 * ph + w * 7, (y + 0.5) * 0.5, 10, 0, seed + 20 + w);
                        var v = (1 - dx * dx - dy * dy) * a + 0.6 * nz - 0.25;
                        if (v > 0) p.blend(x + 0.5, y + 0.5, v > 0.4 ? K[2] : K[3], Math.Min(0.6, 0.2 + v * 0.7));
                    }
            }
        }

        // JS Map semantics over a short list: get (0 when missing) and set (in place, or appended)
        private static double get(List<(int b, double k)> m, int b)
        {
            foreach (var e in m)
                if (e.b == b) return e.k;
            return 0;
        }

        private static void set(List<(int b, double k)> m, int b, double k)
        {
            for (var i = 0; i < m.Count; i++)
                if (m[i].b == b)
                {
                    m[i] = (b, k);
                    return;
                }
            m.Add((b, k));
        }

        private sealed class Glow
        {
            public double x, y, k, r;
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            var K = fit(o.colors("cloud"), 7);
            var RN = fit(o.colors("rain"), 4);
            var S = o.colors("sparks");
            var seed = o.num("seed");
            var f = (int)(Math.Floor(t * FPS + 1e-6) % N);
            var ph = f / (double)N;
            var B = billows(seed, ph);
            var br = rng(seed, 5, BOLT);
            var ba = f - BOLT;
            double bx0 = BILLOWS[BOLT_B][0] + br.range(-4, 4), bx1 = br.range(-24, 24);
            // what's lighting the cloud this frame: discharges inside billows, and the billow the bolt leaves from
            var flashes = new List<(int b, double k)>();
            foreach (var (ff, b, k) in FLASHES)
                if (ff == f) set(flashes, b, k);
            if (ba >= 0 && ba < BK.Length) set(flashes, BOLT_B, Math.Max(get(flashes, BOLT_B), BK[ba]));
            var glows = new List<Glow>();
            foreach (var (b, k) in flashes) glows.Add(new Glow { x = B[b].x, y = B[b].y, k = k, r = B[b].r * VIS * (B[b].sq < 1 ? 1.6 : 2.2) });
            double flash = 0;
            foreach (var l in glows) flash = Math.Max(flash, l.k);

            // rain: slanting streaks from the belly, splashing on the floor, lit when the sky flashes
            cycle(t, PER, 150, seed + 11, g => g.range(0.5, 0.62), (age, life, r, _) =>
            {
                double x0 = r.range(-62, 62), vy = r.range(190, 240), vx = -vy * 0.18, tf = (0 - (BASE + 4)) / vy;
                if (age < tf)
                {
                    double x = x0 + vx * age, y = BASE + 4 + vy * age, l = r.range(4, 6.5);
                    p.line(x - vx * 0.018 * (l / 4), y - l, x, y, colorFn(u => u > 0.7 ? (flash > 0.5 ? C[5] : RN[3]) : flash > 0.5 ? C[3] : RN[u > 0.35 ? 2 : 1]));
                }
                else if (age < tf + 0.12)
                {
                    double x = x0 + vx * tf, a = (age - tf) / 0.12;
                    foreach (var s in SIDES) p.px(x + s * (1 + a * 2.5), -1 - sin(a * Math.PI) * 2.5, a < 0.5 ? RN[3] : RN[2]);
                    if (a < 0.4) p.px(x, 0, RN[3]);
                }
            });
            // the scud hanging under the base, the cloud, then the light of whatever burns inside it
            scud(p, ph, seed, K);
            cloud(p, B, ph, seed, K, C, flashes);
            foreach (var l in glows) p.glow(l.x, l.y, l.r, C[4], 0.4 * l.k);
            p.glow(0, -122, 80, C[2], 0.05 + 0.22 * flash);
            // a discharge crawls along the belly now and then
            foreach (var (ff, b, k) in FLASHES)
                if (ff == f && k > 0.6)
                {
                    var r = rng(seed, 7, ff);
                    var x = B[b].x;
                    crackle(p, zigzag(r, x - r.range(12, 22), BASE - r.range(2, 6), x + r.range(12, 22), BASE - r.range(1, 5), 0.25, 0.5), 0.6, C, 0.4);
                }
            // the bolt: struck once a loop, forked, flickering, the floor lit and sparks thrown where it lands
            if (ba >= 0 && ba < BK.Length)
            {
                var k = BK[ba];
                stroke(p, zigzag(rng(seed, 9, BOLT), bx0, BASE - 3, bx1, 0, 0.22, 0.7), k, C, ba == 0 ? 1.15 : 1, new StrokeOpts { hero = ba == 0 });
                p.circle(bx1, -1, 3 * k + 1.5, C[2]);
                p.circle(bx1, -1, 3 * k + 0.5, C[5]);
                p.circle(bx1, -1, 2 * k, WHITE);
                p.glow(bx1, -22, 78, C[3], 0.5 * k);
                p.glow(bx1, -3, 18, C[5], 0.45 * k);
                p.glow(bx0, BASE, 84, C[4], 0.3 * k);
            }
            var sa = (((t - BOLT / FPS) % PER) + PER) % PER;
            for (var j = 0; j < 16; j++)
            {
                var q = rng(seed, 31, j);
                var life = q.range(0.25, 0.6);
                if (sa >= life) continue;
                double a = -Math.PI / 2 + q.range(-1.3, 1.3), sp = q.range(60, 200);
                var (x, y, vx, vy) = flight(bx1, -1, cos(a) * sp, sin(a) * sp, sa, floor: 0);
                spark(p, x, y, vx, vy, 1 - sa / life, S);
            }
        }
    }
}
