using System;
using System.Collections.Generic;
using UnityEngine;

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
        }

        static Bounds BoundsOf(Renderer[] renderers)
        {
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }
    }
}
