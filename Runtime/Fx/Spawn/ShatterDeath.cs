// The faceted ice shell, the cracks, and the shards, mist and glints of the burst are adapted from Sprite
// Fusion's open-source ice (https://www.spritefusion.com/pixel-art-vfx/ice), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/spawn/shatter-death.js@60097322821f0d07804f2e0a9d2a2f26d7e72a04
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.SpawnLib;

namespace PixelFx.Effects
{
    public sealed class ShatterDeath : Effect
    {
        public const string ID = "spawn/shatter-death";

        private static readonly Meta META = new Meta
        {
            name = "Shatter death",
            desc = "Frost races up the body and seals it in faceted ice, a glint sweeps it, cracks spread from the chest, then it bursts into its own facets that tumble, bounce and melt.",
            tags = new[] { "spawn", "death", "ice", "freeze", "shatter", "shards", "one-shot" },
            size = new double[] { 172, 96 },
            origin = new double[] { 84, 84 },
            duration = 3.3,
            loop = false,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts
            {
                ["palette"] = new[] { "#0e1636", "#1a2f66", "#2557a3", "#3488d6", "#5fc0f0", "#a2e6ff", "#dcf8ff", "#ffffff" },
                ["seed"] = 14.0,
            },
        };

        public override Meta meta => META;

