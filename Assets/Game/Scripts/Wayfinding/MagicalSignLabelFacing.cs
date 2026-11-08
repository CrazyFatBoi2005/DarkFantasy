using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy
{
    /// <summary>
    /// Presents the inscription to each rendering camera without changing the directional arrow.
    /// Carrier must contain only the two inscriptions, with front local rotation identity,
    /// back rotation Y=180 and back-face culling enabled on both text materials.
    /// TMP's visible face points along local -Z. No persistent edit-mode orientation is changed.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MagicalSignLabelFacing : MonoBehaviour
    {
        [SerializeField] private Transform inscriptionCarrier;

        // Preallocated stack handles nested camera rendering without per-render allocation.
        // Excess nesting is ignored while preserving all saved transforms.
        private const int MaxCameraDepth = 32;
        private readonly Camera[] cameras = new Camera[MaxCameraDepth];
        private readonly Transform[] carriers = new Transform[MaxCameraDepth];
        private readonly Quaternion[] rotations = new Quaternion[MaxCameraDepth];
        private int depth;
        private int overflowDepth;
        private readonly int[] contextDepths = new int[MaxCameraDepth];
        private int contextDepth;
        private int contextOverflow;

        public void Configure(Transform carrier)
        {
            RestoreAll();
            inscriptionCarrier = carrier;
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
            RenderPipelineManager.beginContextRendering += BeginContext;
            RenderPipelineManager.endContextRendering += EndContext;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            RenderPipelineManager.beginContextRendering -= BeginContext;
            RenderPipelineManager.endContextRendering -= EndContext;
            RestoreAll();
        }

        /// <summary>Horizontal billboard rotation; top-down/degenerate view leaves pose unchanged.</summary>
        public static bool TryGetFacingRotation(Vector3 carrierPosition, Camera camera, out Quaternion rotation)
        {
            rotation = Quaternion.identity;
            if (camera == null) return false;
            Vector3 towardCamera = camera.orthographic ? -camera.transform.forward : camera.transform.position - carrierPosition;
            towardCamera.y = 0;
            if (towardCamera.sqrMagnitude < 0.0001f) return false;
            rotation = Quaternion.LookRotation(-towardCamera.normalized, Vector3.up);
            return true;
        }

        private void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!isActiveAndEnabled || inscriptionCarrier == null || camera == null) return;
            if (overflowDepth > 0 || depth == MaxCameraDepth)
            {
                overflowDepth++;
                return;
            }
            // Save even a degenerate view so begin/end nesting remains paired.
            cameras[depth] = camera;
            carriers[depth] = inscriptionCarrier;
            rotations[depth] = inscriptionCarrier.localRotation;
            depth++;
            if (TryGetFacingRotation(inscriptionCarrier.position, camera, out Quaternion facing))
                inscriptionCarrier.rotation = facing;
        }

        private void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (overflowDepth > 0)
            {
                overflowDepth--;
                return;
            }
            // Normally the top entry matches. Unwind abandoned inner renders safely if needed.
            for (int i = depth - 1; i >= 0; i--)
            {
                if (cameras[i] != camera) continue;
                while (depth > i) RestoreTop();
                return;
            }
        }

        private void BeginContext(ScriptableRenderContext context, List<Camera> renderedCameras)
        {
            if (contextDepth == MaxCameraDepth || contextOverflow > 0) { contextOverflow++; return; }
            contextDepths[contextDepth++] = depth;
        }

        private void EndContext(ScriptableRenderContext context, List<Camera> renderedCameras)
        {
            if (contextOverflow > 0) { contextOverflow--; return; }
            if (contextDepth == 0) return;
            // A nested render context preserves its outer camera's temporary rotation.
            // An interrupted camera callback is still unwound at its context boundary.
            int restoreDepth = contextDepths[--contextDepth];
            while (depth > restoreDepth) RestoreTop();
            if (contextDepth == 0 && depth == 0) overflowDepth = 0;
        }

        private void RestoreTop()
        {
            int i = --depth;
            if (carriers[i] != null) carriers[i].localRotation = rotations[i];
            cameras[i] = null;
            carriers[i] = null;
        }

        private void RestoreAll()
        {
            while (depth > 0) RestoreTop();
            overflowDepth = 0;
            contextDepth = 0;
            contextOverflow = 0;
        }
    }
}
