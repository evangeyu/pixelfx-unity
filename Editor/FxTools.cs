// The C# twins of pixelfx's tools for a Unity project: check (tools/check.mjs) and render (tools/render.mjs contact
// sheets), over the effects in FxRegistry. Menus belong to the project using the package; these are what they call.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using static PixelFx.Px;

namespace PixelFx.Editor
{
    public static class FxTools
    {
        /// <summary>The C# source of an effect class (a .cs file named after it, in Assets or Packages), or null.</summary>
        public static string sourceOf(Type t)
        {
            foreach (var guid in AssetDatabase.FindAssets($"{t.Name} t:MonoScript"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == t.Name) return File.ReadAllText(path);
            }
            return null;
        }

        /// <summary>Check effects (all registered ones when ids is empty).</summary>
        public static List<CheckReport> check(IReadOnlyCollection<string> ids = null)
        {
            var o = new List<CheckReport>();
            foreach (var id in FxRegistry.all.Keys.OrderBy(x => x, StringComparer.Ordinal))
            {
                if (ids != null && ids.Count > 0 && !ids.Contains(id)) continue;
                var make = FxRegistry.all[id];
                o.Add(Check.run(id, make, sourceOf(make().GetType())));
            }
            return o;
        }

        /// <summary>One line per effect, then the totals, as check.mjs prints them.</summary>
        public static string summary(IReadOnlyList<CheckReport> reps)
        {
            var lines = reps.Select(r => r.ToString()).ToList();
            int fails = reps.Count(r => !r.ok), warns = reps.Count(r => r.notes.Count > 0);
            lines.Add($"\n{reps.Count} effects: {reps.Count - fails} pass, {fails} fail, {warns} with warnings");
            return string.Join("\n", lines);
        }

        /// <summary>Render an effect's contact sheet to a PNG file (every frame with all). Returns the path written.</summary>
        public static string writeContactSheet(string id, string path, RenderOpts o = null, bool all = false, int? zoom = null)
        {
            if (!FxRegistry.all.TryGetValue(id, out var make)) throw new ArgumentException($"{id} isn't ported (not in FxRegistry)");
            var img = Preview.contactSheet(id, make, o, all, 16, zoom);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, BakeWriter.png(img.w, img.h, img.data));
            return path;
        }

        /// <summary>
        /// Contact sheet of a bake_list entry as it will be baked: its fps, seed, options and palettePreset, mirrored when it
        /// faces left (end/fadeOut not applied). Returns the path written.
        /// </summary>
        public static string writeEntrySheet(BakeEntry be, string path, int? zoom = null)
        {
            if (!FxRegistry.all.TryGetValue(be.id, out var make)) throw new ArgumentException($"{be.id} isn't ported (not in FxRegistry)");
            var options = be.options != null ? be.options.clone() : new Opts();
            if (be.palettePreset != null)
            {
                if (!PAL.byName.TryGetValue(be.palettePreset, out var pal)) throw new ArgumentException($"unknown palettePreset \"{be.palettePreset}\"");
                options["palette"] = pal;
            }
            var r = renderFrames(make, new RenderOpts { fps = be.fps, seed = be.seed, options = options, shown = true });
            if (be.facing == "left")
                foreach (var f in r.frames) mirrorRgba(f.color, r.w, r.h);
            var m = make().meta;
            var img = Preview.contactSheet(be.id, m, r, 16, 1600, zoom, $"{be.name}  {be.id}  {be.facing.ToUpperInvariant()}  {r.frames.Count}F");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, BakeWriter.png(img.w, img.h, img.data));
            return path;
        }

        /// <summary>This package's Tests/Golden (where GoldenTests reads the golden data).</summary>
        public static string goldenRoot => Path.GetFullPath("Packages/com.pixelfx.unity/Tests/Golden");

        /// <summary>The registered effects that have no golden data yet.</summary>
        public static List<string> unfrozen() =>
            FxRegistry.all.Keys.Where(id => !File.Exists(Golden.jsonPath(goldenRoot, id))).OrderBy(x => x, StringComparer.Ordinal).ToList();

        /// <summary>
        /// Freeze golden data for ids (effect ids or categories); null or empty: the effects without golden data. An effect that
        /// is frozen already is refrozen only with overwrite (on purpose: it accepts every pixel it now draws).
        /// </summary>
        public static List<Golden.Frozen> freezeGolden(IReadOnlyCollection<string> ids = null, bool overwrite = false)
        {
            var root = goldenRoot;
            var o = new List<Golden.Frozen>();
            foreach (var id in FxRegistry.all.Keys.OrderBy(x => x, StringComparer.Ordinal))
            {
                if (ids != null && ids.Count > 0 && !ids.Any(p => id == p || id.StartsWith(p + "/", StringComparison.Ordinal))) continue;
                if (!overwrite && File.Exists(Golden.jsonPath(root, id))) continue;
                var f = Golden.freeze(id, FxRegistry.all[id]);
                Golden.write(f, root);
                o.Add(f);
            }
            return o;
        }

        static void mirrorRgba(byte[] px, int w, int h)
        {
            for (var y = 0; y < h; y++)
                for (int a = y * w, b = a + w - 1; a < b; a++, b--)
                    for (var c = 0; c < 4; c++)
                    {
                        var t = px[a * 4 + c];
                        px[a * 4 + c] = px[b * 4 + c];
                        px[b * 4 + c] = t;
                    }
        }
    }
}
