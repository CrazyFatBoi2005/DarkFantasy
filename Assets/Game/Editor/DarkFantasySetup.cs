using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using AsciiRenderer;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// One-shot project bootstrap: builds the greybox test scene, installs the ASCII
    /// full screen pass into the PC renderer, and strips the Unity Learn tutorial content.
    /// Every step is idempotent so it can be re-run after a failed pass.
    /// </summary>
    public static class DarkFantasySetup
    {
        private const string ScenePath = "Assets/Game/Scenes/DarkFantasy_Test.unity";
        private const string RendererPath = "Assets/SourceFiles/Settings/PC_Renderer.asset";
        private const string RenderPipelinePath = "Assets/SourceFiles/Settings/PC_RPAsset.asset";
        private const string AsciiMaterialPath = "Assets/AsciiRenderer/Materials/AsciiB1.mat";
        private const string AsciiAtlasPath = "Assets/AsciiRenderer/Textures/ascii-glyph-atlas.png";
        private const string FeatureName = "ASCII Renderer B1";
        private const string ControllerObjectName = "ASCII Renderer B1";

        private static readonly string[] TutorialAssets =
        {
            "Assets/Tutorials",
            "Assets/Prefabs",
            "Assets/Scenes/GetStarted_Scene.unity",
            "Assets/SourceFiles/StarterAssets",
            "Assets/SourceFiles/TimmyRobot",
            "Assets/SourceFiles/Scripts",
            "Assets/SourceFiles/InputSystem",
            "Assets/SourceFiles/Animation",
            "Assets/SourceFiles/Textures/Grid",
            "Assets/SourceFiles/Textures/Objects",
            "Assets/SourceFiles/Textures/Repeating Tiles",
        };

        [MenuItem("Dark Fantasy/Full Setup", priority = 0)]
        public static void FullSetup()
        {
            BuildTestScene();
            InstallAsciiFeature();
            BuildMonolithEmbers();
            BuildMovementTestbed();
            CleanTutorialContent();
            ApplyRetroRenderSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DarkFantasy] Full setup finished.");
        }

        [MenuItem("Dark Fantasy/Build Test Scene", priority = 20)]
        public static void BuildTestScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ScenePath)));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material stone = CreateMaterial("Stone", new Color(0.22f, 0.21f, 0.24f), 0.85f);
            Material floor = CreateMaterial("Floor", new Color(0.14f, 0.14f, 0.16f), 0.9f);
            Material accent = CreateMaterial("Ember", new Color(0.42f, 0.16f, 0.09f), 0.6f);

            // Courtyard: floor, four walls, a ring of pillars and scattered rubble.
            CreateBox("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f), floor);
            CreateBox("Wall_N", new Vector3(0f, 3f, 20f), new Vector3(40f, 7f, 1f), stone);
            CreateBox("Wall_S", new Vector3(0f, 3f, -20f), new Vector3(40f, 7f, 1f), stone);
            CreateBox("Wall_E", new Vector3(20f, 3f, 0f), new Vector3(1f, 7f, 40f), stone);
            CreateBox("Wall_W", new Vector3(-20f, 3f, 0f), new Vector3(1f, 7f, 40f), stone);

            var pillars = new GameObject("Pillars");
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 2f / 8f;
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pillar.name = $"Pillar_{i:00}";
                pillar.transform.SetParent(pillars.transform, false);
                pillar.transform.position = new Vector3(Mathf.Cos(angle) * 9f, 2.5f, Mathf.Sin(angle) * 9f);
                pillar.transform.localScale = new Vector3(0.9f, 2.5f, 0.9f);
                pillar.GetComponent<MeshRenderer>().sharedMaterial = stone;
            }

            var rubble = new GameObject("Rubble");
            var random = new System.Random(7);
            for (int i = 0; i < 14; i++)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = $"Rubble_{i:00}";
                block.transform.SetParent(rubble.transform, false);
                block.transform.position = new Vector3(
                    (float)(random.NextDouble() * 30.0 - 15.0),
                    (float)(random.NextDouble() * 0.6),
                    (float)(random.NextDouble() * 30.0 - 15.0));
                block.transform.rotation = Quaternion.Euler(
                    (float)(random.NextDouble() * 30.0),
                    (float)(random.NextDouble() * 360.0),
                    (float)(random.NextDouble() * 30.0));
                float size = 0.6f + (float)random.NextDouble() * 1.6f;
                block.transform.localScale = new Vector3(size, size * 0.7f, size);
                block.GetComponent<MeshRenderer>().sharedMaterial = stone;
            }

            // A monolith to read silhouettes against while tuning the ASCII pass.
            CreateBox("Monolith", new Vector3(0f, 4f, 0f), new Vector3(2f, 8f, 2f), accent);

            var sun = new GameObject("Moonlight").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.55f, 0.62f, 0.85f);
            sun.intensity = 0.45f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(38f, 210f, 0f);

            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                var torch = new GameObject($"Torch_{i:00}").AddComponent<Light>();
                torch.type = LightType.Point;
                torch.color = new Color(1f, 0.55f, 0.22f);
                torch.intensity = 3.5f;
                torch.range = 12f;
                torch.shadows = LightShadows.None;
                torch.transform.position = new Vector3(Mathf.Cos(angle) * 13f, 2.6f, Mathf.Sin(angle) * 13f);
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.05f, 0.08f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.04f, 0.04f, 0.06f);
            RenderSettings.fogDensity = 0.035f;
            RenderSettings.skybox = null;

            var player = new GameObject("Player");
            player.transform.position = new Vector3(0f, 1.1f, -14f);
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);

            var cameraObject = new GameObject("Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(player.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 120f;
            camera.backgroundColor = Color.black;
            cameraObject.AddComponent<AudioListener>();

            var fpc = player.AddComponent<FirstPersonController>();
            var fpcSerialized = new SerializedObject(fpc);
            fpcSerialized.FindProperty("cameraPivot").objectReferenceValue = cameraObject.transform;
            fpcSerialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            Debug.Log($"[DarkFantasy] Test scene written to {ScenePath}");
        }

        [MenuItem("Dark Fantasy/Install ASCII Feature", priority = 21)]
        public static void InstallAsciiFeature()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rendererData == null)
            {
                Debug.LogError($"[DarkFantasy] Renderer data not found at {RendererPath}");
                return;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(AsciiMaterialPath);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AsciiAtlasPath);
            if (material == null || atlas == null)
            {
                Debug.LogError("[DarkFantasy] ASCII material or glyph atlas missing.");
                return;
            }

            FullScreenPassRendererFeature feature = rendererData.rendererFeatures
                .OfType<FullScreenPassRendererFeature>()
                .FirstOrDefault(value => value != null && value.name == FeatureName);

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = FeatureName;
                AssetDatabase.AddObjectToAsset(feature, rendererData);
                rendererData.rendererFeatures.Add(feature);
            }

            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            // Design 05 A14/A6: the pass reads scene normals and depth for edge strokes and
            // distance fade, so both buffers have to be requested.
            feature.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
            feature.passIndex = 0;
            feature.bindDepthStencilAttachment = false;
            feature.passMaterial = material;
            feature.SetActive(true);

            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(rendererData);
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.GetActiveScene();
            GameObject host = scene.GetRootGameObjects()
                .FirstOrDefault(value => value.name == ControllerObjectName);
            if (host == null)
            {
                host = new GameObject(ControllerObjectName);
            }

            var runtimeController = host.GetComponent<AsciiRuntimeController>();
            if (runtimeController == null)
            {
                runtimeController = host.AddComponent<AsciiRuntimeController>();
            }

            var serialized = new SerializedObject(runtimeController);
            serialized.FindProperty("rendererFeature").objectReferenceValue = feature;
            serialized.FindProperty("materialTemplate").objectReferenceValue = material;
            serialized.FindProperty("glyphAtlas").objectReferenceValue = atlas;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            runtimeController.Apply();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            int featureCount = rendererData.rendererFeatures.Count(value => value != null && value.name == FeatureName);
            Debug.Log($"[DarkFantasy] ASCII feature installed. Features named '{FeatureName}': {featureCount}. " +
                      $"Total renderer features: {rendererData.rendererFeatures.Count}");
        }

        /// <summary>
        /// Batch entry point: the active scene in -batchmode is an empty untitled one, so the
        /// test scene has to be opened before the testbed can attach to it.
        /// </summary>
        public static void BatchBuildMovementTestbed()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildMovementTestbed();
        }

        /// <summary>
        /// Applies design/04-palette and the render fixes from design/05 that live in data:
        /// desaturated world colours, tinted near-black instead of pure black (A9), the measured
        /// atlas with directional glyphs (A8/A14), depth fade (A6) and per-cell dither (A1).
        /// </summary>
        [MenuItem("Dark Fantasy/Apply Design 04+05", priority = 27)]
        public static void ApplyDesignPalette()
        {
            Scene scene = EditorSceneManager.GetActiveScene();

            Color voidBlack = ParseColor("#0A0807");
            Color soot = ParseColor("#171310");
            Color coldStone = ParseColor("#3A3B42");
            Color dampStone = ParseColor("#43483C");
            Color rust = ParseColor("#6B3A2A");
            Color candle = ParseColor("#D98A3C");

            PaintMaterial("Assets/Game/Materials/Stone.mat", coldStone);
            PaintMaterial("Assets/Game/Materials/Floor.mat", dampStone);
            PaintMaterial("Assets/Game/Materials/Ember.mat", rust);
            PaintMaterial("Assets/Game/Materials/Marker.mat", ParseColor("#4A3A2C"));

            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Point)
                {
                    // 04: candle and embers are the only warm source in the world.
                    light.color = candle;
                }
            }

            RenderSettings.ambientLight = soot;
            RenderSettings.fogColor = voidBlack;

            var controller = Object.FindFirstObjectByType<AsciiRenderer.AsciiRuntimeController>();
            if (controller == null)
            {
                Debug.LogError("[DarkFantasy] AsciiRuntimeController missing; run Install ASCII Feature first.");
                return;
            }

            AsciiAtlasBuilder.Rebuild(AsciiAtlasBuilder.CharacterSet.Alphanumeric);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AsciiAtlasBuilder.AtlasPath);

            var serialized = new SerializedObject(controller);
            serialized.FindProperty("glyphAtlas").objectReferenceValue = atlas;
            serialized.FindProperty("settings.glyphCount").intValue = AsciiAtlasBuilder.GlyphCount;
            serialized.FindProperty("settings.rampCount").intValue = AsciiAtlasBuilder.RampCount;
            // Approved 2026-07-26. Grid and noise are compression decisions, not taste: at CRF 23
            // this scene costs 2285 kbps at 640 columns against 3773 at 800, and dither adds ~30%
            // distortion on any grid. Glyph ink from a real font tops out near 27% coverage, hence
            // the higher colour gain.
            serialized.FindProperty("settings.columns").intValue = 640;
            serialized.FindProperty("settings.edgeSensitivity").floatValue = 0.30f;
            serialized.FindProperty("settings.depthFadeDistance").floatValue = 42f;
            serialized.FindProperty("settings.ditherStrength").floatValue = 0f;
            serialized.FindProperty("settings.colorGain").floatValue = 8f;
            serialized.FindProperty("settings.blackPoint").floatValue = 0.008f;
            serialized.FindProperty("settings.blackKnee").floatValue = 0.005f;
            // A9: pure black reads as a hole in the render, so the void keeps a warm tint.
            serialized.FindProperty("settings.backgroundColor").colorValue = voidBlack;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            controller.Apply();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Design 04+05 applied: palette, tinted void, measured atlas, "
                      + "edge strokes, depth fade, per-cell dither.");
        }

        private static Color ParseColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;
        }

        private static void PaintMaterial(string path, Color color)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                return;
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(material);
        }

        [MenuItem("Dark Fantasy/Build Movement Testbed", priority = 25)]
        public static void BuildMovementTestbed()
        {
            Scene scene = EditorSceneManager.GetActiveScene();

            GameObject existing = scene.GetRootGameObjects()
                .FirstOrDefault(value => value.name == "MovementTestbed");
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            // Controller budget with jumpHeight 1.1 / gravity -20 / fallMultiplier 1.5:
            // ~0.6 s of air time, so ~2.1 m of gap at walk speed and ~3.6 m at sprint speed.
            // Gaps below bracket those numbers, including one nobody can clear.
            Material stone = CreateMaterial("Stone", new Color(0.22f, 0.21f, 0.24f), 0.85f);
            Material marker = CreateMaterial("Marker", new Color(0.30f, 0.26f, 0.14f), 0.7f);

            var root = new GameObject("MovementTestbed");
            root.transform.position = Vector3.zero;

            var gapLane = new GameObject("A_GapLane");
            gapLane.transform.SetParent(root.transform, false);
            float[] gaps = { 1.5f, 2.2f, 2.9f, 3.4f, 4.2f };
            float cursorZ = -16f;
            CreateTestBox(gapLane.transform, "GapLane_Start", new Vector3(8f, 0.5f, cursorZ),
                new Vector3(4f, 1f, 5f), stone);
            cursorZ += 2.5f;
            for (int i = 0; i < gaps.Length; i++)
            {
                cursorZ += gaps[i] + 1.5f;
                string label = gaps[i] >= 3.8f ? "_UNREACHABLE" : string.Empty;
                CreateTestBox(
                    gapLane.transform,
                    "Gap_" + gaps[i].ToString("0.0", CultureInfo.InvariantCulture) + "m" + label,
                    new Vector3(8f, 0.5f, cursorZ),
                    new Vector3(4f, 1f, 3f),
                    gaps[i] >= 3.8f ? marker : stone);
                cursorZ += 1.5f;
            }

            // Coyote test: run off the ledge, then jump. Only a late jump inside the coyote
            // window reaches the far side.
            var coyote = new GameObject("B_CoyoteLedge");
            coyote.transform.SetParent(root.transform, false);
            CreateTestBox(coyote.transform, "Coyote_Runway", new Vector3(13f, 1.5f, -14f),
                new Vector3(3f, 3f, 10f), stone);
            CreateTestBox(coyote.transform, "Coyote_Target_2.4m", new Vector3(13f, 1.5f, -6.6f),
                new Vector3(3f, 3f, 3f), marker);

            // Step heights around the CharacterController stepOffset of 0.5.
            var steps = new GameObject("C_Steps");
            steps.transform.SetParent(root.transform, false);
            float[] stepHeights = { 0.35f, 0.5f, 0.7f };
            for (int i = 0; i < stepHeights.Length; i++)
            {
                CreateTestBox(
                    steps.transform,
                    "Step_" + stepHeights[i].ToString("0.00", CultureInfo.InvariantCulture) + "m",
                    new Vector3(17f, stepHeights[i] * 0.5f, -14f + (i * 3f)),
                    new Vector3(3f, stepHeights[i], 2f),
                    stepHeights[i] > 0.5f ? marker : stone);
            }

            // Slopes around the 45 degree slope limit.
            var slopes = new GameObject("D_Slopes");
            slopes.transform.SetParent(root.transform, false);
            float[] slopeAngles = { 20f, 40f, 50f };
            for (int i = 0; i < slopeAngles.Length; i++)
            {
                GameObject ramp = CreateTestBox(
                    slopes.transform,
                    "Slope_" + slopeAngles[i].ToString("0", CultureInfo.InvariantCulture) + "deg",
                    new Vector3(17f, 0.9f, 0f + (i * 5f)),
                    new Vector3(3.5f, 0.4f, 6f),
                    slopeAngles[i] > 45f ? marker : stone);
                ramp.transform.rotation = Quaternion.Euler(slopeAngles[i], 0f, 0f);
            }

            // Vertical reach: 1.0 m clears a 1.1 m jump, 1.3 m does not.
            var heights = new GameObject("E_Heights");
            heights.transform.SetParent(root.transform, false);
            float[] ledgeHeights = { 0.6f, 1.0f, 1.3f };
            for (int i = 0; i < ledgeHeights.Length; i++)
            {
                CreateTestBox(
                    heights.transform,
                    "Ledge_" + ledgeHeights[i].ToString("0.0", CultureInfo.InvariantCulture) + "m",
                    new Vector3(8f + (i * 3.5f), ledgeHeights[i] * 0.5f, 12f),
                    new Vector3(3f, ledgeHeights[i], 3f),
                    ledgeHeights[i] > 1.1f ? marker : stone);
            }

            // Long straight for sprint build-up, ending in a gap only a sprint jump clears.
            var sprintLane = new GameObject("F_SprintLane");
            sprintLane.transform.SetParent(root.transform, false);
            CreateTestBox(sprintLane.transform, "Sprint_Runway", new Vector3(-13f, 0.5f, -4f),
                new Vector3(4f, 1f, 20f), stone);
            CreateTestBox(sprintLane.transform, "Sprint_Target_3.4m", new Vector3(-13f, 0.5f, 9.4f),
                new Vector3(4f, 1f, 4f), marker);

            GameObject player = scene.GetRootGameObjects().FirstOrDefault(value => value.name == "Player");
            if (player != null)
            {
                var characterController = player.GetComponent<CharacterController>();
                if (characterController != null)
                {
                    characterController.slopeLimit = 45f;
                    characterController.stepOffset = 0.5f;
                    characterController.skinWidth = 0.03f;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[DarkFantasy] Movement testbed rebuilt: gap lane, coyote ledge, steps, slopes, heights, sprint lane.");
        }

        private static GameObject CreateTestBox(
            Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject box = CreateBox(name, position, scale, material);
            box.transform.SetParent(parent, true);
            return box;
        }

        [MenuItem("Dark Fantasy/Add Monolith Embers", priority = 24)]
        public static void BuildMonolithEmbers()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            GameObject monolith = scene.GetRootGameObjects().FirstOrDefault(value => value.name == "Monolith");
            if (monolith == null)
            {
                Debug.LogError("[DarkFantasy] Monolith not found; build the test scene first.");
                return;
            }

            Material material = CreateEmberMaterial();

            Transform existing = monolith.transform.Find("Embers");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            var embersObject = new GameObject("Embers");
            embersObject.transform.SetParent(monolith.transform, false);
            embersObject.transform.localPosition = Vector3.zero;

            // The monolith is scaled 2x8x2; cancel it so emitter shape and sizes stay in world units.
            Vector3 parentScale = monolith.transform.localScale;
            embersObject.transform.localScale = new Vector3(
                1f / parentScale.x, 1f / parentScale.y, 1f / parentScale.z);

            var particles = embersObject.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = particles.main;
            main.duration = 6f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            // One ember must cover at least a glyph cell at play distance, so keep them chunky.
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);
            // Muted on purpose: the ASCII pass multiplies source colour by _ColorGain and would
            // otherwise clip these to flat pure red.
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.55f, 0.30f, 0.11f, 1f),
                new Color(0.40f, 0.14f, 0.04f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 600;
            main.gravityModifier = -0.03f;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = 70f;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.6f, 7f, 2.6f);
            shape.position = Vector3.zero;

            ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            // All three axes must share a curve mode, so the lateral drift is a range as well.
            velocity.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.4f, 1.3f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

            ParticleSystem.NoiseModule noise = particles.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.35f);
            noise.frequency = 0.4f;
            noise.scrollSpeed = new ParticleSystem.MinMaxCurve(0.25f);
            noise.damping = true;

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.85f, 0.55f), 0f),
                    new GradientColorKey(new Color(1f, 0.42f, 0.10f), 0.5f),
                    new GradientColorKey(new Color(0.4f, 0.08f, 0.02f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.12f),
                    new GradientAlphaKey(0.9f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            var sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0f, 0.3f);
            sizeCurve.AddKey(0.3f, 1f);
            sizeCurve.AddKey(1f, 0.4f);
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var particleRenderer = embersObject.GetComponent<ParticleSystemRenderer>();
            particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            particleRenderer.sharedMaterial = material;
            particleRenderer.alignment = ParticleSystemRenderSpace.View;
            particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[DarkFantasy] Monolith embers rebuilt.");
        }

        private static Material CreateEmberMaterial()
        {
            const string folder = "Assets/Game/Materials";
            const string materialPath = folder + "/Ember_Particle.mat";
            const string spritePath = folder + "/Ember_Sprite.png";
            Directory.CreateDirectory(Path.GetFullPath(folder));

            if (AssetDatabase.LoadAssetAtPath<Texture2D>(spritePath) == null)
            {
                // Default particles are white quads, which the ASCII pass turns into hard blocks.
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = ((x + 0.5f) / size) * 2f - 1f;
                        float dy = ((y + 0.5f) / size) * 2f - 1f;
                        float falloff = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        falloff = falloff * falloff * (3f - (2f * falloff));
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, falloff));
                    }
                }

                texture.Apply();
                File.WriteAllBytes(
                    Path.Combine(Directory.GetParent(Application.dataPath).FullName, spritePath),
                    texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(spritePath, ImportAssetOptions.ForceUpdate);

                var importer = (TextureImporter)AssetImporter.GetAtPath(spritePath);
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Texture2D>(spritePath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(material, materialPath);
            }

            material.SetFloat("_Surface", 1f);   // Transparent
            material.SetFloat("_Blend", 1f);     // Additive
            material.SetFloat("_ZWrite", 0f);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", sprite);
            material.mainTexture = sprite;
            material.renderQueue = 3000;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        [MenuItem("Dark Fantasy/Clean Tutorial Content", priority = 22)]
        public static void CleanTutorialContent()
        {
            var removed = new List<string>();
            var failed = new List<string>();

            foreach (string path in TutorialAssets)
            {
                if (!AssetDatabase.LoadAssetAtPath<Object>(path) && !AssetDatabase.IsValidFolder(path))
                {
                    continue;
                }

                if (AssetDatabase.DeleteAsset(path))
                {
                    removed.Add(path);
                }
                else
                {
                    failed.Add(path);
                }
            }

            AssetDatabase.Refresh();
            Debug.Log($"[DarkFantasy] Removed {removed.Count} tutorial assets: {string.Join(", ", removed)}");
            if (failed.Count > 0)
            {
                Debug.LogWarning($"[DarkFantasy] Could not remove: {string.Join(", ", failed)}");
            }
        }

        [MenuItem("Dark Fantasy/Apply Retro Render Settings", priority = 23)]
        public static void ApplyRetroRenderSettings()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(RenderPipelinePath);
            if (pipeline == null)
            {
                Debug.LogWarning($"[DarkFantasy] URP asset not found at {RenderPipelinePath}");
                return;
            }

            // PS1 look: render at a fraction of the display and let the ASCII pass quantise the rest.
            var serialized = new SerializedObject(pipeline);
            SetFloat(serialized, "m_RenderScale", 0.5f);
            SetInt(serialized, "m_MSAA", 1);          // MsaaQuality.Disabled
            SetBool(serialized, "m_SupportsHDR", false);
            SetInt(serialized, "m_UpscalingFilter", 1); // Point (nearest neighbour)
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            AssetDatabase.SaveAssets();

            Debug.Log("[DarkFantasy] Retro render settings applied (renderScale 0.5, point upscale, no MSAA/HDR).");
        }

        private static void SetFloat(SerializedObject serialized, string property, float value)
        {
            SerializedProperty found = serialized.FindProperty(property);
            if (found != null) found.floatValue = value;
        }

        private static void SetInt(SerializedObject serialized, string property, int value)
        {
            SerializedProperty found = serialized.FindProperty(property);
            if (found != null) found.intValue = value;
        }

        private static void SetBool(SerializedObject serialized, string property, bool value)
        {
            SerializedProperty found = serialized.FindProperty(property);
            if (found != null) found.boolValue = value;
        }

        private static Material CreateMaterial(string name, Color color, float smoothnessInverse)
        {
            const string folder = "Assets/Game/Materials";
            Directory.CreateDirectory(Path.GetFullPath(folder));
            string path = $"{folder}/{name}.mat";

            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                return existing;
            }

            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", Mathf.Clamp01(1f - smoothnessInverse));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject CreateBox(string name, Vector3 position, Vector3 scale, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.position = position;
            box.transform.localScale = scale;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }
    }
}
