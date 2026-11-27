// The dithered light ramp and the streaked, knotted disc texture are adapted from Sprite Fusion's open-source
// black hole (https://www.spritefusion.com/pixel-art-vfx/black-hole), MIT License, Copyright (c) 2026 Hugo Duprez.
// port-of: src/fx/arcane/portal.js@ddd71b9bd069b29ec4fb839fb5c2e200815794bb
using System;
using static PixelFx.Px;
using static PixelFx.Effects.ArcaneLib;

namespace PixelFx.Effects
{
    public sealed class Portal : Effect
    {
        public const string ID = "arcane/portal";

        private static readonly Meta META = new Meta
        {
            name = "Portal",
            desc = "An upright rift: fibrous spiral arms wind down into the dark, a lit rim wobbles, motes and streaks are pulled in, the floor glows.",
            tags = new[] { "arcane", "portal", "rift", "teleport", "magic", "ground", "loop" },
            size = new double[] { 152, 116 },
            origin = new double[] { 76, 106 },
            duration = D,
            loop = true,
            fps = 30,
            bg = "ground",
            options = new Opts { ["palette"] = PAL.arcane, ["width"] = 17.0, ["height"] = 29.0, ["seed"] = 4.0 },
        };

        public override Meta meta => META;

        private const double D = 2.4;

        private static double wrapPi(double a) => a - TAU * Math.Floor((a + Math.PI) / TAU);

        private readonly struct Setup
        {
            public readonly int[] C;
            public readonly double rx, ry, ph, S, CY, spot0, spot1;

            public Setup(double t, Opts o)
            {
                C = fit(o.colors("palette"), 8);
                rx = o.num("width");
                ry = o.num("height");
                ph = t / D;
                S = o.num("seed");
                CY = -(ry + 5);
                spot0 = ph * TAU * 2 - 0.6;
                spot1 = ph * TAU * 2 + Math.PI - 0.6;
            }

            // the rim's radius (1 = the oval) at angle th: slow noise rolling round it, plus a three-lobed breath
            public double rim(double th) => 1 + 0.05 * tileNoise((th / TAU) * 10 + ph * 10, ph * 4, 10, 4, S) + 0.018 * sin(th * 3 - ph * TAU * 2);

            // where a point at angle th and radius rho (1 = the rim) sits; outside, the field widens so motes come from round about
            public (double x, double y) at(double th, double rho)
            {
                double outv = Math.Max(0, rho - 1), k = Math.Min(1, rho);
                return (cos(th) * (k * rx + outv * 21), Math.Min(-1, CY + sin(th) * (k * ry + outv * 16)));
            }

            // two hot spots chase round the rim with the spin, and a key light sits at the top left
            public double hot(double th) => Math.Max(exp(-pow(wrapPi(th - spot0), 2) / 0.12), 0.85 * exp(-pow(wrapPi(th - spot1), 2) / 0.08)) + 0.35 * Math.Max(0, cos(th + 2.3));
        }

        // the rift itself: the dark well, the fibrous arms winding down into it, the lit rim
        private static void rift(Painter p, in Setup s)
        {
            var C = s.C;
            double rx = s.rx, ry = s.ry, ph = s.ph, CY = s.CY;
            var stCopy = s;
            p.shade(-rx - 4, CY - ry - 4, rx + 4, CY + ry + 4, (x, y, o) =>
            {
                double u = x / rx, v = (y - CY) / ry, r = hypot(u, v);
                if (r == 0) r = 1e-6;
                double th = Math.Atan2(v, u), R0 = stCopy.rim(th);
                double g = hypot(u / rx, v / ry) / r, e = (r - R0) / g, h = stCopy.hot(th);
                if (e > 2.5) return 0;
                // outside the rim: a coloured line where it's lit, a dark one elsewhere, a faint halo past it
                if (e > 1.5)
                {
                    if (h > 0.6) { o.c = C[3]; o.a = 0.5; }
                    return 0;
                }
                if (e > 0.5)
                {
                    o.c = h > 0.5 ? C[4] : C[2];
                    return 0;
                }
                if (e > -0.5)
                {
                    o.c = h > 0.42 ? WHITE : C[6];
                    o.k = 0.25 + 0.4 * h;
                    return 0;
                }
                // inside, in ramp steps: clean depth bands falling away to a dark well; three thin bright arms and three
                // faint ones on a log spiral, flowing inward a turn a loop, with knots of light running down them; the light
                // that spills in round the rim
                double d = r / R0, z = -log(Math.Max(0.02, d)), phi = 3 * th + 6.5 * z - TAU * 3 * ph;
                double c1 = 0.5 + 0.5 * cos(phi), c2 = 0.5 + 0.5 * cos(phi + Math.PI + 0.6 * z), lit = pow(d, 1.5), sink = smooth(0.2, 0.62, d);
                double knot = pow(Math.Max(0, cos(4 * z - phi / 3 + TAU * 5 * ph)), 6);
                double st = smooth(0.4, 0.7, d) + 0.6 * smooth(0.8, 0.95, d);
                double crest = pow(c1, 16) * (0.6 + 5.6 * lit) * (1 + 0.5 * knot) * sink;
                st += crest + pow(c1, 5) * 1.1 * lit;
                st += pow(c2, 18) * (0.3 + 1.8 * lit) * sink;
                // rings of the tunnel shrinking away down the well, two a loop
                st += pow(0.5 + 0.5 * cos(TAU * (z * 1.5 - ph * 2)), 20) * 1.3 * sink * (1 - 0.5 * c1);
                // fine strands between the arms, a step brighter than the dark they run through
                st += pow(0.5 + 0.5 * cos(3 * phi + 2 * z + 1.3), 10) * 1.1 * lit * sink;
                st += 2.2 * pow(smooth(0.8, 1, d), 2) * (0.75 + 0.45 * h);
                o.c = tone(C, st / 7, x, y, 0, 0.65);
                if (crest > 2.2) o.k = 0.12 + 0.05 * crest;
                return 0;
            });
        }

