using System.Linq;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.EditorTools
{
    public static class ReadableRendererSetup
    {
        public const string RendererPath = "Assets/Game/Rendering/Readable/Readable_Renderer.asset";
        private const string Folder = "Assets/Game/Rendering/Readable/";

        [MenuItem("Dark Fantasy/Rendering/Readable Prototype/Build Separate Renderer")]
        public static void Build()
        {
            var source = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/SourceFiles/Settings/PC_Renderer.asset");
            if (source == null) throw new System.InvalidOperationException("Legacy renderer missing; no assets changed.");
            var unknownShader = Shader.Find("DarkFantasy/Readable Unknown Surface");
            var toneShader = Shader.Find("Hidden/DarkFantasy/ReadableTone");
            var pattern = AssetDatabase.LoadAssetAtPath<Texture>(UnknownPatternBuilder.PatternPath);
            if (unknownShader == null || toneShader == null || pattern == null)
                throw new System.InvalidOperationException("Readable shaders / question pattern missing; no assets changed.");
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = Object.Instantiate(source);
                renderer.name = "Readable Renderer (prototype)";
                renderer.rendererFeatures.Clear();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                // Reuse gameplay contracts, never share mutable feature instances with legacy.
                foreach (var feature in source.rendererFeatures)
                    if (feature != null && (feature.name == FogSetup.FeatureName || feature is AfterAsciiBillboardFeature))
                    {
                        var copy = Object.Instantiate(feature);
                        copy.name = feature.name;
                        if (copy is FullScreenPassRendererFeature screen && screen.passMaterial != null)
                        {
                            var material = Object.Instantiate(screen.passMaterial);
                            material.name = "Readable World Fog";
                            material.SetFloat("_LocalLightFog", 1);
                            AssetDatabase.AddObjectToAsset(material, renderer);
                            screen.passMaterial = material;
                        }
                        AssetDatabase.AddObjectToAsset(copy, renderer);
                        renderer.rendererFeatures.Add(copy);
                    }
            }
            var conceal = renderer.rendererFeatures.OfType<ReadableUnknownFeature>().FirstOrDefault();
            if (conceal == null)
            {
                conceal = ScriptableObject.CreateInstance<ReadableUnknownFeature>();
                conceal.name = "Readable Unknown Surfaces";
                AssetDatabase.AddObjectToAsset(conceal, renderer);
                renderer.rendererFeatures.Add(conceal);
            }
            var unknown = EnsureMaterial("UnknownSurface.mat", unknownShader);
            unknown.SetTexture("_Pattern", pattern);
            var serialized = new SerializedObject(conceal);
            serialized.FindProperty("surfaceMaterial").objectReferenceValue = unknown;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var tone = renderer.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(f => f.name == "Readable Tone");
            if (tone == null)
            {
                tone = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                tone.name = "Readable Tone";
                AssetDatabase.AddObjectToAsset(tone, renderer);
                renderer.rendererFeatures.Add(tone);
            }
            tone.passMaterial = EnsureMaterial("ReadableTone.mat", toneShader);
            tone.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            tone.fetchColorBuffer = true;
            tone.requirements = ScriptableRenderPassInput.None;
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer); EditorUtility.SetDirty(conceal); EditorUtility.SetDirty(tone); EditorUtility.SetDirty(unknown);
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Readable prototype renderer built. Legacy renderer and scenes unchanged; camera integration is a separate step.");
        }

        private static Material EnsureMaterial(string name, Shader shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + name);
            if (material != null) return material;
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, Folder + name);
            return material;
        }

        [MenuItem("Dark Fantasy/Rendering/Readable Prototype/Add Preview To Selected Camera")]
        public static void AddPreview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("Configure the preview outside Play Mode.");
            var camera = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<Camera>() : null;
            if (camera == null || EditorUtility.IsPersistent(camera) || !camera.gameObject.scene.IsValid())
                throw new System.InvalidOperationException("Select a scene world camera first.");
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) throw new System.InvalidOperationException("An active URP pipeline is required.");
            if (Object.FindObjectsByType<ReadableRendererPreview>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Any(existing => existing.gameObject != camera.gameObject))
                throw new System.InvalidOperationException("Only one preview camera is supported at a time. Remove the other preview first.");
            Build();
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            var pipelineData = new SerializedObject(pipeline);
            var list = pipelineData.FindProperty("m_RendererDataList");
            int index = -1;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == renderer) index = i;
            if (index < 0)
            {
                index = list.arraySize;
                list.InsertArrayElementAtIndex(index);
                list.GetArrayElementAtIndex(index).objectReferenceValue = renderer;
                pipelineData.ApplyModifiedProperties();
            }
            var cameraData = camera.GetUniversalAdditionalCameraData();
            int original = new SerializedObject(cameraData).FindProperty("m_RendererIndex").intValue;
            var preview = camera.GetComponent<ReadableRendererPreview>();
            if (preview != null) return;
            preview = Undo.AddComponent<ReadableRendererPreview>(camera.gameObject);
            var settings = new SerializedObject(preview);
            settings.FindProperty("pipeline").objectReferenceValue = pipeline;
            settings.FindProperty("originalIndex").intValue = original;
            settings.FindProperty("readableIndex").intValue = index;
            var controllers = camera.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<AsciiRenderer.AsciiRuntimeController>(true)).ToArray();
            var references = settings.FindProperty("legacyControllers");
            references.arraySize = controllers.Length;
            for (int i = 0; i < controllers.Length; i++) references.GetArrayElementAtIndex(i).objectReferenceValue = controllers[i];
            settings.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Added single-camera readable preview. Enter Play Mode and toggle Readable in Inspector. Scene not auto-saved.");
        }
    }
}
