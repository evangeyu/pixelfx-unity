using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static PixelFx.Px;
using static PixelFx.Tests.Fixture;

namespace PixelFx.Tests
{
    /// <summary>
    /// The baker against its golden bakes (Tests/Golden/bake.json: the json text and the SHA-1 of each sheet's RGBA bytes).
    /// The FreezeBakes test writes them. By default only the json's header
    /// is compared (the pixels are GoldenTests' business); PFX_GOLDEN_STRICT=1 compares the whole json and the sheets.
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
            // new in C#
            ["frost_bolt"] = new BakeEntry { id = "ice/frost-bolt", name = "frost_bolt" },
        };

        private static string GoldenPath => Path.GetFullPath($"{PackageRoot}/Tests/Golden/bake.json");

        private static JObject Golden_() => File.Exists(GoldenPath) ? JObject.Parse(File.ReadAllText(GoldenPath)) : new JObject();

        public static IEnumerable<string> Names() => Entries.Keys;

        private static string Sha1(byte[] b)
        {
            using var sha = System.Security.Cryptography.SHA1.Create();
            return BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }

        [TestCaseSource(nameof(Names))]
        public void SameAsBakeMjs(string name)
        {
            var want = Golden_()[name];
            if (want == null) Assert.Fail($"{name} has no golden bake: run the FreezeBakes test");
            var e = Entries[name];
            var r = Baker.bake(e, FxRegistry.all[e.id]);
            var json = (string)want["json"];
            if (!GoldenTests.Strict)
            {
                // pixels may move a little across platforms: the header must stay, the sprites, timeline and sheets may change
                JObject a = JObject.Parse(r.json), b = JObject.Parse(json);
                foreach (var k in new[] { "sprites", "timeline", "sheet" })
                {
                    a.Remove(k);
                    b.Remove(k);
                }
                Assert.That(JToken.DeepEquals(a, b), $"bake json header differs:\n--- C#\n{a}\n--- golden\n{b}");
                Assert.That(r.hasLight, Is.EqualTo(want["light"].Type != JTokenType.Null), "has a light sheet");
                return;
            }
            if (r.json != json)
            {
                var i = 0;
                while (i < r.json.Length && i < json.Length && r.json[i] == json[i]) i++;
                string near(string s) => s.Substring(Math.Max(0, i - 60), Math.Min(120, s.Length - Math.Max(0, i - 60)));
                Assert.Fail($"json differs at char {i}:\n--- now\n{near(r.json)}\n--- golden\n{near(json)}");
            }
            var size = (JArray)want["colorSize"];
            Assert.That(new[] { r.sheetW, r.sheetH }, Is.EqualTo(new[] { (int)size[0], (int)size[1] }), "sheet size");
            Assert.That(Sha1(r.color), Is.EqualTo((string)want["color"]), "color sheet");
            if (want["light"].Type == JTokenType.Null) Assert.That(r.light, Is.Null, "no light sheet");
            else Assert.That(Sha1(r.light), Is.EqualTo((string)want["light"]), "light sheet");
        }

        /// <summary>Adds the golden bakes of entries that have none (PFX_FREEZE=all: every entry, on purpose only).</summary>
        [Test, Explicit]
        public void FreezeBakes()
        {
            var all = Environment.GetEnvironmentVariable("PFX_FREEZE") == "all";
            var gold = Golden_();
            foreach (var kv in Entries)
            {
                if (!all && gold[kv.Key] != null) continue;
                var r = Baker.bake(kv.Value, FxRegistry.all[kv.Value.id]);
                gold[kv.Key] = new JObject
                {
                    ["json"] = r.json,
                    ["color"] = Sha1(r.color),
                    ["colorSize"] = new JArray(r.sheetW, r.sheetH),
                    ["light"] = r.light != null ? Sha1(r.light) : null,
                    ["lightSize"] = r.light != null ? new JArray(r.sheetW, r.sheetH) : null,
                };
                TestContext.WriteLine($"froze {kv.Key}");
            }
            File.WriteAllText(GoldenPath, gold.ToString(Newtonsoft.Json.Formatting.None));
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
