// port-of: src/fx/holy/divine-shield.js@0fb54d67ab10c4b06c3255562c441a709480fbe2
using System;
using System.Collections.Generic;
using static PixelFx.Px;
using static PixelFx.Effects.HolyLib;

namespace PixelFx.Effects
{
    public sealed class DivineShield : Effect
    {
        public const string ID = "holy/divine-shield";

        private static readonly Meta META = new Meta
        {
            name = "Divine shield",
            desc = "A bubble of gold light round the character: a bright rim and a thin gold film, meridians turning like a slow globe, a sheen sweeping across and sparkles winking on it.",
            tags = new[] { "holy", "shield", "bubble", "barrier", "buff", "character", "loop" },
            size = new double[] { 88, 84 },
            origin = new double[] { 44, 68 },
            duration = 2.4,
            loop = true,
            fps = 30,
            bg = "ground",
            actor = 2,
            options = new Opts { ["palette"] = GOLD, ["radius"] = 29.0, ["seed"] = 8.0 },
        };

        public override Meta meta => META;

        private static readonly Pose BRACE = Pose.of("turn", 0.7, "crouch", 3, "lean", 1, "fx", 5, "fy", -33, "bx", 10, "by", -20, "ffx", 4, "fbx", -2);
        private static readonly Act ACT = new Act
        {
            onBody = true,
            poses = new List<Key>
            {
                new Key(0, BRACE),
                new Key(0.6, BRACE.with(Pose.of("crouch", 4))),
                new Key(1.2, BRACE.with(Pose.of("fy", -35, "crouch", 3))),
                new Key(1.8, BRACE.with(Pose.of("crouch", 4))),
                new Key(2.4, BRACE),
            },
        };

        public override Act act => ACT;

        private const double CY = -22, TILT = 0.34, FLOOR_SY = 0.26;
        private const int N = 4;

        // a point of the sphere (lat, lon) seen from a little above: screen x, y and depth z (> 0 faces us)
        private static (double x, double y, double z) onSphere(double r, double lat, double lon)
        {
            double X = r * cos(lat) * sin(lon), Y = r * sin(lat), Z = r * cos(lat) * cos(lon);
            return (X, CY - (Y * cos(TILT) - Z * sin(TILT)), Y * sin(TILT) + Z * cos(TILT));
        }

        // the sheen: a diagonal band crossing the bubble once a loop, then a rest
        private static double sheen(double t, double T) => -1.7 + 3.4 * clamp(((t / T) % 1) / 0.55);

        private struct LatticePx
        {
            public double x, y, f;
            public bool hot;
        }

        private static void lattice(Painter p, double t, Opts o, bool back)
        {
            var C = fit(o.colors("palette"), 8);
            double r = o.num("radius"), T = META.duration, phi = (t / T) * (Math.PI / N), sw = sheen(t, T);
            var seen = new Dictionary<int, LatticePx>();
            // gather the lines' pixels first, so each is drawn once
            void dot(double x, double y, double z)
            {
                if ((z < 0) != back) return;
                var key = (int)Math.Floor(x) * 1000 + (int)Math.Floor(y);
                double f = Math.Abs(z) / r, q = (x - (y - CY)) / (r * 1.414);
                var hot = Math.Abs(q - sw) < 0.12;
                var has = seen.TryGetValue(key, out var v);
                if (!has || f < v.f) seen[key] = new LatticePx { x = x, y = y, f = f, hot = hot || (has && v.hot) };
            }
            // meridians, turning
            for (var k = 0; k < 2 * N; k++)
            {
                var lon = phi + (k * Math.PI) / N;
                for (var lat = -Math.PI / 2; lat <= Math.PI / 2; lat += 0.7 / r)
                {
                    var pt = onSphere(r, lat, lon);
                    dot(pt.x, pt.y, pt.z);
                }
            }
            // the equator
            for (double lon = 0; lon < TAU; lon += 0.7 / r)
            {
                var pt = onSphere(r, 0, lon);
                dot(pt.x, pt.y, pt.z);
            }
            // behind: faint and broken. In front: bright where the surface turns away, a translucent wash of gold
            // where it faces us, so the character still shows through
            foreach (var px in seen.Values)
            {
                if (back) p.blend(px.x, px.y, C[4], 0.32);
                else if (px.hot) p.px(px.x, px.y, WHITE);
                else if (px.f < 0.4) p.px(px.x, px.y, C[6]);
                else p.blend(px.x, px.y, px.f < 0.7 ? C[6] : C[5], px.f < 0.7 ? 0.8 : 0.55);
            }
        }

        private static void film(Painter p, double t, Opts o, bool back)
        {
            var C = fit(o.colors("palette"), 8);
            double r = o.num("radius"), sw = sheen(t, META.duration);
            p.each(-r - 1, CY - r - 1, r + 1, CY + r + 1, (x, y, sx, sy) =>
            {
                var d = hypot(x, y - CY) / r;
                if (d >= 1) return;
                double q = (x - (y - CY)) / (r * 1.414), hot = Math.Max(0, 1 - Math.Abs(q - sw) / 0.22);
                var a = (back ? 0.07 : 0.03) + 0.26 * pow(d, 6) + 0.2 * hot * (back ? 0.3 : 1);
                p.blendPx(sx, sy, hot > 0.5 && !back ? C[6] : C[5], a);
            });
        }

