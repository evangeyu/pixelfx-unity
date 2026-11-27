// port-of: src/fx/explosions/smoke-bomb.js@e6b0cad38117f632250654efdd7e528425229d99
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.ExplosionsLib;

namespace PixelFx.Effects
{
    public sealed class SmokeBomb : Effect
    {
        public const string ID = "explosions/smoke-bomb";

        private static readonly Meta META = new Meta
        {
            name = "Smoke bomb",
            desc = "A round canister clinks down, fuse sparking, and pops: thick grey-violet smoke gushes out, rolls along the floor, billows into a cloud that hides all, then thins to wisps.",
            tags = new[] { "smoke", "smoke-bomb", "ninja", "vanish", "escape", "ground", "one-shot" },
            size = new double[] { 260, 176 },
            origin = new double[] { 130, 156 },
            duration = 5,
            loop = false,
            fps = 30,
            bg = "ground",
            options = new Opts
            {
                ["palette"] = new[] { "#0e0b14", "#1e1828", "#30283e", "#463c58", "#62567a", "#867a9e", "#aea4c4" },
                ["canister"] = new[] { "#16121e", "#2a2434", "#443c52", "#686078", "#9c94ac" },
                ["sparks"] = new[] { "#fff3a6", "#ffe26b", "#ff8a2a", "#f2561d" },
                ["seed"] = 3.0,
            },
        };

        public override Meta meta => META;

        private const double POP = 0.95, R0 = 4;
        private static readonly int[] BAND = { hex("#3a1418"), hex("#7a2a24"), hex("#b84a34") };
        private static readonly int[] GRIT = { hex("#5a4f6b"), hex("#3e3650"), hex("#776c88") };
        private static readonly int[] KINDS = { 0, 0, 1, 1, 2, 3 };
        private static readonly int FUSE = hex("#8a6a48");
        private const int N = 52;

        private sealed class Can
        {
            public double x, y, vx, vy, va, a;
            public bool rest;
            public Can copy() => (Can)MemberwiseClone();
        }

        private sealed class Puff
        {
            public int kind;
            public double t0, vx, vh, d, r0, r1, f, wob;
            public bool on;
            public double x, h, age;
        }

        // the canister's flight: it arcs down, bounces with a clink, rolls and stops. hit(x, speed) on each bounce
        private static void step(Can c, double dt, Action<double, double> hit = null)
        {
            if (c.rest) return;
            c.vy += 900 * dt;
            c.x += c.vx * dt;
            c.y += c.vy * dt;
            if (c.y >= -R0 && c.vy > 0)
            {
                c.y = -R0;
                if (c.vy > 80)
                {
                    hit?.Invoke(c.x, c.vy);
                    c.vy = -c.vy * 0.38;
                    c.vx *= 0.78;
                }
                else c.vy = 0;
            }
            if (c.vy == 0 && c.y >= -R0 - 0.01)
            {
                c.vx -= c.vx * 3 * dt;
                if (Math.Abs(c.vx) < 2)
                {
                    c.vx = 0;
                    c.rest = true;
                }
            }
            c.a += (c.vy == 0 ? c.vx / R0 : c.va) * dt;
        }

        private int[] C, K, SM, sparks;
        private Rng R;
        private double X0, X1, Y0, Y1, OY;
        private Particles ps;
        private Lights lights;
        private Can can;
        private Puff[] lobes;
        private double t;
        private bool popped;

        public override void create(Opts o)
        {
            C = fit(o.colors("palette"), 7);
            K = fit(o.colors("canister"), 5);
            R = new Rng(o.num("seed"));
            Func<double, double> floor = _ => 0;
            SM = new[] { C[5], C[4], C[3], C[2], C[1] };
            sparks = o.colors("sparks");
            double W = META.size[0], H = META.size[1], OX = META.origin[0];
            OY = META.origin[1];
            X0 = -OX + 3;
            X1 = W - OX - 3;
            Y0 = -OY + 3;
            Y1 = H - OY - 3;
            ps = new Particles(new ParticlesOpts { rng = R, ground = floor, sparks = sparks });
            lights = new Lights();
            // thrown in from the left so that it comes to rest on the anchor: run its path once to see where it stops
            var start = new Can { x = -70, y = -60, vx = 125, vy = -80, va = 7, a = 0, rest = false };
            var sim = start.copy();
            for (var i = 0; i < 2400 && !sim.rest; i++) step(sim, 1 / 240.0);
            can = start.copy();
            can.x = start.x - sim.x;
            // the smoke, gushing out front-loaded: rollers that slide out low along the floor, a fat core that stays over the
            // canister, a plume driven up, and a low trickle that keeps the base filled; they rise as they billow
            lobes = new Puff[N];
            for (var i = 0; i < N; i++)
            {
                var kind = KINDS[i % 6];
                var side = R.sign();
                var ang = kind == 0 || kind == 3 ? (side > 0 ? -R.range(0, 0.25) : Math.PI + R.range(0, 0.25)) : -Math.PI / 2 + R.range(-0.6, 0.6);
                var sps = new[] { R.range(70, 170), R.range(0, 25), R.range(45, 95), R.range(20, 60) };
                var sp = sps[kind];
                var r1s = new[] { R.range(12, 17), R.range(16, 22), R.range(13, 18), R.range(14, 19) };
                var r1 = r1s[kind];
                var t0 = kind == 3 ? POP + R.range(0.45, 1.5) : POP + 0.6 * pow(i / (double)(N - 1), 1.6) + R.range(0, 0.03);
                lobes[i] = new Puff { kind = kind, t0 = t0, vx = cos(ang) * sp, vh = -sin(ang) * sp, d = R.range(-1, 1), r0 = R.range(5, 8), r1 = r1, f = R.range(-0.45, 0.4), wob = R.range(0, TAU), on = false, x = 0, h = 0, age = 0 };
            }
            t = 0;
            popped = false;
        }

