// The flames that cool into smoke, the embers and the smouldering glow are adapted from Sprite Fusion's
// open-source fire (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/spawn/dissolve-burn.js@22b57740bdec7b747ad75baf7ab3c24e16154739
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.SpawnLib;

namespace PixelFx.Effects
{
    public sealed class DissolveBurn : Effect
    {
        public const string ID = "spawn/dissolve-burn";

        private static readonly Meta META = new Meta
        {
            name = "Dissolve burn",
            desc = "An ember seam lights at the feet and climbs the body: above it the body scorches and smoulders, at it flames lick up, below it there's only falling ash, embers and smoke.",
            tags = new[] { "spawn", "death", "burn", "fire", "ash", "dissolve", "embers", "one-shot" },
            size = new double[] { 96, 112 },
            origin = new double[] { 48, 100 },
            duration = 3.6,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#2a0e08", "#5a1a0c", "#a8320f", "#e8601a", "#ff9a2e", "#ffd25a", "#fff3c0", "#ffffff" },
                ["ash"] = new[] { "#2a2428", "#4a4248", "#6e6670" },
                ["seed"] = 16.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose WRITHE = Pose.of("turn", 1, "crouch", 2, "fx", -13, "fy", -35, "bx", 13, "by", -26, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(-0.16, READY),
                new Key(0.4, Pose.of("turn", 1, "crouch", 2, "fx", -9, "fy", -22, "bx", 10, "by", -22, "ffx", -3, "fbx", 4)),
                new Key(0.8, WRITHE),
                new Key(1.2, WRITHE.with(Pose.of("lean", 2, "fy", -26, "by", -36))),
                new Key(1.6, WRITHE.with(Pose.of("lean", -2, "fy", -36, "by", -26))),
                new Key(2.1, WRITHE.with(Pose.of("crouch", 5, "lean", 2, "fx", -8, "fy", -38, "bx", 9, "by", -38))),
                new Key(3.6, WRITHE.with(Pose.of("crouch", 6, "lean", 2, "fx", -8, "fy", -36, "bx", 9, "by", -36))),
            },
        };

        public override Act act => ACT;

        private const double IGNITE = 0.15, BURN = 1.9;
        private static readonly int[] CHAR = { hex("#100908"), hex("#22130e"), hex("#3a2016") };
        private static readonly (double lw, double lh, int ci)[] TONGUE_LAYERS = { (1, 1, 3), (0.7, 0.8, 4), (0.45, 0.6, 5), (0.25, 0.35, 6) };

        public override double actorAlpha(double t, Opts o) => 0;

        private sealed class Tongue
        {
            public double x, h;
            public int s;
        }

        private int[] C, A;
        private Rng R;
        private SpawnBody body;
        private double H, t;
        private Particles ps;
        private Lights lights;
        private List<Tongue> tongues;

        private static double front(double t) => -0.04 + 1.1 * ease.inOutSine(clamp((t - IGNITE) / BURN));
        private double left(double a, double b) => Math.Max(0.05, Math.Min(R.range(a, b), META.duration - 0.1 - t));

