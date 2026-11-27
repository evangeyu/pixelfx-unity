// Mapping a lattice onto a dome by longitude and latitude, the ripple measured over its surface, the rim light
// and the glancing sparks are adapted from Sprite Fusion's open-source shield
// (https://www.spritefusion.com/pixel-art-vfx/shield), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/impacts/shield-block.js@ff7cda3a61304a52d9b6ade8b6a45da95e28d9ab
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ImpactsLib;

namespace PixelFx.Effects
{
    public sealed class ShieldBlock : Effect
    {
        public const string ID = "impacts/shield-block";

        private static readonly Meta META = new Meta
        {
            name = "Shield block",
            desc = "A blow is caught on a half-dome of energy in front of the character: its diamond lattice flashes, a ripple runs over it, sparks glance off, then it blinks out cell by cell.",
            tags = new[] { "impact", "block", "shield", "barrier", "energy", "ripple", "actor", "one-shot" },
            size = new double[] { 148, 104 },
            origin = new double[] { 40, 88 },
            duration = 1.1,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#151a3d", "#212f6b", "#2c58aa", "#3a8bd8", "#62c8f4", "#a6ecff", "#dcfbff", "#ffffff" },
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["seed"] = 12.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose BRACE = READY.with(Pose.of("crouch", 4, "lean", 2, "fx", 13, "fy", -28, "bx", 6, "by", -21, "ffx", 9, "fbx", -9));
        private static readonly Act ACT = new Act
        {
            poses = new List<Key>
            {
                new Key(-0.36, READY),
                new Key(-0.1, BRACE),
                new Key(0, BRACE.with(Pose.of("x", -3, "crouch", 6, "lean", -2, "fx", 10, "fy", -26)), "snap"),
                new Key(0.18, BRACE.with(Pose.of("x", -4, "crouch", 5, "lean", 0))),
                new Key(0.65, BRACE.with(Pose.of("x", -3))),
                new Key(1.1, READY.with(Pose.of("x", 0))),
            },
            hits = new List<Hit> { new Hit { t = 0.005, stop = 0.09, shake = 0.2, amp = 2 } },
            dust = new List<Dust> { new Dust { t = 0.01, x = -10, n = 6, dir = -1 } },
        };

        public override Act act => ACT;

        private const double CX = 3, RX = 28, RY = 44, GRID = 3.4; // the dome's flat face, its depth and height, lattice density
        private const double HIT_LON = 1.18, HIT_LAT = 0.5, GONE = 0.5; // where the blow lands; when the dome starts to blink out
        private static readonly double[][] RIPPLES = { new double[] { 0, 1 }, new[] { 0.12, 0.55 } };

        // a point on the dome's surface (lon round from facing us, lat up from the floor) to local space
        private static (double x, double y) onDome(double lon, double lat) => (CX + RX * cos(lat) * sin(lon), -RY * sin(lat));

        private int[] C, S;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private double hx, hy;
        private List<Spike> sp;
        private double t;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            S = fit(o.colors("sparks"), 4);
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = S });
            lights = new Lights();
            (hx, hy) = onDome(HIT_LON, HIT_LAT);
            sp = spikes(R, 8, 0.2, len0: 5, len1: 8, w0: 1.4, w1: 1.9, fwd: 1.2, back: 0.3);

