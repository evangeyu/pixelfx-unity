// The ground's part (grit thrown up that bounces and settles, stones that tumble and kick up dust where they land,
// dust rolling out along the floor and climbing) is adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/nature/quake.js@6fc162d3ec14caca1b85916579ee36b633ad3383
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.NatureLib;

namespace PixelFx.Effects
{
    public sealed class Quake : Effect
    {
        public const string ID = "nature/quake";

        private static readonly Meta META = new Meta
        {
            name = "Quake",
            desc = "The ground jolts three times: a rift tears out along the floor glowing deep inside, slabs of floor heave up and drop back askew, pebbles hop and dust bursts out of the split.",
            tags = new[] { "nature", "earth", "quake", "rift", "aoe", "ground", "one-shot" },
            size = new double[] { 288, 104 },
            origin = new double[] { 144, 88 },
            duration = 3.1,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#0e0c14", "#1a1724", "#211d2d", "#2b2639", "#3a3450", "#4a4263", "#6a6088", "#8e86a8" },
                ["glow"] = new[] { "#4a1a0c", "#a8401a", "#ff8a2a", "#ffd27a", "#fff4d0" },
                ["reach"] = 118.0,
                ["seed"] = 12.0,
            },
        };

        public override Meta meta => META;

        private static readonly double[] JOLTS = { 0.06, 0.5, 0.92 };
        private const double CLOSE = 2.2;
        private static readonly List<double[]> SLAB_PTS = new List<double[]> { new[] { -1.0, -0.38 }, new[] { 1.0, -0.42 }, new[] { 1.02, 0.4 }, new[] { -0.98, 0.38 } };

        private sealed class Slab
        {
            public double x, y, vy, a, va, s;
            public int side;
            public bool rest;
            public List<double[]> pts;
        }

        private int[] S, G;
        private int DUST, DUST2;
        private double REACH, t;
        private int j;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private List<double[]> rift;
        private List<Slab> slabs;

