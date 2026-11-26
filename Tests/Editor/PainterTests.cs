using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static PixelFx.Px;
using static PixelFx.Tests.Fixture;

namespace PixelFx.Tests
{
    /// <summary>
    /// The painter against the JS core: each case of Tools~/ref.mjs's PAINTER_CASES draws into a 48 x 40 frame from a
    /// placement, and the SHA-1 of both buffers must match the fixture's. The shape table is ref.mjs's, in its order.
    /// </summary>
    public class PainterTests
    {
        private static readonly int[] R = ramp(PAL.fire);

        // ref.mjs drawCase's callbacks
        private static readonly Ink dcol = colorFn(d => at(R, 1 - d));
        private static readonly Amount dalpha = alphaFn((d, a) => 1 - d * 0.6 + Math.Sin(a) * 0.1);
        private static readonly Ink vcol = colorFn((v, a) => Math.Cos(a * 3) > 0 ? R[2 + (int)Math.Floor(v * 4)] : R[7]);
        private static readonly Ink uvcol = colorFn((u, v) => at(R, 1 - u * 0.5 - v * 0.4));
        private static readonly Amount ualpha = alphaFn(u => Math.Min(1, u * 2));
        private static readonly Amount taper = alphaFn(u => 6 * Math.Sin(Math.PI * u));
        private static readonly Ink ucol = colorFn(u => mix(R[2], WHITE, u));
        private static readonly Ink xycol = colorFn((x, y) => (i32(Math.Floor(x) + Math.Floor(y)) & 1) != 0 ? R[5] : R[3]);
        private static readonly Func<double, bool> far = g => Math.Sin(g) < 0;

        private static readonly (bool flip, double angle, double fade)[] Placements =
        {
            (false, 0, 0), (true, 0, 0), (false, 0.6, 0), (true, -2.2, 0), (false, 0, 0.55),
        };

        private static readonly Action<Painter>[] Shapes =
        {
            p => p.circle(0, 0, 9, hex("#ff4020")),
            p => p.circle(3, -2, 7, dcol, dalpha),
            p => p.circle(1, 1, 0.4, hex("#ffffff")),
            p => p.ellipse(0, 2, 14, 5, dcol),
            p => p.ring(0, 0, 12, 3, vcol),
            p => p.arc(0, 0, 15, 5, -2.5, 0.9, uvcol, ualpha),
            p => p.arc(0, 0, 15, taper, -1, 2, hex("#a0e0ff")),
            p => p.line(-18, -12, 16, 9, ucol),
            p => p.line(10, -15, -12, 14, hex("#ffee88"), 0.5),
            p => p.beam(-14, 6, 15, -8, 5, uvcol),
            p => p.rect(-10, -6, 17, 9, hex("#40c060"), 0.7),
            p => p.poly(new[] { new double[] { -12, 8 }, new double[] { 0, -14 }, new double[] { 13, 6 }, new double[] { 2, 1 } }, xycol),
            p => p.tri(-5, -5, 9, -2, 1, 11, hex("#8040ff")),
            p => p.glow(0, 0, 16, hex("#ff8a2a"), 0.8),
            p => p.glowLine(-15, 10, 14, -11, 6, hex("#3f8cff"), 0.6),
            p => p.glowRing(0, 0, 11, 4, hex("#ffd84a"), 0.7),
            p => p.disc(-3, 2, 9, hex("#7b6f72"), 0.5),
            p => p.disc(4, -3, 6, dcol, dalpha),
            p => p.dot(5, 5, hex("#ffffff"), 0.4),
            p => p.blend(-6, 4, hex("#20a0ff"), 0.6),
            p => p.text("LV 12!", -18, -10, hex("#ffe066"), new TextOpts { font = "mini", scale = 2, outline = hex("#140c18"), align = "left" }),
            p => p.text("GO", 0, -6, xycol, new TextOpts { font = "big", align = "center", shadow = hex("#000000") }),
            p => p.sprite(new[] { "..##..", ".#oo#.", "#oOOo#", ".#oo#." }, new Dictionary<char, string> { ['#'] = "#222034", ['o'] = "#f0b424", ['O'] = "#fff6c4" }, -6, -4, new SpriteOpts { scale = 2 }),
            p => sparkle(p, 2, -3, 7, hex("#9bdcff"), hex("#2f7fcc"), 0.6),
            p => flare(p, 0, 0, 14, 0.5, PAL.holy),
            p => band(p, 0, 4, 16, 0.3, 4, 0.9, PAL.ice, far, true),
            p => crystal(p, 0, 12, 26, 9, 4, PAL.ice, new CrystalOpts { glint = 0.4 }),
            p => crystal(p, 6, 10, 14, 6, -3, PAL.arcane, new CrystalOpts { a = 0.7 }),
        };

        internal static string Sha1(int[] buf)
        {
            var bytes = new byte[buf.Length * 4];
            Buffer.BlockCopy(buf, 0, bytes, 0, bytes.Length);
            using var sha = SHA1.Create();
            var h = sha.ComputeHash(bytes);
            var sb = new StringBuilder(40);
            foreach (var b in h) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        [Test]
        public void ShapesMatchJs()
        {
            var ck = new Checks();
            var cases = (JArray)Core["painter"];
            Assert.That(cases.Count, Is.EqualTo(Placements.Length * Shapes.Length), "painter cases in core.json");
            foreach (var c in cases)
            {
                int pi = I(c["pi"]), si = I(c["si"]);
                var pl = Placements[pi];
                var f = createFrame(48, 40);
                var p = painterFor(f);
                p.place(24, 22, pl.flip, pl.angle);
                if (pl.fade != 0) p.fade = pl.fade;
                Shapes[si](p);
                string hc = Sha1(f.color), hl = Sha1(f.light);
                ck.That(hc == (string)c["c"] && hl == (string)c["l"], $"{(string)c["name"]}: color {(hc == (string)c["c"] ? "ok" : "DIFF")}, light {(hl == (string)c["l"] ? "ok" : "DIFF")}");
            }
            ck.Done();
        }

        [Test]
        public void TextWidth()
        {
            Assert.That(textWidth("LV 12!"), Is.EqualTo(3 + 1 + 3 + 1 + 2 + 1 + 3 + 1 + 3 + 1 + 1));
            Assert.That(textWidth(""), Is.EqualTo(0));
            Assert.That(textWidth("ab", "big"), Is.EqualTo(5 + 1 + 5));
        }

        [Test]
        public void CompositeRoundsLikeUint8Clamped()
        {
            Assert.That(u8(0.5), Is.EqualTo(0));
            Assert.That(u8(1.5), Is.EqualTo(2));
            Assert.That(u8(2.5), Is.EqualTo(2));
            Assert.That(u8(254.6), Is.EqualTo(255));
            Assert.That(u8(-3), Is.EqualTo(0));
            Assert.That(u8(double.NaN), Is.EqualTo(0));
            Assert.That(u8(300), Is.EqualTo(255));
        }
    }
}
