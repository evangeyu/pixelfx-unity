// The Tools/PixelFx menus: bake the project's bake list and build prefabs, check every effect, preview the bake list as
// contact sheets, freeze the golden data of new effects. Paths come from PixelFxSettings.
// new in C#, not in pixelfx
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PixelFx.Editor
{
    public static class Menus
    {
        public const string LogTag = "[PixelFx]";

        [MenuItem("Tools/PixelFx/Bake All and Build Prefabs", false, 0)]
        public static void bakeAndBuildAll()
        {
            if (!bake()) return;
            PrefabBuilder.buildAll();
        }

        [MenuItem("Tools/PixelFx/Bake All Only", false, 1)]
        public static void bakeOnly()
        {
            bake();
            AssetDatabase.Refresh();
        }

        [MenuItem("Tools/PixelFx/Build All Prefabs", false, 2)]
        public static void buildAll() => PrefabBuilder.buildAll();

        [MenuItem("Tools/PixelFx/Build Selected Prefabs", false, 3)]
        public static void buildSelected() => PrefabBuilder.buildSelected();

        [MenuItem("Tools/PixelFx/Check Every Effect", false, 20)]
        public static void checkAll()
        {
            List<CheckReport> reports;
            try
            {
                EditorUtility.DisplayProgressBar("PixelFx", "Checking every effect...", 0.5f);
                reports = FxTools.check();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            var text = FxTools.summary(reports);
            var fails = reports.Count(r => !r.ok);
            var warns = reports.Count(r => r.notes.Count > 0);
            if (fails > 0) Debug.LogError($"{LogTag} check failed\n{text}");
            else if (warns > 0) Debug.LogWarning($"{LogTag} check passed, with notes\n{text}");
            else Debug.Log($"{LogTag} check passed\n{text}");
            EditorUtility.DisplayDialog("PixelFx check", $"{reports.Count} effects: {reports.Count - fails} passed, {fails} failed, {warns} with notes\nSee the Console", "OK");
        }

        [MenuItem("Tools/PixelFx/Preview Bake List (Contact Sheets)", false, 21)]
        public static void previewAll()
        {
            if (!configured()) return;
            BakeList.Config config;
            try
            {
                config = BakeList.load(PixelFxSettings.bakeList);
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogTag} can't read {PixelFxSettings.bakeList}: {ex}");
                return;
            }
            var dir = PixelFxSettings.records;
            var written = new List<string>();
            var skipped = new List<string>();
            try
            {
                for (var i = 0; i < config.entries.Count; i++)
                {
                    var entry = config.entries[i];
                    EditorUtility.DisplayProgressBar("PixelFx", $"Preview {entry.name}", (float)i / config.entries.Count);
                    if (!FxRegistry.has(entry.id))
                    {
                        skipped.Add(entry.name);
                        continue;
                    }
                    try
                    {
                        written.Add(FxTools.writeEntrySheet(entry, Path.Combine(dir, entry.name + ".png")));
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"{LogTag} preview of {entry.name} failed: {ex}");
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            var log = $"{LogTag} wrote {written.Count} contact sheets to {dir}";
            if (skipped.Count > 0) log += $"\nnot in FxRegistry, skipped: {string.Join(", ", skipped)}";
            Debug.Log(log);
            if (written.Count > 0) EditorUtility.RevealInFinder(written[0]);
        }

        /// <summary>Freezes the effects that have no golden data yet (a new effect, once it looks right); never overwrites.</summary>
        [MenuItem("Tools/PixelFx/Freeze New Golden Data", false, 22)]
        public static void freezeNewGolden()
        {
            var ids = FxTools.unfrozen();
            if (ids.Count == 0)
            {
                EditorUtility.DisplayDialog("PixelFx golden data", "Every effect has golden data", "OK");
                return;
            }
            var list = string.Join("\n", ids);
            if (!EditorUtility.DisplayDialog("PixelFx golden data", $"Freeze every frame these {ids.Count} effects draw now; GoldenTests compares against them from then on:\n{list}", "Freeze", "Cancel")) return;
            List<Golden.Frozen> frozen;
            try
            {
                EditorUtility.DisplayProgressBar("PixelFx", "Freezing golden data...", 0.5f);
                frozen = FxTools.freezeGolden(ids);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            var lines = frozen.Select(f => $"{f.id}: {f.variants} variants, {f.frames} frames");
            Debug.Log($"{LogTag} froze the golden data of {frozen.Count} effects into {FxTools.goldenRoot}\n{string.Join("\n", lines)}");
        }

        private static bool configured()
        {
            if (!string.IsNullOrEmpty(PixelFxSettings.bakeList)) return true;
            Debug.LogError($"{LogTag} PixelFxSettings.bakeList isn't set: set it from an [InitializeOnLoad] class in the project (see Editor/PixelFxSettings.cs)");
            return false;
        }

        // Bakes the bake list; true when at least one entry baked.
        private static bool bake()
        {
            if (!configured()) return false;
            BakeList.Report report;
            try
            {
                EditorUtility.DisplayProgressBar("PixelFx", "Baking...", 0.5f);
                report = BakeList.run(PixelFxSettings.bakeList);
            }
            catch (Exception ex)
            {
                Debug.LogError($"{LogTag} can't read {PixelFxSettings.bakeList}: {ex}");
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            var text = string.Join("\n", report.lines);
            var head = $"{LogTag} baked into {report.outRoot}: {report.baked.Count} baked, {report.failed.Count} failed";
            if (report.failed.Count > 0) Debug.LogError($"{head}\n{text}");
            else Debug.Log($"{head}\n{text}");
            return report.baked.Count > 0;
        }
    }
}
