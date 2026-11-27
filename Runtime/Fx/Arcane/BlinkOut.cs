// The blink (a crackling outline as it gathers, a white flash, the silhouette squeezed into a line, a ring on the
// floor, a fading afterimage) is adapted from Sprite Fusion's open-source blink
// (https://www.spritefusion.com/pixel-art-vfx/movement), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/blink-out.js@d905aa3977e9461ec92b829d19a005dbdae43b71
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ArcaneLib;

namespace PixelFx.Effects
{
    public sealed class BlinkOut : Effect
    {
        public const string ID = "arcane/blink-out";

        private static readonly Meta META = new Meta
        {
            name = "Blink out",
            desc = "The caster crackles with gathering light, flashes white, squeezes into a line of light that collapses and pops away in sparks.",
            tags = new[] { "arcane", "blink", "teleport", "vanish", "movement", "magic", "one-shot" },
            size = new double[] { 136, 96 },
            origin = new double[] { 68, 80 },
            duration = 1.6,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = PAL.arcane, ["seed"] = 11.0 },
        };

        public override Meta meta => META;

        private const double OUT = 0.32, SQUEEZE = 0.12, COLLAPSE = 0.08, POP = OUT + SQUEEZE + COLLAPSE;

        private static readonly Pose IN = Pose.of("turn", 1, "crouch", 4, "fx", -2, "fy", -25, "bx", 2, "by", -25, "armsFront", true, "ffx", 0, "fbx", 2);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(-0.36, READY),
                new Key(-0.1, IN),
                new Key(0.2, IN.with(Pose.of("crouch", 5))),
                new Key(0.32, IN.with(Pose.of("crouch", 0)), "snap"),
                new Key(1.6, IN.with(Pose.of("crouch", 0))),
            },
        };

        public override Act act => ACT;

        /// <summary>The stand-in character is hidden from the flash on: the effect draws it from then.</summary>
        public override double actorAlpha(double t, Opts o) => t < OUT ? 1 : 0;

        private int[] C, COLS, ringRamp, pick0;
        private Rng R;
        private Actor A;
        private int aw, ah;
        private byte[] sh;
        private Particles ps;
        private Lights lights;
        private double mx, my, t;
        private bool out_, popped;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            COLS = new[] { WHITE, C[6], C[6], C[5], C[4] };
            ringRamp = new[] { C[3], C[5], C[6], WHITE };
            pick0 = new[] { WHITE, C[6], C[5] };
            R = new Rng(o.num("seed"));
            A = o.get("actor") as Actor;
            aw = (int)A.w;
            ah = (int)A.h;
            sh = shades(A);
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] } });
            lights = new Lights();
            mx = A.x + A.w / 2;
            my = A.y + A.h * 0.55;
            t = 0;
            out_ = false;
            popped = false;
        }

        private bool inside(int x, int y) => x >= 0 && y >= 0 && x < aw && y < ah && A.mask.data[y * aw + x] != 0;

        public override void update(double dt, Opts o)
        {
            t += dt;
            // gathering: streaks rush in to the chest
            if (t < OUT - 0.04 && R.chance(0.7))
            {
                double a = R.range(0, TAU), D = R.range(22, 44), T = R.range(0.12, 0.18), v = (D * 3) / (exp(3 * T) - 1);
                double x = mx + cos(a) * D, y = Math.Min(-2, my + sin(a) * D), l = orOne(hypot(x - mx, y - my));
                ps.spawn(P.STREAK, x, y, ((mx - x) / l) * v, ((my - y) / l) * v, T, R.chance(0.5) ? C[6] : C[5]);
            }
            if (!out_ && t >= OUT)
            {
                out_ = true;
                lights.add(mx, my - 6, 54, C[5], 0.9, 0.3);
                lights.add(mx, my, 26, WHITE, 0.8, 0.1);
            }
            if (!popped && t >= POP)
            {
                popped = true;
                lights.add(mx, my - 6, 58, C[5], 0.9, 0.35);
                lights.add(mx, my, 24, WHITE, 0.9, 0.08);
                // the line bursts: bits of the character fly off and drift up, sparks and stars scatter
                for (var i = 0; i < 110; i++)
                {
                    double y = A.y + R.range(2, A.h - 2);
                    var s = R.sign();
                    ps.spawn(P.EMBER, mx + R.range(-1, 1), y, s * R.range(25, 105), R.range(-70, 10), R.range(0.5, 0.95), R.pick(COLS), R.chance(0.3) ? 2 : 1);
                }
                for (var i = 0; i < 18; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(80, 240);
                    ps.spawn(P.SPARK, mx, my, cos(a) * sp, sin(a) * sp - 40, R.range(0.2, 0.5));
                }
                for (var i = 0; i < 14; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(20, 110);
                    ps.spawn(i % 2 != 0 ? P.STAR : P.MOTE, mx, my, cos(a) * sp, sin(a) * sp * 0.8 - 20, R.range(0.4, 0.9), R.pick(pick0), R.range(0.8, 1.8));
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            // the afterimage it leaves: a translucent violet ghost that thins away
            if (t > POP && t < POP + 0.6)
            {
                var k = 0.5 * (1 - (t - POP) / 0.6);
                for (var y = 0; y < ah; y++)
                    for (var x = 0; x < aw; x++)
                        if (sh[y * aw + x] != 0) p.blend(A.x + x, A.y + y, sh[y * aw + x] == 1 ? C[3] : C[4], k);
            }
            var kk = (t - POP) / 0.5;
            if (kk >= 0 && kk < 1) band(p, 0, 0, 4 + 30 * ease.outCubic(kk), 0.2, Math.Max(1, 3 * (1 - kk)), 1.15 - kk, ringRamp, g => sin(g) < 0, kk < 0.25);
            if (t < POP + 0.3) p.glow(0, -1, 26, C[5], 0.3 * (t < OUT ? t / OUT : 1 - clamp((t - POP) / 0.3)));
        }

        public override void draw(Painter p, double _, Opts o)
        {
            var f = (int)Math.Floor(t * 30);
            if (t < OUT)
            {
                // the body brightens and an outline of light crackles round it, thicker as it gathers
                var k = t / OUT;
                for (var y = 0; y < ah; y++)
                    for (var x = 0; x < aw; x++)
                    {
                        if (inside(x, y))
                        {
                            // the body fills with light: its lit pixels most
                            p.light(A.x + x, A.y + y, C[6], k * k * (sh[y * aw + x] == 1 ? 0.3 : 0.75));
                        }
                        else if ((inside(x - 1, y) || inside(x + 1, y) || inside(x, y - 1) || inside(x, y + 1)) && rand(x, y, f) < 0.25 + 0.65 * k)
                            p.px(A.x + x, A.y + y, k > 0.6 && rand(x, y, 7) < 0.5 ? WHITE : C[6]);
                    }
                p.glow(mx, my, 30, C[5], 0.5 * k);
            }
            else if (t < OUT + 0.05)
            {
                squeezed(p, A, sh, 1, WHITE, C[6]);
                p.glow(mx, my, 40, C[5], 0.8);
            }
            else if (t < OUT + SQUEEZE)
            {
                // squeezed into a line
                var q = ease.inCubic((t - OUT - 0.05) / (SQUEEZE - 0.05));
                squeezed(p, A, sh, 1 - q, WHITE, C[6]);
                p.glow(mx, my, 34, C[5], 0.8);
            }
            else if (t < POP)
            {
                // the line shrinks to a point
                double q = (t - OUT - SQUEEZE) / COLLAPSE, hh = (A.h / 2 + 2) * (1 - ease.inQuad(q));
                for (var y = -hh - 3; y <= hh + 3; y++) p.dot(mx, my + y, Math.Abs(y) < hh ? WHITE : C[6], Math.Abs(y) < hh ? 1 : 0.7);
                if (hh > 4) for (var y = -hh * 0.7; y <= hh * 0.7; y++) { p.dot(mx - 1, my + y, C[5], 0.6); p.dot(mx + 1, my + y, C[5], 0.6); }
                p.glow(mx, my, 30, C[5], 0.9);
                p.glow(mx, my, 8, WHITE, 0.5);
            }
            if (t >= POP && t < POP + 0.22)
            {
                var q = (t - POP) / 0.22;
                flare(p, mx, my, 22 * pow(1 - q, 1.5) + 2, 1 - q, C);
                if (q < 0.3) p.circle(mx, my, 4 * (1 - q / 0.3) + 1, WHITE);
            }
            var kk = (t - POP) / 0.5;
            if (kk >= 0 && kk < 1) band(p, 0, 0, 4 + 30 * ease.outCubic(kk), 0.2, Math.Max(1, 3 * (1 - kk)), 1.15 - kk, ringRamp, g => sin(g) >= 0, kk < 0.25);
            if (t > POP && t < POP + 0.3) sparkle(p, mx, my - 1, 3, C[6], C[5], 0.3 * (1 - (t - POP) / 0.3));
            ps.draw(p);
            lights.draw(p);
        }
    }
}
