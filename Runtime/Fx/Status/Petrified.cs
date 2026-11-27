// The creeping front, the branching cracks and the burst of the body into chunks, grit and dust are
// adapted from Sprite Fusion's open-source ice freeze and shatter (https://www.spritefusion.com/pixel-art-vfx/ice),
// MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/status/petrified.js@5f7d7600c79fc1497d9702aa7d2f66f9575996c0
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx.Effects
{
    public sealed class Petrified : Effect
    {
        public const string ID = "status/petrified";

        private static readonly Meta META = new Meta
        {
            name = "Petrified",
            desc = "Turned to stone: grey creeps up from the feet behind a crackling edge that spits grit, the statue holds, cracks run through it, and it bursts into tumbling chunks and dust.",
            tags = new[] { "status", "stone", "petrify", "petrified", "debuff", "death", "one-shot" },
            size = new double[] { 120, 74 },
            origin = new double[] { 60, 64 },
            duration = 3.8,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = new[] { "#16141c", "#2a2733", "#433f4d", "#5f5a6a", "#7d7889", "#a29dab", "#cdc8d2", "#f0edf3" }, ["seed"] = 3.0 },
        };

        public override Meta meta => META;

        private static readonly Pose REACH_ = Pose.of("lean", 3, "crouch", 2, "fx", 14, "fy", -29, "bx", -4, "by", -22, "ffx", 8, "fbx", -7, "toeB", true);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(-0.16, READY),
                new Key(0.08, Pose.of("turn", 0.9, "lean", -1, "crouch", 2, "fx", -8, "fy", -24, "bx", 9, "by", -24), "snap"),
                new Key(0.5, REACH_),
                new Key(0.95, REACH_),
                new Key(3.8, REACH_),
            },
            hits = new List<Hit> { new Hit { t = 2.2, stop = 0.08, shake = 0.24, amp = 2 } },
        };

        public override Act act => ACT;

        private const double CREEP = 0.95, CRACK = 1.75, SHATTER = 2.2;

        public override double actorAlpha(double t, Opts o) => t < CREEP ? 1 : 0;

        private static double level(double t) => t >= CREEP ? 1.2 : 1.2 * smooth(0, CREEP, t) + 0.025 * sin((t / CREEP) * TAU * 3);

        private struct StonePx
        {
            public int x, y, c;
            public double up;
        }

        private int[] C;
        private Actor a;
        private ActorShape S;
        private int H, ox, oy;
        private double seed;
        private Rng R;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private List<StonePx> stone;
        private List<List<(double x, double y)>> cracks;
        private double t;
        private bool broke, settled;

        private double front(int mx) => level(t) + 0.06 * tileFbm(mx * 0.4, 0.5, 0, 0, seed, 2);

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            a = o.as_<Actor>("actor");
            S = StatusLib.shape(a);
            H = S.h;
            seed = o.num("seed");
            R = new Rng(seed);
            Func<double, double> floor = _ => 0;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = new[] { C[7], C[6], C[5], C[4] } });
            bits = new Bits(floor);
            lights = new Lights();
            stone = new List<StonePx>(S.body.Count);
            foreach (var (x, y) in S.body)
            {
                double tone = clamp((luma(StatusLib.colorAt(a, x, y)) - 0.06) / 0.78), mottle = tileFbm(x * 0.32, y * 0.32, 0, 0, seed + 5, 2);
                int i = 1 + roundi(tone * 4.6 + mottle * 1.1);
                if (!S.on(x - 1, y) || !S.on(x, y - 1)) i += 1;
                else if (!S.on(x + 1, y) || !S.on(x, y + 1)) i -= 1;
                stone.Add(new StonePx { x = x, y = y, up = 1 - (y + 0.5) / H, c = C[clampi(i, 1, 6)] });
            }
            cracks = new List<List<(double, double)>>();
            ox = roundi(S.w * 0.55);
            oy = roundi(H * 0.42);
            void walk(double x, double y, double ang, double len)
            {
                var pts = new List<(double, double)> { (x, y) };
                for (var s = 0; s < len; s++)
                {
                    ang += R.range(-0.55, 0.55);
                    x += cos(ang) * R.range(1.4, 2.4);
                    y += sin(ang) * R.range(1.4, 2.4);
                    if (!S.on((int)Math.Floor(x), (int)Math.Floor(y))) break;
                    pts.Add((x, y));
                    if (pts.Count > 3 && cracks.Count < 16 && R.chance(0.14)) walk(x, y, ang + R.sign() * R.range(0.6, 1.2), len / 2);
                }
                cracks.Add(pts);
            }
            for (var i = 0; i < 7; i++) walk(ox, oy, (i / 7.0) * TAU + R.range(-0.3, 0.3), 14);
            t = 0; broke = false; settled = false;
        }

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < CREEP)
            {
                double rate = 60 * dt;
                for (var n = 0; n < rate; n++)
                {
                    if (!R.chance(0.5)) continue;
                    var (mx, my) = S.body[R.Int(0, S.body.Count - 1)];
                    if (Math.Abs(1 - (my + 0.5) / H - front(mx)) > 0.04) continue;
                    double x = a.x + mx + 0.5, y = a.y + my;
                    int side = mx < S.w / 2.0 ? -1 : 1;
                    ps.spawn(P.GRIT, x, y, side * R.range(15, 60), -R.range(30, 90), R.range(0.6, 1.1), R.pick(new[] { C[4], C[5], C[6] }), R.chance(0.3) ? 2 : 1);
                    if (R.chance(0.3)) ps.spawn(P.DUST, x + side * 2, y, side * R.range(10, 30), -R.range(4, 14), R.range(0.4, 0.7), C[4], R.range(1.5, 2.6));
                    if (R.chance(0.25)) ps.spawn(P.MOTE, x, y, side * R.range(40, 90), -R.range(20, 70), R.range(0.15, 0.3), C[7], 0.5);
                }
            }
            if (!settled && t >= CREEP)
            {
                settled = true;
                lights.add(0, a.y + H * 0.5, 34, C[6], 0.35, 0.3);
                for (var i = 0; i < 8; i++) ps.spawn(P.DUST, R.range(-8, 8), -R.range(0, 2), R.sign() * R.range(20, 50), -R.range(2, 10), R.range(0.6, 1), C[3], R.range(2, 3.5));
            }
            if (t > CREEP + 0.2 && t < SHATTER && R.chance(1.6 * dt))
            {
                var (mx, my) = S.body[R.Int(0, S.body.Count - 1)];
                if (!S.on(mx, my + 1)) ps.spawn(P.GRIT, a.x + mx + 0.5, a.y + my + 1, R.range(-8, 8), 0, R.range(0.8, 1.2), C[3], 1);
            }
            if (t >= CRACK && t < SHATTER && R.chance(12 * dt))
            {
                var pts = R.pick(cracks);
                var (x, y) = pts[(int)Math.Floor(R.next() * pts.Count)];
                ps.spawn(P.GRIT, a.x + x, a.y + y, R.range(-40, 40), -R.range(30, 80), R.range(0.5, 0.9), R.pick(new[] { C[5], C[6] }), 1);
            }
            if (!broke && t >= SHATTER)
            {
                broke = true;
                lights.add(0, a.y + H * 0.45, 46, C[6], 0.7, 0.5);
                lights.add(0, a.y + H * 0.45, 30, WHITE, 0.7, 0.12);
                double cx = a.x + ox, cy = a.y + oy;
                for (var i = 0; i < 18; i++)
                {
                    var q = stone[R.Int(0, stone.Count - 1)];
                    double x = a.x + q.x + 0.5, y = a.y + q.y + 0.5, dx = x - cx, dy = y - cy, d = hypot(dx, dy);
                    if (d == 0) d = 1;
                    double sp = R.range(35, 110);
                    bits.add(new Bit { kind = B.CHUNK, x = x, y = y, vx = (dx / d) * sp, vy = (dy / d) * sp * 0.6 - R.range(60, 160), g = 1, drag = 0.4, bounce = 0.3, life = R.range(1.1, 1.5), a = R.range(0, TAU), va = R.range(-14, 14), s = R.range(1.3, 2.8), ramp = new[] { C[0], C[2], C[3], C[5], C[6] } });
                }
                foreach (var q in stone)
                {
                    if (rand(q.x, q.y, 9) > 0.22) continue;
                    double x = a.x + q.x + 0.5, y = a.y + q.y + 0.5, dx = x - cx, dy = y - cy, d = hypot(dx, dy);
                    if (d == 0) d = 1;
                    double sp = R.range(40, 130);
                    ps.spawn(P.GRIT, x, y, (dx / d) * sp, (dy / d) * sp * 0.6 - R.range(40, 140), R.range(0.9, 1.4), q.c, R.chance(0.35) ? 2 : 1);
                }
                for (var i = 0; i < 16; i++)
                {
                    double an = -PI / 2 + R.range(-1.4, 1.4), sp = R.range(50, 120);
                    bits.add(new Bit { kind = B.SHARD, x = cx + R.range(-5, 5), y = cy + R.range(-8, 8), vx = cos(an) * sp, vy = sin(an) * sp, g = 0.8, drag = 0.6, bounce = 0.3, life = R.range(0.9, 1.4), a = R.range(0, TAU), va = R.range(-18, 18), s = R.range(1.5, 3), c = R.pick(new[] { C[5], C[6], C[7] }) });
                }
                for (var i = 0; i < 6; i++) ps.spawn(P.STAR, cx + R.range(-12, 12), cy + R.range(-10, 14), R.range(-10, 10), -R.range(5, 20), R.range(0.4, 0.9), C[6], R.range(1, 2.2), R.range(0.05, 0.4));
                for (var i = 0; i < 12; i++)
                {
                    double side = R.sign();
                    ps.spawn(P.SMOKE, side * R.range(0, 8), -R.range(1, 6), side * R.range(20, 60), -R.range(4, 16), R.range(0.9, 1.4), C[4], R.range(2.4, 4), R.range(0, 0.08), 0);
                }
                for (var i = 0; i < 6; i++) ps.spawn(P.SMOKE, R.range(-6, 6), a.y + H * R.range(0.3, 0.8), R.range(-20, 20), -R.range(10, 30), R.range(1, 1.5), C[3], R.range(3, 4.5), R.range(0, 0.1), 0);
            }
            bits.update(dt);
            for (var i = 0; i < bits.list.Count; i++)
            {
                var b = bits.list[i];
                if (b.rest && !b.flag)
                {
                    b.flag = true;
                    ps.spawn(P.DUST, b.x, -0.5, R.range(-20, 20), -R.range(2, 10), R.range(0.3, 0.6), C[3], R.range(1.2, 2.2));
                }
            }
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _, Opts o) => ps.draw(p, "back");

        public override void draw(Painter p, double _, Opts o)
        {
            if (t < SHATTER)
            {
                double sh = t >= CRACK ? round(sin(t * 90) * Math.Min(1, (t - CRACK) / (SHATTER - CRACK)) * 1.2) : 0;
                bool white = t > SHATTER - 0.035;
                int f24 = (int)Math.Floor(t * 24);
                foreach (var q in stone)
                {
                    double f = front(q.x), d = f - q.up;
                    if (d < 0) continue;
                    double x = a.x + q.x + sh, y = a.y + q.y;
                    if (d < 0.035 && t < CREEP) p.px(x, y, rand(q.x, q.y, f24) < 0.5 ? C[7] : C[6]);
                    else if (d < 0.07 && t < CREEP) p.px(x, y, C[5]);
                    else p.px(x, y, white ? WHITE : q.c);
                }
                if (t < CREEP)
                    for (var mx = 0; mx < S.w; mx += 2)
                    {
                        int my = (int)Math.Floor((1 - front(mx)) * H);
                        if (S.on(mx, my)) p.glow(a.x + mx, a.y + my, 5, C[6], 0.18);
                    }
                if (t >= CRACK)
                {
                    double k = clamp((t - CRACK) / 0.3);
                    foreach (var pts in cracks)
                    {
                        int n = (int)Math.Floor(pts.Count * k);
                        for (var i = 0; i < n; i++)
                        {
                            var (x, y) = pts[i];
                            double px = Math.Floor(a.x + x) + sh, py = Math.Floor(a.y + y);
                            bool fresh = i > n - 3;
                            p.px(px, py, fresh ? WHITE : C[0]);
                            if (!fresh) p.px(px, py - 1, C[6]);
                        }
                    }
                    p.glow(a.x + ox, a.y + oy, 12, C[6], 0.25 * k);
                }
            }
            bits.draw(p);
            ps.draw(p, "front");
            lights.draw(p);
        }

        private static int clampi(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