            lights.add(hx, hy, 40, S[1], 0.7, 0.2);
            lights.add(hx, hy, 12, WHITE, 0.7, 0.06);
            // sparks glance off the dome: out and along its surface, mostly upward
            var nA = Math.Atan2(-sin(HIT_LAT) / RY, (cos(HIT_LAT) * sin(HIT_LON)) / RX); // the outward normal, roughly
            for (var i = 0; i < 14; i++)
            {
                double a = nA + R.range(-1.2, 0.9), v = R.range(130, 300);
                ps.spawn(P.SPARK, hx + 1, hy, cos(a) * v, sin(a) * v - 30, R.range(0.15, 0.42), WHITE, 1, i > 10 ? R.range(0.01, 0.04) : 0);
            }
            t = 0;
        }

        // the dome, front (back = false) or the far side seen through it (back = true): a glassy fill, a diamond lattice, a
        // bright rim where it turns away, a sheen sweeping up it
        private void dome(Painter p, bool back)
        {
            var fade = 1 - smooth(GONE + 0.35, GONE + 0.55, t);
            if (fade <= 0) return;
            for (var y = -(int)RY - 1; y < 0; y++)
                for (var x = (int)CX; x <= CX + RX + 1; x++)
                {
                    double u = (x + 0.5 - CX) / RX, v = -(y + 0.5) / RY, q = u * u + v * v;
                    if (q > 1 || u < 0 || v < 0) continue;
                    double z = Math.Sqrt(1 - q) * (back ? -1 : 1), lon = Math.Atan2(u, z), lat = asin(clamp(v));
                    // the lattice, and which cell this is: each cell keeps its own clock for blinking out
                    double a = (lon + lat) * GRID, b = (lon - lat) * GRID, fa = a - Math.Floor(a), fb = b - Math.Floor(b);
                    var cell = rand(Math.Floor(a), Math.Floor(b), 31);
                    var line = Math.Min(Math.Min(fa, 1 - fa), Math.Min(fb, 1 - fb)) < 0.13;
                    var gone = GONE + cell * 0.35;
                    if (t > gone) continue;
                    // how far over the surface from the blow, and the two ripples running out from it
                    var d = acos(clamp(cos(lat) * cos(HIT_LAT) * cos(lon - HIT_LON) + sin(lat) * sin(HIT_LAT), -1, 1));
                    double hit = 0;
                    foreach (var rp in RIPPLES)
                    {
                        double t0 = rp[0], k0 = rp[1], k = t - t0, front = k * 3.6;
                        if (k < 0 || k > 0.55) continue;
                        if (Math.Abs(d - front) < 0.2) hit = Math.Max(hit, k0 * (1 - k / 0.55));
                        else if (d < front) hit = Math.Max(hit, 0.3 * k0 * (1 - k / 0.55));
                    }
                    var rim = 1 - Math.Abs(z);
                    bool flash = t < 0.05, blink = t > gone - 0.06, sheen = Math.Abs(((lat * 0.8 - lon * 0.3 - t * 1.6) % 1 + 1) % 1 - 0.5) < 0.05;
                    if (back)
                    {
                        if (line) p.dot(x, y, C[3], 0.5 * fade);
                        continue;
                    }
                    if (q > 0.9) p.dot(x, y, flash || hit > 0.5 ? WHITE : C[6], fade);
                    else if (line) p.dot(x, y, flash || blink || hit > 0.5 ? WHITE : hit > 0.2 || sheen ? C[6] : rim > 0.7 ? C[5] : rim > 0.35 ? C[4] : C[3], fade);
                    else p.blend(x, y, flash || hit > 0.35 ? C[6] : C[3], fade * Math.Min(0.85, (flash ? 0.35 : 0.1 + 0.25 * rim * rim) + hit * 0.65));
                    if (((x * 7 + y * 3) & 15) == 0) p.light(x, y, C[4], 0.15 + 0.5 * hit);
                }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // as cells blink out, little motes of light lift off
            if (t > GONE && t < GONE + 0.38 && R.chance(0.5))
            {
                double lon = R.range(0, Math.PI / 2), lat = R.range(0.05, 1.4);
                var (x, y) = onDome(lon, lat);
                ps.spawn(P.STAR, x, y, R.range(-10, 10), -R.range(10, 40), R.range(0.2, 0.36), R.chance(0.5) ? C[6] : C[5], R.range(0.6, 1.4));
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            dome(p, true);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            dome(p, false);
            // where the dome meets the floor
            var fade = 1 - smooth(GONE + 0.3, GONE + 0.55, t);
            if (fade > 0)
                for (var x = CX; x <= CX + RX; x++) p.dot(x, 0, t < 0.05 ? WHITE : C[5], fade * (0.6 + 0.4 * ((x - CX) / RX)));
            // the blow: a hot star where it lands, then the sparks glancing off
            if (t < 0.03) star(p, hx, hy, sp, 1, 1, new[] { S[3], S[0], S[1], WHITE }, 1, 2);
            else if (t < 0.06) star(p, hx, hy, sp, 1.25, 0.55, new[] { S[3], S[1], S[2], S[0] }, 1, 2);
            ps.draw(p);
            p.glow(CX + RX * 0.5, -RY * 0.45, RY * 0.9, C[4], 0.2 * (1 - smooth(GONE, GONE + 0.55, t)) + 0.35 * exp(-t / 0.08));
            lights.draw(p);
        }
    }
}
