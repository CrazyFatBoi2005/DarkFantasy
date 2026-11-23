using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.FranksConveyor
{
    public sealed class ConveyorTreeDressing : MonoBehaviour
    {
        public const string LocalResourceFolder = "FranksConveyorPizzaDoggy";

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
        readonly List<(Renderer source, GameObject visual)> active = new();
        readonly Dictionary<Material, Material> windMaterials = new();

        void OnEnable()
        {
            var live = Resources.Load<GameObject>(LocalResourceFolder + "/tree_rt_1");
            var dead = Resources.Load<GameObject>(LocalResourceFolder + "/dead_tree_rt_1");
            if (!live || !dead) return;

            foreach (var placement in placements)
            {
                var source = placement.source;
                if (!source || !source.enabled || source.forceRenderingOff || !source.gameObject.activeInHierarchy) continue;
                var visual = new GameObject("Catalog tree");
                visual.transform.SetParent(transform, false);
                Instantiate(placement.dead ? dead : live, visual.transform, false);
                var renderers = visual.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0 || visual.GetComponentInChildren<Collider>(true))
                {
                    Destroy(visual);
                    continue;
                }

                var bounds = BoundsOf(renderers);
                if (bounds.size.y <= 0) { Destroy(visual); continue; }
                visual.transform.SetPositionAndRotation(placement.position, Quaternion.Euler(0, placement.yaw, 0));
                visual.transform.localScale = Vector3.one * (placement.height / bounds.size.y);
                bounds = BoundsOf(renderers);
                visual.transform.position += Vector3.up * (placement.position.y - bounds.min.y);

                foreach (var renderer in renderers)
                {
                    renderer.gameObject.layer = source.gameObject.layer;
                    renderer.renderingLayerMask = source.renderingLayerMask;
                    renderer.shadowCastingMode = source.shadowCastingMode;
                    renderer.receiveShadows = source.receiveShadows;
                }
                ApplyWind(source, visual, renderers);
                source.forceRenderingOff = true;
                active.Add((source, visual));
            }
        }

        void OnDisable()
        {
            foreach (var (source, visual) in active)
            {
                if (source) source.forceRenderingOff = false;
                if (visual)
                {
                    visual.SetActive(false);
                    Destroy(visual);
                }
            }
            active.Clear();
            foreach (var material in windMaterials.Values) Destroy(material);
            windMaterials.Clear();
        }

        void ApplyWind(Renderer source, GameObject visual, Renderer[] renderers)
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