        private (double x, double y) fuseTip() => (can.x + sin(can.a) * (R0 + 2.5), can.y - cos(can.a) * (R0 + 2.5));
        private double thin(Puff b) => smooth(2.5 + b.f, 3.9 + b.f * 0.6, t);
        private double radius(Puff b) => (b.r0 + (b.r1 - b.r0) * (1 - exp(-b.age / 0.28))) * (1 + 0.05 * sin(t * 3 + b.wob)) * (1 + 0.35 * thin(b));

        public override void update(double dt, Opts o)
        {
            t += dt;
            step(can, dt, (x, sp) =>
            {
                // a clink: a few bright specks and a puff of dust
                for (var i = 0; i < 3; i++) ps.spawn(P.SPARK, x, -1, R.range(-70, 70), -R.range(40, 110), R.range(0.06, 0.14));
                for (var i = 0; i < 3; i++) ps.spawn(P.DUST, x + R.range(-2, 2), -0.5, R.sign() * R.range(10, 40), -R.range(4, 14), R.range(0.3, 0.55), GRIT[2], R.range(1.4, 2.4));
            });
            if (t < POP)
            {
                // the fuse: sparks spitting off its tip, quicker as it burns down, and a thread of smoke
                var (fx, fy) = fuseTip();
                var hurry = smooth(POP - 0.4, POP, t);
                if (R.chance((26 + 50 * hurry) * dt)) ps.spawn(P.SPARK, fx, fy, R.range(-50, 50), -R.range(30, 100), R.range(0.08, 0.18));
                if (R.chance(8 * dt)) ps.spawn(P.VAPOUR, fx, fy - 1, R.range(-4, 4), -R.range(10, 18), R.range(0.5, 0.8), C[5], R.range(1, 1.8));
            }
            else if (!popped)
            {
                popped = true;
                // the pop: a flash, a soft light that dies fast, sparks and grit, the canister jolted
                lights.add(can.x, -9, 64, C[6], 0.75, 0.22);
                lights.add(can.x, -5, 22, WHITE, 0.7, 0.06);
                for (var i = 0; i < 30; i++)
                {
                    double a = R.range(-Math.PI - 0.35, 0.35), sp = R.range(120, 300);
                    ps.spawn(P.SPARK, can.x, -5, cos(a) * sp, sin(a) * sp - 40, R.range(0.15, 0.4));
                }
                for (var i = 0; i < 26; i++)
                {
                    var u = R.range(-1, 1);
                    double a = -Math.PI / 2 + u * 0.9, sp = R.range(80, 220) * (1 - 0.35 * Math.Abs(u));
                    ps.spawn(P.GRIT, can.x + u * 4, -1, cos(a) * sp, sin(a) * sp, R.range(0.9, 1.6), R.pick(GRIT), R.chance(0.35) ? 2 : 1);
                }
                can.vy = -95;
                can.vx = R.range(-25, 25);
                can.va = R.sign() * 9;
                can.rest = false;
            }
            // the cloud: lobes slide out low, slow, then rise as they billow; a breeze takes them late on
            var wind = 6 * smooth(1.8, 3.2, t);
            foreach (var b in lobes)
            {
                if (!b.on)
                {
                    if (t < b.t0) continue;
                    b.on = true;
                    b.x = can.x + R.range(-2, 2);
                    b.h = 1;
                }
                b.age += dt;
                b.vx -= b.vx * 2.4 * dt;
                // rollers hug the floor for a while; everything rises as it billows, gently
                var lift = b.kind == 0 ? 14 * smooth(0.7, 1.6, b.age) : b.kind == 1 ? 3 + 9 * smooth(0.8, 1.8, b.age) : b.kind == 2 ? 6 + 12 * smooth(0.3, 1.4, b.age) : 10 * smooth(0.8, 1.6, b.age);
                b.vh += lift * dt;
                b.vh -= b.vh * 1.6 * dt;
                b.x += (b.vx + wind) * dt;
                b.h = Math.Max(0, b.h + b.vh * dt);
                // thinning, it sheds wisps that drift off
                var k = thin(b);
                if (k > 0.12 && k < 0.85 && R.chance(1.8 * dt))
                {
                    var r = radius(b);
                    var life = Math.Min(R.range(1, 1.6), META.duration - 0.15 - t);
                    if (life > 0.3) ps.spawn(P.VAPOUR, b.x + R.range(-r, r) * 0.5, -(b.h + r * 1.4), wind + R.range(-6, 10), -R.range(8, 20), life, C[4], r * R.range(0.3, 0.45));
                }
            }
            // the spent canister keeps smoking a little
            if (t > POP + 0.5 && t < 4.1 && R.chance(4 * dt)) ps.spawn(P.VAPOUR, can.x, can.y - 3, R.range(-3, 3), -R.range(8, 16), R.range(0.6, 0.9), C[4], R.range(1.5, 2.5));
            ps.update(dt);
            cull(ps, X0, Y0, X1, Y1);
            fadeEdges(ps, X0, X1, 20, Y1);
            lights.update(dt);
        }