        private static readonly Pose FEAR = Pose.of("turn", 0.9, "lean", -2, "crouch", 2, "fx", -9, "fy", -31, "bx", 9, "by", -31, "ffx", -3, "fbx", 4);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(-0.2, READY),
                new Key(0.08, FEAR, "snap"),
                new Key(0.3, FEAR.with(Pose.of("lean", -3, "fy", -34))),
                new Key(0.5, FEAR),
                new Key(3.3, FEAR),
            },
            hits = new List<Hit>
            {
                new Hit { t = 0.5, stop = 0.02, shake = 0.06, amp = 1 },
                new Hit { t = 1.4, stop = 0.09, shake = 0.26, amp = 3 },
            },
        };

        public override Act act => ACT;

        private const double LOCK = 0.5, CRACK = 1.05, BURST = 1.4;

        public override double actorAlpha(double t, Opts o) => t < BURST ? 1 : 0;

        private sealed class Spike
        {
            public double x, @base, h, w, lean, at;
        }

        private sealed class IcePiece
        {
            public int id, n;
            public double x, y, vx, vy, a, va, r, life, max;
            public bool rest;
            public Dictionary<(int, int), int> map;
        }

        private sealed class RimeSpot
        {
            public double x, w, t0;
        }

        private int[] C;
        private Rng R;
        private SpawnBody body;
        private int W, H, IX, IY;
        private double X0, Y0, t;
        private short[] ice;
        private int[] col, glass;
        private byte[] solid;
        private List<Spike> spikes;
        private List<List<(double x, double y)>> cracks;
        private Particles ps;
        private Bits bits;
        private Lights lights;
        private List<IcePiece> pieces;
        private List<RimeSpot> rime;
        private bool locked, cracked, burst;

        private bool at(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && ice[y * W + x] >= 0;
        private static double level(double t) => 0; // unused helper replaced below with instance H

        private void shatter()
        {
            var cells = new Dictionary<int, List<(int x, int y, int c)>>();
            for (var y = 0; y < H; y++)
                for (var x = 0; x < W; x++)
                {
                    int k = ice[y * W + x];
                    if (k < 0) continue;
                    if (!cells.TryGetValue(k, out var list)) cells[k] = list = new List<(int, int, int)>();
                    int i = y * W + x;
                    list.Add((x, y, solid[i] != 0 ? col[i] : mix(col[i], glass[i], 0.3)));
                }
            foreach (var px in cells.Values)
            {
                double cx = 0, cy = 0;
                foreach (var (x, y, _) in px) { cx += x + 0.5; cy += y + 0.5; }
                cx /= px.Count; cy /= px.Count;
                var map = new Dictionary<(int, int), int>();
                double r = 0;
                foreach (var (x, y, c) in px)
                {
                    r = Math.Max(r, hypot(x + 0.5 - cx, y + 0.5 - cy));
                    map[(roundi(x + 0.5 - cx), roundi(y + 0.5 - cy))] = c;
                }
                r += 1;
                double dx = cx - IX, dy = cy - IY, d = orOne(hypot(dx, dy)), sp = R.range(55, 115), life = R.range(1.3, 1.85);
                pieces.Add(new IcePiece
                {
                    id = pieces.Count + 1,
                    x = X0 + cx,
                    y = Y0 + cy,
                    vx = (dx / d) * sp + R.range(-18, 18),
                    vy = (dy / d) * sp * 0.6 - R.range(110, 220),
                    a = 0,
                    va = R.range(-9, 9),
                    r = r,
                    map = map,
                    life = life,
                    max = life,
                    n = px.Count,
                });
            }
            for (var i = 0; i < 64; i++)
            {
                double a = -PI / 2 + R.range(-1.45, 1.45), sp = R.range(60, 180);
                bits.add(new Bit { kind = B.SHARD, x = X0 + IX + R.range(-6, 6), y = Y0 + IY + R.range(-8, 8), vx = cos(a) * sp, vy = sin(a) * sp, g = 0.85, drag = 0.6, bounce = 0.3, life = R.range(0.9, 1.6), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1.5, 3.2), c = R.pick(new[] { C[7], C[6], C[5] }) });
            }
            for (var i = 0; i < 14; i++) ps.spawn(P.VAPOUR, R.range(-10, 10), -R.range(1, 20), R.sign() * R.range(20, 80), -R.range(4, 20), R.range(0.6, 1.1), R.chance(0.5) ? C[6] : C[5], R.range(2.5, 4.5));
            for (var i = 0; i < 16; i++) ps.spawn(P.STAR, R.range(-16, 16), -R.range(4, 38), R.range(-40, 40), -R.range(10, 60), R.range(0.4, 1), R.pick(new[] { WHITE, C[6] }), R.range(1, 2.4));
            lights.add(0, Y0 + IY, 46, WHITE, 0.75, 0.14);
            lights.add(0, Y0 + IY, 70, C[4], 0.6, 0.5);
        }

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 8);
            R = new Rng(o.num("seed", 14));
            body = bodyOf(o.as_<Actor>("actor"), C);
            W = body.w + 2; H = body.h + 1; X0 = body.x - 1; Y0 = body.y - 1;
            ice = new short[W * H];
            Array.Fill(ice, (short)-1);
            col = new int[W * H];
            glass = new int[W * H];
            solid = new byte[W * H];
            bool inBody(int mx, int my) => body.on(mx, my);
            for (var y = 0; y < H; y++)
                for (var x = 0; x < W; x++)
                {
                    int mx = x - 1, my = y - 1;
                    if (inBody(mx, my) || (my < body.h - 1 && (inBody(mx - 1, my) || inBody(mx + 1, my) || inBody(mx, my - 1) || inBody(mx, my + 1)))) ice[y * W + x] = 0;
                }
            var seeds = new List<(double sx, double sy)>(22);
            for (var i = 0; i < 22; i++)
            {
                double x, y;
                int tries = 0;
                do { x = R.range(0, W); y = R.range(0, H); }
                while (ice[(int)Math.Floor(y) * W + (int)Math.Floor(x)] < 0 && ++tries < 40);
                seeds.Add((x, y));
            }
            for (var y = 0; y < H; y++)
                for (var x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (ice[i] < 0) continue;
                    double d1 = 1e9, d2 = 1e9;
                    int k = 0;
                    for (var j = 0; j < seeds.Count; j++)
                    {
                        var (sx0, sy0) = seeds[j];
                        double d = hypot(x + 0.5 - sx0, (y + 0.5 - sy0) * 0.85);
                        if (d < d1) { d2 = d1; d1 = d; k = j; }
                        else if (d < d2) d2 = d;
                    }
                    ice[i] = (short)k;
                    var (sx, sy) = seeds[k];
                    double lit = clamp(0.55 + 0.35 * (rand(k, 41) - 0.5) - 0.5 * ((sx - W / 2.0) / W) - 0.55 * ((sy - H / 2.0) / H));
                    int? own = body.cell(x - 1, y - 1)?.c;
                    bool hasOwn = own.HasValue;
                    col[i] = hasOwn ? mix(own.Value, C[4], 0.36) : C[3];
                    glass[i] = C[3 + Math.Min(2, (int)Math.Floor(lit * 3))];
                    int sc = 0;
                    if (d2 - d1 < 0.42 && !hasOwn) sc = lit > 0.5 ? C[6] : C[5];
                    else if (d2 - d1 < 0.42) col[i] = mix(col[i], C[6], 0.45);
                    if (!at(x - 1, y) || !at(x, y - 1)) sc = C[6];
                    if (!at(x + 1, y) || (!at(x, y + 1) && y < H - 1)) sc = C[3];
                    if (sc != 0) { col[i] = sc; solid[i] = 1; }
                }
            spikes = new List<Spike>();
            for (var i = 0; i < 7; i++)
            {
                int x = R.Int(1, W - 2), y0 = R.Int(2, H - 3), y = y0;
                while (y > 0 && at(x, y - 1)) y--;
                if (at(x, y)) spikes.Add(new Spike { x = X0 + x + 0.5, @base = Y0 + y + 1, h = R.range(3, 6), w = R.range(2.5, 3.5), lean = R.range(-2.5, 2.5), at = LOCK + R.range(-0.02, 0.08) });
            }
            foreach (var sd in new[] { -1, 1 })
                for (var i = 0; i < 2; i++)
                {
                    double h = i != 0 ? R.range(5, 7) : R.range(8, 11);
                    spikes.Add(new Spike { x = sd * (i != 0 ? R.range(11, 13) : R.range(7, 9)), @base = 0, h = h, w = i != 0 ? 3.5 : 4.5, lean = sd * h * R.range(0.25, 0.45), at = R.range(0.08, 0.2) });
                }
            IX = roundi(W * 0.48); IY = roundi(H * 0.42);
            cracks = new List<List<(double, double)>>();
            void walk(double x, double y, double a, double len)
            {
                var pts = new List<(double, double)> { (x, y) };
                for (var s = 0; s < len; s++)
                {
                    a += R.range(-0.5, 0.5);
                    x += cos(a) * R.range(1.4, 2.4);
                    y += sin(a) * R.range(1.4, 2.4);
                    if (!at((int)Math.Floor(x), (int)Math.Floor(y))) break;
                    pts.Add((x, y));
                    if (pts.Count > 3 && cracks.Count < 18 && R.chance(0.15)) walk(x, y, a + R.sign() * R.range(0.6, 1.1), len / 2);
                }
                cracks.Add(pts);
            }
            for (var i = 0; i < 7; i++) walk(IX, IY, (i / 7.0) * TAU + R.range(-0.3, 0.3), 20);
            ps = new Particles(new ParticlesOpts { rng = R, ground = _ => 0, sparks = new[] { WHITE, C[6], C[5], C[4] }, haze = C[5] });
            bits = new Bits(_ => 0);
            lights = new Lights();
            pieces = new List<IcePiece>();
            rime = new List<RimeSpot>();
            t = 0; locked = false; cracked = false; burst = false;
        }

        private double levelAt(double t) => H * (1 - ease.outCubic(clamp(t / LOCK)));

        public override void update(double dt, Opts o)
        {
            t += dt;
            if (t < LOCK)
            {
                double y = Y0 + levelAt(t);
                if (R.chance(0.7)) ps.spawn(P.STAR, R.range(-10, 10), y, R.range(-12, 12), -R.range(0, 18), R.range(0.25, 0.5), R.chance(0.5) ? WHITE : C[6], R.range(0.8, 1.8));
                if (R.chance(0.25)) ps.spawn(P.VAPOUR, R.range(-8, 8), -1, R.sign() * R.range(15, 50), -R.range(2, 10), R.range(0.6, 1), C[6], R.range(2, 3.5));
            }
            if (!locked && t >= LOCK)
            {
                locked = true;
                lights.add(0, -20, 54, C[4], 0.6, 0.3);
                for (var i = 0; i < 6; i++) ps.spawn(P.STAR, R.range(-12, 12), -R.range(4, 36), 0, -4, R.range(0.35, 0.7), R.pick(new[] { WHITE, C[6] }), R.range(1.2, 2.4));
            }
            if (locked && t < CRACK && R.chance(0.08)) ps.spawn(P.STAR, R.range(-11, 11), -R.range(2, 36), 0, -3, R.range(0.3, 0.6), R.pick(new[] { WHITE, C[6] }), R.range(0.8, 2));
            if (!cracked && t >= CRACK)
            {
                cracked = true;
                for (var i = 0; i < 5; i++)
                {
                    double a = R.range(0, TAU), sp = R.range(60, 150);
                    bits.add(new Bit { kind = B.SHARD, x = X0 + IX, y = Y0 + IY, vx = cos(a) * sp, vy = sin(a) * sp - 60, g = 0.8, drag = 0.6, bounce = 0.3, life = R.range(0.5, 0.9), a = R.range(0, TAU), va = R.range(-20, 20), s = R.range(1, 2), c = C[6] });
                }
                lights.add(0, Y0 + IY, 24, WHITE, 0.7, 0.1);
            }
            if (!burst && t >= BURST) { burst = true; shatter(); }
            for (var i = pieces.Count - 1; i >= 0; i--)
            {
                var q = pieces[i];
                if ((q.life -= dt) <= 0) { pieces.RemoveAt(i); continue; }
                if (q.rest)
                {
                    if (t < META.duration - 0.9 && R.chance(0.02)) ps.spawn(P.VAPOUR, q.x, q.y - 1, R.range(-4, 4), -R.range(4, 10), R.range(0.5, 0.8), C[5], R.range(1.5, 2.5));
                    continue;
                }
                q.vy += 900 * dt;
                q.vx -= q.vx * 0.5 * dt;
                q.x += q.vx * dt;
                q.y += q.vy * dt;
                q.a += q.va * dt;
                double g = -q.r * 0.55;
                if (q.y > g && q.vy > 0)
                {
                    q.y = g;
                    if (q.vy > 90)
                    {
                        rime.Add(new RimeSpot { x = q.x, w = 2 + q.r * 0.6, t0 = t });
                        q.vy *= -0.32;
                        q.vx *= 0.65;
                        q.va = q.va * 0.5 + R.range(-4, 4);
                        if (q.n > 8) ps.spawn(P.STAR, q.x, q.y, 0, -6, 0.3, WHITE, 1.2);
                        for (var j = 0; j < 2; j++) ps.spawn(P.DUST, q.x + R.range(-2, 2), -0.5, R.sign() * R.range(10, 30), -R.range(2, 8), R.range(0.3, 0.5), C[5], R.range(1.2, 2));
                    }
                    else if (Math.Abs(q.vx) > 12) { q.vy = 0; q.vx *= 0.9; q.va *= 0.85; }
                    else { q.rest = true; q.vx = q.vy = 0; }
                }
            }
            bits.update(dt);
            ps.update(dt);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double _t, Opts o)
        {
            double k = smooth(0.1, LOCK, t) * (1 - smooth(BURST + 0.6, BURST + 1.6, t)), reach = 6 + 12 * smooth(0, LOCK + 0.3, t);
            if (k > 0)
            {
                for (var x = (int)Math.Floor(-reach); x <= Math.Ceiling(reach); x++)
                {
                    double h = rand(x, 17), e = 1 - Math.Abs(x) / (reach + 1);
                    p.dot(x, 0, h < 0.3 ? WHITE : C[6], k * Math.Min(1, e * 2));
                    if (h < 0.5) p.dot(x, 1, C[5], k * e);
                    if (h < 0.35 && e > 0.3) p.dot(x, -1, C[6], k * e);
                }
                p.glow(0, -2, 26, C[4], 0.25 * k);
            }
            foreach (var r in rime)
            {
                double a = clamp((t - r.t0) / 0.08) * (1 - smooth(META.duration - 1, META.duration - 0.15, t));
                for (var x = (int)Math.Floor(r.x - r.w); x <= r.x + r.w; x++)
                {
                    double h = rand(x, 23);
                    if (h < 0.7) p.dot(x, 0, h < 0.25 ? WHITE : C[6], a);
                    if (h < 0.3) p.dot(x, 1, C[5], a * 0.7);
                }
            }
            ps.draw(p, "back");
        }

        public override void draw(Painter p, double _t, Opts o)
        {
            if (!burst)
            {
                double lv = levelAt(t), shake = t > CRACK && t < BURST ? (((int)Math.Floor(t * 50)) % 2 != 0 ? 1 : -1) * (t > BURST - 0.15 ? 1 : 0.5) : 0;
                double glint = t > LOCK ? ((t - LOCK) * 0.9) % 1.6 : -1;
                for (var y = 0; y < H; y++)
                {
                    if (y < Math.Floor(lv)) continue;
                    for (var x = 0; x < W; x++)
                    {
                        int i = y * W + x;
                        if (ice[i] < 0) continue;
                        int c = y == (int)Math.Floor(lv) && t < LOCK ? (rand(x, 5) < 0.6 ? WHITE : C[6]) : t >= LOCK && t < LOCK + 0.05 ? WHITE : col[i];
                        double g = Math.Abs((x + (H - y) * 0.6) / (W + H * 0.6) - glint);
                        bool on = glint >= 0 && glint <= 1;
                        if (on && g < 0.035) c = WHITE;
                        // JS col is Uint32Array (unsigned) while C[3] from hex() is signed int32, so c !== C[3] is always true.
                        else if (on && g < 0.07) c = C[6];
                        p.px(X0 + x + shake, Y0 + y, c);
                        if (solid[i] == 0 && c == col[i]) p.blend(X0 + x + shake, Y0 + y, glass[i], 0.3);
                    }
                }
                for (var y = Math.Max(0, (int)Math.Floor(lv) - 1); y <= H; y++)
                    for (var x = -1; x <= W; x++)
                        if (!at(x, y) && (at(x - 1, y) || at(x + 1, y) || (at(x, y + 1) && y + 1 >= lv) || at(x, y - 1)) && y < H)
                            p.px(X0 + x + shake, Y0 + y, C[0]);
                foreach (var s in spikes)
                {
                    double g = ease.outBack(clamp((t - s.at) / 0.12), 2.4);
                    if (g > 0) crystal(p, s.x + shake, s.@base, s.h * g, s.w, s.lean * g, C, new CrystalOpts { white = t < s.at + 0.04 });
                }
                if (cracked)
                {
                    double k = clamp((t - CRACK) / 0.25);
                    foreach (var pts in cracks)
                    {
                        int n = (int)Math.Floor(pts.Count * k);
                        for (var i = 0; i < n; i++)
                        {
                            var (x, y) = pts[i];
                            bool fresh = i > n - 3 && t - CRACK < 0.3;
                            p.px(X0 + x + shake, Y0 + y, fresh ? WHITE : C[7]);
                            if (!fresh) p.px(X0 + x + shake, Y0 + y + 1, C[1]);
                        }
                    }
                }
                p.glow(0, -18, 30, C[4], 0.18 * smooth(0, LOCK, t));
                if (t > LOCK && t < LOCK + 0.18) sparkle(p, -4, Y0 + 8, round(8 * (1 - (t - LOCK) / 0.18)), WHITE, C[5], 0.6);
            }
            else if (t < BURST + 0.08)
            {
                double k = (t - BURST) / 0.08;
                p.circle(X0 + IX, Y0 + IY, 10 * (1 - k) + 3, WHITE);
            }
            foreach (var q in pieces)
            {
                double ca = cos(q.a), sa = sin(q.a), fade = Math.Min(1, q.life / 0.5);
                int r = (int)Math.Ceiling(q.r);
                for (var py = -r; py <= r; py++)
                    for (var px = -r; px <= r; px++)
                    {
                        int ux = roundi(px * ca + py * sa), uy = roundi(-px * sa + py * ca);
                        if (q.map.TryGetValue((ux, uy), out var c) && rand(ux, uy, q.id) < fade)
                            p.px(Math.Floor(q.x) + px, Math.Floor(q.y) + py, q.max - q.life < 0.05 ? WHITE : c);
                    }
                if (q.n > 6) p.glow(q.x, q.y, 6, C[5], 0.2 * fade);
            }
            bits.draw(p);
            ps.draw(p, "front");
            lights.draw(p);
        }
    }
}
