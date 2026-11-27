// The earth recipe (grit thrown in a fan, rocks that bounce and kick up dust, a dust column and dust rolling out along
// the floor) is adapted from Sprite Fusion's open-source explosion (https://www.spritefusion.com/pixel-art-vfx/explosion),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/explosions/dirt-explosion.js@98730262d42acee9259c349636706e9bc9dd6012
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ExplosionsLib;

namespace PixelFx.Effects
{
    public sealed class DirtExplosion : Effect
    {
        public const string ID = "explosions/dirt-explosion";

        private static readonly Meta META = new Meta
        {
            name = "Dirt explosion",
            desc = "A buried charge goes off: a flash under the floor, a V of dirt clods and grit thrown high, a brown dust plume that billows and settles, and a crater left behind.",
            tags = new[] { "explosion", "dirt", "earth", "dust", "debris", "ground", "one-shot" },
            size = new double[] { 260, 240 },
            origin = new double[] { 130, 206 },
            duration = 3.6,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#1c1610", "#33281c", "#4f3f2c", "#6e5a40", "#927a58", "#b89f78", "#dcc8a2" },
                ["fire"] = new[] { "#4a1712", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private static readonly Func<double, bool> FarHalf = g => sin(g) < 0, NearHalf = g => sin(g) >= 0;

        private int[] E, F;
        private Rng R;
        private double X0, X1, Y0, Y1;
        private Stone clod;
        private int DUST, SOIL, DARK;
        private Particles ps;
        private Lights lights;
        private Bits clods;
        private double t;

        public override void create(Opts o)
        {
            E = fit(o.colors("palette"), 7);
            F = fit(o.colors("fire"), 8);
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            double W = META.size[0], H = META.size[1], OX = META.origin[0], OY = META.origin[1];
            X0 = -OX + 3;
            X1 = W - OX - 3;
            Y0 = -OY + 3;
            Y1 = H - OY - 3;
            clod = new Stone { light = E[5], body = E[3], shade = E[2] };
            DUST = mix(E[4], rgb(150, 140, 150), 0.2);
            SOIL = mix(E[3], rgb(90, 80, 90), 0.2);
            DARK = mix(E[2], rgb(60, 52, 60), 0.3);
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { F[6], F[5], F[3], F[2] } });
            lights = new Lights();
            clods = new Bits(floor);
            t = 0;

            lights.add(0, -10, 56, F[4], 0.7, 0.22);
            lights.add(0, -4, 26, WHITE, 0.6, 0.06);
            // the charge: a few sparks out of the hole
            for (var i = 0; i < 14; i++)
            {
                double a = -Math.PI / 2 + R.range(-0.7, 0.7), sp = R.range(160, 320);
                ps.spawn(P.SPARK, 0, -2, cos(a) * sp, sin(a) * sp, R.range(0.15, 0.35));
            }
            // the fountain: grit in a V, clods thrown high, a few pebbles
            var gritCols = new[] { E[1], E[2], E[2], E[3], E[3], E[4], E[5] };
            for (var i = 0; i < 300; i++)
            {
                var side = R.sign();
                var a = -Math.PI / 2 + side * R.range(0.05, 0.62);
                var sp = R.range(150, 470) * (1 - 0.3 * Math.Abs(a + Math.PI / 2));
                ps.spawn(P.GRIT, R.range(-4, 4), -1, cos(a) * sp, sin(a) * sp, R.range(1.2, 2.2), R.pick(gritCols), R.chance(0.45) ? 2 : 1, R.range(0, 0.06));
            }
            for (var i = 0; i < 30; i++)
            {
                var side = R.sign();
                double a = -Math.PI / 2 + side * R.range(0.1, 0.6), sp = R.range(200, 430);
                clods.add(new Bit { kind = B.CHUNK, x = R.range(-5, 5), y = -2, vx = cos(a) * sp, vy = sin(a) * sp, g = 1, drag = 0.35, bounce = 0.25, life = R.range(2.2, 3), a = R.range(0, TAU), va = R.range(-12, 12), s = i < 12 ? R.range(2.6, 3.8) : R.range(1.4, 2.4) });
            }
            // the dust: a plume punched straight up, two lobes riding the V, and a skirt rolling out along the floor
            for (var i = 0; i < 22; i++)
                ps.spawn(P.SMOKE, R.range(-7, 7), -R.range(2, 12), R.range(-25, 25), -R.range(70, 180), R.range(1.8, 2.6), R.chance(0.6) ? SOIL : DUST, R.range(9, 14), R.range(0, 0.14), PF.BIG);
            for (var i = 0; i < 14; i++)
            {
                var side = R.sign();
                double a = -Math.PI / 2 + side * R.range(0.35, 0.6), sp = R.range(110, 210);
                ps.spawn(P.SMOKE, side * R.range(2, 8), -R.range(2, 8), cos(a) * sp, sin(a) * sp, R.range(1.6, 2.4), R.chance(0.5) ? SOIL : DUST, R.range(8, 12), R.range(0.02, 0.1), PF.BIG);
            }
            for (var i = 0; i < 16; i++)
            {
                var s = R.sign();
                ps.spawn(P.SMOKE, s * R.range(4, 16), -R.range(1, 5), s * R.range(70, 200), -R.range(2, 12), R.range(1.4, 2.2), DUST, R.range(6, 9), R.range(0.02, 0.1), PF.BIG);
            }
            // dark soil thrown up with it, heavier and lower
            for (var i = 0; i < 8; i++) ps.spawn(P.SMOKE, R.range(-8, 8), -R.range(2, 8), R.range(-40, 40), -R.range(40, 110), R.range(1.2, 1.8), DARK, R.range(6, 9), R.range(0, 0.05));
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // aux: the vertical speed before this step (JS b.pvy); flag: it has thudded (JS b.thud)
            foreach (var b in clods.list) b.aux = b.vy;
            clods.update(dt);
            // clods thud down: a puff of dust and a spray of crumbs where they land, the big ones break up
            var crumbs = new[] { E[2], E[3], E[4] };
            for (var i = clods.list.Count - 1; i >= 0; i--)
            {
                var b = clods.list[i];
                if (b.x < X0 + 4 || b.x > X1 - 4)
                {
                    clods.list.RemoveAt(i);
                    continue;
                }
                var landed = (b.aux > 0 && b.vy <= 0) || (b.rest && !b.flag);
                if (!landed || b.aux < 80)
                {
                    if (b.rest) b.flag = true;
                    continue;
                }
                b.flag = b.rest;
                for (var j = 0; j < 2 + round(b.s); j++) ps.spawn(P.DUST, b.x + R.range(-2, 2), -0.5, R.sign() * R.range(15, 55), -R.range(4, 22), R.range(0.35, 0.7), DUST, R.range(1.6, 1.2 + b.s));
                for (var j = 0; j < round(b.s * 3); j++) ps.spawn(P.GRIT, b.x, -1, R.range(-70, 70), -R.range(40, 140), R.range(0.8, 1.4), R.pick(crumbs), 1);
                if (b.s > 2.2 && b.aux > 200) b.s *= 0.6;
            }
            ps.update(dt);
            cull(ps, X0, Y0, X1, Y1);
            fadeEdges(ps, X0, X1, 24, Y1);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            crater(p, E, 0, 28, ease.outCubic(Math.Min(1, t / 0.12)), 1 - smooth(META.duration - 0.7, META.duration - 0.1, t));
            var k = t / 0.45;
            if (k < 1) band(p, 0, 0.5, 90 * ease.outCubic(k), 0.16, Math.Max(1, 3 * (1 - k)), 1.1 - k, new[] { E[2], E[4], E[5], E[6] }, FarHalf);
            drawDirt(p, ps, "back");
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            var k = t / 0.45;
            if (k < 1) band(p, 0, 0.5, 90 * ease.outCubic(k), 0.16, Math.Max(1, 3 * (1 - k)), 1.1 - k, new[] { E[2], E[4], E[5], E[6] }, NearHalf);
            // the flash out of the ground: a squat dome of white-hot air for a frame or two
            if (t < 0.09) dome(p, F, 0, 15 * (1 - t * 3), 1 - t / 0.09);
            foreach (var b in clods.list) rock(p, b, clod, F);
            drawDirt(p, ps, "front");
            pool(p, 0, 1, 60, 10, F[3], 0.5 * Math.Max(0, 1 - t / 0.3));
            lights.draw(p);
        }
    }
}