        // specks of light deep in the well, swept round with the arms and sinking towards the far end
        private static void well(Painter p, in Setup s)
        {
            var stCopy = s;
            var C = s.C;
            double rx = s.rx, ry = s.ry, ph = s.ph, S = s.S, CY = s.CY, t = ph * D;
            cycle(t, D, 18, S * 7 + 5, g => g.range(1.1, 1.8), (age, life, r, _) =>
            {
                double q = age / life, th = r.range(0, TAU) + q * 2.6, rho = 0.92 * (1 - ease.inQuad(q) * 0.9), R0 = stCopy.rim(th);
                double x = cos(th) * rho * R0 * rx, y = CY + sin(th) * rho * R0 * ry, tw = sin(ph * TAU * r.Int(14, 22) + r.range(0, TAU));
                double a = Math.Min(1, q * 6) * (rho > 0.25 ? 1 : rho / 0.25);
                if (tw > -0.3) p.dot(x, y, rho > 0.6 && tw > 0.6 ? WHITE : rho > 0.45 ? C[6] : C[5], a);
            });
        }

        // motes riding round just outside the rim, sinking in as they go
        private static void orbit(Painter p, in Setup s)
        {
            var C = s.C;
            double rx = s.rx, ry = s.ry, ph = s.ph, S = s.S, CY = s.CY;
            for (var i = 0; i < 7; i++)
            {
                double k = (ph * 2 + i / 7.0) % 1, th = ((i * 2.39 + S) % TAU) + ph * TAU * 2 + k * 2.5, rho = 1.2 + 0.35 * ((i * 0.618) % 1) - 0.3 * ease.inQuad(k);
                double x = cos(th) * rho * rx, y = CY + sin(th) * rho * ry, a = Math.Min(1, sin(k * Math.PI) * 2.2);
                mote(p, x, y, -sin(th) * rx * 10, cos(th) * ry * 10, i % 3 != 0 ? C[6] : WHITE, 0.6, a, 0.3);
            }
        }

