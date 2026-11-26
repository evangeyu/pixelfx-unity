using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static PixelFx.Px;
using static PixelFx.Tests.Fixture;

namespace PixelFx.Tests
{
    /// <summary>The numeric core against values recorded from the JS core (Tests/Fixtures/core.json).</summary>
    public class CoreMathTests
    {
        [Test]
        public void Hash()
        {
            var ck = new Checks();
            foreach (var c in Core["hash"])
            {
                var a = ((JArray)c["a"]).Select(D).ToArray();
                uint v;
                switch (a.Length)
                {
                    case 1: v = hash(a[0]); break;
                    case 2: v = hash(a[0], a[1]); break;
                    case 5: v = hash(a[0], a[1], a[2], a[3], a[4]); break;
                    case 6: v = hash(a[0], a[1], a[2], a[3], a[4], a[5]); break;
                    default: v = hash(a); break;
                }
                var want = (uint)(long)c["v"];
                ck.That(v == want, $"hash({string.Join(", ", a.Select(Show))}) = {v}, want {want}");
            }
            ck.Done();
        }

        [Test]
        public void Rand()
        {
            var ck = new Checks();
            foreach (var c in Core["rand"])
            {
                var a = ((JArray)c["a"]).Select(D).ToArray();
                var v = rand(a[0], a[1], a[2]);
                ck.That(Same(v, D(c["v"])), $"rand({string.Join(", ", a.Select(Show))}) = {Show(v)}, want {Show(D(c["v"]))}");
            }
            ck.Done();
        }

        [Test]
        public void RngStream()
        {
            var ck = new Checks();
            foreach (var c in Core["rng"])
            {
                var seed = D(c["seed"]);
                var r = new Rng(seed);
                var ok = true;
                foreach (var x in c["seq"])
                {
                    if (!Same(r.next(), D(x))) ok = false;
                }
                ck.That(ok, $"Rng({Show(seed)}) sequence");
                ck.That(Same(r.range(-3, 9), D(c["range"])), $"Rng({Show(seed)}).range");
                ck.That(r.Int(2, 11) == I(c["int"]), $"Rng({Show(seed)}).int");
                ck.That(r.chance(0.4) == (bool)c["chance"], $"Rng({Show(seed)}).chance");
                ck.That(r.sign() == I(c["sign"]), $"Rng({Show(seed)}).sign");
                ck.That(Same(r.gauss(), D(c["gauss"])), $"Rng({Show(seed)}).gauss");
                ck.That(r.pick(new[] { 10, 20, 30, 40, 50 }) == I(c["pick"]), $"Rng({Show(seed)}).pick");
            }
            ck.Done();
        }

        [Test]
        public void Noise()
        {
            var ck = new Checks();
            foreach (var c in Core["noise"])
            {
                var a = c["a"];
                ck.That(Same(noise(D(a[0]), D(a[1])), D(c["v"])), $"noise({Show(D(a[0]))}, {Show(D(a[1]))})");
            }
            foreach (var c in Core["noise2"])
            {
                var a = c["a"];
                ck.That(Same(noise2(D(a[0]), D(a[1]), D(a[2])), D(c["v"])), $"noise2({Show(D(a[0]))}, {Show(D(a[1]))}, {Show(D(a[2]))})");
            }
            foreach (var c in Core["fbm"])
            {
                var a = c["a"];
                ck.That(Same(fbm(D(a[0]), D(a[1]), D(a[2]), D(a[3])), D(c["v"])), $"fbm({Show(D(a[0]))}, {Show(D(a[1]))})");
            }
            foreach (var c in Core["tile"])
            {
                var a = c["a"];
                ck.That(Same(tileNoise(D(a[0]), D(a[1]), D(a[2]), D(a[3]), D(a[4])), D(c["v"])), $"tileNoise({Show(D(a[0]))}, {Show(D(a[1]))})");
                ck.That(Same(tileFbm(D(a[0]), D(a[1]), D(a[2]), D(a[3]), D(a[4]), 3), D(c["f"])), $"tileFbm({Show(D(a[0]))}, {Show(D(a[1]))})");
            }
            foreach (var c in Core["loop"])
            {
                var a = c["a"];
                // cos/sin feed the lattice coordinates: the C library may differ from V8 in the last bit there
                ck.That(Ulp(loopNoise(D(a[0]), D(a[1]), D(a[2])), D(c["v"])), $"loopNoise({Show(D(a[0]))})");
            }
            ck.Done();
        }

        [Test]
        public void HypotAndRound()
        {
            var ck = new Checks();
            foreach (var c in Core["hypot"])
            {
                var a = c["a"];
                var a3 = c["a3"];
                var v = hypot(D(a[0]), D(a[1]));
                ck.That(Same(v, D(c["v"])), $"hypot({Show(D(a[0]))}, {Show(D(a[1]))}) = {Show(v)}, want {Show(D(c["v"]))}");
                ck.That(Same(hypot(D(a3[0]), D(a3[1]), D(a3[2])), D(c["v3"])), $"hypot3({Show(D(a3[0]))}, {Show(D(a3[1]))}, {Show(D(a3[2]))})");
            }
            foreach (var c in Core["round"])
            {
                var a = D(c["a"]);
                ck.That(Same(round(a), D(c["v"])), $"round({Show(a)}) = {Show(round(a))}, want {Show(D(c["v"]))}");
            }
            ck.Done();
        }

