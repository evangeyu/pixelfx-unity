// The rocks, grit and dust are adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/impacts/heavy-landing.js@673802dfca343b212b8720838b4776998b8e4bcc
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ImpactsLib;

namespace PixelFx.Effects
{
    public sealed class HeavyLanding : Effect
    {
        public const string ID = "impacts/heavy-landing";

        private static readonly Meta META = new Meta
        {
            name = "Heavy landing",
            desc = "A character lands hard: the floor dents and cracks under their feet, two rings of dust roll out along the floor one after the other, and pebbles hop away.",
            tags = new[] { "impact", "landing", "ground", "stomp", "dust", "rocks", "actor", "one-shot" },
            size = new double[] { 176, 80 },
            origin = new double[] { 88, 60 },
            duration = 1.6,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#1c1a24", "#2f2a3a", "#4a4258", "#6b6280", "#9088a4", "#bdb6cc", "#e6e1ee" }, ["stone"] = "#4a3f69", ["seed"] = 14.0 },
        };

        public override Meta meta => META;

        private static readonly Pose FALL = Pose.of("turn", 0.8, "y", -46, "crouch", -1, "lean", -1, "fx", -9, "fy", -42, "bx", 10, "by", -42, "ffx", 6, "ffy", -8, "fbx", -3, "fby", -3, "toeB", true, "ghost", 1);
        private static readonly Pose HERO_ = Pose.of("y", 0, "crouch", 8, "lean", 5, "fx", 13, "fy", -8, "bx", -6, "by", -23, "ffx", 11, "fbx", -10);
        private static readonly Act ACT = new Act
        {
            poses = new List<Key>
            {
                new Key(-0.26, FALL),
                new Key(-0.01, FALL.with(Pose.of("y", -6)), "in"),
                new Key(0, HERO_, "snap"),
                new Key(0.55, HERO_.with(Pose.of("crouch", 7))),
                new Key(0.95, HERO_.with(Pose.of("crouch", 5, "lean", 3, "fx", 13, "fy", -15, "bx", -5, "by", -20))),
                new Key(1.3, READY),
                new Key(1.6, READY),
            },
            hits = new List<Hit> { new Hit { t = 0.005, stop = 0.13, shake = 0.32, amp = 3 } },
        };

        public override Act act => ACT;

        // the dent: the floor's edge pressed into a shallow dish, scuffed lips either side
        private static void dent(Painter p, Stone st, double k)
        {
            for (var x = -10; x <= 9; x++)
            {
                var q = Math.Abs(x + 0.5) / 10;
                var dep = round(1.8 * (1 - q * q));
                if (q < 0.82)
                {
                    for (var y = 0; y < dep; y++) p.dot(x, y, SOOT, k);
                    p.dot(x, dep, st.lip, k);
                }
                else p.dot(x, -1, q > 0.92 ? st.light : st.lip, k);
            }
        }

        // the two dust rings: t0, dur, r1, w, k0, edge
        private static readonly double[][] RINGS = { new[] { 0.01, 0.45, 58, 4.5, 0.75, 1 }, new[] { 0.12, 0.85, 42, 6, 0.8, 0 } };
        private static readonly int[] WHITES = { WHITE, WHITE, WHITE, WHITE };

        private int[] C;
        private Stone st;
        private Rng R;
        private double D;
        private Particles back, front;
        private Bits bits;
        private List<Crack> cracks;
        private int DUST, LIT;
        private double PH;
        private double t;

