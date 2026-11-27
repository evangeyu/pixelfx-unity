// Turns baked sheets (Tools/PixelFx/Bake only) into prefabs: slice the sheets, a frame-by-frame AnimationClip, an
// AnimatorController, then <prefabRoot>/<name>.prefab (an Animator on the root; Art/Color and Art/Light sprite renderers
// with the two shared materials), and last the constants file (PixelFxSettings.catalogPath). Animator-driven, so a host's
// time scale, start offset and pooling work on it as on any animated prefab.
// new in C#, not in pixelfx
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PixelFx.Editor
{
    public static class PrefabBuilder
    {
        public const string ArtPath = "Art";
        public const string ColorPath = "Art/Color";
        public const string LightPath = "Art/Light";
        public const string ColorPrefix = "c";
        public const string LightPrefix = "l";
        public const string ColorMaterial = "PixelFx_Color";
        public const string LightMaterial = "PixelFx_Light";

        /// <summary>Every baked effect under PixelFxSettings.bakeRoot.</summary>
        public static void buildAll()
        {
            AssetDatabase.Refresh();
            build(findJsons(SheetImporter.root.TrimEnd('/')));
        }

        /// <summary>The selected effect folders, json files or sheets under PixelFxSettings.bakeRoot.</summary>
        public static void buildSelected()
        {
            AssetDatabase.Refresh();
            var jsonPaths = new SortedSet<string>();
            foreach (var guid in Selection.assetGUIDs)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.IsValidFolder(path)) jsonPaths.UnionWith(findJsons(path));
                else if (path.StartsWith(SheetImporter.root))
                {
                    var json = path.EndsWith(".json") ? path : SheetImporter.jsonPathOf(path);
                    if (File.Exists(json)) jsonPaths.Add(json);
                }
            }
            if (jsonPaths.Count == 0)
            {
                EditorUtility.DisplayDialog("PixelFx", $"Select effect folders, json files or sheets under {SheetImporter.root}", "OK");
                return;
            }
            build(jsonPaths.ToList());
        }

        public static void build(List<string> jsonPaths)
        {
            var built = new List<BakeJson>();
            var failures = new List<string>();
            try
            {
                var colorMaterial = ensureMaterial(ColorMaterial, PixelFxSettings.colorShader);
                var lightMaterial = ensureMaterial(LightMaterial, PixelFxSettings.lightShader);
                ensureFolder(PixelFxSettings.prefabRoot);
                for (var i = 0; i < jsonPaths.Count; i++)
                {
                    var jsonPath = jsonPaths[i];
                    EditorUtility.DisplayProgressBar("PixelFx", jsonPath, (float)i / jsonPaths.Count);
                    try
                    {
                        built.Add(buildOne(jsonPath, colorMaterial, lightMaterial));
                    }
                    catch (Exception e)
                    {
                        failures.Add($"{jsonPath}: {e.Message}");
                        Debug.LogException(e);
                    }
                }
                writeCatalog();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
            var message = $"built {built.Count} prefabs, {failures.Count} failed";
            if (failures.Count > 0) Debug.LogError($"{Menus.LogTag} {message}\n{string.Join("\n", failures)}");
            else Debug.Log($"{Menus.LogTag} {message}: {string.Join(", ", built.Select(d => d.name))}");
        }

        private static BakeJson buildOne(string jsonPath, Material colorMaterial, Material lightMaterial)
        {
            var data = SheetImporter.readJson(jsonPath) ?? throw new InvalidOperationException("can't read the json");
            if (data.format != BakeJson.SupportedFormat)
                throw new InvalidOperationException($"json format {data.format}; this builder reads format {BakeJson.SupportedFormat}");
            if (data.fps <= 0 || data.timeline == null || data.timeline.Length == 0)
                throw new InvalidOperationException("the json has no fps or timeline");
            var directory = Path.GetDirectoryName(jsonPath)?.Replace('\\', '/');
            var colorSprites = sliceSheet($"{directory}/{data.name}_color.png", data, ColorPrefix);
            var lightSprites = data.hasLight ? sliceSheet($"{directory}/{data.name}_light.png", data, LightPrefix) : null;
            var clip = saveClip($"{directory}/{data.name}.anim", data, colorSprites, lightSprites);
            var controller = saveController($"{directory}/{data.name}.controller", clip);
            savePrefab(data, controller, colorSprites, lightSprites, colorMaterial, lightMaterial);
            return data;
        }

        private static Sprite[] sliceSheet(string sheetPath, BakeJson data, string prefix)
        {
            var importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter ?? throw new InvalidOperationException($"no sheet at {sheetPath}");
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            // keep each sprite's id across rebakes, so clips and prefabs that point at it stay valid
            var oldIds = new Dictionary<string, GUID>();
            foreach (var old in provider.GetSpriteRects()) oldIds[old.name] = old.spriteID;
            var rects = new SpriteRect[data.sprites.Length];
            for (var i = 0; i < rects.Length; i++)
            {
                var sprite = data.sprites[i];
                var name = $"{data.name}_{prefix}{i}";
                rects[i] = new SpriteRect
                {
                    name = name,
                    rect = new Rect(sprite.rect[0], sprite.rect[1], sprite.rect[2], sprite.rect[3]),
                    alignment = SpriteAlignment.Custom,
                    pivot = new Vector2(sprite.pivot[0], sprite.pivot[1]),
                    spriteID = oldIds.TryGetValue(name, out var id) ? id : GUID.Generate(),
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.spritePixelsPerUnit = data.pixelsPerUnit;
            importer.SaveAndReimport();

            var byName = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToDictionary(s => s.name);
            var sprites = new Sprite[rects.Length];
            for (var i = 0; i < rects.Length; i++)
                if (!byName.TryGetValue(rects[i].name, out sprites[i]))
                    throw new InvalidOperationException($"{sheetPath} has no {rects[i].name} after slicing");
            return sprites;
        }

        private static AnimationClip saveClip(string clipPath, BakeJson data, Sprite[] colorSprites, Sprite[] lightSprites)
        {
            var clip = new AnimationClip { name = data.name, frameRate = data.fps };
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve(ColorPath, typeof(SpriteRenderer), "m_Sprite"), keys(data, colorSprites));
            if (lightSprites != null)
                AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve(LightPath, typeof(SpriteRenderer), "m_Sprite"), keys(data, lightSprites));
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = data.loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(clip, clipPath);
                return clip;
            }
            EditorUtility.CopySerialized(clip, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(clip);
            return existing;
        }

        // A key where the sprite changes (repeats merged), and one more at the end so the clip lasts frameCount / fps and
        // the last frame shows for its full time.
        private static ObjectReferenceKeyframe[] keys(BakeJson data, Sprite[] sprites)
        {
            var list = new List<ObjectReferenceKeyframe>();
            var last = -2;
            for (var frame = 0; frame < data.timeline.Length; frame++)
            {
                var index = data.timeline[frame];
                if (index == last) continue;
                last = index;
                list.Add(new ObjectReferenceKeyframe { time = (float)frame / data.fps, value = index >= 0 ? sprites[index] : null });
            }
            var tail = data.timeline[data.timeline.Length - 1];
            list.Add(new ObjectReferenceKeyframe { time = data.clipLength, value = tail >= 0 ? sprites[tail] : null });
            return list.ToArray();
        }

        private static AnimatorController saveController(string controllerPath, AnimationClip clip)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) return AnimatorController.CreateAnimatorControllerAtPathWithClip(controllerPath, clip);
            var stateMachine = controller.layers[0].stateMachine;
            var state = stateMachine.defaultState ?? stateMachine.AddState(clip.name);
            state.motion = clip;
            stateMachine.defaultState = state;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void savePrefab(BakeJson data, AnimatorController controller, Sprite[] colorSprites, Sprite[] lightSprites, Material colorMaterial, Material lightMaterial)
        {
            var root = new GameObject(data.name);
            try
            {
                var animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var art = new GameObject(ArtPath).transform;
                art.SetParent(root.transform, false);
                addLayer(art, "Color", colorMaterial, 0, firstSprite(data, colorSprites));
                if (lightSprites != null) addLayer(art, "Light", lightMaterial, 1, firstSprite(data, lightSprites));
                PrefabUtility.SaveAsPrefabAsset(root, $"{PixelFxSettings.prefabRoot}/{data.name}.prefab", out var success);
                if (!success) throw new InvalidOperationException("saving the prefab failed");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void addLayer(Transform parent, string name, Material material, int sortingOrder, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = sortingOrder;
            renderer.sprite = sprite;
        }

        private static Sprite firstSprite(BakeJson data, Sprite[] sprites)
        {
            foreach (var index in data.timeline)
                if (index >= 0) return sprites[index];
            return null;
        }

        private static Material ensureMaterial(string name, string shaderName)
        {
            ensureFolder(PixelFxSettings.materialRoot);
            var path = $"{PixelFxSettings.materialRoot}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = UnityEngine.Shader.Find(shaderName) ?? throw new InvalidOperationException($"no shader {shaderName}");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void ensureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            ensureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>The bake json files under a folder: &lt;name&gt;/&lt;name&gt;.json.</summary>
        public static List<string> findJsons(string folder)
        {
            if (!Directory.Exists(folder)) return new List<string>();
            return Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories)
                .Select(p => p.Replace('\\', '/'))
                .Where(p => Path.GetFileNameWithoutExtension(p) == Path.GetFileName(Path.GetDirectoryName(p)))
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>The first line of the constants file.</summary>
        public static string catalogHeader = "// Written by the Tools/PixelFx menus from the baked json files: don't edit.";

        /// <summary>The doc comment of each effect's class in the constants file.</summary>
        public static Func<BakeJson, string> catalogSummary = d => $"pixelfx {d.id}, {(d.loop ? "loop" : "one-shot")}, faces {(d.facing == "left" ? "left" : "right")}";

        /// <summary>
        /// Rewrites the constants file from every baked json under bakeRoot that has a prefab (not only those built now, so
        /// building a selection keeps the others). Unchanged text isn't written.
        /// </summary>
        public static void writeCatalog()
        {
            var path = PixelFxSettings.catalogPath;
            if (string.IsNullOrEmpty(path)) return;
            var all = findJsons(SheetImporter.root.TrimEnd('/'))
                .Select(SheetImporter.readJson)
                .Where(d => d != null && File.Exists($"{PixelFxSettings.prefabRoot}/{d.name}.prefab"))
                .ToList();
            var code = new StringBuilder();
            code.AppendLine(catalogHeader);
            code.AppendLine($"namespace {PixelFxSettings.catalogNamespace}");
            code.AppendLine("{");
            code.AppendLine($"    public static class {PixelFxSettings.catalogClass}");
            code.AppendLine("    {");
            for (var i = 0; i < all.Count; i++)
            {
                var d = all[i];
                if (i > 0) code.AppendLine();
                code.AppendLine($"        /// <summary>{catalogSummary(d)}</summary>");
                code.AppendLine($"        public static class {pascal(d.name)}");
                code.AppendLine("        {");
                code.AppendLine($"            public const string Path = \"{PixelFxSettings.prefabLoadPrefix}{d.name}\";");
                code.AppendLine($"            public const float Duration = {literal(d.clipLength)};");
                code.AppendLine($"            public const float HitAt = {literal(d.hitAt)};");
                code.AppendLine($"            public const bool Loop = {(d.loop ? "true" : "false")};");
                code.AppendLine("        }");
            }
            code.AppendLine("    }");
            code.AppendLine("}");
            ensureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            var text = code.ToString().Replace("\r\n", "\n");
            if (File.Exists(path) && File.ReadAllText(path).Replace("\r\n", "\n") == text) return;
            File.WriteAllText(path, text);
            AssetDatabase.ImportAsset(path);
        }

        private static string pascal(string snake)
        {
            var name = string.Concat(snake.Split('_').Where(p => p.Length > 0).Select(p => char.ToUpperInvariant(p[0]) + p.Substring(1)));
            return char.IsDigit(name[0]) ? $"Fx{name}" : name;
        }

        private static string literal(float value) => value.ToString("0.######", CultureInfo.InvariantCulture) + "f";
    }
}
