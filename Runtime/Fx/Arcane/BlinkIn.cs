// The arrival (bits converging, a line of light that opens into the silhouette, a ring on the floor, a burst of
// stars) is adapted from Sprite Fusion's open-source blink (https://www.spritefusion.com/pixel-art-vfx/movement),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/blink-in.js@ae7ec5071adacf19538e28d2d6022cd00315d1b6
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ArcaneLib;

namespace PixelFx.Effects
{
    public sealed class BlinkIn : Effect
    {
        public const string ID = "arcane/blink-in";

        private static readonly Meta META = new Meta
        {
            name = "Blink in",
            desc = "Glittering bits spiral in to a point of light that opens into a line, then into a white silhouette that cools into the caster.",
            tags = new[] { "arcane", "blink", "teleport", "appear", "movement", "magic", "one-shot" },
            size = new double[] { 136, 96 },
            origin = new double[] { 68, 80 },
            duration = 1.4,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = PAL.arcane, ["seed"] = 12.0 },
        };

        public override Meta meta => META;

        private const double LINE = 0.26, GROW = 0.1, OPEN = 0.12, ARRIVE = LINE + GROW + OPEN;

        private static readonly Pose LANDED = Pose.of("crouch", 7, "lean", 3, "fx", 9, "fy", -12, "bx", 12, "by", -12, "ffx", 8, "fbx", -6);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, LANDED),
                new Key(0.48, LANDED),
                new Key(0.56, LANDED.with(Pose.of("crouch", 6)), "snap"),
                new Key(0.95, READY),
                new Key(1.4, READY),
            },
            hits = new List<Hit> { new Hit { t = 0.48, stop = 0.03, shake = 0.1, amp = 1 } },
            dust = new List<Dust> { new Dust { t = 0.48, x = 0, n = 7 } },
        };

        public override Act act => ACT;

        /// <summary>The stand-in character appears once the silhouette has opened.</summary>
        public override double actorAlpha(double t, Opts o) => t < ARRIVE ? 0 : 1;

        private sealed class BitItem
        {
            public double tx, ty, ox, oy, t0, t1, spin;
            public int c;
        }

        private int[] C, COLS, ringRamp;
        private Rng R;
        private Actor A;
        private int aw, ah;
        private byte[] sh;
        private Particles ps;
        private Lights lights;
        private double mx, my, t;
        private BitItem[] bits;
        private bool arrived;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            COLS = new[] { WHITE, C[6], C[6], C[5], C[4] };
            ringRamp = new[] { C[3], C[5], C[6], WHITE };
            R = new Rng(o.num("seed"));
            A = o.get("actor") as Actor;
            aw = (int)A.w;
            ah = (int)A.h;
            sh = shades(A);
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            mx = A.x + A.w / 2;
            my = A.y + A.h * 0.55;
            // the bits: each spirals in from its own spot to a point on the line, arriving as the line forms
            bits = new BitItem[230];
            for (var i = 0; i < 230; i++)
            {
                double a = R.range(0, TAU), d = R.range(16, 46), ty = A.y + R.range(3, A.h - 2);
                var oy = sin(a) * d * 0.8 - 6;
                if (ty + oy > -2) oy = -Math.Abs(oy) - 2; // none start under the floor
                bits[i] = new BitItem
                {
                    tx = mx + R.range(-1, 1), ty = ty, ox = cos(a) * d, oy = oy,
                    t0 = R.range(0, 0.1), t1 = LINE + R.range(-0.02, GROW),
                    spin = R.range(0.8, 1.8) * R.sign(), c = R.pick(COLS),
                };
            }
            t = 0;
            arrived = false;
        }

        private bool inside(int x, int y) => x >= 0 && y >= 0 && x < aw && y < ah && A.mask.data[y * aw + x] != 0;

        private static (double x, double y, double k) at(BitItem b, double tt)
        {
            double k = clamp((tt - b.t0) / (b.t1 - b.t0)), e = ease.outCubic(k), r = 1 - e, sp = b.spin * r * 1.2;
            double ox = b.ox * cos(sp) - b.oy * sin(sp), oy = b.ox * sin(sp) + b.oy * cos(sp);
            return (b.tx + ox * r, Math.Min(-1, b.ty + oy * r), k);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < LINE && R.chance(0.6))
            {
                double a = R.range(0, TAU), D = R.range(22, 44), T = R.range(0.12, 0.18), v = (D * 3) / (exp(3 * T) - 1);
                double x = mx + cos(a) * D, y = Math.Min(-2, my + sin(a) * D), l = orOne(hypot(x - mx, y - my));
                ps.spawn(P.STREAK, x, y, ((mx - x) / l) * v, ((my - y) / l) * v, T, R.chance(0.5) ? C[6] : C[5]);
            }
            if (!arrived && t >= ARRIVE)
            {
                arrived = true;
                lights.add(mx, my - 6, 56, C[5], 0.9, 0.35);
                lights.add(mx, my, 24, WHITE, 0.8, 0.1);
                for (var i = 0; i < 30; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(35, 110);
                    ps.spawn(R.chance(0.6) ? P.STAR : P.MOTE, mx, my, cos(a) * sp, sin(a) * sp * 0.7 - 30, R.range(0.4, 0.85), R.pick(COLS), R.range(0.6, 1.6));
                }
                for (var i = 0; i < 12; i++)
                {
                    var s = R.sign();
                    ps.spawn(P.SPARK, mx + s * R.range(2, 8), -1, s * R.range(60, 180), -R.range(20, 110), R.range(0.2, 0.45));
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            var k = (t - ARRIVE + 0.03) / 0.5;
            if (k >= 0 && k < 1) band(p, 0, 0, 4 + 30 * ease.outCubic(k), 0.2, Math.Max(1, 3 * (1 - k)), 1.15 - k, ringRamp, g => sin(g) < 0, k < 0.25);
            p.glow(0, -1, 26, C[5], 0.3 * (t < ARRIVE ? t / ARRIVE : 1 - clamp((t - ARRIVE) / 0.5)));
        }

        public override void draw(Painter p, double _, Opts o)
        {
            // the bits rushing in, streaking as they speed up, white as they land
            foreach (var b in bits)
            {
                if (t < b.t0 || t > b.t1 + 0.02) continue;
                var (x, y, k) = at(b, t);
                p.dot(x, y, k > 0.75 ? WHITE : b.c, Math.Min(1, 0.35 + k * 2));
                // a short tail once they're rushing
                if (k > 0.55)
                {
                    var (px, py, _) = at(b, t - 0.015);
                    p.dot((x + px) / 2, (y + py) / 2, C[5], 0.8);
                }
                if (k > 0.8) p.glow(x, y, 3, C[6], 0.3);
            }
            if (t >= LINE - 0.04 && t < LINE)
            {
                // a point of light where it gathers
                var q = (t - LINE + 0.04) / 0.04;
                sparkle(p, mx, my, 2 + 3 * q, C[6], C[5], 0.6);
            }
            else if (t >= LINE && t < LINE + GROW)
            {
                // it opens into a line, top to bottom
                double q = ease.outCubic((t - LINE) / GROW), hh = (A.h / 2 + 3) * q;
                for (var y = -hh - 2; y <= hh + 2; y++) p.dot(mx, my + y, Math.Abs(y) < hh ? WHITE : C[6], Math.Abs(y) < hh ? 1 : 0.7);
                for (var y = -hh * 0.7; y <= hh * 0.7; y++) { p.dot(mx - 1, my + y, C[5], 0.6); p.dot(mx + 1, my + y, C[5], 0.6); }
                p.glow(mx, my, 30, C[5], 0.9);
                p.glow(mx, my, 8, WHITE, 0.5);
            }
            else if (t >= LINE + GROW && t < ARRIVE)
            {
                // the line opens sideways into the silhouette, white hot
                var q = ease.outCubic((t - LINE - GROW) / OPEN);
                squeezed(p, A, sh, q, WHITE, C[6]);
                p.glow(mx, my, 36, C[5], 0.8);
            }
            else if (t >= ARRIVE && t < ARRIVE + 0.42)
            {
                // the caster cools out of the white: its body full of light, an outline crackling round it, both fading
                var k = 1 - (t - ARRIVE) / 0.42;
                var f = (int)Math.Floor(t * 30);
                if (k > 0.86) squeezed(p, A, sh, 1, WHITE, C[6]);
                for (var y = 0; y < ah; y++)
                    for (var x = 0; x < aw; x++)
                        if (inside(x, y)) p.light(A.x + x, A.y + y, C[6], k * k * (sh[y * aw + x] == 1 ? 0.3 : 0.8));
                        else if ((inside(x - 1, y) || inside(x + 1, y) || inside(x, y - 1) || inside(x, y + 1)) && rand(x, y, f) < 0.85 * k) p.px(A.x + x, A.y + y, k > 0.5 && rand(x, y, 7) < 0.5 ? WHITE : C[6]);
                p.glow(mx, my, 34, C[5], 0.6 * k);
            }
            if (t >= ARRIVE && t < ARRIVE + 0.2)
            {
                var q = (t - ARRIVE) / 0.2;
                flare(p, mx, my - 4, 18 * pow(1 - q, 1.5) + 2, 1 - q, C);
            }
            var kk = (t - ARRIVE + 0.03) / 0.5;
            if (kk >= 0 && kk < 1) band(p, 0, 0, 4 + 30 * ease.outCubic(kk), 0.2, Math.Max(1, 3 * (1 - kk)), 1.15 - kk, ringRamp, g => sin(g) >= 0, kk < 0.25);
            ps.draw(p);
            lights.draw(p);
        }
    }
}
