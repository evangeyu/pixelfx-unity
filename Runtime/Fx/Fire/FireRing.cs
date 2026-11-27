// The flame-puff, smoke and spark recipe and the floor ring are adapted from Sprite Fusion's open-source explosion
// (https://www.spritefusion.com/pixel-art-vfx/explosion), and the tongue from its fire
// (https://www.spritefusion.com/pixel-art-vfx/fire), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/fire/fire-ring.js@94591eab6f9e00c1b3bcfc5cf23bb6af0574d6f9
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.FireLib;

namespace PixelFx.Effects
{
    public sealed class FireRing : Effect
    {
        public const string ID = "fire/fire-ring";

        private static readonly Meta META = new Meta
        {
            name = "Fire ring",
            desc = "A white flash at the feet, then flames race outward along the floor in a ring, flaring as the front passes and burning down behind it over a smouldering scorch.",
            tags = new[] { "fire", "ring", "nova", "aoe", "spell", "ground", "one-shot" },
            size = new double[] { 224, 128 },
            origin = new double[] { 112, 92 },
            duration = 3.9,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#4a1712", "#8a1f17", "#c9281f", "#f2561d", "#ff8a2a", "#ffc23d", "#ffe26b", "#fff3a6", "#ffffff" },
                ["reach"] = 92.0,
                ["seed"] = 6.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose HIGH = Pose.of("turn", 1.15, "crouch", 0, "fx", -7, "fy", -44, "bx", 8, "by", -44, "ffx", -5, "fbx", 6);
        private static readonly Pose SLAM = Pose.of("turn", 1.15, "crouch", 8, "lean", 3, "fx", -9, "fy", -8, "bx", 11, "by", -8, "ffx", -8, "fbx", 9);
        private static readonly Pose EASE = Pose.of("turn", 1, "crouch", 2, "fx", -8, "fy", -17, "bx", 9, "by", -17, "ffx", -4, "fbx", 5);
        private static readonly Act ACT = new Act
        {
            target = new TargetSpec { x = 70 },
            poses = new List<Key>
            {
                new Key(-0.32, READY),
                new Key(0.02, HIGH),
                new Key(0.27, HIGH.with(Pose.of("y", -1))),
                new Key(0.32, SLAM, "snap"),
                new Key(0.85, SLAM.with(Pose.of("crouch", 7))),
                new Key(1.5, EASE),
                new Key(2.4, READY),
                new Key(3.9, READY),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.32, stop = 0.1, shake = 0.28, amp = 3, target = false },
                new Hit { t = 0.6, push = 1.2, straw = 10, y = -8, skin = "char" },
                new Hit { t = 3.5, push = 0, straw = 0, flash = 0, skin = null, clearSkin = true },
            },
            dust = new List<Dust> { new Dust { t = 0.32, x = 10, n = 6, dir = 1 }, new Dust { t = 0.32, x = -10, n = 6, dir = -1 } },
        };

        public override Act act => ACT;

        private const double SY = 0.2, CHARGE = 0.32, SPREAD = 0.75;
        private static readonly int SOOT = hex("#0d0a12"), SOOT2 = hex("#17121d"), WARM = rgb(255, 176, 96);
        // the dying flames: deep orange and red, no white heart
        private static readonly double[][] EMBER_LAYERS = { new[] { 1, 1, 7.0 }, new[] { 0.7, 0.8, 6 }, new[] { 0.4, 0.55, 5 } };

        private sealed class Site
        {
            public double x, y, t0, life, h, w, n;
            public bool back;
        }

        private int[] H;
        private double REACH, S;
        private Rng R;
        private Particles ps;
        private Lights lights;
        private int GLOW;
        private List<Site> sites;
        private double t;
        private bool burst;

        private double front(double tt) => REACH * ease.outCubic(clamp((tt - CHARGE) / SPREAD));
        private double reachedAt(double d) => CHARGE + SPREAD * (1 - cbrt(1 - Math.Min(1, d / REACH)));