        public override void drawBack(Painter p, double tt, Opts o)
        {
            ps.draw(p, "back");
            clouds(p, true);
        }

        public override void draw(Painter p, double tt, Opts o)
        {
            // the canister: live with its fuse burning, then spent; it fades as the last smoke clears
            var fade = 1 - smooth(4.3, 4.8, t);
            if (fade > 0) drawCanister(p, K, can, t < POP, fade);
            if (t < POP)
            {
                var (fx, fy) = fuseTip();
                p.px(fx, fy, sin(t * 50) > 0 ? WHITE : sparks[1]);
                p.glow(fx, fy, 6, sparks[2], 0.45 + 0.2 * sin(t * 37));
            }
            clouds(p, false);
            ps.draw(p, "front");
            // the flash of the pop
            var u = t - POP;
            if (u >= 0 && u < 0.067)
            {
                p.circle(can.x, -5, 6.5, C[5]);
                p.circle(can.x, -5, 4.5, WHITE);
            }
            if (u >= 0 && u < 0.16) flare(p, can.x, -5, 22 * (1 - u / 0.16), 1 - u / 0.16, new[] { C[3], C[4], C[5], C[6] });
            if (u >= 0 && u < 0.35) pool(p, can.x, 1, 50, 8, C[6], 0.5 * (1 - u / 0.35));
            lights.draw(p);
        }

        // far lobes behind, near ones in front; each a cel-shaded ball: a lit crescent on top, a mid tone, a dark underside.
        // The cloud is lit from above, so lobes low in it sit in its shadow a step darker; anything nearing the top of the
        // canvas thins out
        private void clouds(Painter p, bool back)
        {
            var on = new List<Puff>();
            foreach (var b in lobes)
                if (b.on) on.Add(b);
            if (on.Count == 0) return;
            double top = 0;
            foreach (var b in on) top = Math.Min(top, -(b.h + radius(b) * 1.92));
            var half = new List<Puff>();
            foreach (var b in on)
                if ((b.d < -0.35) == back) half.Add(b);
            foreach (var b in sort(half, (m, n2) => m.d - n2.d))
            {
                var r = radius(b);
                var y = -(b.h + r * 0.92) + b.d * 2.5;
                var k = thin(b);
                var a = Math.Min(1, b.age / 0.05) * pow(1 - k, 1.4) * 0.97 * (1 - smooth(-OY + 34, -OY + 6, y - r));
                if (a <= 0.01) continue;
                var shade = (y - top) / Math.Max(20, -top) > 0.55 ? 1 : 0;
                lobe(p, b.x, y, r, SM, SM, 0, 0, a, b.d, Math.Min(2, shade + (k > 0.6 ? 1 : 0)), 1);
            }
        }

        // a round canister turned by its roll: dark metal lit from the top left, a red band, an outline, and a fuse on top
        // while it's live (spent, its cap is blown off)
        private static void drawCanister(Painter p, int[] K, Can c, bool live, double a)
        {
            double ca = cos(c.a), sa = sin(c.a);
            p.shade(c.x - R0 - 2, c.y - R0 - 2, c.x + R0 + 2, c.y + R0 + 2, (px, py, out_) =>
            {
                double dx = px - c.x, dy = py - c.y, d = hypot(dx, dy);
                if (d > R0 + 1) return 0;
                out_.a = a;
                if (d > R0) return OUTLINE;
                double v = -dx * sa + dy * ca, lit = -(dx * 0.6 + dy * 0.8) / R0;
                if (Math.Abs(v) < 0.9) return BAND[lit > 0.3 ? 2 : lit > -0.4 ? 1 : 0];
                if (d < R0 * 0.5 && lit > 0.45) return K[4];
                return K[lit > 0.5 ? 3 : lit > 0 ? 2 : lit > -0.5 ? 1 : 0];
            });
            double cx = c.x + sa * R0, cy = c.y - ca * R0;
            if (live) p.line(cx, cy, cx + sa * 2.5, cy - ca * 2.5, FUSE, a);
            else p.dot(cx, cy, K[0], a);
        }
    }
}
