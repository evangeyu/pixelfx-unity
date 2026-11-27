// Simulated particles, debris and lights, for effects that want real physics: sparks that streak and bounce
// off the floor, shards that tumble and settle, vapour and smoke that swell and thin, lights that flare and die.
// Adapted from Sprite Fusion's open-source pixel art VFX (https://www.spritefusion.com/pixel-art-vfx),
// MIT License, Copyright (c) 2026 Hugo Duprez. Units here are art pixels and seconds; draw through a Painter,
// so effects stay in local space and mirror or rotate like any other.
// Colors here are numbers: where JS takes "a hex string or a number", pass hex("#...") (sparks: ramp(...)).
// port-of: src/core/sim.js@68f1a7097a6cf263b03d61a5144cfdb3938e4850
using System;
using System.Collections.Generic;
using static PixelFx.Px;

namespace PixelFx
{
    /// <summary>Particle kinds.</summary>
    public static class P
    {
        public const int SPARK = 0, MOTE = 1, STREAK = 2, FLAKE = 3, VAPOUR = 4, DUST = 5, STAR = 6, EMBER = 7, SMOKE = 8, FIRE = 9, BRAND = 10, GRIT = 11;
    }

    /// <summary>Particle flags: SMOKES (a FIRE puff leaves smoke when it dies), BIG (bigger, slower smoke), BACK (draw behind).</summary>
    public static class PF
    {
        public const int SMOKES = 1, BIG = 2, BACK = 4;
    }

    /// <summary>Debris kinds.</summary>
    public static class B
    {
        public const int SHARD = 0, CHUNK = 1, DRIP = 2;
    }

    public sealed class Particle
    {
        public int k;
        public double x, y, vx, vy, life, max;
        public int col;
        public double size, seed, delay;
        public int flag;
    }

    public sealed class ParticlesOpts
    {
        public Rng rng;
        public double? seed;
        /// <summary>(x) => floor y (local px; sparks bounce on it).</summary>
        public Func<double, double> ground;
        /// <summary>[head..tail] colors for SPARK.</summary>
        public IReadOnlyList<int> sparks;
        /// <summary>The color vapour glows with.</summary>
        public int? haze;
        /// <summary>(x, y) when a BRAND hits the floor.</summary>
        public Action<double, double> onLand;
    }

    /// <summary>
    /// A particle system. spawn(kind, x, y, vx, vy, life, color, size); update(dt); draw(p, layer): "back" draws the
    /// soft kinds (vapour, dust, smoke), "front" the rest, null for both.
    /// </summary>
    public sealed class Particles
    {
        private static readonly Func<double, double> NoGround = _ => double.PositiveInfinity;

        public readonly Rng R;
        public readonly List<Particle> list = new List<Particle>();
        public double t;
        public Func<double, double> ground;
        public int[] sparks;
        public int? haze;
        public Action<double, double> onLand;

        public Particles(ParticlesOpts opts = null)
        {
            opts ??= new ParticlesOpts();
            R = opts.rng ?? new Rng(opts.seed ?? 1);
            ground = opts.ground ?? NoGround;
            var s = opts.sparks ?? Sim.HOT;
            sparks = new int[s.Count];
            for (var i = 0; i < s.Count; i++) sparks[i] = s[i];
            haze = opts.haze;
            onLand = opts.onLand;
        }

        /// <summary>delay: seconds before it appears; flag: PF bits. col 0 lets FIRE and SMOKE use their own ramps (null is WHITE).</summary>
        public void spawn(int k, double x, double y, double vx, double vy, double life, int? col = null, double size = 1, double delay = 0, int flag = 0)
        {
            var c = col ?? WHITE;
            list.Add(new Particle { k = k, x = x, y = y, vx = vx, vy = vy, life = life, max = life, col = c, size = size, seed = R.next() * 100, delay = delay, flag = flag });
        }

        public int count => list.Count;

        private static bool soft(int k) => k == P.VAPOUR || k == P.DUST || k == P.SMOKE;

