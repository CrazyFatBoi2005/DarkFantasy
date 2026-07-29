using AsciiRenderer;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// Guards the one thing that already went wrong: the approved ASCII configuration existing in
    /// exactly one hand-tuned place, and every other path producing field defaults.
    ///
    /// The prefab is the artefact agents and scenes consume; the table in
    /// <see cref="AsciiRendererPrefab"/> is what it is generated from. These tests fail if either
    /// drifts from the other, if the prefab loses an asset reference, or if it ever comes to carry
    /// the component's own defaults — which are not a milder version of the look, they are a
    /// different render.
    /// </summary>
    public class AsciiRendererPrefabTests
    {
        private static AsciiRuntimeController LoadPrefabController()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AsciiRendererPrefab.PrefabPath);
            Assert.That(
                prefab, Is.Not.Null,
                AsciiRendererPrefab.PrefabPath + " is missing. It is the only supported way to put "
                + "an ASCII renderer in a scene — run Dark Fantasy/Rebuild ASCII Renderer Prefab.");

            var controller = prefab.GetComponent<AsciiRuntimeController>();
            Assert.That(
                controller, Is.Not.Null,
                "The prefab carries no AsciiRuntimeController, so instantiating it renders nothing.");
            return controller;
        }

        /// <summary>
        /// A controller with the approved table applied and nothing else, built inactive so the
        /// component's own OnEnable/OnValidate cannot reach <c>Apply()</c> — that would assign a
        /// runtime material to the project's URP renderer feature from inside a test.
        /// </summary>
        private static GameObject BuildReference(bool withReferences)
        {
            var host = new GameObject("AsciiApprovedReference");
            host.SetActive(false);
            var controller = host.AddComponent<AsciiRuntimeController>();
            var serialized = new SerializedObject(controller);
            if (withReferences)
            {
                Assert.That(
                    AsciiRendererPrefab.ApplyReferences(serialized), Is.True,
                    "The approved asset references could not be resolved. The renderer feature, the "
                    + "B1 material and the built atlas all have to exist before the prefab means anything.");
            }

            AsciiRendererPrefab.ApplyApprovedSettings(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return host;
        }

        [Test]
        public void Prefab_MatchesTheApprovedTablePropertyForProperty()
        {
            AsciiRuntimeController prefabController = LoadPrefabController();
            GameObject reference = BuildReference(withReferences: true);
            try
            {
                var expected = new SerializedObject(reference.GetComponent<AsciiRuntimeController>());
                var actual = new SerializedObject(prefabController);

                SerializedProperty expectedIterator = expected.GetIterator();
                int compared = 0;
                while (expectedIterator.NextVisible(true))
                {
                    if (expectedIterator.propertyPath == "m_Script")
                    {
                        continue;
                    }

                    SerializedProperty actualProperty = actual.FindProperty(expectedIterator.propertyPath);
                    Assert.That(
                        actualProperty, Is.Not.Null,
                        "The prefab has no '" + expectedIterator.propertyPath + "'. Rebuild it.");
                    Assert.That(
                        SerializedProperty.DataEquals(expectedIterator, actualProperty), Is.True,
                        "'" + expectedIterator.propertyPath + "' differs between the approved table in "
                        + "AsciiRendererPrefab and " + AsciiRendererPrefab.PrefabPath + ". Either the "
                        + "prefab was hand-edited — re-run Dark Fantasy/Rebuild ASCII Renderer Prefab "
                        + "— or the table changed and the prefab was not rebuilt with it. Both halves "
                        + "have to move together, or the next scene built from the prefab renders "
                        + "something nobody approved.");
                    compared++;
                }

                Assert.That(
                    compared, Is.GreaterThan(20),
                    "Almost nothing was compared, so this test proves almost nothing: the settings "
                    + "block should contribute a couple of dozen properties.");
            }
            finally
            {
                Object.DestroyImmediate(reference);
            }
        }

        [Test]
        public void Prefab_CarriesEveryAssetItCannotRenderWithout()
        {
            var serialized = new SerializedObject(LoadPrefabController());

            Assert.That(
                serialized.FindProperty("rendererFeature").objectReferenceValue, Is.Not.Null,
                "No renderer feature: AsciiRuntimeController.Apply bypasses itself and logs, and the "
                + "screen renders unprocessed.");
            Assert.That(
                serialized.FindProperty("materialTemplate").objectReferenceValue, Is.Not.Null,
                "No material template: same bypass.");

            var atlas = serialized.FindProperty("glyphAtlas").objectReferenceValue;
            Assert.That(atlas, Is.Not.Null, "No glyph atlas: same bypass.");
            Assert.That(
                AssetDatabase.GetAssetPath(atlas), Is.EqualTo(AsciiAtlasBuilder.AtlasPath),
                "The atlas must be the one AsciiAtlasBuilder writes. The package ships a 10-tile "
                + "sample at Assets/AsciiRenderer/Textures/ascii-glyph-atlas.png and both files exist, "
                + "so pointing at the wrong one fails quietly: the luminance ramp renders and the "
                + "directional strokes and '?' tiles are simply absent.");

            Assert.That(
                serialized.FindProperty("settings.unknownPattern").objectReferenceValue, Is.Not.Null,
                "No unknown pattern: design/07's '?' marks on unrecognised props have no lattice to "
                + "ride, so the unknown pass draws nothing.");
        }

        [Test]
        public void Prefab_IsNotJustTheComponentDefaults()
        {
            GameObject defaults = BuildReferenceWithoutTable();
            try
            {
                var expected = new SerializedObject(defaults.GetComponent<AsciiRuntimeController>());
                var actual = new SerializedObject(LoadPrefabController());

                // The four that separate the approved render from a fresh AddComponent by the widest
                // margin, and the four that were actually found reset in the working tree.
                AssertDiffers(expected, actual, "settings.columns");
                AssertDiffers(expected, actual, "settings.glyphCount");
                AssertDiffers(expected, actual, "settings.edgeSensitivity");
                AssertDiffers(expected, actual, "settings.lumaExposure");
            }
            finally
            {
                Object.DestroyImmediate(defaults);
            }
        }

        private static GameObject BuildReferenceWithoutTable()
        {
            var host = new GameObject("AsciiDefaultsReference");
            host.SetActive(false);
            host.AddComponent<AsciiRuntimeController>();
            return host;
        }

        private static void AssertDiffers(SerializedObject defaults, SerializedObject prefab, string path)
        {
            Assert.That(
                SerializedProperty.DataEquals(defaults.FindProperty(path), prefab.FindProperty(path)),
                Is.False,
                "'" + path + "' in the prefab equals the component's field default. Either the prefab "
                + "was built from a fresh component instead of the approved table, or a default was "
                + "edited to match the approved value and this test now watches nothing. Defaults are "
                + "a different render, not a milder one.");
        }
    }
}
