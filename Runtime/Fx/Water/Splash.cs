// The droplet recipe (shaded beads with tails that fly, land and throw up a little crown of their own) is
// adapted from Sprite Fusion's open-source blood (https://www.spritefusion.com/pixel-art-vfx/blood),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/water/splash.js@abb52499d80bcb461a33e8a94f2355dfe90c2bcc
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.WaterLib;

namespace PixelFx.Effects
{
    public sealed class Splash : Effect
    {
        public const string ID = "water/splash";

        private static readonly Meta META = new Meta
        {
            name = "Splash",
            desc = "A stone drops into still water: a white hit, a crown that tears into droplets arcing out to plink down with rings, a jet that bounces back, foam and drifting mist.",
            tags = new[] { "water", "splash", "impact", "drop", "liquid", "one-shot" },
            size = new double[] { 176, 100 },
            origin = new double[] { 88, 78 },
            duration = 2.5,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = WATER, ["stone"] = true, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private const double SY = 0.22, HIT = 0.16, G = 820, JET = 0.3, TEAR = 0.11;
        private const int FINGERS = 12;
        private static readonly double[][] GLUGS = { new double[] { 0, 0.95 }, new double[] { 1, 1.2 }, new double[] { 2, 1.5 } };

        // the crown over time u after the hit: it leaps up in a few frames, flares out, then falls back
        private static double height(double u) => 19 * ease.outCubic(clamp(u / 0.09)) * (1 - ease.inQuad(clamp((u - 0.12) / 0.3)));
        private static double foot(double u) => 3 + 7.5 * ease.outCubic(clamp(u / 0.45));
        private static double lip(double u) => foot(u) + height(u) * 0.42 + 3 * ease.outCubic(clamp(u / 0.25));
        // the jet that bounces back up the middle once the crown has fallen
        private static double jetH(double u) => 26 * (ease.outCubic(clamp(u / 0.12)) - ease.inQuad(clamp((u - 0.15) / 0.28)));

        private sealed class Spike
        {
            public double a, L;
        }

        private sealed class Plink
        {
            public double x, y, s, age;
        }

        private sealed class Bubble
        {
            public double x, z, t0, r;
            public bool popped;
        }

        private struct Cell
        {
            public int x, y, c, r;
            public double a;
        }

        private int[] C, ST;
        private Rng R;
        private double phi, seed;
        private Particles ps;
        private Mist mist;
        private Lights lights;
        private Ripples rings;
        private Drops drops;
        private readonly List<Plink> plinks = new List<Plink>();
        private readonly List<Bubble> bubbles = new List<Bubble>();
        private readonly List<Spike> spikes = new List<Spike>();
        private readonly HashSet<string> done = new HashSet<string>();
        private double t;

        private bool once(string key, double at)
        {
            if (done.Contains(key) || t < at) return false;
            done.Add(key);
            return true;
        }

        // the lip isn't level: it rises and dips round the crown
        private double scallop(double a, double h) => h * (0.86 + 0.14 * noise(cos(a) * 2.2 + sin(a) * 1.3 + phi * 3, seed));

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            seed = o.num("seed");
            R = new Rng(seed);
            ST = rock();
            phi = R.range(0, TAU);
            ps = new Particles(new ParticlesOpts { rng = R });
            mist = new Mist();
            lights = new Lights();
            rings = new Ripples(SY);
            plinks.Clear();
            bubbles.Clear();
            spikes.Clear();
            for (var k = 0; k < FINGERS; k++) spikes.Add(new Spike { a = ((k * TAU) / FINGERS + phi) % TAU, L = R.range(0.2, 0.36) });
            drops = new Drops(sy: SY, g: G, onLand: d =>
            {
                // every drop that comes down plinks: a white fleck, a ring, and the bigger ones throw up a tiny crown
                rings.add(d.x, d.z, 0.6, 2 + d.s * 1.8, 0.34 + d.s * 0.1, n: 1, k: 0.95, hot: 0.06);
                plinks.Add(new Plink { x = d.x, y = d.z * SY, s = d.s, age = 0 });
                if (d.s > 1 && !d.small)
                    for (var i = 0; i < d.s; i++)
                    {
                        double a = R.range(0, TAU), v = R.range(10, 34);
                        drops.add(new Drop { x = d.x, z = d.z, h = 0.5, vx = cos(a) * v, vz = sin(a) * v, vh = R.range(55, 110), s = 1, small = true, life = 1 });
                    }
            });
            t = 0;
            done.Clear();
        }