        public override void drawBack(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double r = o.num("radius"), rf = Math.Sqrt(r * r - CY * CY);
            film(p, t, o, true);
            lattice(p, t, o, true);
            // where it meets the floor: the far half of a bright seal
            oval(p, 0, 0, rf, rf * FLOOR_SY, C[5], 0.8, FAR);
            p.glow(0, CY, r * 1.1, C[4], 0.14);
        }

        public override void draw(Painter p, double t, Opts o)
        {
            var C = fit(o.colors("palette"), 8);
            double r = o.num("radius"), T = META.duration, rf = Math.Sqrt(r * r - CY * CY);
            var A = o.get("actor") as Actor;
            // the bubble lights the character from all round
            if (A != null) foreach (var pt in shapeOf(A).out_) p.light(pt.x, pt.y, C[5], 0.3);
            film(p, t, o, false);
            lattice(p, t, o, false);
            // the rim: bright where the light sits (top left) and where the sheen crosses it
            var sw = sheen(t, T);
            for (int j = 0, n = (int)Math.Ceiling(r * TAU * 1.4); j < n; j++)
            {
                double g = ((double)j / n) * TAU, x = cos(g) * r, y = CY + sin(g) * r, q = (x - (y - CY)) / (r * 1.414);
                double lit = cos(g + 2.36);
                var hot = Math.Abs(q - sw) < 0.15;
                p.dot(x, y, hot || lit > 0.75 ? WHITE : lit > -0.2 ? C[6] : C[5], 1);
                p.dot(cos(g) * (r - 1), CY + sin(g) * (r - 1), C[4], 0.35 + 0.3 * lit);
            }
            p.glowRing(0, CY, r, 6, C[4], 0.32);
            // where the meridians cross the equator, and at the pole they all turn round, the lattice catches the light
            var phi = (t / T) * (Math.PI / N);
            for (var k = 0; k < 2 * N; k++)
            {
                var pt = onSphere(r, 0, phi + (k * Math.PI) / N);
                if (pt.z < r * 0.15) continue;
                p.px(pt.x, pt.y, WHITE);
                if (pt.z > r * 0.45)
                {
                    p.blend(pt.x + 1, pt.y, C[6], 0.7);
                    p.blend(pt.x - 1, pt.y, C[6], 0.7);
                    p.blend(pt.x, pt.y + 1, C[6], 0.7);
                    p.blend(pt.x, pt.y - 1, C[6], 0.7);
                }
                p.glow(pt.x, pt.y, 4, C[5], 0.3);
            }
            var pole = onSphere(r, Math.PI / 2, 0);
            sparkle(p, pole.x, pole.y, 2 + round(1.5 + 1.5 * sin((t / T) * TAU * 2)), WHITE, C[6], 0.45);
            // two glints chase each other round the rim
            for (var oi = 0; oi < 2; oi++)
            {
                var g = (t / T) * TAU + oi * Math.PI + 0.8;
                sparkle(p, cos(g) * r, CY + sin(g) * r, 2, WHITE, C[6], 0.4);
            }
            // a bubble's shine: a bright curl up on the left, a dot under it, a faint one low on the right
            for (var g = 3.55; g < 4.2; g += 0.04) p.px(cos(g) * r * 0.74, CY + sin(g) * r * 0.74, g > 3.7 && g < 4.05 ? WHITE : C[6]);
            p.px(cos(3.4) * r * 0.62, CY + sin(3.4) * r * 0.62, WHITE);
            for (var g = 0.45; g < 0.8; g += 0.05) p.dot(cos(g) * r * 0.8, CY + sin(g) * r * 0.8, C[5], 0.6);
            // the near half of the floor seal and a pool of light
            oval(p, 0, 0, rf, rf * FLOOR_SY, colorFn(g => sin(g) > 0.6 ? WHITE : C[6]), 1, NEAR);
            for (var i = -2; i <= 2; i++) p.glow(i * rf * 0.5, 0, 12, C[4], 0.18);
            // sparkles winking on its skin as it turns, motes rising inside
            cycle(t, T, 9, o.num("seed"), g => g.range(0.35, 0.6), (age, life, R, _) =>
            {
                var pt = onSphere(r, R.range(-1.2, 1.3), R.range(0, TAU) + phi);
                var k = sin((age / life) * Math.PI);
                if (pt.z < 0) return;
                sparkle(p, pt.x, pt.y, 1 + 2.5 * k * R.range(0.6, 1), WHITE, C[6], 0.45 * k);
            });
            cycle(t, T, 12, o.num("seed") + 1, g => g.range(1.2, 2.2), (age, life, R, _) =>
            {
                double x0 = R.range(-0.7, 0.7) * r, u = age / life, x = x0 + sin(u * 6 + R.range(0, 6)) * 2, y = CY + r * 0.75 - u * r * 1.4;
                if (hypot(x, y - CY) > r - 2) return;
                p.dot(x, y, u < 0.5 ? C[6] : C[5], sin(u * Math.PI));
                p.light(x, y, C[5], 0.4 * sin(u * Math.PI));
            });
        }
    }
}