        private void tongue(Painter p, double x, double y, double h, int n)
        {
            foreach (var (lw, lh, ci) in TONGUE_LAYERS)
            {
                int c = C[ci];
                double Hh = h * lh;
                for (var r = 0; r <= Hh; r++)
                {
                    double u = r / Math.Max(1, Hh), half = 1.8 * lw * pow(1 - u, 0.9) + noise(t * 9 + r * 0.5, n) * 0.4;
                    double cxr = x + noise(t * 4 + r * 0.25, n + 7) * u * 1.6;
                    if (half < 0.3) continue;
                    int x1 = roundi(cxr + half), yy = roundi(y - r);
                    for (var px = roundi(cxr - half); px <= x1; px++) p.px(px, yy, c);
                }
            }
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            A = fit(o.colors("ash"), 3);
            R = new Rng(o.num("seed", 16));
            body = bodyOf(o.as_<Actor>("actor"), C);
            H = body.h;
            foreach (var b in body.list)
            {
                b.key = (body.h - 1 - b.my) / H + 0.08 * (rand(b.mx, b.my, 3) - 0.5) + 0.06 * noise(b.mx * 0.35, 4) - (b.edge ? 0.02 : 0);
                b.gone = false;
            }
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { C[6], C[5], C[4], C[3] } });
            lights = new Lights();
            tongues = new List<Tongue>(6);
            for (var i = 0; i < 6; i++) tongues.Add(new Tongue { x = -9 + i * 3.6 + rand(i, 1) * 1.5, h = 6 + rand(i, 2) * 6, s = i * 13 });
            t = 0;
        }

        public override void update(double dt, Opts o)
        {
            double prevT = t;
            t += dt;
            double f = front(t);
            foreach (var b in body.list)
            {
                if (b.gone || b.key >= f) continue;
                b.gone = true;
                double r = R.next();
                if (r < 0.2)
                {
                    if (b.y > -7) ps.spawn(P.GRIT, b.x, b.y, R.range(-12, 12), R.range(-20, 0), left(0.6, 1.2), R.pick(A), 1);
                    else ps.spawn(P.FLAKE, b.x, b.y, R.range(-10, 10), R.range(-8, 4), left(0.5, Math.Min(1.5, -b.y / 18)), R.pick(A), R.chance(0.2) ? 1.4 : 1);
                }
                else if (r < 0.32) ps.spawn(P.EMBER, b.x, b.y, R.range(-12, 12), -R.range(15, 45), left(0.6, 1.4), C[5], R.range(1, 1.6));
                else if (r < 0.46) ps.spawn(P.FIRE, b.x, b.y, R.range(-6, 6), -R.range(14, 30), R.range(0.2, 0.42), 0, R.range(1.2, 2.2), 0, R.chance(0.5) ? PF.SMOKES : 0);
                else if (r < 0.5) ps.spawn(P.SMOKE, b.x, b.y - 2, R.range(-5, 5), -R.range(14, 26), left(1.2, 2), mix(A[1], C[1], 0.3), R.range(2, 3.4));
            }
            if (t >= IGNITE && prevT < IGNITE)
            {
                lights.add(0, -4, 34, C[4], 0.8, 0.4);
                for (var i = 0; i < 10; i++) ps.spawn(P.SPARK, R.range(-8, 8), -1, R.range(-80, 80), -R.range(40, 150), R.range(0.2, 0.5));
            }
            if (f > 0 && f < 1.02)
            {
                double fy = body.y + (1 - clamp(f)) * H;
                if (R.chance(0.34)) ps.spawn(P.SMOKE, R.range(-7, 7), fy - 5, R.range(-6, 6), -R.range(16, 30), left(1.4, 2.4), mix(A[1], C[3], 0.35), R.range(2.6, 4.2));
                if (R.chance(0.5)) ps.spawn(P.FIRE, R.range(-9, 9), fy, R.range(-6, 6), -R.range(18, 34), R.range(0.18, 0.36), 0, R.range(1.2, 2.4), 0, R.chance(0.35) ? PF.SMOKES : 0);
                if (R.chance(0.15)) ps.spawn(P.EMBER, R.range(-9, 9), fy, R.range(-15, 15), -R.range(30, 70), left(0.8, 1.6), C[5], 1.4);
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            double k = smooth(0, IGNITE + 0.2, t) * (1 - smooth(IGNITE + BURN * 0.6, IGNITE + BURN + 0.4, t));
            if (k > 0) p.glow(0, -1, 30, C[4], 0.3 * k);
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            double f = front(t), fr = Math.Floor(t * 30);
            foreach (var b in body.list)
            {
                if (b.gone) continue;
                double d = b.key - f;
                int c;
                if (d < 0.025) c = rand(b.mx, b.my, fr) < 0.35 ? WHITE : C[6];
                else if (d < 0.05) c = rand(b.mx, b.my, fr + 7) < 0.5 ? C[5] : C[4];
                else if (d < 0.11) c = rand(b.mx, b.my, 13) < 0.15 && rand(b.mx, fr, 2) < 0.6 ? C[3] : CHAR[d < 0.075 ? 0 : 1];
                else if (d < 0.16) c = mix(b.c, CHAR[2], 0.6);
                else if (d < 0.26) c = mix(b.c, C[2], 0.18);
                else c = b.c;
                p.px(b.x, b.y, c);
            }
            if (f > -0.02 && f < 1.05)
            {
                double fy = body.y + (1 - clamp(f)) * H, k = 1 - smooth(0.95, 1.05, f);
                foreach (var g in tongues)
                {
                    int row = roundi(fy - body.y), mx = roundi(g.x - body.x);
                    if (!body.on(mx, Math.Min((int)H - 1, Math.Max(0, row)))) continue;
                    double h = g.h * k * (0.6 + 0.6 * (noise(t * 2.6 + g.s, g.s) * 0.5 + 0.5)) * smooth(-0.02, 0.06, f);
                    if (h >= 1) tongue(p, g.x, fy + 1, h, g.s);
                }
                double fl = 0.85 + 0.15 * noise(t * 11, 9);
                p.glowLine(-11, fy, 11, fy, 9, C[4], 0.45 * k);
                p.glow(0, fy - 6, 56, C[4], 0.38 * k * fl);
                p.glow(0, fy - 2, 18, C[5], 0.28 * k * fl);
            }
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
