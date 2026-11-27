// The cracks walking out from a point and the burst into tumbling shards, glints and light are adapted from
// Sprite Fusion's open-source ice shatter (https://www.spritefusion.com/pixel-art-vfx/ice), MIT License,
// Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/time-stop.js@c617f57cccb3b6a7b9128179a0506da8b5042086
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class TimeStop : Effect
    {
        public const string ID = "arcane/time-stop";

        private static readonly Meta META = new Meta
        {
            name = "Time stop",
            desc = "A clock face springs open, ticks slower and slower, freezes drained of colour, cracks, then shatters into falling shards.",
            tags = new[] { "arcane", "time", "clock", "freeze", "stop", "shatter", "magic", "one-shot" },
            size = new double[] { 196, 136 },
            origin = new double[] { 98, 118 },
            duration = 3.6,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = PAL.arcane, ["seed"] = 14.0 },
        };

        public override Meta meta => META;

        private const double CY = -42, RC = 26, OPEN = 0.3, FREEZE = 1.75, CRACK = 2.2, SHATTER = 2.42;
        // the second hand ticks, each wait longer than the last, until time stops
        private static readonly double[] TICKS = { 0.36, 0.46, 0.57, 0.7, 0.85, 1.03, 1.24, 1.49 };
        private static readonly int[] WHITE_RAMP = { WHITE, WHITE, WHITE, WHITE, WHITE, WHITE, WHITE, WHITE };

        // how far the hand has gone: a snap with a little overshoot at each tick
        private static double hand(double t)
        {
            double a = 0;
            foreach (var tk in TICKS) if (t > tk) a += ease.outBack(clamp((t - tk) / 0.07), 3);
            return -Math.PI / 2 + a * (TAU / 12);
        }

        // how fast time flows: full speed, slowing to nothing at the freeze
        private static double flow(double t) => t < OPEN ? 1 : pow(Math.Max(0, 1 - (t - OPEN) / (FREEZE - OPEN)), 1.6);

        // the motes' clock: time itself, slowing down (integrated flow)
        private static double clockTime(double t)
        {
            double s = 0;
            for (double u = 0; u < Math.Min(t, FREEZE); u += 1.0 / 120) s += flow(u) / 120;
            return s;
        }

        private sealed class MoteItem
        {
            public double a, r, w, tilt;
            public int c;
        }

        private int[] C, G, chunkRamp, pickMote, pickTick, pickShard, pickBurst, pickShatter;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private MoteItem[] motes;
        private double ix, iy;
        private List<List<double[]>> cracks;
        private double t, tc;
        private int ticked;
        private bool shattered, frozen;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed"));
            // the drained ramp: each step's own lightness, cold grey
            G = new int[C.Length];
            for (var i = 0; i < C.Length; i++)
            {
                var l = luma(C[i]) * 255;
                G[i] = rgb(l * 0.92, l * 0.96, Math.Min(255, l * 1.06));
            }
            chunkRamp = new[] { G[1], G[3], G[4], G[6], G[7] };
            pickMote = new[] { WHITE, C[6], C[5] };
            pickTick = new[] { WHITE, C[6] };
            pickShard = new[] { G[7], G[6], G[6], G[5] };
            pickBurst = new[] { WHITE, C[6], C[5] };
            pickShatter = new[] { WHITE, C[6], C[5] };
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            bits = new Bits(_ => 0);
            lights = new Lights();
            motes = new MoteItem[14];
            for (var i = 0; i < 14; i++)
                motes[i] = new MoteItem { a = R.range(0, TAU), r = RC + R.range(5, 14), w = R.range(1.4, 2.6) * (i % 2 != 0 ? 1 : -1), tilt = R.range(-0.5, 0.5), c = R.pick(pickMote) };
            // cracks: jagged walks out from a point on the face
            ix = R.range(-6, 6);
            iy = R.range(-6, 6);
            cracks = new List<List<double[]>>();
            void walk(double x, double y, double a, double len, int depth)
            {
                var pts = new List<double[]> { new[] { x, y } };
                for (var s = 0; s < len; s++)
                {
                    a += R.range(-0.55, 0.55);
                    x += cos(a) * R.range(1.6, 2.6);
                    y += sin(a) * R.range(1.6, 2.6);
                    if (hypot(x, y) > RC - 0.5) break;
                    pts.Add(new[] { x, y });
                    if (depth < 1 && pts.Count > 3 && R.chance(0.14)) walk(x, y, a + R.sign() * R.range(0.6, 1.1), len / 2, depth + 1);
                }
                cracks.Add(pts);
            }
            for (var i = 0; i < 7; i++) walk(ix, iy, (i / 7.0) * TAU + R.range(-0.3, 0.3), 16, 0);
            t = 0;
            tc = 0;
            ticked = 0;
            shattered = false;
            frozen = false;
        }

        // the face, in ramp K: glass, rims, ticks and dots, hands, hub
        private void face(Painter p, int[] K, double s, double cracked)
        {
            double cy = CY, r = RC * s;
            if (r < 1) return;
            p.disc(0, cy, r, K[1], alphaFn(d => 0.3 + 0.35 * d * d));
            p.ring(0, cy, r + 0.5, 1, K[6]);
            p.ring(0, cy, r - 1.5, 1, K[4]);
            p.ring(0, cy, r + 2, 1, K[3], 0.6);
            // minute dots and hour ticks; the quarters long and bright
            for (var i = 0; i < 60; i++)
            {
                var a = (i / 60.0) * TAU;
                if (i % 5 != 0) p.dot(cos(a) * (r - 3.5), cy + sin(a) * (r - 3.5), K[4], 0.8);
                else
                {
                    var q = i % 15 == 0;
                    var r0 = r - (q ? 8 : 6.5);
                    p.line(cos(a) * r0, cy + sin(a) * r0, cos(a) * (r - 3), cy + sin(a) * (r - 3), q ? K[7] : K[6]);
                }
            }
            p.ring(0, cy, r * 0.3, 1, K[4], 0.8);
            // the hour hand, then the second hand with its tail, then the hub
            double ha = -Math.PI / 2 + (hand(t) + Math.PI / 2) / 12 + 0.9, sa = hand(t) + (frozen ? sin(t * 70) * 0.012 : 0);
            p.beam(0, cy, cos(ha) * r * 0.48, cy + sin(ha) * r * 0.48, 2.6, colorFn((u, v) => v < 0.5 ? K[6] : K[4]));
            p.line(-cos(sa) * 5, cy - sin(sa) * 5, cos(sa) * (r - 4), cy + sin(sa) * (r - 4), colorFn(u => u > 0.75 ? K[7] : K[6]));
            p.line(-cos(sa) * 5 + 0.5, cy - sin(sa) * 5, -cos(sa) * 2, cy - sin(sa) * 2, K[5]);
            p.circle(0, cy, 2.2, K[5]);
            p.circle(0, cy, 1.2, K[7]);
            if (cracked > 0)
                foreach (var pts in cracks)
                    for (int i = 0, n = (int)Math.Floor(pts.Count * cracked); i < n; i++)
                    {
                        double x = pts[i][0], y = pts[i][1];
                        var fresh = i > n - 3 && cracked < 1;
                        p.px(x, cy + y, fresh ? WHITE : K[7]);
                        if (!fresh) p.px(x, cy + y - 1, K[2]);
                    }
        }

        // a mote circling the clock on a tilted orbit, slowing with time; drained and still once it stops
        private void drawMote(Painter p, MoteItem m, bool back)
        {
            double a = m.a + m.w * tc, z = sin(a);
            if (z < 0 != back) return;
            double x = cos(a) * m.r, y = CY + cos(a) * m.r * m.tilt + z * m.r * 0.3;
            var cold = t >= FREEZE;
            var v = flow(t) * m.w;
            var c = cold ? G[6] : m.c;
            p.dot(x, y, c, back ? 0.6 : 1);
            // a tail while it still moves
            if (Math.Abs(v) > 0.2)
                for (var k = 1; k <= 3; k++)
                {
                    var b = a - Math.Sign(m.w) * k * 0.05 * Math.Min(1, Math.Abs(v));
                    p.dot(cos(b) * m.r, CY + cos(b) * m.r * m.tilt + sin(b) * m.r * 0.3, k < 2 ? C[5] : C[4], (back ? 0.5 : 0.9) * (1 - k / 4.0));
                }
            if (!back) p.glow(x, y, 5, cold ? G[6] : C[6], 0.3);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            tc = clockTime(t);
            // each tick sends a ripple and a spark off the hand's tip
            while (ticked < TICKS.Length && t >= TICKS[ticked])
            {
                ticked++;
                var a = hand(t + 0.1);
                lights.add(cos(a) * (RC - 4), CY + sin(a) * (RC - 4), 22, C[6], 0.6, 0.12);
                for (var i = 0; i < 3; i++) ps.spawn(P.STAR, cos(a) * (RC + 1), CY + sin(a) * (RC + 1), cos(a) * 30 + R.range(-15, 15), sin(a) * 30 + R.range(-15, 15), R.range(0.2, 0.4), R.pick(pickTick), R.range(0.7, 1.3));
            }
            if (!frozen && t >= FREEZE)
            {
                frozen = true;
                lights.add(0, CY, 70, WHITE, 0.7, 0.2);
            }
            if (!shattered && t >= SHATTER)
            {
                shattered = true;
                lights.add(0, CY, 80, WHITE, 0.8, 0.16);
                lights.add(0, CY, 100, C[5], 0.6, 0.6);
                // the face bursts into shards and chunks, cold grey; colour sparks back into the world around them
                for (var i = 0; i < 64; i++)
                {
                    double a = R.range(0, TAU), d = R.range(0, RC), x = cos(a) * d, y = CY + sin(a) * d, sp = R.range(40, 140);
                    double dx = x - ix, dy = y - CY - iy, l = orOne(hypot(dx, dy));
                    bits.add(new Bit { kind = B.SHARD, x = x, y = y, vx = (dx / l) * sp + R.range(-25, 25), vy = (dy / l) * sp * 0.7 - R.range(40, 120), g = 0.9, drag = 0.5, bounce = 0.25, life = R.range(0.8, 1.15), a = R.range(0, TAU), va = R.range(-22, 22), s = R.range(1.5, 3.6), c = R.pick(pickShard) });
                }
                for (var i = 0; i < 10; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(40, 110);
                    bits.add(new Bit { kind = B.CHUNK, x = cos(a) * RC * 0.6, y = CY + sin(a) * RC * 0.6, vx = cos(a) * sp, vy = sin(a) * sp * 0.6 - R.range(60, 130), g = 1, drag = 0.4, bounce = 0.3, life = R.range(0.9, 1.15), a = R.range(0, TAU), va = R.range(-14, 14), s = R.range(1.6, 3), ramp = chunkRamp });
                }
                for (var i = 0; i < 26; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(30, 110);
                    ps.spawn(i % 2 != 0 ? P.STAR : P.MOTE, 0, CY, cos(a) * sp, sin(a) * sp, R.range(0.4, 0.8), R.pick(pickBurst), R.range(0.8, 1.8));
                }
                for (var i = 0; i < 18; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(90, 200);
                    ps.spawn(P.SPARK, 0, CY, cos(a) * sp, sin(a) * sp, R.range(0.2, 0.45));
                }
                // the stopped time it held lifts away as a cold vapour
                for (var i = 0; i < 12; i++)
                {
                    double a = R.range(0, TAU), d = R.range(0, RC * 0.8);
                    ps.spawn(P.VAPOUR, cos(a) * d, CY + sin(a) * d, cos(a) * R.range(10, 40), sin(a) * R.range(10, 30) - R.range(5, 20), R.range(0.6, 1), R.chance(0.5) ? G[5] : C[4], R.range(3, 6));
                }
            }
            bits.update(dt);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            // the floor lit beneath the clock while it stands
            var k = smooth(0, OPEN, t) * (1 - smooth(SHATTER, SHATTER + 0.5, t));
            var cold = t >= FREEZE;
            if (k > 0) p.glow(0, -1, 40, cold ? G[5] : C[4], 0.25 * k);
            // the motes behind the face
            if (t < SHATTER) foreach (var m in motes) drawMote(p, m, true);
        }

        public override void draw(Painter p, double _, Opts o)
        {
            var cold = t >= FREEZE;
            var s = t < OPEN ? ease.outBack(t / OPEN, 2.6) : 1;
            if (t < SHATTER)
            {
                // white for a beat as it freezes, then cold grey; white again in the moment it bursts
                var white = (t >= FREEZE && t < FREEZE + 0.06) || t >= SHATTER - 0.05;
                face(p, white ? WHITE_RAMP : cold ? G : C, s, clamp((t - CRACK) / 0.18));
                p.glow(0, CY, RC * 1.9, cold ? G[5] : C[4], 0.32 * s);
                p.glowRing(0, CY, RC, 7, cold ? G[6] : C[5], 0.28 * s);
                foreach (var m in motes) drawMote(p, m, false);
            }
            // springing open: a ring thrown out and a flare
            if (t < 0.35)
            {
                var q = t / 0.35;
                p.ring(0, CY, RC * (0.4 + 1.2 * ease.outCubic(q)), Math.Max(1, 3 * (1 - q)), q < 0.3 ? WHITE : C[6], 1.2 - q);
                if (q < 0.5) flare(p, 0, CY, 26 * (1 - q * 2) + 2, 1 - q * 2, C);
            }
            // a ripple of time off each tick; ripples run on the clock's own slowing time, so they drag to a halt and
            // hang there, drained, until it all breaks
            if (t < SHATTER)
                foreach (var tk in TICKS)
                {
                    if (t < tk) continue;
                    var q = (tc - clockTime(tk)) / 0.32;
                    if (q >= 1) continue;
                    p.ring(0, CY, RC + 3 + 24 * ease.outCubic(q), 1, cold ? G[5] : C[5], (cold ? 0.6 : 0.8) * pow(1 - q, 1.6));
                }
            if (t >= SHATTER && t < SHATTER + 0.2)
            {
                var q = (t - SHATTER) / 0.2;
                flare(p, 0, CY, 34 * (1 - q) + 2, 1 - q, C);
                p.ring(0, CY, RC + 30 * ease.outCubic(q), Math.Max(1, 3 * (1 - q)), WHITE, 1.2 - q);
            }
            bits.draw(p);
            ps.draw(p);
            lights.draw(p);
        }
    }
}
