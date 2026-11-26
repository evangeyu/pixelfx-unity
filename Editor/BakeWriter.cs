// Writes what Baker.bake() makes, the way hgame's tools/pixelfx/bake.mjs writes it: <out>/<name>/{<name>_color.png,
// <name>_light.png (only when the effect has light), <name>.json}. And BakeList.run(), the C# twin of running bake.mjs
// over a bake_list.json: the same config, the same defaults, the same output. Effects not ported yet (not in
// FxRegistry) are reported and skipped, so the JS bake can still make them during the migration.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace PixelFx.Editor
{
    public static class BakeWriter
    {
        /// <summary>RGBA bytes, top row first, as a PNG.</summary>
        public static byte[] png(int w, int h, byte[] rgba)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            try
            {
                // a texture's first row is the bottom one
                var flipped = new byte[rgba.Length];
                var row = w * 4;
                for (var y = 0; y < h; y++) Buffer.BlockCopy(rgba, y * row, flipped, (h - 1 - y) * row, row);
                tex.LoadRawTextureData(flipped);
                tex.Apply(false, false);
                return tex.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        /// <summary>Write a bake into outRoot/name/.</summary>
        public static string write(BakeResult r, string outRoot)
        {
            var dir = Path.Combine(outRoot, r.name);
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, $"{r.name}_color.png"), png(r.sheetW, r.sheetH, r.color));
            if (r.hasLight) File.WriteAllBytes(Path.Combine(dir, $"{r.name}_light.png"), png(r.sheetW, r.sheetH, r.light));
            File.WriteAllText(Path.Combine(dir, $"{r.name}.json"), r.json);
            return dir;
        }
    }

    public static class BakeList
    {
        public sealed class Report
        {
            public readonly List<string> baked = new List<string>();
            /// <summary>Entries whose effect isn't ported yet: the JS bake still makes those.</summary>
            public readonly List<string> skipped = new List<string>();
            public readonly List<string> failed = new List<string>();
            public readonly List<string> lines = new List<string>();
            public string outRoot;
        }

        private static object value(JToken v)
        {
            switch (v.Type)
            {
                case JTokenType.Integer: return (double)(long)v;
                case JTokenType.Float: return (double)v;
                case JTokenType.Boolean: return (bool)v;
                case JTokenType.String: return (string)v;
                case JTokenType.Null: return null;
                case JTokenType.Array:
                {
                    var a = (JArray)v;
                    var allStrings = true;
                    foreach (var x in a)
                        if (x.Type != JTokenType.String) allStrings = false;
                    if (allStrings)
                    {
                        var s = new string[a.Count];
                        for (var i = 0; i < s.Length; i++) s[i] = (string)a[i];
                        return s;
                    }
                    var o = new object[a.Count];
                    for (var i = 0; i < o.Length; i++) o[i] = value(a[i]);
                    return o;
                }
                case JTokenType.Object:
                {
                    var o = new Opts();
                    foreach (var kv in (JObject)v) o[kv.Key] = value(kv.Value);
                    return o;
                }
                default: return v.ToString();
            }
        }

        private static double? optNum(JObject e, string k) => e.TryGetValue(k, out var v) && v.Type != JTokenType.Null ? (double?)v : null;

        /// <summary>
        /// Bake every entry of a bake_list.json (or only those named, by name or pixelfx id). outOverride: an output folder
        /// instead of the config's "out". dry: render and report, write nothing.
        /// </summary>
        public sealed class Config
        {
            public string outRoot;
            public readonly List<BakeEntry> entries = new List<BakeEntry>();
        }

        // Reads bake_list.json: defaults merged into each entry, names checked. Paths resolve against the config's folder.
        public static Config load(string configPath, string outOverride = null)
        {
            configPath = Path.GetFullPath(configPath);
            var config = JObject.Parse(File.ReadAllText(configPath));
            var configDir = Path.GetDirectoryName(configPath);
            string rel(string p) => Path.IsPathRooted(p) ? p : Path.GetFullPath(Path.Combine(configDir, p));
            var cfg = new Config { outRoot = rel(outOverride ?? (string)config["out"] ?? "../../hgameUnity/Assets/RawResources/Effect/PixelFx") };
            var defaults = new JObject { ["pixelsPerUnit"] = 32, ["facing"] = "right", ["maxSheet"] = 2048, ["padding"] = 1 };
            if (config["defaults"] is JObject d)
                foreach (var kv in d) defaults[kv.Key] = kv.Value;
            var names = new HashSet<string>();
            foreach (JObject e0 in (JArray)config["effects"] ?? new JArray())
            {
                var e = (JObject)defaults.DeepClone();
                foreach (var kv in e0) e[kv.Key] = kv.Value;
                if (e["name"] == null || e["name"].Type == JTokenType.Null) e["name"] = ((string)e["id"]).Replace('/', '_').Replace('-', '_');
                var name = (string)e["name"];
                if (!Baker.validName(name)) throw new ArgumentException($"entry name \"{name}\" must be lowercase letters, digits and _");
                if (!names.Add(name)) throw new ArgumentException($"duplicate entry name \"{name}\"");
                cfg.entries.Add(new BakeEntry
                {
                    id = (string)e["id"],
                    name = name,
                    facing = (string)e["facing"],
                    fps = optNum(e, "fps"),
                    seed = optNum(e, "seed"),
                    options = e["options"] is JObject oo ? (Opts)value(oo) : null,
                    palettePreset = (string)e["palettePreset"],
                    end = optNum(e, "end"),
                    fadeOut = optNum(e, "fadeOut"),
                    pixelsPerUnit = optNum(e, "pixelsPerUnit") ?? 32,
                    maxSheet = (int)(optNum(e, "maxSheet") ?? 2048),
                    padding = (int)(optNum(e, "padding") ?? 1),
                });
            }
            return cfg;
        }

        public static Report run(string configPath, IReadOnlyCollection<string> only = null, string outOverride = null, bool dry = false)
        {
            var cfg = load(configPath, outOverride);
            var rep = new Report { outRoot = cfg.outRoot };
            foreach (var be in cfg.entries)
            {
                string id = be.id, name = be.name;
                if (only != null && only.Count > 0 && !only.Contains(id) && !only.Contains(name)) continue;
                if (!FxRegistry.has(id))
                {
                    rep.skipped.Add(name);
                    rep.lines.Add($"{name,-28} {id,-28} not ported yet: bake it with bake.mjs");
                    continue;
                }
                try
                {
                    var r = Baker.bake(be, FxRegistry.all[id]);
                    if (r.warning != null) rep.lines.Add(r.warning);
                    if (!dry) BakeWriter.write(r, rep.outRoot);
                    rep.baked.Add(name);
                    rep.lines.Add($"{name,-28} {id,-28} {r.frames,3} frames  {r.sprites,3} sprites  {r.sheetW}x{r.sheetH}  fill {Math.Round(r.fill * 100)}%{(r.hasLight ? "" : "  (no light)")}");
                }
                catch (Exception ex)
                {
                    rep.failed.Add(name);
                    rep.lines.Add($"{name}  FAILED: {ex}");
                }
            }
            return rep;
        }
    }
}