        public override void create(Opts o)
        {
            var F = fit(o.colors("palette"), 9);
            H = hotFirst(F);
            REACH = o.num("reach");
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            S = o.num("seed") * 7;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { H[1], H[2], H[4], H[5] } });
            lights = new Lights();
            GLOW = mix(mix(H[3], H[4], 0.5), WHITE, 0.25);
            // the flames: rings of tongues on the floor, each lit as the front reaches it, flaring then burning down
            sites = new List<Site>();
            for (double r = 10; r <= REACH; r += 9)
            {
                var per = TAU * Math.Sqrt((r * r + pow(r * SY, 2)) / 2);
                var n = Math.Max(5, round(per / 8.5));
                for (double k = 0; k < n; k++)
                {
                    var a = ((k + R.range(0.15, 0.85)) / n) * TAU;
                    var rr = r + R.range(-3, 3);
                    var q = Math.Min(1, rr / REACH);
                    // near the middle they flash and go out as the front passes; the rim, where it stops, burns on and down
                    sites.Add(new Site { x = cos(a) * rr, y = sin(a) * rr * SY, back = sin(a) < 0, t0 = reachedAt(rr) + R.range(0, 0.04), life = (0.3 + 1.0 * q * q) * R.range(0.85, 1.2), h = R.range(9, 15) * (0.6 + 0.55 * q), w = R.range(1.8, 2.7) * (0.75 + 0.3 * q), n = R.Int(0, 1e5) });
                }
            }
            sort(sites, (a, b) => a.y - b.y);
            t = 0;
            burst = false;
        }

        private void flames(Painter p, bool back)
        {
            FrameNoise NZ = (rate, seed, off) => noise(t * rate + off, seed);
            foreach (var s in sites)
            {
                if (s.back != back) continue;
                var age = t - s.t0;
                if (age < 0 || age > s.life) continue;
                double u = age / s.life, rise = ease.outBack(clamp(age / 0.08), 2), fade = 1 - pow(Math.Max(0, (u - 0.1) / 0.9), 1.3);
                var h = s.h * rise * fade * (0.85 + 0.15 * noise(t * 3.3, s.n)) * (1 + 0.5 * Math.Max(0, noise(t * 2.6, s.n + 70) - 0.55));
                if (h < 1) continue;
                // fresh flames white-hot, then cooling as they burn down; the far ones a step dimmer
                var L = u < 0.3 ? (back ? BACK_LAYERS : LAYERS) : u < 0.65 ? BACK_LAYERS : EMBER_LAYERS;
                flameTongue(p, s.x, s.y, h, s.w * (0.6 + 0.4 * fade), NZ(2.2, s.n + 40) * 1.5 - s.x * 0.02, NZ, s.n, H, L);
            }
        }

        // the scorch: a translucent stain of soot where the fire has crossed, sparse embers cooling in it
        private void scorch(Painter p)
        {
            double fr = front(t), end = 1 - smooth(META.duration - 1.2, META.duration - 0.15, t);
            if (fr < 1 || end <= 0) return;
            for (var y = Math.Floor(-fr * SY); y <= Math.Ceiling(fr * SY); y++)
                for (var x = Math.Floor(-fr); x <= Math.Ceiling(fr); x++)
                {
                    var d = hypot(x + 0.5, (y + 0.5) / SY);
                    if (d > fr) continue;
                    double since = t - reachedAt(d), h = rand(x, y, S), hot = 1 - since / (1.2 + h * 0.9);
                    if (hot > 0 && h < 0.03 + 0.06 * hot)
                    {
                        p.px(x, y, hot > 0.7 ? H[3] : hot > 0.45 ? H[4] : hot > 0.2 ? H[5] : H[6]);
                        p.light(x, y, H[4], 0.3 * hot);
                        continue;
                    }
                    p.blend(x, y, h < 0.5 ? SOOT : SOOT2, Math.Min(1, since * 3) * (0.55 - (d / REACH) * 0.25) * end);
                }
        }

        private void ring(Painter p, bool back)
        {
            var k = (t - CHARGE) / (SPREAD + 0.1);
            if (k < 0 || k >= 1) return;
            band(p, 0, 0, front(t) + 1.5, SY, Math.Max(1.5, 6 * (1 - k)), k < 0.75 ? 1 : (1 - k) / 0.25, new[] { H[6], H[4], H[2], H[1] }, g => (sin(g) < 0) == back, k < 0.12);
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            // the charge: streaks of fire spiral in to the feet, heat building there
            if (t < CHARGE - 0.05 && R.chance(0.9 * dt * 60))
            {
                double a = R.range(0, TAU), d = R.range(26, 54), T = R.range(0.18, 0.26), v = (d * 3) / (exp(3 * T) - 1);
                double x = cos(a) * d, y = Math.Min(-2, -6 + sin(a) * d * 0.45), l = orOne(hypot(x, y + 4));
                ps.spawn(P.STREAK, x, y, (-x / l) * v, ((-4 - y) / l) * v, T, R.chance(0.5) ? H[2] : H[3]);
            }
            if (t < CHARGE && R.chance(0.5 * dt * 60 * (t / CHARGE))) ps.spawn(P.FIRE, R.range(-4, 4), -1, R.range(-8, 8), -R.range(20, 40), R.range(0.12, 0.24), 0, R.range(1, 2.2));
            if (!burst && t >= CHARGE)
            {
                burst = true;
                lights.add(0, -18, 64, WARM, 0.85, 0.5);
                lights.add(0, -6, 30, WHITE, 0.8, 0.08);
                for (var i = 0; i < 40; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(80, 220);
                    ps.spawn(P.SPARK, cos(a) * 3, -2, cos(a) * sp, sin(a) * sp * 0.4 - R.range(40, 120), R.range(0.2, 0.5));
                }
            }
            // fire shed off the burning ring: puffs that rise and some cool into smoke, and embers
            if (t > CHARGE && t < CHARGE + SPREAD + 1.2)
                for (var i = 0; i < 3; i++)
                {
                    if (!R.chance(0.75 * dt * 60)) continue;
                    var s = R.pick(sites);
                    var age = t - s.t0;
                    if (age < 0 || age > s.life * 0.7) continue;
                    ps.spawn(P.FIRE, s.x + R.range(-1, 1), s.y - s.h * 0.6, R.range(-5, 5), -R.range(20, 40), R.range(0.2, 0.4), 0, R.range(1.2, 2.4), 0, R.chance(0.5) ? PF.SMOKES | (s.back ? PF.BACK : 0) : s.back ? PF.BACK : 0);
                    if (R.chance(0.12)) ps.spawn(P.EMBER, s.x, s.y - s.h * 0.5, R.range(-15, 15), -R.range(30, 70), R.range(0.6, 1.3), H[3], 1, 0, s.back ? PF.BACK : 0);
                }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            scorch(p);
            ring(p, true);
            flames(p, true);
            simDraw(p, ps, H, "back");
            // light on the floor running with the front
            double fr = front(t), k = t < CHARGE ? 0 : 1 - smooth(CHARGE + SPREAD, CHARGE + SPREAD + 1.4, t);
            if (k > 0)
                for (var i = 0; i < 16; i++) p.glow(cos((i / 16.0) * TAU) * fr, sin((i / 16.0) * TAU) * fr * SY - 3, 16, GLOW, 0.2 * k);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            ring(p, false);
            flames(p, false);
            simDraw(p, ps, H, "front");
            // the charge glowing at the feet, then the white flash as it goes
            if (t < CHARGE) p.glow(0, -3, 8 + 22 * (t / CHARGE), GLOW, 0.6 * (t / CHARGE));
            if (t >= CHARGE && t < CHARGE + 0.1)
            {
                var kf = 1 - (t - CHARGE) / 0.1;
                p.ellipse(0, -1, 14 * (0.6 + 0.4 * kf), 4, H[2]);
                p.ellipse(0, -1, 9 * (0.6 + 0.4 * kf), 2.6, kf > 0.5 ? WHITE : H[1]);
            }
            var k = smooth(CHARGE - 0.05, CHARGE, t) * (1 - smooth(CHARGE + SPREAD * 0.5, CHARGE + SPREAD + 1.2, t));
            if (k > 0) p.glow(0, -6, 92, GLOW, 0.3 * k);
            lights.draw(p);
        }
    }
}