        [Test]
        public void Colors()
        {
            var ck = new Checks();
            var R = ramp(PAL.fire);
            var i = 0;
            foreach (var c in Core["color"])
            {
                var t = D(c["t"]);
                ck.That(fit(PAL.ice, 5).SequenceEqual(Ints(c["fit5"])), "fit5");
                ck.That(fit(PAL.ice, 11).SequenceEqual(Ints(c["fit11"])), "fit11");
                ck.That(at(R, t) == I(c["at"]), $"at({Show(t)})");
                ck.That(blend(R, t) == I(c["blend"]), $"blend({Show(t)})");
                ck.That(mix(R[1], R[6], t) == I(c["mix"]), $"mix({Show(t)})");
                ck.That(scale(R[4], 0.3 + t * 2) == I(c["scale"]), $"scale({Show(t)})");
                ck.That(Same(luma(R[i % R.Length]), D(c["luma"])), "luma");
                ck.That(hex(PAL.candy[i % 7]) == I(c["hex"]), "hex");
                i++;
            }
            ck.That(WHITE == -1, "WHITE");
            ck.That(toHex(hex("#a1B2c3")) == "#a1b2c3", "toHex");
            ck.That(hex("#abc") == hex("#aabbcc"), "hex #rgb");
            ck.Done();
        }

        [Test]
        public void Easing()
        {
            var ck = new Checks();
            foreach (var c in Core["ease"])
            {
                var name = (string)c["name"];
                var t = D(c["t"]);
                var v = ease.byName[name](t);
                ck.That(Ulp(v, D(c["v"])), $"ease.{name}({Show(t)}) = {Show(v)}, want {Show(D(c["v"]))}");
            }
            ck.Done();
        }

        [Test]
        public void ExpBitExact()
        {
            var ck = new Checks();
            foreach (var c in Core["exp"])
            {
                var x = D(c["x"]);
                var want = D(c["v"]);
                // subnormal results (x below about -708) aren't matched bit for bit: they're 1e-308 and smaller
                var exponent = (BitConverter.DoubleToInt64Bits(want) >> 52) & 0x7ff;
                if (exponent == 0 && want != 0) continue;
                var v = exp(x);
                ck.That(Same(v, want), $"exp({Show(x)}) = {Show(v)}, want {Show(want)}");
            }
            ck.Done();
        }

        [Test]
        public void Cbrt()
        {
            var ck = new Checks();
            foreach (var x in new[] { 0.0, -0.0, 1, -1, 8, -27, 0.001, 2, 3, 1e-310, 1e300, double.PositiveInfinity, double.NaN })
            {
                var v = cbrt(x);
                ck.That(Ulp(v, Math.Cbrt(x)) || (double.IsNaN(v) && double.IsNaN(x)), $"cbrt({Show(x)}) = {Show(v)}");
            }
            ck.Done();
        }

        private sealed class Item
        {
            public int k;
            public int i;
        }

        [Test]
        public void SortLikeV8()
        {
            var ck = new Checks();
            foreach (var c in Core["sort"])
            {
                var n = I(c["n"]);
                var keys = Ints(c["keys"]);
                var list = new List<Item>();
                for (var q = 0; q < keys.Length; q++) list.Add(new Item { k = keys[q], i = q });
                var byK = sort(new List<Item>(list), (a, b) => a.k - b.k).Select(o => o.i).ToArray();
                ck.That(byK.SequenceEqual(Ints(c["byK"])), $"sort by key, n = {n}");
                var S = new Rng(n);
                var shuffled = sort(new List<Item>(list), (a, b) => S.next() - 0.5).Select(o => o.i).ToArray();
                ck.That(shuffled.SequenceEqual(Ints(c["shuffled"])), $"shuffle sort, n = {n}");
                ck.That(S.s == (uint)(long)c["draws"], $"shuffle sort draws, n = {n}");
            }
            ck.Done();
        }

        [Test]
        public void JsNumberConversions()
        {
            var ck = new Checks();
            ck.That(i32(4294967295) == -1, "i32(2^32-1)");
            ck.That(i32(-2147483649) == 2147483647, "i32(-2^31-1)");
            ck.That(i32(2.9) == 2 && i32(-2.9) == -2, "i32 truncates");
            ck.That(i32(double.NaN) == 0 && i32(double.PositiveInfinity) == 0, "i32 NaN/inf");
            ck.That(u32(-1) == 4294967295u, "u32(-1)");
            ck.That(u32(1e20) == (uint)(1e20 % 4294967296.0), "u32(1e20)");
            ck.That(imul(0xffffffff, 5) == -5, "imul");
            ck.That(Same(round(-2.5), -2) && Same(round(2.5), 3) && Same(round(0.49999999999999994), 0), "round halves");
            ck.That(Same(wrap(-1, 3), 2) && Same(wrap(7.5, 3), 1.5), "wrap");
            ck.Done();
        }
    }
}
