using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static PixelFx.Px;
using static PixelFx.Tests.Fixture;

namespace PixelFx.Tests
{
    /// <summary>
    /// The C# baker against hgame's tools/pixelfx/bake.mjs: the same entries must give the very same json text and the same
    /// sheet pixels (Tests/Fixtures/bake/bake.json: the JS json, and the SHA-1 of each sheet's RGBA bytes).
    /// </summary>
    public class BakeTests
    {
        private static readonly Dictionary<string, BakeEntry> Entries = new Dictionary<string, BakeEntry>
        {
            ["hit_spark"] = new BakeEntry { id = "impacts/hit-spark", name = "hit_spark" },
            ["small_explosion"] = new BakeEntry { id = "explosions/small-explosion", name = "small_explosion", end = 1.5 },
            ["hit_spark_left"] = new BakeEntry { id = "impacts/hit-spark", name = "hit_spark_left", facing = "left", fps = 24, seed = 9, options = new Opts { ["aim"] = -0.3 } },
            // hgame's bake_list.json
            ["fireball"] = new BakeEntry { id = "fire/fireball", name = "fireball" },
            ["plasma_shot"] = new BakeEntry { id = "projectiles/plasma-shot", name = "plasma_shot" },
            ["plasma_explosion"] = new BakeEntry { id = "explosions/plasma-explosion", name = "plasma_explosion" },
            ["ground_slam"] = new BakeEntry { id = "impacts/ground-slam", name = "ground_slam", end = 1.6 },
            ["heavy_cleave"] = new BakeEntry { id = "melee/heavy-cleave", name = "heavy_cleave", facing = "left" },
        };

        public static IEnumerable<string> Names() => Entries.Keys;

        private static string Sha1(byte[] b)
        {
            using var sha = System.Security.Cryptography.SHA1.Create();
            return BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }

        [TestCaseSource(nameof(Names))]
        public void SameAsBakeMjs(string name)
        {
            var want = Load("bake/bake.json")[name];
            var e = Entries[name];
            var r = Baker.bake(e, FxRegistry.all[e.id]);
            var json = (string)want["json"];
            if (r.json != json)
            {
                var i = 0;
                while (i < r.json.Length && i < json.Length && r.json[i] == json[i]) i++;
                string near(string s) => s.Substring(Math.Max(0, i - 60), Math.Min(120, s.Length - Math.Max(0, i - 60)));
                Assert.Fail($"json differs at char {i}:\n--- C#\n{near(r.json)}\n--- JS\n{near(json)}");
            }
            var size = (JArray)want["colorSize"];
            Assert.That(new[] { r.sheetW, r.sheetH }, Is.EqualTo(new[] { (int)size[0], (int)size[1] }), "sheet size");
            Assert.That(Sha1(r.color), Is.EqualTo((string)want["color"]), "color sheet");
            if (want["light"].Type == JTokenType.Null) Assert.That(r.light, Is.Null, "no light sheet");
            else Assert.That(Sha1(r.light), Is.EqualTo((string)want["light"]), "light sheet");
        }

        [Test]
        public void JsonNumbersLikeJs()
        {
            Assert.That(Json.num(0.5), Is.EqualTo("0.5"));
            Assert.That(Json.num(1.5333333333333334), Is.EqualTo("1.5333333333333334"));
            Assert.That(Json.num(100), Is.EqualTo("100"));
            Assert.That(Json.num(-0.3), Is.EqualTo("-0.3"));
            Assert.That(Json.num(0.1 + 0.2), Is.EqualTo("0.30000000000000004"));
            Assert.That(Json.num(1e-7), Is.EqualTo("1e-7"));
            Assert.That(Json.num(1e21), Is.EqualTo("1e+21"));
            Assert.That(Json.num(123456789012345680000.0), Is.EqualTo("123456789012345680000"));
            Assert.That(Json.num(5e-324), Is.EqualTo("5e-324"));
            Assert.That(Json.stringify(new JsonObj { { "a", new int[0] }, { "b", new Opts() }, { "c", new[] { 1, 2 } } }, 1), Is.EqualTo("{\n \"a\": [],\n \"b\": {},\n \"c\": [\n  1,\n  2\n ]\n}"));
        }
    }
}
