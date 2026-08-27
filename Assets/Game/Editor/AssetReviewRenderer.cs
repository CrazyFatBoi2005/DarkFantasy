using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AsciiRenderer;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Offline review pass over the third-party packs dropped in Assets/AssetReview.
    /// For every model it writes a plain shot, the same shot through the B1 ASCII
    /// material, and a row of optimisation metrics. Resumable: an already rendered
    /// model is skipped, so the pass can be re-run until <c>done</c> is reported.
    /// </summary>
    public static class AssetReviewRenderer
    {
        private const string Root = "Assets/AssetReview";
        private const string FallbackMaterialPath = "Assets/AsciiRenderer/Materials/AsciiB1.mat";
        private const int ShotSize = 512;
        private const float BudgetSeconds = 1500f;

        // Parked far from the level so no scene geometry can leak into the frame.
        private static readonly Vector3 Stage = new(10000f, 10000f, 10000f);
        private static readonly int EffectEnabledId = Shader.PropertyToID("_EffectEnabled");

        [MenuItem("Dark Fantasy/Asset Review/Render Pass (resumable)")]
        public static void RenderPass()
        {
            var outputRoot = OutputRoot();
            Directory.CreateDirectory(Path.Combine(outputRoot, "shots"));
            Directory.CreateDirectory(Path.Combine(outputRoot, "ascii"));

            var models = AssetDatabase
                .FindAssets("t:GameObject", new[] { Root })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (models.Count == 0)
            {
                Debug.LogError($"Asset review: no FBX found under {Root}.");
                return;
            }

            var asciiTemplate = ResolveAsciiTemplate();
            if (asciiTemplate == null)
            {
                Debug.LogError("Asset review: no ASCII material available, aborting.");
                return;
            }

            var rows = LoadExistingRows(outputRoot);
            var clock = Stopwatch.StartNew();
            var rendered = 0;
            var skipped = 0;
            var failed = 0;
            var index = 0;

            var rig = BuildRig();
            try
            {
                foreach (var path in models)
                {
                    index++;
                    var key = KeyFor(path);
                    var shotPath = Path.Combine(outputRoot, "shots", key + ".png");
                    var asciiPath = Path.Combine(outputRoot, "ascii", key + ".png");

                    if (rows.ContainsKey(key) && File.Exists(shotPath) && File.Exists(asciiPath))
                    {
                        skipped++;
                        continue;
                    }

                    if (clock.Elapsed.TotalSeconds > BudgetSeconds)
                    {
                        break;
                    }

                    if (EditorUtility.DisplayCancelableProgressBar(
                            "Asset review",
                            $"{index}/{models.Count}  {Path.GetFileName(path)}",
                            index / (float)models.Count))
                    {
                        break;
                    }

                    try
                    {
                        var row = Capture(path, key, rig, asciiTemplate, shotPath, asciiPath);
                        if (row != null) { rows[key] = Serialize(row); rendered++; }
                        else failed++;
                    }
                    catch (Exception exception)
                    {
                        failed++;
                        Debug.LogWarning($"Asset review: {path} failed — {exception.Message}");
                    }

                    if (rendered % 50 == 0) WriteManifest(outputRoot, rows);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                UnityEngine.Object.DestroyImmediate(rig.Root);
                WriteManifest(outputRoot, rows);
                // Put _EffectEnabled back where the scene settings want it.
                var controller = UnityEngine.Object.FindFirstObjectByType<AsciiRuntimeController>(
                    FindObjectsInactive.Include);
                if (controller != null) controller.Apply();
            }

            var remaining = models.Count - rows.Count;
            Debug.Log(
                $"Asset review: rendered {rendered}, skipped {skipped}, failed {failed}, " +
                $"remaining {remaining} of {models.Count}. " +
                (remaining <= 0 ? "DONE" : "run the pass again to continue."));
        }

        [MenuItem("Dark Fantasy/Asset Review/Clear Renders")]
        public static void ClearRenders()
        {
            var outputRoot = OutputRoot();
            foreach (var sub in new[] { "shots", "ascii" })
            {
                var dir = Path.Combine(outputRoot, sub);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }

            var manifest = Path.Combine(outputRoot, "manifest.json");
            if (File.Exists(manifest)) File.Delete(manifest);
            Debug.Log("Asset review: renders cleared.");
        }

        private static string OutputRoot() =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "assets-review", "site"));

        private static string KeyFor(string assetPath)
        {
            var relative = assetPath.Substring(Root.Length + 1);
            relative = Path.ChangeExtension(relative, null);
            var builder = new StringBuilder(relative.Length);
            foreach (var c in relative)
                builder.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '.');
            return builder.ToString();
        }

        private static Material ResolveAsciiTemplate()
        {
            // The scene controller owns the live settings; its material already carries them.
            var controller = UnityEngine.Object.FindFirstObjectByType<AsciiRuntimeController>(
                FindObjectsInactive.Include);
            if (controller != null)
            {
                controller.Apply();
                if (controller.Material != null) return controller.Material;
            }

            return AssetDatabase.LoadAssetAtPath<Material>(FallbackMaterialPath);
        }

        private readonly struct Rig
        {
            public Rig(GameObject root, Camera camera) { Root = root; Camera = camera; }
            public GameObject Root { get; }
            public Camera Camera { get; }
        }

        private static Rig BuildRig()
        {
            var root = new GameObject("~AssetReviewRig") { hideFlags = HideFlags.HideAndDontSave };
            root.transform.position = Stage;

            var cameraObject = new GameObject("Camera") { hideFlags = HideFlags.HideAndDontSave };
            cameraObject.transform.SetParent(root.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.0235f, 0.0627f, 0.0941f, 1f);
            camera.fieldOfView = 30f;
            camera.enabled = false;

            AddLight(root, new Vector3(35f, 145f, 0f), new Color(1f, 0.96f, 0.9f), 1.5f);
            AddLight(root, new Vector3(20f, -35f, 0f), new Color(0.55f, 0.65f, 0.85f), 0.55f);
            AddLight(root, new Vector3(-25f, 40f, 0f), new Color(0.7f, 0.75f, 0.85f), 0.35f);

            return new Rig(root, camera);
        }

        private static void AddLight(GameObject parent, Vector3 euler, Color color, float intensity)
        {
            var go = new GameObject("Light") { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(parent.transform, false);
            go.transform.rotation = Quaternion.Euler(euler);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
        }

        private static Dictionary<string, object> Capture(
            string assetPath,
            string key,
            Rig rig,
            Material asciiTemplate,
            string shotPath,
            string asciiPath)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (source == null) return null;

            var instance = UnityEngine.Object.Instantiate(source, rig.Root.transform);
            instance.hideFlags = HideFlags.HideAndDontSave;
            SetHideFlagsRecursive(instance.transform);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            try
            {
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) return null;

                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);

                FrameCamera(rig.Camera, bounds);
                if (!File.Exists(shotPath) || !File.Exists(asciiPath))
                {
                    // The ASCII pass lives on the URP renderer, so it applies to any camera.
                    // Toggling _EffectEnabled is the only way to get a clean plate as well.
                    asciiTemplate.SetFloat(EffectEnabledId, 0f);
                    Render(rig.Camera, shotPath);
                    asciiTemplate.SetFloat(EffectEnabledId, 1f);
                    Render(rig.Camera, asciiPath);
                }

                // The rig is parked far from the origin, so bounds are only meaningful
                // relative to the instance itself.
                var local = bounds;
                local.center -= instance.transform.position;
                return Measure(assetPath, key, instance, renderers, local);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void SetHideFlagsRecursive(Transform transform)
        {
            transform.gameObject.hideFlags = HideFlags.HideAndDontSave;
            for (var i = 0; i < transform.childCount; i++) SetHideFlagsRecursive(transform.GetChild(i));
        }

        private static void FrameCamera(Camera camera, Bounds bounds)
        {
            var radius = Mathf.Max(bounds.extents.magnitude, 0.001f);
            var distance = radius / Mathf.Sin(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.12f;
            var direction = new Vector3(0.85f, 0.55f, -1f).normalized;

            camera.transform.position = bounds.center + direction * distance;
            camera.transform.rotation = Quaternion.LookRotation(-direction, Vector3.up);
            camera.nearClipPlane = Mathf.Max(0.01f, distance - radius * 3f);
            camera.farClipPlane = distance + radius * 3f;
        }

        private static void Render(Camera camera, string outputPath)
        {
            var descriptor = new RenderTextureDescriptor(ShotSize, ShotSize)
            {
                graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB,
                depthBufferBits = 24,
                msaaSamples = 1,
                useMipMap = false,
                autoGenerateMips = false
            };

            var target = RenderTexture.GetTemporary(descriptor);
            var previousActive = RenderTexture.active;
            Texture2D readback = null;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                camera.targetTexture = null;

                RenderTexture.active = target;
                readback = new Texture2D(ShotSize, ShotSize, TextureFormat.RGBA32, false, false)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                readback.ReadPixels(new Rect(0f, 0f, ShotSize, ShotSize), 0, 0, false);
                readback.Apply(false, false);

                Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");
                File.WriteAllBytes(outputPath, readback.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
            }
        }

        private static Dictionary<string, object> Measure(
            string assetPath,
            string key,
            GameObject instance,
            Renderer[] renderers,
            Bounds bounds)
        {
            var triangles = 0;
            var vertices = 0;
            var subMeshes = 0;
            var meshes = 0;
            var hasVertexColors = false;
            var hasUv2 = false;
            var hasTangents = false;
            var readWrite = false;

            foreach (var filter in instance.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null) continue;
                meshes++;
                vertices += mesh.vertexCount;
                triangles += mesh.triangles.Length / 3;
                subMeshes += mesh.subMeshCount;
                hasVertexColors |= mesh.colors32 is { Length: > 0 };
                hasUv2 |= mesh.uv2 is { Length: > 0 };
                hasTangents |= mesh.tangents is { Length: > 0 };
                readWrite |= mesh.isReadable;
            }

            foreach (var skinned in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skinned.sharedMesh;
                if (mesh == null) continue;
                meshes++;
                vertices += mesh.vertexCount;
                triangles += mesh.triangles.Length / 3;
                subMeshes += mesh.subMeshCount;
            }

            var materialNames = new List<string>();
            var textures = new List<string>();
            var maxTexture = 0;
            foreach (var renderer in renderers)
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null) continue;
                    if (!materialNames.Contains(material.name)) materialNames.Add(material.name);
                    foreach (var propertyName in material.GetTexturePropertyNames())
                    {
                        var texture = material.GetTexture(propertyName);
                        if (texture == null) continue;
                        var label = $"{texture.name} {texture.width}x{texture.height}";
                        if (!textures.Contains(label)) textures.Add(label);
                        maxTexture = Mathf.Max(maxTexture, Mathf.Max(texture.width, texture.height));
                    }
                }
            }

            var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            var fileInfo = new FileInfo(Path.GetFullPath(assetPath));
            var relative = assetPath.Substring(Root.Length + 1);
            var pack = relative.Split('/')[0];

            return new Dictionary<string, object>
            {
                ["key"] = key,
                ["pack"] = pack,
                ["name"] = Path.GetFileNameWithoutExtension(assetPath),
                ["path"] = assetPath,
                ["tris"] = triangles,
                ["verts"] = vertices,
                ["meshes"] = meshes,
                ["submeshes"] = subMeshes,
                ["materials"] = materialNames.Count,
                ["materialNames"] = materialNames,
                ["textures"] = textures,
                ["maxTexture"] = maxTexture,
                ["sizeX"] = Round(bounds.size.x),
                ["sizeY"] = Round(bounds.size.y),
                ["sizeZ"] = Round(bounds.size.z),
                ["pivotOffsetY"] = Round(bounds.center.y - bounds.extents.y),
                ["vertexColors"] = hasVertexColors,
                ["uv2"] = hasUv2,
                ["tangents"] = hasTangents,
                ["readable"] = readWrite,
                ["fileKb"] = (int)(fileInfo.Length / 1024),
                ["importScale"] = importer != null ? Round(importer.globalScale) : 0d,
                ["animations"] = AssetDatabase.LoadAllAssetsAtPath(assetPath)
                    .Count(asset => asset is AnimationClip),
                ["colliders"] = instance.GetComponentsInChildren<Collider>(true).Length
            };
        }

        private static double Round(float value) =>
            Math.Round(value, 3, MidpointRounding.AwayFromZero);

        /// <summary>
        /// Rows are kept as their serialized text so a resumed pass re-emits earlier
        /// rows verbatim instead of dropping them.
        /// </summary>
        private static Dictionary<string, string> LoadExistingRows(string outputRoot)
        {
            var rows = new Dictionary<string, string>(StringComparer.Ordinal);
            var path = Path.Combine(outputRoot, "manifest.json");
            if (!File.Exists(path)) return rows;

            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim().TrimEnd(',');
                if (!line.StartsWith("{", StringComparison.Ordinal)) continue;
                var marker = line.IndexOf("\"key\":", StringComparison.Ordinal);
                if (marker < 0) continue;
                var start = line.IndexOf('"', marker + 6);
                var end = line.IndexOf('"', start + 1);
                if (start < 0 || end < 0) continue;
                rows[line.Substring(start + 1, end - start - 1)] = line;
            }

            return rows;
        }

        private static void WriteManifest(string outputRoot, Dictionary<string, string> rows)
        {
            var ordered = rows.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
                .Select(pair => pair.Value);
            File.WriteAllText(
                Path.Combine(outputRoot, "manifest.json"),
                "[\n" + string.Join(",\n", ordered) + "\n]\n");
        }

        private static string Serialize(Dictionary<string, object> row)
        {
            var parts = row.Select(pair => $"\"{pair.Key}\":{SerializeValue(pair.Value)}");
            return "{" + string.Join(",", parts) + "}";
        }

        private static string SerializeValue(object value) => value switch
        {
            null => "null",
            bool flag => flag ? "true" : "false",
            int number => number.ToString(CultureInfo.InvariantCulture),
            double number => number.ToString("0.###", CultureInfo.InvariantCulture),
            IEnumerable<string> list => "[" + string.Join(",", list.Select(Quote)) + "]",
            _ => Quote(value.ToString())
        };

        private static string Quote(string value) =>
            "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}
