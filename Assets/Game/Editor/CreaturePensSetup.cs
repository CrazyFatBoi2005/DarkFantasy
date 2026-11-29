using System;
using System.IO;
using DarkFantasy.Locomotion;
using DarkFantasy.Rendering;
using DarkFantasy.VFX;
using UnityEngine.Rendering.Universal;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class CreaturePensSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/CreaturePens.unity";
        private const string Art = "Assets/Game/Art/";
        private const string Prefabs = "Assets/Game/Prefabs/";
        private const string Controllers = Art + "CreaturePens/";
        private const string FarmPlayerPath = SharedPlayer.Path;
        private const string WatcherVisualPath = Controllers + "FarmWatcherVisual.prefab";
        private const string ImportedCargoUndo = "Place imported cargo in Creature Pens";
        private static readonly string[] OriginalPens =
        {
            "Polar Bear", "Arctic Sentinel", "Sheep", "Raven", "Frank", "GloomSprout", "Watcher", "Zombie", "Horse"
        };
        private static readonly (string Label, string PrefabId)[] CargoPens =
        {
            ("Owlbear", "Owlbear"), ("Cockatrice", "Cockatrice"), ("Rust Monster", "RustMonster"),
            ("Blink Dog", "BlinkDog"), ("Basilisk", "Basilisk")
        };
        private static readonly Vector3 CourtyardSize = new(21.4f, .4f, 22f);
        private static readonly Vector3 OverviewPosition = new(0, 14f, -21f);
        private static readonly Vector3 OverviewTarget = new(0, 0, .1f);
        private const float OverviewSize = 9f;

        [MenuItem("Dark Fantasy/Review/Open Creature Pens")]
        public static void Open()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) EditorSceneManager.OpenScene(ScenePath);
            else Build();
        }

        public static void Build()
        {
            if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save the current scene and stop Play Mode first.");

            if (!AssetDatabase.IsValidFolder(Controllers.TrimEnd('/')))
                AssetDatabase.CreateFolder(Art.TrimEnd('/'), "CreaturePens");
            var entries = new[]
            {
                Bear("PolarBear", .95f),
                Bear("ArcticSentinel", 1.4f),
                Prefab(Art + "Sheep/GaitV4/AnimatedSheepV4.prefab"),
                Prefab(Prefabs + "Raven_FlightLab.prefab"),
                Prefab(Prefabs + "Frank_Walk_Review.prefab"),
                Prefab(Art + "Models/GloomSprout/GloomSprout.prefab"),
                BakeFarmWatcherVisual(),
                Prefab(Art + "Models/zombie-rigged.fbx"),
                Prefab(Art + "Models/Horse/Horse.prefab")
            };
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var floor = Load<Material>("Assets/Game/Materials/Floor.mat");
            var rail = Load<Material>("Assets/Game/Materials/Stone.mat");
            var camera = new GameObject("Creature pens overview").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.gameObject.AddComponent<AudioListener>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(18, 21, 29, 255);
            camera.gameObject.AddComponent<CreaturePensCamera>();
            ConfigureRender(camera);
            var key = new GameObject("Warm key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1, .94f, .84f);
            key.intensity = 2.2f;
            key.shadows = LightShadows.Soft;
            key.shadowNormalBias = 0.65f;
            key.transform.rotation = Quaternion.Euler(48, -32, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.46f, .48f, .52f);

            var courtyard = Block(null, "Courtyard", new Vector3(0, -.22f, 0), CourtyardSize, floor);
            var pens = new GameObject("Creature Pens").transform;
            for (int i = 0; i < entries.Length; i++)
                CreatePen(pens, OriginalPens[i], entries[i], i, rail, floor);

            FitOverview(courtyard.transform, camera);
            AddCargoPens(pens, rail, floor);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Creature Pens] Saved {pens.childCount} pens with one linked creature each.");
        }

        public static void PlaceImportedCargo()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty)
                throw new InvalidOperationException("Save the current scene and stop Play Mode first.");
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);

            var roots = scene.GetRootGameObjects();
            var pens = roots.Single(root => root.name == "Creature Pens").transform;
            var courtyard = roots.Single(root => root.name == "Courtyard").transform;
            var camera = roots.Single(root => root.name == "Creature pens overview").GetComponent<Camera>();
            var originals = OriginalPens.Select(label => pens.Find(label + " Pen") ??
                throw new InvalidOperationException("Missing original Creature Pens enclosure: " + label)).ToArray();
            var floor = Load<Material>("Assets/Game/Materials/Floor.mat");
            var rail = Load<Material>("Assets/Game/Materials/Stone.mat");

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(ImportedCargoUndo);
            try
            {
                bool changed = FitOverview(courtyard, camera);
                for (int i = 0; i < originals.Length; i++)
                    changed |= PlacePen(originals[i], i);
                changed |= AddCargoPens(pens, rail, floor);
                if (changed)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                        throw new IOException("Could not save the imported cargo in Creature Pens.");
                }
                Undo.CollapseUndoOperations(undo);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        private static bool AddCargoPens(Transform pens, Material rail, Material floor)
        {
            bool changed = false;
            for (int i = 0; i < CargoPens.Length; i++)
            {
                var (label, prefabId) = CargoPens[i];
                int slot = OriginalPens.Length + i;
                var existing = pens.Find(label + " Pen");
                if (existing)
                {
                    changed |= PlacePen(existing, slot);
                    continue;
                }

                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(LowerShiftIntegration.Art + prefabId + ".prefab");
                if (!asset) continue;
                CreatePen(pens, label, asset, slot, rail, floor);
                changed = true;
            }
            return changed;
        }

        private static Vector3 PenPosition(int slot) =>
            new((slot % 4 - 1.5f) * 5.15f, 0, (1.5f - slot / 4) * 5.35f);

        private static bool PlacePen(Transform pen, int slot)
        {
            var position = PenPosition(slot);
            if (pen.localPosition == position) return false;
            Undo.RecordObject(pen, ImportedCargoUndo);
            pen.localPosition = position;
            return true;
        }

        private static bool FitOverview(Transform courtyard, Camera camera)
        {
            bool changed = courtyard.localScale != CourtyardSize;
            if (changed)
            {
                Undo.RecordObject(courtyard, ImportedCargoUndo);
                courtyard.localScale = CourtyardSize;
            }
            var rotation = Quaternion.LookRotation(OverviewTarget - OverviewPosition);
            if (camera.transform.position != OverviewPosition || camera.transform.rotation != rotation ||
                !Mathf.Approximately(camera.orthographicSize, OverviewSize))
            {
                Undo.RecordObjects(new Object[] { camera.transform, camera }, ImportedCargoUndo);
                camera.transform.SetPositionAndRotation(OverviewPosition, rotation);
                camera.orthographicSize = OverviewSize;
                changed = true;
            }
            return changed;
        }

        private static void CreatePen(Transform pens, string label, GameObject asset, int slot, Material rail, Material floor)
        {
            var pen = new GameObject(label + " Pen").transform;
            pen.SetParent(pens, false);
            pen.localPosition = PenPosition(slot);
            Undo.RegisterCreatedObjectUndo(pen.gameObject, ImportedCargoUndo);
            Enclosure(pen, rail, floor);
            var station = new GameObject("Animation station").transform;
            station.SetParent(pen, false);
            station.localPosition = new Vector3(0, .65f, -2.36f);
            station.localRotation = Quaternion.Euler(25, 0, 0);
            Block(station, "Plaque", Vector3.zero, new Vector3(1.85f, .68f, .12f), rail);
            var name = Sign(station, "Name plate", label, new Vector3(0, .224f, -.071f), .068f);
            var currentClip = Sign(station, "Selected clip", "", new Vector3(0, .058f, -.071f), .047f);
            var buttons = new[]
            {
                Button(station, "Previous clip", "<", -.60f, floor),
                Button(station, "Play or stop", "STOP", 0, floor),
                Button(station, "Next clip", ">", .60f, floor)
            };
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, pen);
            model.transform.localRotation = Quaternion.Euler(0, label == "Horse" ? 125 : slot < 2 ? 148 : 180, 0);
            Ground(model);
            switch (label)
            {
                case "Raven":
                    var raven = new SerializedObject(model.GetComponent<RavenFlightLabPreview>());
                    raven.FindProperty("perchA").objectReferenceValue = Perch(pen, "Perch A", -1.4f, rail);
                    raven.FindProperty("perchB").objectReferenceValue = Perch(pen, "Perch B", 1.4f, rail);
                    raven.FindProperty("arcHeight").floatValue = .82f;
                    raven.FindProperty("showControls").boolValue = false;
                    raven.ApplyModifiedPropertiesWithoutUndo();
                    model.GetComponent<RavenFlightLabPreview>().ApplyTime(0);
                    break;
                case "Frank":
                    // His review script walks around world origin; play its existing clip in place here.
                    var preview = model.GetComponent<FrankWalkPreview>();
                    preview.enabled = false;
                    var setup = new SerializedObject(preview);
                    var legacy = (Animation)setup.FindProperty("modelAnimation").objectReferenceValue;
                    var walk = (AnimationClip)setup.FindProperty("walkingClip").objectReferenceValue;
                    legacy.clip = walk;
                    legacy.wrapMode = WrapMode.Loop;
                    legacy.playAutomatically = true;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(preview);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(legacy);
                    break;
                case "GloomSprout":
                    Loop(model, label, GloomSproutMotionSetup.LoadClip("Walking"));
                    break;
                case "Watcher":
                    ConfigureWatcher(model);
                    break;
                case "Zombie":
                    var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    MeshyZombieSetup.ApplyVisual(skin);
                    Loop(model, label, Clip(Art + "Animations/Mixamo/zombie idle.fbx"));
                    break;
            }
            pen.gameObject.AddComponent<CreaturePenControls>().Configure(name, currentClip, buttons, model, ReviewClips(label, model));
            PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
            if (pen.Cast<Transform>().Count(child => PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject)) != 1)
                throw new InvalidOperationException("Expected one creature instance in " + label);
        }

        [MenuItem("Dark Fantasy/Review/Refresh Creature Pens Watcher")]
        public static void RefreshWatcher()
        {
            if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save the current scene and stop Play Mode first.");

            var scene = EditorSceneManager.OpenScene(ScenePath);
            var pen = scene.GetRootGameObjects().Single(root => root.name == "Creature Pens").transform.Find("Watcher Pen");
            var previous = pen.Cast<Transform>().Single(child => PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject));
            var controls = pen.GetComponent<CreaturePenControls>();
            var panel = new SerializedObject(controls);
            var label = (TextMesh)panel.FindProperty("label").objectReferenceValue;
            var clipLabel = (TextMesh)panel.FindProperty("clipLabel").objectReferenceValue;
            var buttonData = panel.FindProperty("buttons");
            var buttons = Enumerable.Range(0, buttonData.arraySize)
                .Select(i => (Collider)buttonData.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();

            var model = (GameObject)PrefabUtility.InstantiatePrefab(BakeFarmWatcherVisual(), scene);
            model.transform.SetParent(pen, false);
            model.transform.localRotation = previous.localRotation;
            Ground(model);
            ConfigureWatcher(model);
            controls.Configure(label, clipLabel, buttons, model, ReviewClips("Watcher", model));
            Object.DestroyImmediate(previous.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save Creature Pens.");
            AssetDatabase.SaveAssets();
        }

        private static GameObject BakeFarmWatcherVisual()
        {
            var source = Prefab(FarmPlayerPath).GetComponentsInChildren<WatcherFloatingSkull>(true).Single();
            if (!source.TryGetComponent<NecromancerHeadVfx>(out var effect) || !effect.enabled)
                throw new InvalidOperationException("Farm Watcher visual must have the neck binding effect.");

            // The farm prefab owns the appearance. Only copy its animated model, so the pen has no player systems.
            var visual = Object.Instantiate(source.gameObject);
            try
            {
                visual.name = "FarmWatcherVisual";
                visual.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                return PrefabUtility.SaveAsPrefabAsset(visual, WatcherVisualPath)
                    ?? throw new IOException("Could not save the farm Watcher visual.");
            }
            finally { Object.DestroyImmediate(visual); }
        }

        private static void ConfigureWatcher(GameObject model)
        {
            // The FBX avatar treats lowered arms as its T-pose, crossing the wrists on humanoid clips.
            var animator = model.GetComponentInChildren<Animator>(true);
            animator.avatar = Load<Avatar>(WatcherClipAnimationBuilder.AvatarPath);
            Loop(model, "Watcher", Clip(Art + "Watcher/Motion/Review/Walk_8FPS.fbx"));
        }

        private static void ConfigureRender(Camera camera)
        {
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            var renderer = Load<ScriptableRendererData>(ReadableRendererSetup.RendererPath);
            var list = new SerializedObject(pipeline).FindProperty("m_RendererDataList");
            int index = Enumerable.Range(0, list.arraySize)
                .First(i => list.GetArrayElementAtIndex(i).objectReferenceValue == renderer);
            var preview = camera.gameObject.AddComponent<ReadableRendererPreview>();
            var settings = new SerializedObject(preview);
            settings.FindProperty("pipeline").objectReferenceValue = pipeline;
            settings.FindProperty("originalIndex").intValue = -1;
            settings.FindProperty("readableIndex").intValue = index;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var pixels = camera.gameObject.AddComponent<ReadablePixelCanvas>();
            pixels.PaletteStrength = .91f;
            pixels.WarmLightPreservation = 1;
            var presentation = new SerializedObject(pixels);
            presentation.FindProperty("presentation").objectReferenceValue = Shader.Find("Hidden/DarkFantasy/PixelPresent");
            presentation.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AnimationClip[] ReviewClips(string label, GameObject model)
        {
            var animator = model.GetComponentInChildren<Animator>(true);
            var legacy = model.GetComponentInChildren<Animation>(true);
            if (label == "Raven")
            {
                var raven = new SerializedObject(model.GetComponent<RavenFlightLabPreview>());
                return new[] { "perchClip", "takeoffClip", "flightClip", "landingClip" }
                    .Select(name => (AnimationClip)raven.FindProperty(name).objectReferenceValue).ToArray();
            }
            if (label == "Frank") return new[] { legacy.clip };
            var clips = animator && animator.runtimeAnimatorController
                ? animator.runtimeAnimatorController.animationClips
                : Array.Empty<AnimationClip>();
            return label switch
            {
                "Watcher" => clips.Append(Clip(Art + "Watcher/Motion/Review/Run_8FPS.fbx")).Distinct().ToArray(),
                "GloomSprout" => clips.Append(GloomSproutMotionSetup.LoadClip("Running")).Distinct().ToArray(),
                "Zombie" => clips.Append(Clip(Art + "Animations/Mixamo/zombie scratch idle.fbx")).Distinct().ToArray(),
                _ => clips
            };
        }

        private static GameObject Bear(string name, float height)
        {
            string folder = Art + "Models/" + name + "/";
            var modelPath = folder + name + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }
            Debug.Log("[Creature Pens] " + name + " embedded clips: " + AssetDatabase.LoadAllAssetsAtPath(modelPath)
                .OfType<AnimationClip>().Count(clip => !clip.name.StartsWith("__preview__")));
            string materialPath = folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetTexture("_BaseMap", Load<Texture2D>(folder + name + "_Albedo.png"));
                material.SetFloat("_Smoothness", .04f);
                AssetDatabase.CreateAsset(material, materialPath);
            }

            string prefabPath = folder + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath)) return Prefab(prefabPath);
            var root = new GameObject(name);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(modelPath));
                model.transform.SetParent(root.transform, false);
                // Meshy exports have no gameplay scale; size the preview from its rendered bounds.
                model.transform.localScale *= height / BoundsOf(model).size.y;
                Ground(model);
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void Loop(GameObject model, string label, AnimationClip clip)
        {
            var animator = model.GetComponentInChildren<Animator>(true);
            if (!animator || !animator.avatar || !animator.avatar.isValid || !clip)
                throw new InvalidOperationException("Missing preview animation binding for " + label);
            string path = Controllers + label + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            if (controller.layers.Length == 0) controller.AddLayer("Base Layer");

            var state = controller.layers[0].stateMachine.defaultState;
            if (!state) controller.AddMotion(clip);
            else if (state.motion != clip)
            {
                state.motion = clip;
                EditorUtility.SetDirty(state);
            }
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        }

        private static AnimationClip Clip(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .First(clip => !clip.name.StartsWith("__preview__"));
        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: " + path);
        private static GameObject Prefab(string path) => Load<GameObject>(path);
        private static Bounds BoundsOf(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("No renderers on " + model.name);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
        private static void Ground(GameObject model)
        {
            var bounds = BoundsOf(model);
            model.transform.position += model.transform.parent.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }
        private static TextMesh Sign(Transform parent, string name, string text, Vector3 position, float size)
        {
            var sign = new GameObject(name).AddComponent<TextMesh>();
            sign.transform.SetParent(parent, false);
            sign.transform.localPosition = position;
            sign.text = text;
            sign.fontSize = 48;
            sign.characterSize = size;
            sign.anchor = TextAnchor.MiddleCenter;
            sign.alignment = TextAlignment.Center;
            sign.color = new Color32(241, 230, 204, 255);
            return sign;
        }

        private static Collider Button(Transform parent, string name, string glyph, float x, Material material)
        {
            var button = Block(parent, name, new Vector3(x, -.17f, -.094f), new Vector3(x == 0 ? .62f : .40f, .23f, .10f), material);
            // A child of the station (not the scaled cube) keeps the text the same size for all buttons.
            var text = Sign(parent, name + " text", glyph, new Vector3(x, -.17f, -.151f), .048f);
            text.transform.SetParent(button.transform, true);
            return button.GetComponent<Collider>();
        }

        private static void Enclosure(Transform pen, Material rail, Material floor)
        {
            Block(pen, "Pen floor", new Vector3(0, -.035f, 0), new Vector3(4.75f, .07f, 4.5f), floor);
            for (int side = -1; side <= 1; side += 2)
            {
                Block(pen, "Side rail", new Vector3(side * 2.31f, .38f, 0), new Vector3(.14f, .13f, 4.5f), rail);
                Block(pen, "Cross rail", new Vector3(0, .38f, side * 2.19f), new Vector3(4.75f, .13f, .14f), rail);
                for (int end = -1; end <= 1; end += 2)
                    Block(pen, "Corner post", new Vector3(side * 2.31f, .32f, end * 2.19f), new Vector3(.23f, .64f, .23f), rail);
            }
        }
        private static Transform Perch(Transform pen, string name, float x, Material rail)
        {
            var anchor = new GameObject(name).transform;
            anchor.SetParent(pen, false);
            anchor.localPosition = new Vector3(x, .78f, .35f);
            Block(pen, "Raven perch", anchor.localPosition - Vector3.up * .39f, new Vector3(.32f, .78f, .32f), rail);
            return anchor;
        }
        private static GameObject Block(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = localPosition;
            block.transform.localScale = size;
            block.GetComponent<Renderer>().sharedMaterial = material;
            return block;
        }

        public static void BuildAndCapture()
        {
            Build();
            Capture();
        }

        public static void Capture()
        {
            var camera = Camera.main;
            var target = new RenderTexture(1600, 900, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                Directory.CreateDirectory("docs/testing/creature-pens");
                File.WriteAllBytes("docs/testing/creature-pens/overview.png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
            }
        }
    }
}
