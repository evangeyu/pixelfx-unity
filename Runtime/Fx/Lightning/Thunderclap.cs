// The flash and flare, the bolts and their flicker, the plasma spray, the scorch where bolts land and the dust
// thrown along the floor follow Sprite Fusion's open-source lightning and explosion
// (https://www.spritefusion.com/pixel-art-vfx/lightning), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/lightning/thunderclap.js@6fac4bbf932c9ad91d01085d257b97fcdd309c09
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.LightningLib;

namespace PixelFx.Effects
{
    public sealed class Thunderclap : Effect
    {
        public const string ID = "lightning/thunderclap";

        private static readonly Meta META = new Meta
        {
            name = "Thunderclap",
            desc = "A thunderclap round the caster: a white flash, forked bolts burst out and stab the floor, a heavy shock ring tears across the ground raising dust and grit, sparks streak away.",
            tags = new[] { "lightning", "electric", "nova", "aoe", "spell", "shockwave", "one-shot" },
            size = new double[] { 288, 156 },
            origin = new double[] { 144, 124 },
            duration = 1.9,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = VOLT, ["sparks"] = PLASMA, ["reach"] = 104.0, ["seed"] = 6.0 },
        };

        public override Meta meta => META;

        private static readonly Pose WIDE = Pose.of("turn", 1.15, "crouch", 5, "lean", -1, "fx", -15, "fy", -33, "bx", 15, "by", -33, "ffx", -7, "fbx", 8);
        private static readonly Pose CLAP_ = Pose.of("turn", 1.15, "y", -2, "crouch", 0, "fx", -1, "fy", -45, "bx", 1, "by", -45, "ffx", -3, "ffy", -5, "fbx", 4, "fby", -5);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            follow = 0,
            target = new TargetSpec { x = 104 },
            poses = new List<Key>
            {
                new Key(-0.46, READY),
                new Key(-0.18, WIDE),
                new Key(0.08, WIDE.with(Pose.of("crouch", 6))),
                new Key(0.12, CLAP_, "snap"),
                new Key(0.55, CLAP_.with(Pose.of("y", 0, "ffy", -4, "fby", -4, "crouch", 1))),
                new Key(1.05, Pose.of("turn", 1, "crouch", 3, "fx", -10, "fy", -28, "bx", 11, "by", -28, "ffx", -4, "fbx", 5)),
                new Key(1.7, READY),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.12, stop = 0.13, shake = 0.3, amp = 3, target = false },
                new Hit { t = 0.42, push = 2, straw = 14, y = -8, skin = "shock", shiver = 0.5 },
                new Hit { t = 1.2, push = 0, straw = 0, flash = 0, clearSkin = true },
            },
        };

        public override Act act => ACT;

        private const double CLAP = 0.12, CY = -22;
        private static readonly double[] BK = { 1, 0.7, 0.95, 0.5, 0.8, 0.3 };
        private static readonly int DUST = hex("#6e6382"), ASH = hex("#5b5566");
        private static readonly int[] STONE = { hex("#655b7a"), hex("#4a4263"), hex("#342d45") };
        private static readonly int[] SIDES = { -1, 1 };

        private sealed class Fork
        {
            public bool down;
            public double x1, y1, t0;
        }

        private int[] C, RING;
        private Rng R;
        private double seed, REACH;
        private Particles ps, hot;
        private Lights lights;
        private Fork[] bolts;
        private bool[] landed;
        private double t;
        private bool clapped;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            seed = o.num("seed");
            R = new Rng(seed);
            REACH = o.num("reach");
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = o.colors("sparks") });
            hot = new Particles(new ParticlesOpts { rng = R, ground = floor });
            lights = new Lights();
            // eight bolts: the lower ones stab the floor, the upper ones tear into the air
            bolts = new Fork[8];
            for (var i = 0; i < 8; i++)
            {
                bool down = i % 2 == 0;
                var side = i % 4 < 2 ? -1 : 1;
                var a = down ? (side > 0 ? R.range(0.35, 0.75) : Math.PI - R.range(0.35, 0.75)) : side > 0 ? -R.range(0.15, 1.2) : Math.PI + R.range(0.15, 1.2);
                var L = down ? -CY / sin(a) : R.range(40, 62);
                double x1 = cos(a) * L, y1 = down ? 0 : CY + sin(a) * L;
                bolts[i] = new Fork { down = down, x1 = x1, y1 = y1, t0 = CLAP + R.range(0, 0.06) };
            }
            landed = new bool[bolts.Length];
            RING = new[] { C[1], C[2], C[4], C[6] };
            t = 0;
            clapped = false;
        }

        private double front(double t) => t < CLAP ? 0 : 8 + (REACH - 8) * ease.outCubic(clamp((t - CLAP) / 0.5));

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the breath before: sparks rush in to the caster's chest
            if (t < CLAP && R.chance(60 * dt))
            {
                double a = R.range(0, TAU), d = R.range(16, 30), T = R.range(0.07, 0.1), v = (d * 3) / (exp(3 * T) - 1);
                ps.spawn(P.STREAK, cos(a) * d, CY + sin(a) * d * 0.8, -cos(a) * v, -sin(a) * v * 0.8, T, R.chance(0.5) ? C[6] : C[5]);
            }
            if (t >= CLAP && !clapped)
            {
                clapped = true;
                lights.add(0, CY - 10, 100, C[4], 0.65, 0.45);
                lights.add(0, CY, 26, WHITE, 0.5, 0.07);
                for (var i = 0; i < 64; i++)
                {
                    var a = R.range(0, TAU);
                    var sp = R.range(170, 380) * (sin(a) > 0.4 ? 0.5 : 1);
                    ps.spawn(P.SPARK, cos(a) * 6, CY + sin(a) * 6, cos(a) * sp, sin(a) * sp - 40, R.range(0.2, 0.55));
                }
                for (var i = 0; i < 8; i++) ps.spawn(P.SMOKE, R.range(-8, 8), CY + R.range(-6, 6), R.range(-25, 25), -R.range(10, 30), R.range(0.8, 1.3), mix(ASH, C[4], 0.3), R.range(4, 7), R.range(0.05, 0.2));
            }
            for (var i = 0; i < bolts.Length; i++)
            {
                var b = bolts[i];
                if (b.down && !landed[i] && t >= b.t0)
                {
                    landed[i] = true;
                    lights.add(b.x1, -4, 46, C[4], 0.7, 0.25);
                    for (var j = 0; j < 12; j++)
                    {
                        double a = -Math.PI / 2 + R.range(-1.2, 1.2), sp = R.range(70, 240);
                        ps.spawn(P.SPARK, b.x1, -1, cos(a) * sp, sin(a) * sp, R.range(0.2, 0.5));
                    }
                    for (var j = 0; j < 5; j++) hot.spawn(P.SPARK, b.x1 + R.range(-2, 2), -1, R.range(-80, 80), -R.range(60, 180), R.range(0.4, 0.8));
                }
            }
            // the ring tears the floor up as it passes: dust rolling out, grit tossed
            var fr = front(t);
            if (t > CLAP && t < CLAP + 0.5)
                foreach (var s in SIDES)
                {
                    if (R.chance(70 * dt)) ps.spawn(P.SMOKE, s * fr + R.range(-3, 3), -R.range(1, 4), s * R.range(10, 40), -R.range(5, 20), R.range(0.6, 1.1), DUST, R.range(3, 6) * (1 - 0.4 * (fr / REACH)), 0, PF.BIG);
                    if (R.chance(50 * dt)) ps.spawn(P.GRIT, s * fr, -1, s * R.range(10, 60), -R.range(60, 180), R.range(0.8, 1.3), R.pick(STONE), R.chance(0.3) ? 2 : 1);
                }
            ps.update(dt);
            hot.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            // scorch where the bolts struck, and the far half of the shock ring
            foreach (var b in bolts)
                if (b.down && t >= b.t0) scorch(p, b.x1, 0, 9, pow(clamp(1 - (t - b.t0) / 1.1), 1.3), 1 - smooth(1.4, 1.85, t));
            var u = (t - CLAP) / 0.5;
            if (u > 0 && u < 1) band(p, 0, 0.5, front(t), 0.18, Math.Max(2, 16 * (1 - u)), 1.25 - u, RING, g => sin(g) < 0, u < 0.15);
            ps.draw(p, "back");
            hot.draw(p, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var f = (int)Math.Floor(t * 30 + 1e-4);
            var u = (t - CLAP) / 0.5;
            var A = o.get("actor") as Actor;
            // the flash: the caster lit white for a frame, a flare, a core
            var a = t - CLAP;
            if (a >= 0 && a < 0.07) p.mask(A.mask, A.x, A.y, a < 0.035 ? WHITE : C[6]);
            if (a >= 0 && a < 0.2)
            {
                var q = a / 0.2;
                flare(p, 0, CY, 44 * pow(1 - q, 1.4), 1 - q, C);
                if (q < 0.35) p.circle(0, CY, 10 * (1 - q * 2) + 2, WHITE);
                p.glow(0, CY, 44, C[5], 0.32 * (1 - q));
            }
            // the bolts: struck, flickering, re-struck every other frame
            for (var i = 0; i < bolts.Length; i++)
            {
                var b = bolts[i];
                if (t < b.t0) continue;
                var ba = (int)Math.Floor((t - b.t0) * 30 + 1e-4);
                if (ba >= BK.Length) continue;
                var r = rng(seed, 3, i, ba >> 1);
                stroke(p, zigzag(r, 0, CY, b.x1, b.y1, 0.25, b.down ? 0.5 : 0.8), BK[ba], C, ba == 0 ? 1 : 0.8, new StrokeOpts { hero = ba == 0 });
                if (b.down)
                {
                    p.circle(b.x1, -1, 3 * BK[ba] + 1, C[5]);
                    p.px(b.x1, -1, WHITE);
                    p.glow(b.x1, -3, 20, C[5], 0.5 * BK[ba]);
                }
                else if (ba < 2) sparkle(p, b.x1, b.y1, 4, C[6], C[4], 0.4);
            }
            // the shock: the near half of the floor ring, and a ring in the air that bursts out from the clap
            if (u > 0 && u < 1)
            {
                band(p, 0, 0.5, front(t), 0.18, Math.Max(2, 16 * (1 - u)), 1.25 - u, RING, g => sin(g) >= 0, u < 0.15);
                foreach (var s in SIDES) p.glow(s * front(t), -3, 28, C[4], 0.45 * (1 - u));
                var ua = (t - CLAP) / 0.26;
                var ra = 8 + 60 * ease.outCubic(ua);
                if (ua < 1) p.ring(0, CY, ra, Math.Max(1, 2 * (1 - ua)), ua < 0.25 ? C[5] : ua < 0.6 ? C[4] : C[3], alphaFn((v, g) => CY + sin(g) * ra > -1 ? 0 : 0.85 - 0.85 * ua));
            }
            // the hum after: small arcs crackle round the caster as the charge bleeds away
            if (a > 0.2 && a < 0.9)
            {
                var r = rng(seed, 9, f);
                var k = 1 - (a - 0.2) / 0.7;
                if (r.next() < 0.8)
                {
                    double x0 = r.range(-14, 14), y0 = r.range(-34, -4), b = r.range(0, TAU), l = r.range(6, 13);
                    crackle(p, zigzag(r, x0, y0, x0 + cos(b) * l, y0 + sin(b) * l, 0.4, 0.3), 0.85 * k + 0.1, C, 0.35);
                }
            }
            ps.draw(p, "front");
            hot.draw(p, "front");
            lights.draw(p);
        }
    }
}
