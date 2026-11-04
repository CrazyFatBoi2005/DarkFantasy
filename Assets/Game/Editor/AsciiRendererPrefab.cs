using AsciiRenderer;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// The approved ASCII render configuration, as a prefab and as the one table it is generated
    /// from.
    ///
    /// <para>Why this file exists. The configuration used to live in exactly one place — inside
    /// <c>DarkFantasy_Test.unity</c>, on a hand-tuned <see cref="AsciiRuntimeController"/>. Every
    /// other path to an ASCII renderer produced <em>field defaults</em>: a fresh
    /// <c>AddComponent</c>, a new scene, a second agent wiring it by hand. Defaults are not a
    /// milder version of the approved look, they are a different render — 64 columns against 640,
    /// a 10-tile alphabet against the measured 19, no edge strokes, no depth fade, no unknown
    /// pass, and the wrong atlas. It happened: the working tree was found with the scene silently
    /// reset to defaults while the committed scene still carried the approved numbers.</para>
    ///
    /// <para>So the numbers live here, in code, and the prefab is <em>generated</em> from them.
    /// Instantiating the prefab is the only supported way to put an ASCII renderer in a scene —
    /// <c>Install ASCII Feature</c> does exactly that — and
    /// <c>AsciiRendererPrefabTests</c> fails if either the table or the prefab drifts from the
    /// other.</para>
    ///
    /// <para>Two values are derived rather than typed: <c>glyphCount</c> and <c>rampCount</c> come
    /// from <see cref="AsciiAtlasBuilder"/>, because they are facts about the atlas the builder
    /// writes and a copy here would be a second truth to keep in sync.</para>
    /// </summary>
    public static class AsciiRendererPrefab
    {
        public const string PrefabPath = "Assets/Game/Prefabs/AsciiRendererB1.prefab";

        /// <summary>Name of the scene object. <c>DarkFantasySetup</c> finds the host by this name,
        /// so an instance is renamed to it explicitly rather than inheriting the asset's.</summary>
        public const string ObjectName = "ASCII Renderer B1";

        private const string RendererPath = "Assets/SourceFiles/Settings/PC_Renderer.asset";
        private const string MaterialPath = "Assets/AsciiRenderer/Materials/AsciiB1.mat";
        private const string UnknownPatternPath = "Assets/Game/Art/unknown-pattern.png";

        /// <summary>
        /// Tone/atlas settings recovered from the approved 2026-07-26 test scene.
        /// Updated 2026-11-03: user selected B, 240 columns, 45% ASCII on a fixed 1080p canvas.
        ///
        /// The grid and the noise are compression decisions rather than taste: at CRF 23 the greybox
        /// scene costs 2285 kbps at 640 columns against 3773 at 800, and dither adds ~30% distortion
        /// on any grid, hence <c>ditherStrength 0</c>. Glyph ink from a real font tops out near 27%
        /// coverage, hence the high <c>colorGain</c> and <c>lumaExposure</c>. <c>backgroundColor</c>
        /// is design/04's void black <c>#0A0807</c> — design/05 A9: pure black reads as a hole in
        /// the render, so the void keeps a warm tint.
        /// </summary>
        public static void ApplyApprovedSettings(SerializedObject controller)
        {
            SetFloat(controller, "settings.glyphAspectRatio", 0.58f);
            SetInt(controller, "settings.columns", 240);
            SetBool(controller, "settings.fixedCanvas", true);
            SetInt(controller, "settings.canvasHeight", 1080);
            SetFloat(controller, "settings.styleStrength", 0.45f);
            SetFloat(controller, "settings.coldFogStrength", 1f);
            SetFloat(controller, "settings.coldFogStart", 2.5f);
            SetFloat(controller, "settings.coldFogSoftness", 10f);
            SetFloat(controller, "settings.coldFogEnd", 8f);
            SetColor(controller, "settings.coldFogColor", new Color(.045f, .052f, .065f, 1f));
            SetFloat(controller, "settings.gamma", 0.6f);
            SetFloat(controller, "settings.lumaExposure", 8f);
            SetInt(controller, "settings.characterOffset", 0);
            SetInt(controller, "settings.minimumGlyphIndex", 0);
            SetFloat(controller, "settings.localContrastStrength", 0.15f);
            SetFloat(controller, "settings.colorGain", 8f);
            SetFloat(controller, "settings.colorLift", 0.001f);
            SetColor(controller, "settings.backgroundColor", new Color(.004f,.005f,.008f,1f));
            SetBool(controller, "settings.preserveSourceColor", true);
            SetColor(controller, "settings.glyphColor", new Color(0.88f, 0.95f, 0.90f, 1f));
            SetFloat(controller, "settings.glyphAlpha", 1f);
            SetFloat(controller, "settings.backgroundOpacity", 1f);
            SetFloat(controller, "settings.blackPoint", 0.012f);
            SetFloat(controller, "settings.blackKnee", 0.005f);
            SetFloat(controller, "settings.edgeSensitivity", 0.3f);
            SetFloat(controller, "settings.depthFadeDistance", 42f);
            SetFloat(controller, "settings.ditherStrength", 0f);
            SetBool(controller, "settings.enabled", true);

            // design/07: unknown props are drawn with '?'. The tile indices are the atlas's own
            // layout, so they come from the builder together with the counts below.
            SetInt(controller, "settings.questionBase", AsciiAtlasBuilder.QuestionBase);
            SetInt(controller, "settings.questionCount", AsciiAtlasBuilder.QuestionCount);
            SetFloat(controller, "settings.unknownCellSizeOS", 0.7f);
            SetColor(controller, "settings.unknownColor", Color.white);
            SetFloat(controller, "settings.unknownDensity", 1f);

            // Facts about the atlas the builder writes, never a second copy of them. The gutter
            // especially: it is one slot's empty share, and a typed 0.1 that stopped matching the
            // builder would show up as a bright frame around every cell.
            SetInt(controller, "settings.glyphCount", AsciiAtlasBuilder.GlyphCount);
            SetInt(controller, "settings.rampCount", AsciiAtlasBuilder.RampCount);
            SetFloat(controller, "settings.glyphGutter", AsciiAtlasBuilder.GutterFraction);
        }

        /// <summary>
        /// Points the controller at the three assets it cannot work without, plus the unknown-pass
        /// pattern. All four are project assets, which is what lets a prefab carry them at all —
        /// nothing here is a scene reference.
        /// </summary>
        /// <returns>False, with the reason logged, if any asset is missing.</returns>
        public static bool ApplyReferences(SerializedObject controller)
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AsciiAtlasBuilder.AtlasPath);
            var unknownPattern = AssetDatabase.LoadAssetAtPath<Texture2D>(UnknownPatternPath);

            if (rendererData == null || material == null || atlas == null)
            {
                Debug.LogError(
                    "[DarkFantasy] ASCII prefab: missing "
                    + (rendererData == null ? RendererPath : material == null ? MaterialPath : AsciiAtlasBuilder.AtlasPath)
                    + ". Run Dark Fantasy/Rebuild ASCII Atlas and Install ASCII Feature first.");
                return false;
            }

            FullScreenPassRendererFeature feature = null;
            foreach (ScriptableRendererFeature candidate in rendererData.rendererFeatures)
            {
                if (candidate is FullScreenPassRendererFeature pass && pass.name == ObjectName)
                {
                    feature = pass;
                    break;
                }
            }

            if (feature == null)
            {
                Debug.LogError(
                    $"[DarkFantasy] ASCII prefab: no FullScreenPassRendererFeature named '{ObjectName}' "
                    + $"on {RendererPath}. Run Dark Fantasy/Install ASCII Feature first — it creates the feature.");
                return false;
            }

            controller.FindProperty("rendererFeature").objectReferenceValue = feature;
            controller.FindProperty("materialTemplate").objectReferenceValue = material;
            controller.FindProperty("glyphAtlas").objectReferenceValue = atlas;

            if (unknownPattern == null)
            {
                Debug.LogWarning(
                    $"[DarkFantasy] ASCII prefab: {UnknownPatternPath} missing, unknown '?' pass left without a pattern.");
            }

            controller.FindProperty("settings.unknownPattern").objectReferenceValue = unknownPattern;
            return true;
        }

        /// <summary>
        /// Writes the prefab from the table above. Idempotent, like everything under
        /// Dark Fantasy/*: re-running replaces the asset in place, so existing instances keep
        /// their link and pick the new values up.
        /// </summary>
        [MenuItem("Dark Fantasy/Rebuild ASCII Renderer Prefab", priority = 22)]
        public static void Rebuild()
        {
            var temporary = new GameObject(ObjectName);
            try
            {
                var controller = temporary.AddComponent<AsciiRuntimeController>();
                temporary.AddComponent<DarkFantasy.Rendering.FogController>();
                var serialized = new SerializedObject(controller);
                if (!ApplyReferences(serialized))
                {
                    return;
                }

                ApplyApprovedSettings(serialized);
                serialized.ApplyModifiedPropertiesWithoutUndo();

                if (!AssetDatabase.IsValidFolder("Assets/Game/Prefabs"))
                {
                    AssetDatabase.CreateFolder("Assets/Game", "Prefabs");
                }

                PrefabUtility.SaveAsPrefabAsset(temporary, PrefabPath, out bool saved);
                if (!saved)
                {
                    Debug.LogError($"[DarkFantasy] ASCII prefab: failed to write {PrefabPath}.");
                    return;
                }

                AssetDatabase.SaveAssets();
                Debug.Log(
                    $"[DarkFantasy] ASCII renderer prefab written to {PrefabPath}: "
                    + $"{240} columns, alphabet {AsciiAtlasBuilder.GlyphCount} tiles "
                    + $"({AsciiAtlasBuilder.RampCount} ramp), edge 0.3, depth fade 42 m. "
                    + "Instantiate this instead of adding AsciiRuntimeController by hand — "
                    + "a fresh component carries field defaults, which is a different render.");
            }
            finally
            {
                Object.DestroyImmediate(temporary);
            }
        }

        /// <summary>
        /// The scene's ASCII renderer, as a prefab instance, whatever state the scene was in.
        ///
        /// A plain object left by an older install — or by anyone adding the component by hand —
        /// is replaced rather than patched: patching would leave the settings that made it wrong
        /// in the first place, and there is nothing on such an object worth keeping that the
        /// prefab does not carry.
        /// </summary>
        public static GameObject EnsureInScene()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                // Built on demand rather than reported missing: the caller is Install ASCII
                // Feature, which has just created the renderer feature the prefab needs, so this
                // is the first-install path and not an error.
                Rebuild();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            }

            if (prefab == null)
            {
                Debug.LogError(
                    $"[DarkFantasy] {PrefabPath} could not be built. See the errors above.");
                return null;
            }

            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name != ObjectName)
                {
                    continue;
                }

                if (PrefabUtility.GetCorrespondingObjectFromSource(root) == prefab)
                {
                    // Already an instance of this prefab. Property overrides are the one way the
                    // approved configuration can still drift, so drop them.
                    PrefabUtility.RevertPrefabInstance(root, InteractionMode.AutomatedAction);
                    return root;
                }

                Undo.DestroyObjectImmediate(root);
                break;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance, "Install ASCII Feature");
            instance.name = ObjectName;
            return instance;
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.magenta;
        }

        private static void SetFloat(SerializedObject so, string path, float value)
        {
            Find(so, path).floatValue = value;
        }

        private static void SetInt(SerializedObject so, string path, int value)
        {
            Find(so, path).intValue = value;
        }

        private static void SetBool(SerializedObject so, string path, bool value)
        {
            Find(so, path).boolValue = value;
        }

        private static void SetColor(SerializedObject so, string path, Color value)
        {
            Find(so, path).colorValue = value;
        }

        /// <summary>Throws rather than silently writing nothing: a renamed settings field would
        /// otherwise drop one approved value with no sign, which is the exact failure mode this
        /// whole file exists to make impossible.</summary>
        private static SerializedProperty Find(SerializedObject so, string path)
        {
            SerializedProperty property = so.FindProperty(path);
            if (property == null)
            {
                throw new System.InvalidOperationException(
                    $"AsciiRuntimeController has no serialized property '{path}'. "
                    + "The approved-settings table in AsciiRendererPrefab is out of date with AsciiSettings.");
            }

            return property;
        }
    }
}