        public void update(double dt)
        {
            t += dt;
            var R = this.R;
            var t_ = t;
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var p = list[i];
                if (p.delay > 0)
                {
                    p.delay -= dt;
                    continue;
                }
                if ((p.life -= dt) <= 0)
                {
                    if (p.k == P.FIRE && (p.flag & PF.SMOKES) != 0)
                    {
                        var big = (p.flag & PF.BIG) != 0;
                        spawn(P.SMOKE, p.x, p.y, p.vx * 0.6, p.vy * 0.6 - 6, big ? R.range(1.3, 2.3) : R.range(0.8, 1.4), 0, p.size * (big ? 0.85 : 0.7), 0, big ? PF.BIG : 0);
                    }
                    list.RemoveAt(i);
                    continue;
                }
                switch (p.k)
                {
                    case P.FIRE:
                        p.vy -= 95 * dt;
                        p.vx += sin(t_ * 17 + p.seed) * 30 * dt;
                        p.vx -= p.vx * 5 * dt;
                        p.vy -= p.vy * 3.2 * dt;
                        break;
                    case P.GRIT:
                    {
                        p.vy += Sim.GRAVITY * dt;
                        p.vx -= p.vx * 0.8 * dt;
                        double g = ground(p.x), ny = p.y + p.vy * dt;
                        p.x += p.vx * dt;
                        if (p.vy > 0 && p.y <= g && ny >= g)
                        {
                            p.y = g - 0.25;
                            if (p.vy > 130 && R.chance(0.4))
                            {
                                p.vy = -p.vy * 0.25;
                                p.vx = p.vx * 0.5 + R.range(-10, 10);
                            }
                            else
                            {
                                p.vx = p.vy = 0;
                                p.life = Math.Min(p.life, 0.5);
                            }
                        }
                        else p.y = ny;
                        continue;
                    }
                    case P.BRAND:
                    {
                        // a burning chunk: arcs, trails flame, and starts a little fire where it lands
                        p.vy += Sim.GRAVITY * 0.8 * dt;
                        p.vx -= p.vx * 0.9 * dt;
                        if (R.chance(0.9 * Math.Min(1, dt * 60))) spawn(P.FIRE, p.x, p.y, p.vx * 0.1 + R.range(-7, 7), p.vy * 0.1 - 10, R.range(0.16, 0.32), 0, R.range(0.9, 1.7) * (0.5 + (p.life / p.max) * 0.6), 0, R.chance(0.4) ? PF.SMOKES : 0);
                        double g = ground(p.x), ny = p.y + p.vy * dt;
                        p.x += p.vx * dt;
                        if (p.vy > 0 && p.y <= g && ny >= g)
                        {
                            onLand?.Invoke(p.x, g);
                            list.RemoveAt(i);
                        }
                        else p.y = ny;
                        continue;
                    }
                    case P.SPARK:
                    {
                        p.vy += Sim.GRAVITY * 0.45 * dt;
                        p.vx -= p.vx * 2.2 * dt;
                        p.vy -= p.vy * 2.2 * dt;
                        double g = ground(p.x), ny = p.y + p.vy * dt;
                        p.x += p.vx * dt;
                        if (p.vy > 0 && p.y <= g && ny >= g)
                        {
                            p.vy = -p.vy * 0.45;
                            p.vx *= 0.7;
                            p.y = g - 0.25;
                        }
                        else p.y = ny;
                        continue;
                    }
                    case P.STREAK:
                        p.vx += p.vx * 3 * dt;
                        p.vy += p.vy * 3 * dt;
                        break;
                    case P.FLAKE:
                        p.vx -= p.vx * 2.2 * dt;
                        p.vy -= p.vy * 2.2 * dt - 35 * dt;
                        p.x += sin(t * 2.5 + p.seed) * 7 * dt;
                        break;
                    case P.EMBER:
                        p.vy += (-30 + sin(t_ * 3 + p.seed) * 20) * dt;
                        p.vx += cos(t_ * 2.3 + p.seed) * 45 * dt;
                        p.vx -= p.vx * 1.6 * dt;
                        p.vy -= p.vy * 1.6 * dt;
                        break;
                    case P.SMOKE:
                    {
                        var big = (p.flag & PF.BIG) != 0;
                        p.vy -= (big ? 23 : 16) * dt;
                        p.vx += sin(t_ * 1.3 + p.seed) * 8 * dt;
                        p.vx -= p.vx * 1.6 * dt;
                        p.vy -= p.vy * 1.2 * dt;
                        break;
                    }
                    case P.MOTE:
                        p.vx -= p.vx * 0.6 * dt;
                        p.vy -= p.vy * 0.6 * dt;
                        break;
                    default:
                    {
                        var drag = soft(p.k) ? 4 : 1.6;
                        p.vx -= p.vx * drag * dt;
                        p.vy -= p.vy * drag * dt + 5 * dt;
                        break;
                    }
                }
                p.x += p.vx * dt;
                p.y += p.vy * dt;
            }
        }

