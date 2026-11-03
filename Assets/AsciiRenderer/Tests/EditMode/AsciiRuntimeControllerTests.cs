using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;

namespace AsciiRenderer.Tests
{
    public sealed class AsciiRuntimeControllerTests
    {
        private const string MissingDependencyMessage =
            "ASCII Renderer is bypassed: assign the Full Screen Pass Renderer Feature, B1 material template, and glyph atlas.";
        private const string TemplatePath = "Assets/AsciiRenderer/Materials/AsciiB1.mat";
        private const string AtlasPath = "Assets/AsciiRenderer/Textures/ascii-glyph-atlas.png";

        [Test]
        public void Apply_FreshDefaultsMatchApprovedB1WithoutManualSettingsEdits()
        {
            var template = AssetDatabase.LoadAssetAtPath<Material>(TemplatePath);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
            Assert.That(template, Is.Not.Null);
            Assert.That(atlas, Is.Not.Null);

            var gameObject = new GameObject("ASCII controller B1 defaults test");
            var feature = CreateFeature();
            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, template, atlas);

                Assert.That(controller.Apply(), Is.True);
                var clone = controller.Material;
                Assert.That(clone, Is.Not.Null);
                Assert.That(clone, Is.Not.SameAs(template));
                Assert.That(feature.passMaterial, Is.SameAs(clone));
                Assert.That(clone.GetFloat("_Columns"), Is.EqualTo(64f));
                Assert.That(clone.GetFloat("_Gamma"), Is.EqualTo(0.65f));
                Assert.That(clone.GetFloat("_LumaExposure"), Is.EqualTo(1.2f));
                Assert.That(clone.GetFloat("_MinimumGlyphIndex"), Is.EqualTo(1f));
                Assert.That(clone.GetFloat("_LocalContrastStrength"), Is.EqualTo(0.2f));
                Assert.That(clone.GetFloat("_ColorGain"), Is.EqualTo(2f));
                Assert.That(clone.GetFloat("_ColorLift"), Is.EqualTo(0.12f));
                Assert.That(clone.GetColor("_BackgroundColor"), Is.EqualTo(
                    new Color(0.0235f, 0.0627f, 0.0941f, 1f)).Using(ColorEqualityComparer.Instance));
                Assert.That(clone.IsKeywordEnabled("_SOURCE_MAIN_TEX"), Is.False);
                Assert.That(clone.IsKeywordEnabled("_ASCII_LOCAL_CONTRAST"), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void Apply_MissingDependenciesClearFeatureDisableCloneAndLogOncePerEpisode()
        {
            var gameObject = new GameObject("ASCII controller missing atlas test");
            var feature = CreateFeature();
            var template = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, template, atlas);
                Assert.That(controller.Apply(), Is.True);
                var clone = controller.Material;
                Assert.That(feature.passMaterial, Is.SameAs(clone));

                LogAssert.Expect(LogType.Error, MissingDependencyMessage);
                SetDependencies(controller, feature, template, null);
                Assert.That(controller.Apply(), Is.False);
                Assert.That(controller.Apply(), Is.False);
                Assert.That(feature.passMaterial, Is.Null);
                Assert.That(clone.GetFloat("_EffectEnabled"), Is.EqualTo(0f));

                SetDependencies(controller, feature, template, atlas);
                Assert.That(controller.Apply(), Is.True);
                Assert.That(feature.passMaterial, Is.SameAs(clone));

                LogAssert.Expect(LogType.Error, MissingDependencyMessage);
                SetDependencies(controller, null, template, atlas);
                Assert.That(controller.Apply(), Is.False);
                Assert.That(feature.passMaterial, Is.Null);
                Assert.That(clone.GetFloat("_EffectEnabled"), Is.EqualTo(0f));

                SetDependencies(controller, feature, template, atlas);
                Assert.That(controller.Apply(), Is.True);
                Assert.That(feature.passMaterial, Is.SameAs(clone));

                LogAssert.Expect(LogType.Error, MissingDependencyMessage);
                SetDependencies(controller, feature, null, atlas);
                Assert.That(controller.Apply(), Is.False);
                Assert.That(feature.passMaterial, Is.Null);
                Assert.That(clone.GetFloat("_EffectEnabled"), Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void Apply_ValidDependenciesAppliesEverySettingAndUsesUrpSourceVariant()
        {
            var gameObject = new GameObject("ASCII controller valid settings test");
            var feature = CreateFeature();
            var template = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, template, atlas);
                var settings = controller.Settings;
                settings.enabled = false;
                settings.columns = 123;
                settings.glyphAspectRatio = 0.71f;
                settings.gamma = 1.25f;
                settings.lumaExposure = 1.4f;
                settings.characterOffset = -4;
                settings.minimumGlyphIndex = 2;
                settings.localContrastStrength = 0.5f;
                settings.colorGain = 2.5f;
                settings.colorLift = 0.35f;
                settings.backgroundColor = new Color(0.1f, 0.2f, 0.3f, 0.4f);
                settings.preserveSourceColor = false;
                settings.glyphColor = new Color(0.6f, 0.7f, 0.8f, 0.9f);
                template.EnableKeyword("_SOURCE_MAIN_TEX");

                Assert.That(controller.Apply(), Is.True);
                var clone = controller.Material;
                Assert.That(clone, Is.Not.Null);
                Assert.That(clone, Is.Not.SameAs(template));
                Assert.That(clone.hideFlags, Is.EqualTo(HideFlags.DontSave));
                Assert.That(feature.passMaterial, Is.SameAs(clone));
                Assert.That(clone.GetFloat("_EffectEnabled"), Is.EqualTo(0f));
                Assert.That(clone.GetTexture("_GlyphAtlas"), Is.SameAs(atlas));
                Assert.That(clone.GetFloat("_Columns"), Is.EqualTo(123f));
                Assert.That(clone.GetFloat("_GlyphAspectRatio"), Is.EqualTo(0.71f).Within(0.0001f));
                Assert.That(clone.GetFloat("_Gamma"), Is.EqualTo(1.25f));
                Assert.That(clone.GetFloat("_LumaExposure"), Is.EqualTo(1.4f));
                Assert.That(clone.GetFloat("_CharacterOffset"), Is.EqualTo(-4f));
                Assert.That(clone.GetFloat("_MinimumGlyphIndex"), Is.EqualTo(2f));
                Assert.That(clone.GetFloat("_LocalContrastStrength"), Is.EqualTo(0.5f));
                Assert.That(clone.GetFloat("_ColorGain"), Is.EqualTo(2.5f));
                Assert.That(clone.GetFloat("_ColorLift"), Is.EqualTo(0.35f).Within(0.0001f));
                Assert.That(clone.GetColor("_ColdFogColor"), Is.EqualTo(settings.coldFogColor).Using(ColorEqualityComparer.Instance));
                Assert.That(clone.GetColor("_BackgroundColor"), Is.EqualTo(settings.backgroundColor).Using(ColorEqualityComparer.Instance));
                Assert.That(clone.GetFloat("_PreserveSourceColor"), Is.EqualTo(0f));
                Assert.That(clone.GetColor("_GlyphColor"), Is.EqualTo(settings.glyphColor).Using(ColorEqualityComparer.Instance));
                Assert.That(clone.IsKeywordEnabled("_SOURCE_MAIN_TEX"), Is.False);
                Assert.That(clone.IsKeywordEnabled("_ASCII_LOCAL_CONTRAST"), Is.True);

                settings.enabled = true;
                settings.preserveSourceColor = true;
                settings.localContrastStrength = 0f;
                Assert.That(controller.Apply(), Is.True);
                Assert.That(controller.Material, Is.SameAs(clone));
                Assert.That(clone.GetFloat("_EffectEnabled"), Is.EqualTo(1f));
                Assert.That(clone.GetFloat("_PreserveSourceColor"), Is.EqualTo(1f));
                Assert.That(clone.IsKeywordEnabled("_ASCII_LOCAL_CONTRAST"), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void Apply_ValidatesAndAppliesClampedSettings()
        {
            var gameObject = new GameObject("ASCII controller validation test");
            var feature = CreateFeature();
            var template = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, template, atlas);
                var settings = controller.Settings;
                settings.columns = 1;
                settings.glyphAspectRatio = 0f;
                settings.gamma = -2f;
                settings.characterOffset = 999;
                settings.colorGain = -1f;
                settings.colorLift = -1f;

                Assert.That(controller.Apply(), Is.True);
                var clone = controller.Material;
                Assert.That(settings.columns, Is.EqualTo(16));
                Assert.That(settings.glyphAspectRatio, Is.EqualTo(0.58f).Within(0.0001f));
                Assert.That(settings.gamma, Is.EqualTo(0.05f));
                Assert.That(settings.characterOffset, Is.EqualTo(9));
                Assert.That(settings.colorGain, Is.EqualTo(0f));
                Assert.That(settings.colorLift, Is.EqualTo(0f));
                Assert.That(clone.GetFloat("_Columns"), Is.EqualTo(16f));
                Assert.That(clone.GetFloat("_GlyphAspectRatio"), Is.EqualTo(0.58f).Within(0.0001f));
                Assert.That(clone.GetFloat("_Gamma"), Is.EqualTo(0.05f));
                Assert.That(clone.GetFloat("_CharacterOffset"), Is.EqualTo(9f));
                Assert.That(clone.GetFloat("_ColorGain"), Is.EqualTo(0f));
                Assert.That(clone.GetFloat("_ColorLift"), Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void Apply_RecoversAfterDependenciesBecomeValid()
        {
            LogAssert.Expect(LogType.Error, MissingDependencyMessage);
            var gameObject = new GameObject("ASCII controller recovery test");
            var feature = CreateFeature();
            var template = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                Assert.That(controller.Apply(), Is.False);
                Assert.That(controller.Material, Is.Null);

                SetDependencies(controller, feature, template, atlas);
                controller.Settings.columns = 144;

                Assert.That(controller.Apply(), Is.True);
                Assert.That(controller.Material.GetFloat("_EffectEnabled"), Is.EqualTo(1f));
                Assert.That(controller.Material.GetTexture("_GlyphAtlas"), Is.SameAs(atlas));
                Assert.That(controller.Material.GetFloat("_Columns"), Is.EqualTo(144f));
                Assert.That(feature.passMaterial, Is.SameAs(controller.Material));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void Apply_AssetBackedTemplateRemainsUnchanged()
        {
            var template = AssetDatabase.LoadAssetAtPath<Material>(TemplatePath);
            Assert.That(template, Is.Not.Null);
            var templateFile = Path.Combine(Directory.GetParent(Application.dataPath).FullName, TemplatePath);
            var bytesBefore = File.ReadAllBytes(templateFile);
            var propertiesBefore = EditorJsonUtility.ToJson(template);
            var keywordBefore = template.IsKeywordEnabled("_SOURCE_MAIN_TEX");

            var gameObject = new GameObject("ASCII controller immutable template test");
            var feature = CreateFeature();
            var atlas = CreateAtlas();
            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, template, atlas);
                controller.Settings.columns = 222;
                controller.Settings.enabled = false;

                Assert.That(controller.Apply(), Is.True);
                Assert.That(controller.Material, Is.Not.SameAs(template));
                Assert.That(template.GetFloat("_Columns"), Is.Not.EqualTo(222f));
                Assert.That(EditorJsonUtility.ToJson(template), Is.EqualTo(propertiesBefore));
                Assert.That(template.IsKeywordEnabled("_SOURCE_MAIN_TEX"), Is.EqualTo(keywordBefore));
                CollectionAssert.AreEqual(bytesBefore, File.ReadAllBytes(templateFile));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void Apply_TwoControllersOwnIsolatedClones()
        {
            var firstObject = new GameObject("ASCII controller isolation one");
            var secondObject = new GameObject("ASCII controller isolation two");
            var firstFeature = CreateFeature();
            var secondFeature = CreateFeature();
            var template = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var first = firstObject.AddComponent<AsciiRuntimeController>();
                var second = secondObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(first, firstFeature, template, atlas);
                SetDependencies(second, secondFeature, template, atlas);
                first.Settings.columns = 80;
                second.Settings.columns = 160;

                Assert.That(first.Apply(), Is.True);
                Assert.That(second.Apply(), Is.True);
                Assert.That(first.Material, Is.Not.SameAs(second.Material));
                Assert.That(firstFeature.passMaterial, Is.SameAs(first.Material));
                Assert.That(secondFeature.passMaterial, Is.SameAs(second.Material));
                Assert.That(first.Material.GetFloat("_Columns"), Is.EqualTo(80f));
                Assert.That(second.Material.GetFloat("_Columns"), Is.EqualTo(160f));
            }
            finally
            {
                Object.DestroyImmediate(firstObject);
                Object.DestroyImmediate(secondObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(firstFeature);
                Object.DestroyImmediate(secondFeature);
            }
        }

        [Test]
        public void Apply_TemplateSwapDestroysOldCloneAndUsesNewTemplateProvenance()
        {
            var gameObject = new GameObject("ASCII controller template swap test");
            var feature = CreateFeature();
            var firstTemplate = CreateMaterial();
            var secondTemplate = CreateMaterial();
            var atlas = CreateAtlas();
            firstTemplate.renderQueue = 2101;
            secondTemplate.renderQueue = 2456;

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, firstTemplate, atlas);
                Assert.That(controller.Apply(), Is.True);
                var oldClone = controller.Material;
                Assert.That(oldClone.renderQueue, Is.EqualTo(firstTemplate.renderQueue));

                SetDependencies(controller, feature, secondTemplate, atlas);
                Assert.That(controller.Apply(), Is.True);
                var newClone = controller.Material;

                Assert.That(oldClone == null, Is.True);
                Assert.That(newClone, Is.Not.Null);
                Assert.That(newClone, Is.Not.SameAs(oldClone));
                Assert.That(newClone.shader, Is.SameAs(secondTemplate.shader));
                Assert.That(newClone.renderQueue, Is.EqualTo(secondTemplate.renderQueue));
                Assert.That(feature.passMaterial, Is.SameAs(newClone));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(firstTemplate);
                Object.DestroyImmediate(secondTemplate);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void Apply_FeatureSwapPreservesForeignMaterialOnPreviousFeature()
        {
            var gameObject = new GameObject("ASCII controller feature swap ownership test");
            var firstFeature = CreateFeature();
            var secondFeature = CreateFeature();
            var template = CreateMaterial();
            var foreign = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, firstFeature, template, atlas);
                Assert.That(controller.Apply(), Is.True);
                var clone = controller.Material;
                firstFeature.passMaterial = foreign;

                SetDependencies(controller, secondFeature, template, atlas);
                Assert.That(controller.Apply(), Is.True);

                Assert.That(firstFeature.passMaterial, Is.SameAs(foreign));
                Assert.That(secondFeature.passMaterial, Is.SameAs(clone));
                Assert.That(controller.Material, Is.SameAs(clone));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(foreign);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(firstFeature);
                Object.DestroyImmediate(secondFeature);
            }
        }

        [Test]
        public void Apply_MissingDependencyPreservesForeignMaterial()
        {
            var gameObject = new GameObject("ASCII controller foreign material bypass test");
            var feature = CreateFeature();
            var template = CreateMaterial();
            var foreign = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, template, atlas);
                Assert.That(controller.Apply(), Is.True);
                var clone = controller.Material;
                feature.passMaterial = foreign;

                LogAssert.Expect(LogType.Error, MissingDependencyMessage);
                SetDependencies(controller, feature, template, null);
                Assert.That(controller.Apply(), Is.False);

                Assert.That(feature.passMaterial, Is.SameAs(foreign));
                Assert.That(clone.GetFloat("_EffectEnabled"), Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(foreign);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void OnValidate_CoalescesValidatedSettingsIntoMaterialApply()
        {
            var gameObject = new GameObject("ASCII controller delayed settings test");
            var feature = CreateFeature();
            var template = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, template, atlas);
                Assert.That(controller.Apply(), Is.True);
                var clone = controller.Material;
                Assert.That(clone.GetFloat("_Columns"), Is.EqualTo(64f));

                controller.Settings.columns = 1;
                InvokeLifecycle(controller, "OnValidate");
                InvokeLifecycle(controller, "OnValidate");
                Assert.That(controller.Settings.columns, Is.EqualTo(16));
                Assert.That(clone.GetFloat("_Columns"), Is.EqualTo(64f));

                PumpEditorDelayCall();

                Assert.That(controller.Material, Is.SameAs(clone));
                Assert.That(clone.GetFloat("_Columns"), Is.EqualTo(16f));
                Assert.That(feature.passMaterial, Is.SameAs(clone));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void OnValidate_AtlasRemovalSchedulesSafeBypass()
        {
            var gameObject = new GameObject("ASCII controller delayed atlas removal test");
            var feature = CreateFeature();
            var template = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, template, atlas);
                Assert.That(controller.Apply(), Is.True);
                var clone = controller.Material;

                LogAssert.Expect(LogType.Error, MissingDependencyMessage);
                SetDependencies(controller, feature, template, null);
                InvokeLifecycle(controller, "OnValidate");
                PumpEditorDelayCall();

                Assert.That(feature.passMaterial, Is.Null);
                Assert.That(clone.GetFloat("_EffectEnabled"), Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void OnValidate_FeatureSwapSchedulesOwnedCloneReassignment()
        {
            var gameObject = new GameObject("ASCII controller delayed feature swap test");
            var firstFeature = CreateFeature();
            var secondFeature = CreateFeature();
            var template = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, firstFeature, template, atlas);
                Assert.That(controller.Apply(), Is.True);
                var clone = controller.Material;

                SetDependencies(controller, secondFeature, template, atlas);
                InvokeLifecycle(controller, "OnValidate");
                PumpEditorDelayCall();

                Assert.That(firstFeature.passMaterial, Is.Null);
                Assert.That(secondFeature.passMaterial, Is.SameAs(clone));
                Assert.That(controller.Material, Is.SameAs(clone));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(firstFeature);
                Object.DestroyImmediate(secondFeature);
            }
        }

        [Test]
        public void OnDisable_ClearsFeatureAndDestroysOwnedClone()
        {
            var gameObject = new GameObject("ASCII controller disable cleanup test");
            var feature = CreateFeature();
            var template = CreateMaterial();
            var atlas = CreateAtlas();

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, template, atlas);
                Assert.That(controller.Apply(), Is.True);
                var clone = controller.Material;

                InvokeLifecycle(controller, "OnDisable");
                PumpEditorDelayCall();

                Assert.That(feature.passMaterial, Is.Null);
                Assert.That(controller.Material, Is.Null);
                Assert.That(clone == null, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(feature);
            }
        }

        [Test]
        public void OnDestroy_ClearsFeatureAndDestroysOwnedClone()
        {
            var gameObject = new GameObject("ASCII controller destroy cleanup test");
            var feature = CreateFeature();
            var template = CreateMaterial();
            var atlas = CreateAtlas();
            Material clone = null;

            try
            {
                var controller = gameObject.AddComponent<AsciiRuntimeController>();
                SetDependencies(controller, feature, template, atlas);
                Assert.That(controller.Apply(), Is.True);
                clone = controller.Material;

                InvokeLifecycle(controller, "OnDestroy");
                PumpEditorDelayCall();

                Assert.That(feature.passMaterial, Is.Null);
                Assert.That(clone == null, Is.True);
            }
            finally
            {
                if (gameObject != null) Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(atlas);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(feature);
            }
        }

        private static Material CreateMaterial()
        {
            var shader = Shader.Find("Hidden/AsciiRenderer/Glyph");
            Assert.That(shader, Is.Not.Null);
            return new Material(shader);
        }

        private static Texture2D CreateAtlas()
        {
            return new Texture2D(AsciiSettings.GlyphCount, 1, TextureFormat.RGBA32, false, true);
        }

        private static FullScreenPassRendererFeature CreateFeature()
        {
            return ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
        }

        private static void InvokeLifecycle(AsciiRuntimeController controller, string methodName)
        {
            var method = typeof(AsciiRuntimeController).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName);
            method.Invoke(controller, null);
        }

        private static void PumpEditorDelayCall()
        {
            var method = typeof(EditorApplication).GetMethod(
                "Internal_CallDelayFunctions",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, "Unity Editor delay-call pump API");
            method.Invoke(null, null);
        }

        private static void SetDependencies(
            AsciiRuntimeController controller,
            FullScreenPassRendererFeature feature,
            Material template,
            Texture2D atlas)
        {
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("rendererFeature").objectReferenceValue = feature;
            serialized.FindProperty("materialTemplate").objectReferenceValue = template;
            serialized.FindProperty("glyphAtlas").objectReferenceValue = atlas;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