        // puffs riding each ring out along the floor
        private void ring(int n, double v0, double v1, double size0, double size1, double delay)
        {
            for (var i = 0; i < n; i++)
            {
                double g = ((double)i / n) * TAU + R.range(-0.1, 0.1), v = R.range(v0, v1);
                var far = sin(g) < 0;
                (far ? back : front).spawn(P.DUST, cos(g) * 4, sin(g) * 0.7 - 1, cos(g) * v, sin(g) * v * 0.16 - R.range(2, 10), R.range(0.45, 0.8), R.chance(0.45) ? LIT : DUST, R.range(size0, size1), delay + R.range(0, 0.03));
            }
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            st = stone(o.color("stone"));
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            D = META.duration;
            // the rings' far halves go behind the character, the near halves and all the debris in front
            back = new Particles(new ParticlesOpts { rng = R, ground = floor });
            front = new Particles(new ParticlesOpts { rng = R, ground = floor });
            bits = new Bits(floor);
            cracks = makeCracks(R, 6, 8, 20, 0.7, 12, 0.4, 2, 6);
            DUST = mix(st.dust, C[5], 0.4);
            LIT = mix(DUST, WHITE, 0.3);
            PH = R.range(0, TAU);
            ring(20, 140, 190, 2.2, 3.4, 0.01);
            ring(18, 70, 110, 3.4, 5.4, 0.12);
            // and a low cloud at the feet that rises a little and hangs
            for (var i = 0; i < 12; i++)
            {
                var s = R.sign();
                var up = i < 6;
                (i % 2 != 0 ? front : back).spawn(P.DUST, s * R.range(2, 10), -R.range(1, 4), s * R.range(10, 35) * (up ? 0.6 : 1), -(up ? R.range(25, 60) : R.range(4, 12)), R.range(0.55, 0.9), R.chance(0.5) ? LIT : DUST, R.range(3, 5), R.range(0.02, 0.1));
            }
            // pebbles that hop away along the floor, and grit
            for (var i = 0; i < 12; i++)
            {
                var s = R.sign();
                var v = R.range(50, 130);
                bits.add(new Bit { kind = B.CHUNK, x = s * R.range(3, 8), y = -1, vx = s * v, vy = -R.range(140, 230), g = 1, drag = 0.5, bounce = 0.55, life = R.range(1, 1.45), a = R.range(0, TAU), va = s * R.range(8, 16), s = R.chance(0.3) ? 2 : 1, data = rockShape(R) });
            }
            for (var i = 0; i < 24; i++)
            {
                var s = R.sign();
                double a = -Math.PI / 2 + s * R.range(0.3, 1.2), v = R.range(60, 170);
                front.spawn(P.GRIT, s * R.range(2, 7), -1, cos(a) * v, sin(a) * v, R.range(0.6, 1.1), R.pick(new[] { st.light, st.body, st.lip }), R.chance(0.3) ? 2 : 1);
            }
            t = 0;
        }

        // the two dust rings themselves: soft bands on the floor, the second slower, lumpier and later
        private void rings(Painter p, bool far)
        {
            foreach (var rg in RINGS)
            {
                double t0 = rg[0], dur = rg[1], r1 = rg[2], w = rg[3], k0 = rg[4], edge = rg[5];
                var g = (t - t0) / dur;
                if (g <= 0 || g >= 1) continue;
                var r = 6 + r1 * ease.outCubic(g);
                dustRing(p, 0, 0, r, w * (1 + g), k0 * pow(1 - g, 1.2) * Math.Min(1, g / 0.06), DUST, sy: 0.2, ph: PH + t0 * 10, brk: g * 0.8, half: far ? -1 : 1);
                // the fast ring's leading edge: a crisp lit band on the floor
                if (edge != 0 && g < 0.75) band(p, 0, 0.5, r + 2, 0.2, Math.Max(1, 2.5 * (1 - g)), 1.1 - g / 0.75, new[] { st.body, st.light, LIT, WHITE }, a => (sin(a) < 0) == far);
            }
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            foreach (var b in bits.list) b.aux = b.vy;
            bits.update(dt);
            foreach (var b in bits.list)
                if (b.aux > 80 && b.vy <= 0)
                {
                    front.spawn(P.DUST, b.x, -0.5, R.sign() * R.range(6, 20), -R.range(2, 10), R.range(0.25, 0.45), DUST, R.range(1, 1.8));
                    b.aux = 0;
                }
            back.update(dt);
            front.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            var fade = 1 - smooth(D - 0.5, D - 0.1, t);
            dent(p, st, fade);
            drawCracks(p, cracks, c => c.len * ease.outCubic(clamp((t - c.t0) / 0.08)), _ => 0, WHITES, SOOT, st.light, fade);
            rings(p, true);
            back.draw(p);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            rings(p, false);
            front.draw(p);
            foreach (var b in bits.list) rock(p, b, st);
            // the thud: a flat streak of light along the floor for a frame or two
            if (t < 0.035) p.ellipse(0, 0, 15, 2.5, colorFn(d => d < 0.55 ? WHITE : C[6]));
            else if (t < 0.07)
                for (var x = -22; x <= 22; x++) p.dot(x, 0, Math.Abs(x) < 10 ? WHITE : C[5], 1 - Math.Abs(x) / 24.0);
            if (t < 0.12) p.glowLine(-20, 0, 20, 0, 8, C[6], 0.45 * (1 - t / 0.12));
        }
    }
}