        public void draw(Painter p, string layer = null)
        {
            foreach (var q in list)
            {
                if (q.delay > 0) continue;
                if (!string.IsNullOrEmpty(layer) && (soft(q.k) || (q.flag & PF.BACK) != 0 ? "back" : "front") != layer) continue;
                double k = q.life / q.max, x = q.x, y = q.y, sp = orOne(hypot(q.vx, q.vy)), ux = q.vx / sp, uy = q.vy / sp;
                switch (q.k)
                {
                    case P.SPARK:
                    {
                        var S = sparks;
                        var head = k > 0.6 ? S[0] : k > 0.3 ? S[1] : S[2];
                        var len = Math.Min(9, 1 + sp * 0.022);
                        p.line(x - ux * len, y - uy * len, x - ux * len * 0.4, y - uy * len * 0.4, k > 0.5 ? head : S[S.Length - 1]);
                        p.line(x - ux * len * 0.45, y - uy * len * 0.45, x, y, head);
                        p.glow(x, y, 3, head, 0.45 * k);
                        break;
                    }
                    case P.MOTE:
                    {
                        double len = Math.Min(16, 0.5 + sp * 0.026) * q.size, a = k < 0.35 ? k / 0.35 : 1;
                        p.line(x - ux * len, y - uy * len, x - ux * len * 0.35, y - uy * len * 0.35, scale(q.col, 0.55), a);
                        p.line(x - ux * len * 0.4, y - uy * len * 0.4, x, y, q.col, a);
                        p.glow(x, y, 2.5 + q.size, q.col, 0.4 * k);
                        break;
                    }
                    case P.STREAK:
                    {
                        var L = clamp(sp / 30, 1, 7);
                        for (var d = L; d >= 0; d -= 0.5) p.dot(x - ux * d, y - uy * d, d < 1 ? WHITE : d < L * 0.5 ? q.col : scale(q.col, 0.6), d < L * 0.5 ? 1 : 1.2 - d / L);
                        p.glow(x, y, 4, q.col, 0.4);
                        break;
                    }
                    case P.FLAKE:
                    {
                        var a = Math.Min(1, k * 3);
                        p.dot(x, y, q.col, a);
                        if (q.size > 1.3)
                        {
                            foreach (var c in Sim.CROSS) p.dot(x + c[0], y + c[1], scale(q.col, 0.8), a * 0.8);
                        }
                        break;
                    }
                    case P.VAPOUR:
                    {
                        var r = q.size * (0.6 + (1 - k) * 0.9);
                        p.disc(x, y, r, q.col, pow(k, 1.3) * 0.45);
                        if (haze is int hz && hz != 0) p.glow(x, y, r * 1.8, hz, 0.16 * k);
                        break;
                    }
                    case P.DUST:
                        p.disc(x, y, q.size * (0.6 + (1 - k) * 0.9), q.col, pow(k, 1.3) * 0.7);
                        break;
                    case P.SMOKE:
                    {
                        // three soft discs: a body, a denser core sitting low, a lit cap while it's young
                        var age = 1 - k;
                        var big = (q.flag & PF.BIG) != 0;
                        var r = q.size * (0.65 + Math.Min(1, age * 2.5) * 0.45 + age * (big ? 0.5 : 0.4));
                        var a = Math.Min(1, age * 12) * Math.Min(1, k * 2.4) * (big ? 0.7 : 0.58);
                        var c = q.col != 0 ? mix(q.col, Sim.rampAt(Sim.SMOKE_RAMP, age), age) : Sim.rampAt(Sim.SMOKE_RAMP, age * 1.05);
                        p.disc(x, y, r, c, a * 0.45);
                        p.disc(x + r * 0.05, y + r * 0.06, r * 0.74, c, a * 0.62);
                        if (age < 0.5) p.disc(x - r * 0.22, y - r * 0.3, r * 0.5, mix(c, WHITE, 0.12), a * 0.4 * (1 - age * 2));
                        break;
                    }
                    case P.FIRE:
                    {
                        // a ball of flame that cools down the ramp as it rises: a darker rim, a lit core, a tongue on top
                        var age = 1 - k;
                        var heat = Math.Min(0.999, pow(age, 0.62) + (q.seed % 1) * 0.1);
                        var F = Sim.FIRE_RAMP;
                        var n = F.Length;
                        var idx = (int)Math.Min(n - 2, Math.Floor(heat * (n - 1)));
                        var r = q.size * (0.55 + 0.45 * Math.Min(1, age * 7)) * (1 - age * 0.55);
                        var c = F[idx];
                        if (idx >= n - 2) p.disc(x, y, r, c, Math.Min(1, k * 3) * 0.85);
                        else
                        {
                            p.circle(x, y, r, F[Math.Min(n - 1, idx + 2)]);
                            p.circle(x - r * 0.16, y - r * 0.22, r * 0.78, c);
                            if (r > 1.6) p.circle(x, y - r * 0.9, r * 0.42, c);
                            if (idx <= 3 && r > 1.8) p.circle(x - r * 0.28, y - r * 0.34, r * 0.36, F[Math.Max(0, idx - 1)]);
                            if (idx < 6) p.glow(x, y, r * 2.4 + 2, c, 0.18 * k);
                        }
                        break;
                    }
                    case P.BRAND:
                        p.circle(x, y, 1.6, Sim.HOT[3]);
                        p.px(x, y, sin(t * 40 + q.seed) > 0 ? Sim.HOT[0] : Sim.HOT[1]);
                        p.px(x + 1, y, Sim.HOT[1]);
                        p.glow(x, y, 7, Sim.HOT[2], 0.45);
                        break;
                    case P.GRIT:
                        if (k > 0.25 || k * 4 > 0.5)
                        {
                            p.px(x, y, q.col);
                            if (q.size >= 2)
                            {
                                p.px(x + 1, y, q.col);
                                p.px(x, y + 1, scale(q.col, 0.8));
                                p.px(x + 1, y + 1, scale(q.col, 0.7));
                            }
                        }
                        break;
                    case P.EMBER:
                    {
                        var c = k > 0.6 ? sparks[0] : k > 0.3 ? sparks[1] : sparks[2];
                        if (k < 0.25 && sin(t * 40 + q.seed) < 0) break;
                        p.px(x, y, c);
                        if (q.size > 1.5) p.px(x, y + 1, sparks[sparks.Length - 1]);
                        p.glow(x, y, 3 + q.size, c, 0.35 * k);
                        break;
                    }
                    default:
                    {
                        // STAR: a twinkling cross, arms set by size
                        var tw = 0.6 + 0.4 * sin(t * (8 + (q.seed % 5)) + q.seed);
                        if (q.size < 1)
                        {
                            if (tw * k > 0.25) p.px(x, y, tw > 0.8 ? WHITE : q.col);
                            p.glow(x, y, 3, q.col, 0.4 * k * tw);
                            break;
                        }
                        sparkle(p, x, y, q.size * tw * Math.Min(1, k * 3), q.col, scale(q.col, 0.75), 0.5 * k * tw);
                        break;
                    }
                }
            }
        }
    }

    public sealed class Blaze
    {
        public double x, y, life, max, acc, power;
    }

    /// <summary>
    /// Little fires burning where something landed: add(x, y, life, power) feeds FIRE puffs (and the odd ember)
    /// into a particle system, fading over its life. update(dt); drawBack(p) adds a hot pixel and a glow at its foot.
    /// </summary>
    public sealed class Blazes
    {
        public readonly Particles ps;
        public readonly List<Blaze> list = new List<Blaze>();

        public Blazes(Particles ps) => this.ps = ps;

        public void add(double x, double y, double life, double power) =>
            list.Add(new Blaze { x = x, y = y, life = life, max = life, acc = ps.R.next(), power = power });

        public int count => list.Count;

        public void update(double dt)
        {
            var ps = this.ps;
            var R = ps.R;
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var b = list[i];
                if ((b.life -= dt) <= 0)
                {
                    list.RemoveAt(i);
                    continue;
                }
                double k = b.life / b.max, intensity = b.power * (k > 0.7 ? 1 : 0.35 + (k / 0.7) * 0.65);
                for (b.acc += dt * (6 + 16 * intensity); b.acc > 1; b.acc--)
                {
                    var s = R.range(1.2, 2.8) * intensity;
                    ps.spawn(P.FIRE, b.x + R.range(-1.5, 1.5), b.y - s * 0.6, R.range(-6, 6), R.range(-30, -12), R.range(0.28, 0.6), 0, s, 0, PF.BACK | (R.chance(0.3) ? PF.SMOKES : 0));
                    if (R.chance(0.06)) ps.spawn(P.EMBER, b.x, b.y - 1.5, R.range(-15, 15), R.range(-45, -15), R.range(0.6, 1.4), Sim.HOT[2], 1, 0, PF.BACK);
                }
            }
        }

        public void drawBack(Painter p)
        {
            foreach (var b in list)
            {
                var k = b.life / b.max;
                p.px(b.x, b.y, k > 0.4 ? (sin(b.life * 31 + b.x) > 0 ? Sim.HOT[1] : Sim.HOT[2]) : Sim.HOT[3]);
                p.glow(b.x, b.y, 6 + 5 * k * b.power, Sim.HOT[2], 0.3 * k * b.power);
            }
        }
    }

    /// <summary>A piece of debris. Set what you need; the rest keep the JS defaults.</summary>
    public sealed class Bit
    {
        public int kind = B.SHARD;
        public double x, y, vx, vy, a, va, s = 1;
        public int c = WHITE;
        /// <summary>Chunk shading, dark to bright (null: the default steel ramp).</summary>
        public int[] ramp;
        public double g = 1, drag, bounce;
        public bool rest;
        public double life = 1, max;
        /// <summary>Free for the effect: JS effects hang their own fields on a bit (small-explosion's `dusted`, ground-slam's
        /// `pts` and `pvy`): a flag, a number and an object.</summary>
        public bool flag;
        public double aux;
        public object data;
        /// <summary>The explosions' molten rocks and staves (rock() in ExplosionsLib): 0..1, cooling to 0.</summary>
        public double heat;

        public Bit copy() => (Bit)MemberwiseClone();
    }

    /// <summary>
    /// Rigid debris that tumbles, bounces and settles. add(new Bit { kind, x, y, vx, vy, a, va, s (size), c (color),
    /// ramp (chunk shading, dark to bright), g (gravity scale), drag, bounce, life }); update(dt); draw(p).
    /// </summary>
    public sealed class Bits
    {
        private static readonly Func<double, double> NoGround = _ => double.PositiveInfinity;
        private static readonly int[] CHUNK = ramp(new[] { "#1c2030", "#3a4a66", "#6e86a8", "#a8c0dc", "#e8f2ff" });

        public readonly List<Bit> list = new List<Bit>();
        public Func<double, double> ground;

        public Bits(Func<double, double> ground = null) => this.ground = ground ?? NoGround;

        /// <summary>Adds a copy of b (JS spreads it into a new record), with max = life.</summary>
        public void add(Bit b)
        {
            var o = b.copy();
            o.max = o.life;
            list.Add(o);
        }

        public int count => list.Count;

        public void update(double dt)
        {
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var b = list[i];
                if ((b.life -= dt) <= 0)
                {
                    list.RemoveAt(i);
                    continue;
                }
                if (b.rest) continue;
                b.vy += Sim.GRAVITY * b.g * dt;
                b.vx -= b.vx * b.drag * dt;
                b.vy -= b.vy * b.drag * dt;
                b.x += b.vx * dt;
                b.y += b.vy * dt;
                b.a += b.va * dt;
                double floor = ground(b.x), sp = b.vy;
                if (b.g <= 0 || b.y < floor || sp <= 0) continue;
                b.y = floor - 0.01;
                if (b.kind == B.DRIP) b.life = 0;
                else if (b.bounce > 0 && sp > 70)
                {
                    b.vy = -sp * b.bounce;
                    b.vx *= 0.7;
                    b.va *= 0.6;
                }
                else
                {
                    b.rest = true;
                    b.vx = b.vy = 0;
                }
            }
        }

        public void draw(Painter p)
        {
            foreach (var b in list)
            {
                double a = Math.Min(1, b.life / 0.4), ca = cos(b.a), sa = sin(b.a);
                if (b.kind == B.SHARD)
                {
                    for (var d = -b.s / 2; d <= b.s / 2; d += 0.5) p.dot(b.x + ca * d, b.y + sa * d, d > b.s / 2 - 0.6 ? WHITE : b.c, a);
                }
                else if (b.kind == B.DRIP)
                {
                    p.dot(b.x, b.y, b.c, a);
                    p.dot(b.x, b.y - 1, b.c, a * 0.5);
                }
                else
                {
                    // a shaded chunk: lit top-left, dark bottom-right, a dark rim
                    var R = b.ramp ?? CHUNK;
                    var n = R.Length;
                    double x = round(b.x), y = round(b.y), r = Math.Ceiling(b.s) + 1;
                    for (var py = -r; py <= r; py++)
                        for (var px = -r; px <= r; px++)
                        {
                            double u = (px + 0.5) * ca + (py + 0.5) * sa, v = -(px + 0.5) * sa + (py + 0.5) * ca;
                            var d = Math.Abs(u) / b.s + Math.Abs(v) / (b.s * 0.62);
                            if (d > 1.3) continue;
                            p.dot(x + px, y + py, d > 1 ? R[0] : v < 0 ? (u < 0 ? R[n - 1] : R[n - 2]) : u < 0 ? R[n - 3] : R[Math.Max(1, n - 4)], a);
                        }
                }
            }
        }
    }

    public sealed class Light
    {
        public double x, y, r;
        public int color;
        public double k, life, max;
    }

    /// <summary>Lights that flare and die: add(x, y, r, color, k, life); update(dt); draw(p).</summary>
    public sealed class Lights
    {
        public readonly List<Light> list = new List<Light>();

        public void add(double x, double y, double r, int color, double k, double life) =>
            list.Add(new Light { x = x, y = y, r = r, color = color, k = k, life = life, max = life });

        public void update(double dt)
        {
            for (var i = list.Count - 1; i >= 0; i--)
                if ((list[i].life -= dt) <= 0) list.RemoveAt(i);
        }

        public void draw(Painter p)
        {
            foreach (var l in list)
            {
                var k = l.life / l.max;
                p.glow(l.x, l.y, l.r * (0.55 + 0.45 * k), l.color, l.k * k * k);
            }
        }
    }

    /// <summary>sim.js's module constants.</summary>
    public static class Sim
    {
        public const double GRAVITY = 950; // px/s²
        internal static readonly int[][] CROSS = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
        internal static readonly int[][] DIAG = { new[] { 1, 1 }, new[] { 1, -1 }, new[] { -1, 1 }, new[] { -1, -1 } };
        public static readonly int[] HOT = ramp(new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" });
        /// <summary>Fire from white-hot to smouldering, and smoke from fresh to thin: the ramps FIRE puffs and SMOKE walk down.</summary>
        public static readonly int[] FIRE_RAMP = ramp(new[] { "#ffffff", "#fff3a6", "#ffe26b", "#ffc23d", "#ff8a2a", "#f2561d", "#c9281f", "#8a1f17", "#4a1712" });
        public static readonly int[] SMOKE_RAMP = ramp(new[] { "#7b6f72", "#5d5660", "#433d48", "#2b2630", "#1a171e" });

        internal static int rampAt(int[] r, double t) => r[(int)Math.Min(r.Length - 1, Math.Max(0, Math.Floor(t * r.Length)))];
    }

    public sealed class CrystalOpts
    {
        public double a = 1;
        public bool white;
        public double glint = -1;
    }

    public static partial class Px
    {
        public const double GRAVITY = Sim.GRAVITY;
        public static int[] FIRE_RAMP => Sim.FIRE_RAMP;
        public static int[] SMOKE_RAMP => Sim.SMOKE_RAMP;

        private static readonly Func<double, bool> KeepAll = _ => true;
        private static readonly CrystalOpts NoCrystalOpts = new CrystalOpts();

        /// <summary>A star glint: arms of length arm in color c with tips in tip, a white heart, light.</summary>
        public static void sparkle(Painter p, double x, double y, double arm, int c, int? tip = null, double k = 0.6)
        {
            var tp = tip ?? c;
            var n = round(arm);
            if (n < 1) return;
            double X = Math.Floor(x), Y = Math.Floor(y);
            for (double d = 1; d <= n; d++)
            {
                var cc = d > n * 0.6 ? tp : c;
                foreach (var q in Sim.CROSS) p.px(X + q[0] * d, Y + q[1] * d, cc);
            }
            if (n >= 3)
            {
                foreach (var q in Sim.DIAG) p.px(X + q[0], Y + q[1], c);
            }
            if (n >= 6)
            {
                foreach (var q in Sim.DIAG) p.px(X + q[0] * 2, Y + q[1] * 2, tp);
            }
            p.px(X, Y, WHITE);
            p.glow(x, y, 4 + n * 2, c, k);
        }

        /// <summary>An 8-ray flare: long rays on the axes, shorter between, fading out along their length. ramp dark to bright.</summary>
        public static void flare(Painter p, double x, double y, double L, double k, IReadOnlyList<string> ramp_) => flare(p, x, y, L, k, ramp(ramp_));

        public static void flare(Painter p, double x, double y, double L, double k, IReadOnlyList<int> R)
        {
            if (L < 1) return;
            var n = R.Count;
            for (var i = 0; i < 8; i++)
            {
                double an = (i * Math.PI) / 4, len = i % 4 == 0 ? L : i % 2 == 0 ? L * 0.6 : L * 0.3, ca = cos(an), sa = sin(an);
                for (double d = 0; d <= len; d += 0.5)
                {
                    var u = d / len;
                    p.dot(x + ca * d, y + sa * d, u < 0.35 ? WHITE : u < 0.7 ? R[n - 2] : R[n - 3], u < 0.6 ? 1 : k * 1.5 * (1 - u) + 0.2);
                }
            }
        }

        /// <summary>
        /// A ring on a tilted plane (sy squashes it: 0.16 lies on the floor, 1 stands up), thickness th inward, alpha k,
        /// colored by depth through the band with ramp (dark to bright). keep(angle) picks which part to draw, so the
        /// far half can go behind things and the near half in front: g => Math.Sin(g) &lt; 0 is the far half.
        /// </summary>
        public static void band(Painter p, double cx, double cy, double r, double sy, double th, double k, IReadOnlyList<string> ramp_, Func<double, bool> keep = null, bool hot = false) =>
            band(p, cx, cy, r, sy, th, k, ramp(ramp_), keep, hot);

        public static void band(Painter p, double cx, double cy, double r, double sy, double th, double k, IReadOnlyList<int> R, Func<double, bool> keep = null, bool hot = false)
        {
            if (r <= 0 || k <= 0) return;
            keep ??= KeepAll;
            var n = R.Count;
            for (double j = 0, m = Math.Ceiling(r * TAU * 1.2); j < m; j++)
            {
                double ang = (j / m) * TAU, ca = cos(ang), sa = sin(ang);
                if (!keep(ang)) continue;
                for (var o = th; o >= 0; o -= 0.5)
                {
                    var u = o / th;
                    var c = u < 0.15 ? (hot ? WHITE : R[n - 1]) : u < 0.4 ? R[n - 2] : u < 0.7 ? R[n - 3] : R[n - 4];
                    p.dot(cx + ca * (r - o), cy + sa * (r - o) * sy, c, k * (u < 0.4 ? 1.2 : 1.15 - u));
                }
            }
        }

        /// <summary>
        /// A faceted crystal spike standing on (x, base), height h, base width w, leaning lean px at the tip, shaded in
        /// ramp (dark to bright, 6+ steps): a lit ridge, a bright left face, a darker right face, a dark rim.
        /// opts: { a (alpha), white (flash it white), glint (0..1 height of a sweeping highlight, or -1) }.
        /// </summary>
        public static void crystal(Painter p, double x, double base_, double h, double w, double lean, IReadOnlyList<string> ramp_, CrystalOpts opts = null) =>
            crystal(p, x, base_, h, w, lean, ramp(ramp_), opts);

        public static void crystal(Painter p, double x, double base_, double h, double w, double lean, IReadOnlyList<int> R, CrystalOpts opts = null)
        {
            if (h < 1.5) return;
            opts ??= NoCrystalOpts;
            var n = R.Count;
            int C(int i) => R[Math.Max(0, n - 1 - i)];
            double a = opts.a, top = base_ - h, ridge0 = x - w * 0.14, glint = opts.glint;
            bool inside(double px, double py)
            {
                var u = (base_ - (py + 0.5)) / h;
                return u >= 0 && u <= 1 && Math.Abs(px + 0.5 - (x + lean * u)) <= (w / 2) * (1 - u) + 0.35;
            }
            for (var py = Math.Floor(top) - 1; py < Math.Ceiling(base_); py++)
                for (var px = Math.Floor(x - w / 2 - Math.Abs(lean) - 2); px <= Math.Ceiling(x + w / 2 + Math.Abs(lean) + 2); px++)
                {
                    if (!inside(px, py))
                    {
                        if (inside(px - 1, py) || inside(px + 1, py) || inside(px, py + 1) || (inside(px, py - 1) && py < base_ - 1)) p.dot(px, py, R[0], a);
                        continue;
                    }
                    if (opts.white)
                    {
                        p.dot(px, py, WHITE, a);
                        continue;
                    }
                    double u = (base_ - (py + 0.5)) / h, rx = ridge0 + (x + lean - ridge0) * u, c = x + lean * u, hw = (w / 2) * (1 - u) + 0.35, fx = px + 0.5;
                    var col = u > 0.9 ? WHITE : Math.Abs(fx - rx) < 0.55 ? C(1)
                        : fx < rx ? (fx - (c - hw) < 1 ? C(1) : (fx - (c - hw)) / Math.Max(1, rx - (c - hw)) > 0.55 ? C(2) : C(3))
                        : c + hw - fx < 1.2 ? C(Math.Min(n - 2, 6)) : (fx - rx) / Math.Max(1, c + hw - rx) > 0.5 ? C(5) : C(4);
                    if (glint >= 0 && fx <= rx + 0.6)
                    {
                        var g = Math.Abs(u - glint);
                        if (g < 0.05) col = WHITE;
                        else if (g < 0.1) col = C(1);
                    }
                    p.dot(px, py, col, a);
                }
        }
    }
}
