using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.FranksConveyor
{
    [ExecuteAlways]
    [SelectionBase]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CapsuleCollider))]
    public sealed class ConveyorTreePrefab : MonoBehaviour
    {
        public const string LocalResourceFolder = "FranksConveyorPizzaDoggy";
        public const string LiveModelName = "tree_rt_1";
        public const string DeadModelName = "dead_tree_rt_1";
        public const string PrefabResourceFolder = "FranksConveyorTreePrefabs";
        public const string LivePrefabName = "PSX Live Tree";
        public const string DeadPrefabName = "PSX Dead Tree";
        public const string MissingPackMessage = "Frank's Conveyor needs the locally acquired Pizza Doggy Retro Tree Pack. "
            + "Run tools/install-conveyor-trees.py with your local catalog.json and refresh Unity. "
            + "See docs/validation/franks-conveyor-catalog-art.md.";

        [SerializeField] string modelName;
        [SerializeField] Renderer fallbackRenderer;

        sealed class WindMaterial
        {
            public Material material;
            public int users;
        }

        static readonly Dictionary<Material, WindMaterial> windMaterials = new();
        readonly List<Material> windSources = new();

        GameObject visual;
        Renderer[] renderers;
        VegetationWind modelWind;
        VegetationWind fallbackWind;
        Matrix4x4 lastWindPose;
        bool hiddenFallback;
        bool suppressedCollider;

        void OnEnable()
        {
            if (gameObject.scene.IsValid())
                TryGetRenderers(out _);
        }

        void OnDisable() => ClearVisual();

#if UNITY_EDITOR
        void Update()
        {
            if (Application.IsPlaying(gameObject) || !fallbackRenderer) return;
            if (!visual)
            {
                TryGetRenderers(out _);
                return;
            }
            if (modelWind && transform.localToWorldMatrix != lastWindPose)
                ConfigureWind();
        }
#endif

        public bool TryGetRenderers(out Renderer[] modelRenderers)
        {
            if (!visual)
                CreateVisual();
            modelRenderers = renderers ?? Array.Empty<Renderer>();
            return modelRenderers.Length > 0;
        }

        void CreateVisual()
        {
            if (string.IsNullOrEmpty(modelName))
                return;

            var model = Resources.Load<GameObject>(LocalResourceFolder + "/" + modelName);
            string otherModel = modelName == LiveModelName ? DeadModelName : LiveModelName;
            if (!model || (fallbackRenderer && !Resources.Load<GameObject>(LocalResourceFolder + "/" + otherModel)))
            {
                // Keep the original forest and its collision when the local model pair is incomplete.
                if (Application.IsPlaying(gameObject))
                {
                    var trunk = GetComponent<CapsuleCollider>();
                    suppressedCollider |= trunk.enabled;
                    trunk.enabled = false;
                }
                return;
            }

            var editorPreview = !Application.IsPlaying(gameObject);
            visual = new GameObject("Tree model");
            visual.transform.SetParent(transform, false);
            var instance = Instantiate(model, visual.transform, false);
            if (editorPreview)
                foreach (var node in visual.GetComponentsInChildren<Transform>(true))
                    node.gameObject.hideFlags = HideFlags.DontSave;

            renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                ClearVisual();
                return;
            }

            var bounds = ModelBounds(renderers, transform.worldToLocalMatrix);
            if (bounds.size.y <= 0)
            {
                ClearVisual();
                return;
            }

            float scale = 1f / bounds.size.y;
            visual.transform.localScale = Vector3.one * scale;
            visual.transform.localPosition = Vector3.down * (bounds.min.y * scale);

            if (suppressedCollider)
            {
                GetComponent<CapsuleCollider>().enabled = true;
                suppressedCollider = false;
            }
            if (fallbackRenderer)
                ApplyFallbackSettings();
        }

        void ClearVisual()
        {
            if (hiddenFallback && fallbackRenderer)
                fallbackRenderer.forceRenderingOff = false;
            hiddenFallback = false;
            if (suppressedCollider)
                GetComponent<CapsuleCollider>().enabled = true;
            suppressedCollider = false;
            if (!visual)
                return;
            var instance = visual;
            visual = null;
            renderers = null;
            modelWind = null;
            fallbackWind = null;
            if (Application.IsPlaying(gameObject))
            {
                instance.SetActive(false);
                Destroy(instance);
            }
            else
                DestroyImmediate(instance);

            foreach (var source in windSources)
            {
                var wind = windMaterials[source];
                if (--wind.users != 0) continue;
                windMaterials.Remove(source);
                if (Application.IsPlaying(gameObject))
                    Destroy(wind.material);
                else
                    DestroyImmediate(wind.material);
            }
            windSources.Clear();
        }

        void ApplyFallbackSettings()
        {
            fallbackWind = fallbackRenderer.GetComponent<VegetationWind>();
            Shader windShader = null;
            if (fallbackWind && fallbackWind.enabled)
                foreach (var original in fallbackRenderer.sharedMaterials)
                    if (original && original.shader.name == "DarkFantasy/Vegetation Wind Lit")
                    {
                        windShader = original.shader;
                        break;
                    }

            foreach (var renderer in renderers)
            {
                renderer.gameObject.layer = gameObject.layer;
                renderer.renderingLayerMask = fallbackRenderer.renderingLayerMask;
                renderer.shadowCastingMode = fallbackRenderer.shadowCastingMode;
                renderer.receiveShadows = fallbackRenderer.receiveShadows;
                if (!windShader) continue;

                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var original = materials[i];
                    if (!original || !original.HasTexture("baseColorTexture")) continue;
                    if (!windMaterials.TryGetValue(original, out var wind))
                    {
                        wind = new WindMaterial { material = MakeWindMaterial(original, windShader) };
                        windMaterials.Add(original, wind);
                    }
                    wind.users++;
                    windSources.Add(original);
                    materials[i] = wind.material;
                }
                renderer.sharedMaterials = materials;
            }

            if (windShader)
            {
                modelWind = visual.AddComponent<VegetationWind>();
                ConfigureWind();
            }
            hiddenFallback = !fallbackRenderer.forceRenderingOff;
            fallbackRenderer.forceRenderingOff = true;
        }

        void ConfigureWind()
        {
            modelWind.enabled = false;
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            modelWind.ConfigureFrom(fallbackWind, renderers, bounds);
            modelWind.enabled = true;
            lastWindPose = transform.localToWorldMatrix;
        }

        static Material MakeWindMaterial(Material original, Shader shader)
        {
            bool cutout = original.IsKeywordEnabled("_ALPHATEST_ON");
            var material = new Material(shader) { name = original.name + " wind", hideFlags = HideFlags.DontSave };
            material.SetTexture("_BaseMap", original.GetTexture("baseColorTexture"));
            material.SetFloat("_Smoothness", 0);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_AlphaClip", cutout ? 1 : 0);
            material.SetFloat("_Cutoff", .5f);
            material.SetShaderPassEnabled("MotionVectors", false);
            if (cutout)
            {
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            return material;
        }

        static Bounds ModelBounds(Renderer[] renderers, Matrix4x4 rootFromWorld)
        {
            var first = renderers[0];
            var bounds = new Bounds(rootFromWorld.MultiplyPoint3x4(first.bounds.center), Vector3.zero);
            foreach (var renderer in renderers)
            {
                var local = renderer.localBounds;
                var rootFromRenderer = rootFromWorld * renderer.localToWorldMatrix;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    var offset = Vector3.Scale(local.extents, new Vector3(x, y, z));
                    bounds.Encapsulate(rootFromRenderer.MultiplyPoint3x4(local.center + offset));
                }
            }
            return bounds;
        }
    }
}