        // the crown: a thin sheet from its foot to a rolled lip. The far wall's shadowed inside shows over the near
        // lip; the near wall is see-through between bright streaks, white down its lit edge; fingers rise off the lip
        private void crown(Painter p, bool back)
        {
            double u = t - HIT, h = height(u);
            if (u < 0 || h < 0.7) return;
            double r0 = foot(u), rt = lip(u);
            var white = u < 0.045;
            // JS keeps the cells in a Map: first-put order, the highest rank's look
            var cells = new List<Cell>();
            var slot = new Dictionary<double, int>();
            void put(double x, double y, int c, double a, int rank)
            {
                double X = Math.Floor(x), Y = Math.Floor(y), key = (Y + 4096) * 8192 + X + 4096;
                var cell = new Cell { x = (int)X, y = (int)Y, c = c, a = a, r = rank };
                if (!slot.TryGetValue(key, out var at))
                {
                    slot[key] = cells.Count;
                    cells.Add(cell);
                }
                else if (rank > cells[at].r) cells[at] = cell;
            }
            var n = Math.Ceiling(rt * TAU * 1.6);
            for (var i = 0; i < n; i++)
            {
                double a = (i / n) * TAU, s = sin(a), c = cos(a);
                if ((s < 0) != back) continue;
                var lane = Math.Floor(((a + phi) * rt) / 2.2);
                var streak = rand(lane, 31) < 0.3;
                var H = scallop(a, h);
                // as it falls, each lane of the sheet gives way from the top at its own moment
                double keep = 1 - clamp((u - 0.13 - 0.14 * rand(lane, 7)) / 0.1), steps = Math.Ceiling(H * 1.4) + 2;
                for (var k = 0; k <= steps * keep; k++)
                {
                    double v = k / steps, r = r0 + (rt - r0) * pow(v, 2.2), x = c * r, y = s * r * SY - H * v;
                    if (white) put(x, y, WHITE, 1, 3);
                    else if (back) put(x, y, v > 0.72 ? (streak ? C[5] : C[4]) : streak ? C[3] : C[2], 1, 1);
                    else if (Math.Abs(c) > 0.9) put(x, y, c < 0 ? (Math.Abs(c) > 0.97 ? WHITE : C[6]) : C[4], 1, 2);
                    else if (v < 0.1) put(x, y, v < 0.05 ? WHITE : C[6], 1, 2);
                    else if (streak) put(x, y, c < -0.2 ? C[6] : C[5], 1, 1);
                    else put(x, y, c < 0 ? C[5] : C[4], 0.22, 0);
                }
                // the rolled lip: a hard white line on the near side, softer on the far, gone where the lane broke
                if (!white && keep >= 1)
                {
                    double x = c * rt, y = s * rt * SY - H;
                    put(x, y, back ? C[5] : c < 0.45 ? WHITE : C[6], 1, 3);
                    if (!back && c < 0.2) put(x, y + 1, C[6], 1, 2);
                }
            }
            foreach (var q in cells)
            {
                if (q.r == 0) p.blend(q.x, q.y, q.c, q.a);
                else p.px(q.x, q.y, q.c);
            }
            // fingers: spikes running on up and out from the lip, a bead on each until it tears off
            var reach = 1 - smooth(TEAR, TEAR + 0.1, u);
            foreach (var f in spikes)
            {
                if ((sin(f.a) < 0) != back || reach <= 0) continue;
                double H = scallop(f.a, h), L = h * f.L * reach, x0 = cos(f.a) * rt, y0 = sin(f.a) * rt * SY - H, x1 = x0 + cos(f.a) * L * 0.45, y1 = y0 - L;
                if (L >= 1) p.line(x0, y0, x1, y1, white ? WHITE : back ? C[4] : C[6]);
                if (u > 0.04 && u < TEAR) bead(p, x1 - (back ? 0 : 0.5), y1 - 1, 0, -1, back ? 1 : 2, C);
                if (!back && sin(f.a) > 0.3) p.glow(x0, y0, 6, C[5], 0.22 * reach);
            }
        }