        public override void create(Opts o)
        {
            S = fit(o.colors("palette"), 8);
            G = fit(o.colors("glow"), 5);
            R = new Rng(o.num("seed"));
            REACH = o.num("reach");
            DUST = mix(S[6], hex("#8c8494"), 0.4);
            DUST2 = mix(S[5], hex("#6c6474"), 0.35);
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { G[4], G[3], G[2], G[1] } });
            bits = new Bits(_ => 0);
            lights = new Lights();
            // the rift: a jagged line out both ways, its depth into the floor at each step
            rift = new List<double[]>();
            for (var x = -REACH; x <= REACH; x += R.range(2.5, 5)) rift.Add(new double[] { x, R.Int(0, 2) });
            slabs = new List<Slab>();
            for (var x = -REACH + 8; x < REACH - 6; x += R.range(12, 17))
                slabs.Add(new Slab { x = x + R.range(-2, 2), y = 0, vy = 0, a = 0, va = 0, rest = true, s = R.range(4.5, 6), side = R.sign(), pts = SLAB_PTS });
            t = 0;
            j = 0;
        }

        private double open() => ease.outCubic(clamp((t - JOLTS[0]) / 0.45)) * REACH * (0.55 + 0.45 * smooth(JOLTS[1], JOLTS[1] + 0.3, t));
        private double gap(double x) => (1 - smooth(CLOSE, CLOSE + 0.5, t)) * (1 + 2.6 * (1 - Math.Abs(x) / REACH)) * (0.6 + 0.4 * smooth(JOLTS[1], JOLTS[2] + 0.2, t));
        private double heat() => smooth(0, 0.3, t) * (1 - smooth(1.4, CLOSE + 0.3, t)) * (0.8 + 0.2 * sin(t * 17));

        private double shake()
        {
            double s = 0;
            for (var i = 0; i < JOLTS.Length; i++)
            {
                var tj = JOLTS[i];
                if (t > tj) s += exp(-(t - tj) * 9) * sin((t - tj) * 80) * (1.6 - i * 0.3);
            }
            return s;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            var f = Math.Min(1, dt * 120);
            while (j < JOLTS.Length && t >= JOLTS[j])
            {
                double k = 1 - j * 0.2, L = open() + 10;
                j++;
                lights.add(0, -2, 60, G[2], 0.5 * k, 0.5);
                lights.add(0, -2, 26, WHITE, 0.4 * k, 0.07);
                // the floor heaves: slabs along the split jump and twist, pebbles and stones hop, dust bursts out
                foreach (var s in slabs)
                {
                    var d = Math.Abs(s.x) / REACH;
                    if (Math.Abs(s.x) > L || R.chance(0.25 + d * 0.3)) continue;
                    s.rest = false;
                    s.vy = -R.range(70, 170) * k * (1 - d * 0.5);
                    s.va = s.side * R.range(3, 8);
                }
                for (var i = 0; i < 70 * k; i++)
                {
                    double x = R.range(-L, L), a = -Math.PI / 2 + R.range(-0.6, 0.6), sp = R.range(40, 200) * k;
                    ps.spawn(P.GRIT, x, -1, cos(a) * sp, sin(a) * sp, R.range(0.6, 1.2), R.pick(new[] { S[7], S[6], S[5], S[4] }), R.chance(0.35) ? 2 : 1);
                }
                for (var i = 0; i < 8 * k; i++)
                {
                    double x = R.range(-L, L) * 0.8, a = -Math.PI / 2 + R.range(-0.9, 0.9), sp = R.range(100, 230) * k;
                    bits.add(new Bit { kind = B.CHUNK, x = x, y = -2, vx = cos(a) * sp, vy = sin(a) * sp, g = 1, drag = 0.5, bounce = 0.3, life = Math.Min(R.range(1.1, 1.6), META.duration - 0.1 - t), a = R.range(0, TAU), va = R.range(-14, 14), s = R.range(1.6, 3.2), data = stoneShape(R) });
                }
                for (var i = 0; i < 14 * k; i++)
                {
                    var x = R.range(-L, L) * 0.9;
                    ps.spawn(P.SMOKE, x, -R.range(1, 4), R.range(-40, 40), -R.range(15, 55) * k, R.range(1, 1.7), R.chance(0.5) ? DUST : DUST2, R.range(4, 7) * k, R.range(0, 0.15), PF.BIG);
                }
                for (var i = 0; i < 10 * k; i++)
                {
                    double x = R.range(-L, L) * 0.7, a = -Math.PI / 2 + R.range(-1, 1), sp = R.range(120, 300);
                    ps.spawn(P.SPARK, x, -1, cos(a) * sp, sin(a) * sp, R.range(0.12, 0.3));
                }
            }
            // between jolts the split keeps breathing grit and wisps of dust, embers float up out of it
            if (t > JOLTS[0] && t < CLOSE && R.chance(0.3 * f))
            {
                var x = R.range(-1, 1) * open();
                ps.spawn(P.GRIT, x, -1, R.range(-20, 20), -R.range(20, 70), R.range(0.5, 0.8), R.pick(new[] { S[6], S[5] }), 1);
                if (R.chance(0.3)) ps.spawn(P.EMBER, x, -1, R.range(-10, 10), -R.range(20, 45), Math.Min(R.range(0.6, 1.2), META.duration - 0.1 - t), G[3], 1);
                if (R.chance(0.25)) ps.spawn(P.DUST, x, -1, R.range(-15, 15), -R.range(4, 14), R.range(0.5, 0.8), DUST2, R.range(2, 3.5));
            }
            foreach (var s in slabs)
            {
                if (s.rest) continue;
                s.vy += 950 * dt;
                s.y += s.vy * dt;
                s.a += s.va * dt;
                if (s.y >= 0 && s.vy > 0)
                {
                    s.y = 0;
                    s.a = clamp(s.a, -0.45, 0.45);
                    if (s.vy > 160)
                    {
                        s.vy *= -0.25;
                        s.va *= -0.4;
                    }
                    else
                    {
                        s.rest = true;
                        for (var i = 0; i < 3; i++) ps.spawn(P.DUST, s.x + R.range(-5, 5), -0.5, R.sign() * R.range(10, 40), -R.range(2, 12), R.range(0.4, 0.7), DUST2, R.range(1.5, 3));
                    }
                }
            }
            bits.update(dt);
            foreach (var b in bits.list)
                if (b.rest && !b.flag)
                {
                    b.flag = true;
                    ps.spawn(P.DUST, b.x, -0.5, R.sign() * R.range(8, 30), -R.range(2, 10), Math.Min(R.range(0.3, 0.6), META.duration - 0.1 - t), DUST2, R.range(1.3, 2.4));
                }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o)
        {
            // the rift: lit along its upper lip, dark inside with a deep glow, opening out from the middle
            double L = open(), hk = heat(), jx = shake(), fade = 1 - smooth(CLOSE + 0.3, CLOSE + 0.7, t);
            if (t > JOLTS[0])
                for (var i = 1; i < rift.Count; i++)
                {
                    double x0 = rift[i - 1][0], d0 = rift[i - 1][1], x1 = rift[i][0], d1 = rift[i][1];
                    if (Math.Abs(x0) > L) continue;
                    for (var x = (int)Math.Ceiling(x0); x < x1; x++)
                    {
                        double u = (x - x0) / (x1 - x0), d = round(d0 + (d1 - d0) * u), w = gap(x), X = x + jx;
                        if (w < 0.4)
                        {
                            p.dot(X, d, S[1], fade);
                            continue;
                        }
                        p.dot(X, d - 1, S[6], fade);
                        double deep = rand(Math.Floor(x / 3.0), 41) + (w - 1.5) * 0.35, hot = hk * clamp(deep - 0.35, 0, 1) * 1.6;
                        for (double y = 0; y < w; y++)
                            p.dot(X, d + y, y > w / 2 - 1 && hot > 0.25 ? (hot > 0.9 && rand(x, Math.Floor(t * 12)) < 0.6 ? G[3] : G[2]) : y > w / 2 - 1 && hot > 0.08 ? G[1] : S[0], fade);
                        p.dot(X, d + Math.Ceiling(w), S[2], fade);
                    }
                    if (i % 3 == 0 && hk > 0) p.glow(x1 + jx, d1 + 1, 9, G[2], 0.35 * hk * (1 - Math.Abs(x1) / (REACH * 1.2)));
                }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _, Opts o)
        {
            // slabs of floor heaved up out of it, tilted, sinking back as it closes
            double jx = shake(), sink = smooth(CLOSE, CLOSE + 0.6, t);
            foreach (var s in slabs)
                if (!(s.rest && s.a == 0 && s.y == 0) && sink < 1)
                    drawRock(p, s.x + jx, s.y - 1.5 + sink * 4, s.s, s.a, s.pts, S, 1 - sink);
            foreach (var b in bits.list) drawRock(p, b.x, b.y, b.s, b.a, (List<double[]>)b.data, S, Math.Min(1, b.life / 0.4));
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