        // motes and streaks pulled in from round about, spinning faster as they fall; inside they sink into the dark
        private static void infall(Painter p, in Setup s)
        {
            var stCopy = s;
            var C = s.C;
            double ph = s.ph, S = s.S, t = ph * D;
            cycle(t, D, 60, S * 7 + 1, g => g.range(0.3, 0.5), (age, life, r, _) =>
            {
                double a0 = r.range(0, TAU), d0 = r.range(1.8, 3), spin = r.range(0.8, 1.8) * (r.chance(0.8) ? 1 : 0.35), size = r.range(0.8, 1.5), hue = r.next();
                (double x, double y) pos(double qv) => stCopy.at(a0 + spin * qv * qv, d0 * (1 - pow(qv, 1.4)));
                var q = age / life;
                var (x, y) = pos(q);
                var (x2, y2) = pos(Math.Min(1, q + 0.015));
                double vx = (x2 - x) / (0.015 * life), vy = (y2 - y) / (0.015 * life);
                double rho = d0 * (1 - pow(q, 1.4)), R0 = stCopy.rim(a0 + spin * q * q), fade = Math.Min(1, q * 5);
                if (rho > R0 + 0.06) mote(p, x, y, vx, vy, hue < 0.25 ? WHITE : hue < 0.55 ? C[6] : hue < 0.8 ? C[5] : C[4], hue < 0.8 ? size : size * 1.4, fade, hue < 0.8 ? 0.4 : 0.15);
                else if (rho > 0.3) p.dot(x, y, rho > 0.65 ? C[6] : C[5], rho);
            });
            cycle(t, D, 12, S * 7 + 2, g => g.range(0.36, 0.5), (age, life, r, _) =>
            {
                double a0 = r.range(0, TAU), d0 = r.range(2.3, 3), spin = r.range(0.2, 0.5);
                double qc = Math.Sqrt(1 - 1.05 / d0), q = age / life;
                (double x, double y) pos(double qv) => stCopy.at(a0 + spin * qv * qv, d0 * (1 - qv * qv));
                if (q < qc)
                {
                    var (x, y) = pos(q);
                    var (x2, y2) = pos(q + 0.015);
                    streak(p, x, y, (x2 - x) / (0.015 * life), (y2 - y) / (0.015 * life), C[6], Math.Min(1, q * 5));
                }
                else
                {
                    // it hits the rim: a pinprick of white
                    var k = 1 - (q - qc) / (1 - qc);
                    var (x, y) = pos(qc);
                    if (k > 0.55) p.px(x, y, WHITE);
                    p.glow(x, y, 7, C[6], 0.6 * k * k);
                }
            });
        }

        // grit and sparks skating in along the floor, lifting into the foot of the rift
        private static void skaters(Painter p, in Setup s)
        {
            var C = s.C;
            double ph = s.ph, S = s.S, CY = s.CY, ry = s.ry, t = ph * D, foot = CY + ry;
            cycle(t, D, 14, S * 7 + 3, g => g.range(0.7, 1.1), (age, life, r, _) =>
            {
                int side = r.sign();
                double x0 = side * r.range(22, 50), y0 = -1 - r.range(0, 1.5), q = age / life, e = ease.inCubic(q);
                double x = x0 * (1 - e), y = y0 + (foot + 2) * smooth(0.55, 1, q);
                double xb = x0 * (1 - ease.inCubic(Math.Max(0, q - 0.04))), yb = y0 + (foot + 2) * smooth(0.55, 1, q - 0.04);
                var big = r.chance(0.3);
                mote(p, x, y, (x - xb) * 25, (y - yb) * 25, big ? C[6] : C[5], big ? 0.9 : 0.6, Math.Min(1, q * 4) * (1 - smooth(0.85, 1, q)), 0.3);
            });
        }

        private static void floor(Painter p, in Setup s)
        {
            var C = s.C;
            var pulse = 0.85 + 0.15 * sin(s.ph * TAU * 2);
            for (var x = -36; x <= 36; x++)
            {
                double u = Math.Abs(x + 0.5) / 36, a = (u < 0.55 ? 1 : 1 - (u - 0.55) / 0.45) * (0.8 + 0.2 * pulse);
                p.dot(x, 0, u < 0.2 ? WHITE : u < 0.5 ? C[6] : C[5], a);
                if (u < 0.3) p.dot(x, 1, u < 0.15 ? C[5] : C[4], u < 0.15 ? 1 : 0.5);
            }
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var s = new Setup(t, o);
            floor(p, in s);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var s = new Setup(t, o);
            var C = s.C;
            double CY = s.CY, rx = s.rx, ry = s.ry, ph = s.ph, pulse = 0.85 + 0.15 * sin(ph * TAU * 2);
            rift(p, in s);
            well(p, in s);
            orbit(p, in s);
            infall(p, in s);
            skaters(p, in s);
            // light comes off the rim, not the void: a big soft pool, a halo hugging the rim, hot spots that shine, the floor lit
            p.glow(0, CY, ry * 5, C[4], 0.17 * pulse);
            p.glow(0, CY, ry * 2.6, C[4], 0.1 * pulse);
            for (var i = 0; i < 16; i++)
            {
                double th = ((double)i / 16) * TAU, R0 = s.rim(th) * 1.08;
                p.glow(cos(th) * R0 * rx, CY + sin(th) * R0 * ry, 15, C[4], 0.15 * pulse);
            }
            p.glow(cos(s.spot0) * s.rim(s.spot0) * rx, CY + sin(s.spot0) * s.rim(s.spot0) * ry, 16, C[6], 0.42);
            p.glow(cos(s.spot1) * s.rim(s.spot1) * rx, CY + sin(s.spot1) * s.rim(s.spot1) * ry, 16, C[6], 0.42);
            for (var i = -3; i <= 3; i++) p.glow(i * 7, -1, 16, C[5], 0.12 * pulse);
        }
    }
}