        private void jet(Painter p)
        {
            double u = t - HIT - JET, h = jetH(u);
            if (u < 0 || h < 0.8) return;
            var top = -h;
            // a mound of water heaves up under it
            p.ellipse(0, 0, 5, 2.4, colorFn((d, a) => sin(a) > 0 ? 0 : d < 0.5 ? WHITE : cos(a) < 0 ? C[6] : C[5]));
            p.shade(-3, top - 2, 3, 0, (x, y, out_) =>
            {
                double v = clamp((y - top) / h), w = 1.15 + 1.5 * v * v * v, q = x / w;
                if (Math.Abs(q) > 1) return 0;
                out_.c = q < -0.5 ? C[6] : q < 0.3 ? WHITE : q < 0.72 ? C[5] : C[4];
                return 0;
            });
            if (u < 0.12)
            {
                // the bulb at its tip, about to pinch off
                p.circle(0, top - 1, 1.7, C[5]);
                p.circle(-0.3, top - 1.3, 1.1, C[6]);
                p.px(-1, top - 2, WHITE);
            }
            p.glowLine(0, -1, 0, top, 7, C[5], 0.3);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (once("hit", HIT))
            {
                lights.add(0, -6, 52, C[5], 0.6, 0.45);
                lights.add(0, -4, 16, WHITE, 0.5, 0.08);
                rings.add(0, 0, 8, 56, 2.0, n: 2, gap: 3.4, k: 1.35, hot: 0.16, glint: 1);
                rings.add(0, 0, 5, 38, 1.7, n: 1, k: 0.9, delay: 0.14);
                // the first sheet of spray, thrown up fast and fine
                for (var i = 0; i < 20; i++)
                {
                    double a = R.range(0, TAU), v = R.range(50, 125);
                    drops.add(new Drop { x = cos(a) * 3, z = sin(a) * 3, h = R.range(1, 6), vx = cos(a) * v, vz = sin(a) * v, vh = R.range(160, 270), s = R.chance(0.25) ? 2 : 1, delay = R.range(0, 0.04) });
                }
                // mist rolls out low along the water
                for (var i = 0; i < 9; i++)
                {
                    double s = i % 2 != 0 ? 1 : -1, x = s * R.range(4, 12);
                    mist.add(x, -R.range(1, 7), s * R.range(25, 70), -R.range(4, 16), R.range(2.5, 4), R.range(7, 11), R.range(0.9, 1.5), R.chance(0.5) ? C[6] : C[5], R.range(0.3, 0.42), R.range(0, 0.1));
                }
            }
            if (once("spray", HIT + 0.04))
            {
                for (var i = 0; i < 20; i++)
                {
                    var a = R.range(0, TAU);
                    ps.spawn(P.FLAKE, cos(a) * 9, sin(a) * 9 * SY - R.range(6, 15), cos(a) * R.range(25, 90), -R.range(30, 100), R.range(0.7, 1.3), R.chance(0.5) ? WHITE : C[6], R.range(0.6, 1.5));
                }
                for (var i = 0; i < 5; i++) ps.spawn(P.STAR, R.range(-13, 13), -R.range(6, 20), 0, -4, R.range(0.25, 0.55), C[6], R.range(1, 2.4), R.range(0, 0.15));
            }
            if (once("tear", HIT + TEAR))
            {
                // the beads on the finger tips tear off and arc away
                double h = height(TEAR), rt = lip(TEAR);
                foreach (var f in spikes)
                {
                    double a = f.a + R.range(-0.08, 0.08), v = R.range(32, 88), L = h * f.L;
                    drops.add(new Drop { x = cos(f.a) * (rt + L * 0.45), z = sin(f.a) * rt, h = h + L + 1, vx = cos(a) * v, vz = sin(a) * v, vh = R.range(90, 190), s = R.chance(0.3) ? 3 : 2 });
                }
            }
            // as the crown gives way its lip comes apart into drops
            var u = t - HIT;
            if (u > 0.13 && u < 0.3 && R.chance(0.3))
            {
                double a = R.range(0, TAU), rt = lip(u), v = R.range(15, 45);
                drops.add(new Drop { x = cos(a) * rt, z = sin(a) * rt, h = scallop(a, height(u)) * R.range(0.6, 1), vx = cos(a) * v, vz = sin(a) * v, vh = R.range(-10, 45), s = R.chance(0.3) ? 2 : 1 });
            }
            if (once("fall", HIT + 0.3))
            {
                // the crown falls back, shedding a few heavy drops close in
                for (var i = 0; i < 8; i++)
                {
                    double a = R.range(0, TAU), r = lip(0.3), v = R.range(15, 40);
                    drops.add(new Drop { x = cos(a) * r, z = sin(a) * r, h = R.range(3, 7), vx = cos(a) * v, vz = sin(a) * v, vh = R.range(30, 80), s = R.chance(0.4) ? 2 : 1 });
                }
            }
            if (once("bead", HIT + JET + 0.12))
            {
                // the jet's tip pinches off into a bead that hangs, then drops back
                drops.add(new Drop { x = 0, z = 0.2, h = jetH(0.12) + 1, vx = R.range(-6, 6), vz = 0, vh = 55, s = 3 });
                for (var i = 0; i < 3; i++) mist.add(R.range(-3, 3), -jetH(0.12) + R.range(2, 8), R.range(-14, 14), -R.range(4, 12), 2, R.range(4, 6), R.range(0.6, 1), C[6], 0.3);
            }
            if (once("slump", HIT + JET + 0.38))
            {
                rings.add(0, 0, 3, 30, 1.5, n: 2, gap: 2.6, k: 0.9);
                for (var i = 0; i < 4; i++) mist.add(R.range(-6, 6), -R.range(1, 4), R.range(-30, 30), -R.range(3, 10), 2.5, R.range(6, 9), R.range(0.8, 1.2), C[5], 0.28);
            }
            // the stone sinks and lets go of its air: a few bubbles come up and pop
            foreach (var gl in GLUGS)
                if (once("glug" + gl[0], HIT + gl[1])) bubbles.Add(new Bubble { x = R.range(-5, 5), z = R.range(-6, 6), t0 = t, r = R.range(1.3, 2.3), popped = false });
            foreach (var b in bubbles)
                if (!b.popped && t - b.t0 > 0.2)
                {
                    b.popped = true;
                    rings.add(b.x, b.z, 1, 7, 0.6, n: 1, k: 0.9);
                    plinks.Add(new Plink { x = b.x, y = b.z * SY, s = 1, age = 0 });
                    for (var i = 0; i < 2; i++) drops.add(new Drop { x = b.x, z = b.z, h = 1, vx = R.range(-20, 20), vz = R.range(-10, 10), vh = R.range(50, 90), s = 1, small = true, life = 1 });
                }
            for (var i = plinks.Count - 1; i >= 0; i--)
                if ((plinks[i].age += dt) > 0.14) plinks.RemoveAt(i);
            drops.update(dt);
            rings.update(dt);
            mist.update(dt);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            var u = t - HIT;
            // the cavity the stone punches, dark inside the foot of the crown
            if (u > 0 && u < 0.26)
            {
                var r = foot(u) * 0.85 * (1 - smooth(0.12, 0.26, u));
                p.ellipse(0, 0, r, r * SY + 0.6, colorFn((d, a) => sin(a) < 0 ? C[1] : C[2]));
            }
            rings.draw(p, C, -1);
            crown(p, true);
            drops.draw(p, C, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var u = t - HIT;
            rings.draw(p, C, 1);
            if (u > 0.2)
            {
                double rx = 4 + 11 * ease.outCubic(clamp((u - 0.2) / 0.7)), k = smooth(0.2, 0.32, u) * (1 - smooth(0.5, 2.0, u)) * 0.9;
                lace(p, 0, 0, rx, rx * SY + 0.5, k, C, t, seed);
            }
            crown(p, false);
            jet(p);
            foreach (var b in bubbles)
            {
                var g = (t - b.t0) / 0.2;
                if (g > 1) continue;
                double r = b.r * ease.outBack(g), x = b.x, y = b.z * SY;
                for (var a = Math.PI; a <= TAU + 0.01; a += 0.5 / Math.Max(1, r)) p.dot(x + cos(a) * r, y + sin(a) * r, C[6]);
                p.px(x - r * 0.4, y - r * 0.6, WHITE);
                p.glow(x, y - 1, 4, C[5], 0.25);
            }
            foreach (var q in plinks)
            {
                var k = q.age / 0.14;
                if (k < 0.5) p.px(q.x, q.y, WHITE);
                if (q.s > 1) p.line(q.x, q.y - 1, q.x, q.y - 1 - 3 * (1 - k), k < 0.4 ? WHITE : C[6]);
                p.glow(q.x, q.y, 4, C[5], 0.3 * (1 - k));
            }
            drops.draw(p, C, "front");
            // the hit: a flat white flash on the surface for two frames
            if (u >= 0 && u < 0.07)
            {
                p.ellipse(0, 0, 10, 2.4, colorFn(d => d < 0.6 ? WHITE : C[6]));
                sparkle(p, 0, -3, 5 * (1 - u / 0.07), C[6], C[5], 0.5);
            }
            // the stone, falling fast with a streak of air off it
            if (o.flag("stone") && t < HIT)
            {
                double v = t / HIT, y = -70 + 70 * (0.4 * v + 0.6 * v * v);
                p.line(0, y - 12, 0, y - 3, ST[4], alphaFn(w => w * 0.8));
                pebble(p, 0, y, 2.6, ST);
            }
            mist.draw(p, C[5]);
            ps.draw(p);
            lights.draw(p);
            // the disturbed water keeps a cool light on it while it settles
            if (u > 0)
            {
                p.glow(0, -2, 34, C[4], 0.2 * (1 - smooth(0, 1.6, u)));
                p.glow(0, 2, 64, C[3], 0.16 * (1 - smooth(0.1, 2.1, u)));
            }
        }
    }
}
