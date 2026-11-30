using System;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CapsuleCollider))]
    public sealed class ConveyorTreePrefab : MonoBehaviour
    {
        [SerializeField] string modelName;

        GameObject visual;
        Renderer[] renderers;

        void OnEnable()
        {
            if (gameObject.scene.IsValid())
                TryGetRenderers(out _);
        }

        void OnDisable() => ClearVisual();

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

            var model = Resources.Load<GameObject>(ConveyorTreeDressing.LocalResourceFolder + "/" + modelName);
            if (!model)
            {
                // A standalone prefab must not leave an invisible obstacle without the local tree pack.
                if (Application.IsPlaying(gameObject))
                    GetComponent<CapsuleCollider>().enabled = false;
                return;
            }

            var editorPreview = !Application.IsPlaying(gameObject);
            visual = new GameObject("Tree model");
            if (editorPreview)
                visual.hideFlags = HideFlags.HideAndDontSave;
            visual.transform.SetParent(transform, false);
            var instance = Instantiate(model, visual.transform, false);
            if (editorPreview)
                foreach (var node in instance.GetComponentsInChildren<Transform>(true))
                    node.gameObject.hideFlags = HideFlags.HideAndDontSave;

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
        }

        void ClearVisual()
        {
            if (!visual)
                return;
            var instance = visual;
            visual = null;
            renderers = null;
            if (Application.IsPlaying(gameObject))
            {
                instance.SetActive(false);
                Destroy(instance);
            }
            else
                DestroyImmediate(instance);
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
