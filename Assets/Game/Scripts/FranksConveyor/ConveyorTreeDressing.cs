using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.FranksConveyor
{
    public sealed class ConveyorTreeDressing : MonoBehaviour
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

        [Serializable]
        struct Placement
        {
            public Renderer source;
            public Vector3 position;
            public float yaw;
            public float height;
            public bool dead;
        }

        [SerializeField] Placement[] placements = Array.Empty<Placement>();
        [SerializeField, Min(1f), Tooltip("Widens the narrow catalog crowns without changing their authored height.")]
        float crownWidth = 1f;
        [SerializeField, Min(1f)] float heightMultiplier = 1.45f;
        [SerializeField, Min(1f)] float widthMultiplier = 1.15f;
        readonly List<(Renderer source, GameObject visual)> active = new();
        readonly Dictionary<Material, Material> windMaterials = new();

        void OnEnable() => BuildVisuals(editorPreview: false);

        void OnDisable() => ClearVisuals(immediate: !Application.isPlaying);

#if UNITY_EDITOR
        public void ShowEditorPreview()
        {
            if (!Application.isPlaying && isActiveAndEnabled && active.Count == 0)
                BuildVisuals(editorPreview: true);
        }

        public void ClearEditorPreview()
        {
            if (!Application.isPlaying) ClearVisuals(immediate: true);
        }
#endif

        void BuildVisuals(bool editorPreview)
        {
            if (!Resources.Load<GameObject>(LocalResourceFolder + "/" + LiveModelName)
                || !Resources.Load<GameObject>(LocalResourceFolder + "/" + DeadModelName))
            {
                if (!editorPreview)
                    Debug.LogWarning(MissingPackMessage + " Using the original tree visuals for this session.", this);
                return;
            }

            var live = Resources.Load<GameObject>(PrefabResourceFolder + "/" + LivePrefabName);
            var dead = Resources.Load<GameObject>(PrefabResourceFolder + "/" + DeadPrefabName);
            if (!live || !dead)
            {
                if (!editorPreview)
                    Debug.LogError("The Conveyor tree prefabs are missing. Using the original tree visuals.", this);
                return;
            }

            foreach (var placement in placements)
            {
                var source = placement.source;
                if (!source || !source.enabled || source.forceRenderingOff || !source.gameObject.activeInHierarchy) continue;

                var instance = Instantiate(placement.dead ? dead : live, transform, false);
                instance.name = "Catalog tree";
                if (editorPreview) instance.hideFlags = HideFlags.HideAndDontSave;
                var tree = instance.GetComponent<ConveyorTreePrefab>();
                if (!tree || !tree.TryGetRenderers(out var renderers))
                {
                    DestroyVisual(instance, editorPreview);
                    continue;
                }

                float width = placement.height * crownWidth * widthMultiplier;
                instance.transform.localScale = new Vector3(width, placement.height * heightMultiplier, width);
                instance.transform.SetPositionAndRotation(placement.position, Quaternion.Euler(0, placement.yaw, 0));
                instance.layer = source.gameObject.layer;

                foreach (var renderer in renderers)
                {
                    renderer.gameObject.layer = source.gameObject.layer;
                    renderer.renderingLayerMask = source.renderingLayerMask;
                    renderer.shadowCastingMode = source.shadowCastingMode;
                    renderer.receiveShadows = source.receiveShadows;
                }
                ApplyWind(source, instance, renderers, editorPreview);
                source.forceRenderingOff = true;
                active.Add((source, instance));
            }
        }

        void ClearVisuals(bool immediate)
        {
            foreach (var (source, visual) in active)
            {
                if (source) source.forceRenderingOff = false;
                if (visual)
                {
                    visual.SetActive(false);
                    DestroyVisual(visual, immediate);
                }
            }
            active.Clear();
            foreach (var material in windMaterials.Values) DestroyVisual(material, immediate);
            windMaterials.Clear();
        }

        static void DestroyVisual(UnityEngine.Object visual, bool immediate)
        {
            if (immediate) DestroyImmediate(visual);
            else Destroy(visual);
        }

        void ApplyWind(Renderer source, GameObject visual, Renderer[] renderers, bool editorPreview)
        {
            var originalWind = source.GetComponentInParent<VegetationWind>();
            if (!originalWind || !originalWind.enabled) return;

            Shader shader = null;
            foreach (var material in source.sharedMaterials)
                if (material && material.shader.name == "DarkFantasy/Vegetation Wind Lit")
                {
                    shader = material.shader;
                    break;
                }
            if (!shader) return;

            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var gltf = materials[i];
                    if (!gltf || !gltf.HasTexture("baseColorTexture")) continue;
                    if (!windMaterials.TryGetValue(gltf, out var wind))
                    {
                        bool cutout = gltf.IsKeywordEnabled("_ALPHATEST_ON");
                        wind = new Material(shader) { name = gltf.name + " wind" };
                        if (editorPreview) wind.hideFlags = HideFlags.HideAndDontSave;
                        wind.SetTexture("_BaseMap", gltf.GetTexture("baseColorTexture"));
                        wind.SetFloat("_Smoothness", 0);
                        wind.SetFloat("_Cull", (float)CullMode.Off);
                        wind.SetFloat("_AlphaClip", cutout ? 1 : 0);
                        wind.SetFloat("_Cutoff", .5f);
                        wind.SetShaderPassEnabled("MotionVectors", false);
                        if (cutout)
                        {
                            wind.EnableKeyword("_ALPHATEST_ON");
                            wind.SetOverrideTag("RenderType", "TransparentCutout");
                            wind.renderQueue = (int)RenderQueue.AlphaTest;
                        }
                        windMaterials.Add(gltf, wind);
                    }
                    materials[i] = wind;
                }
                renderer.sharedMaterials = materials;
            }
            visual.AddComponent<VegetationWind>().ConfigureFrom(originalWind, renderers, BoundsOf(renderers));
        }

        static Bounds BoundsOf(Renderer[] renderers)
        {
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }
    }
}
