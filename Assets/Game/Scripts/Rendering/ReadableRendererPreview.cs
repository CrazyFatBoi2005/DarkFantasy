using DarkFantasy.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Rendering
{
    /// <summary>Explicit single-world-camera lab switch; never changes the pipeline default.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class ReadableRendererPreview : MonoBehaviour
    {
        [SerializeField] private bool readable = true;
        [SerializeField] private UniversalRenderPipelineAsset pipeline;
        [SerializeField] private int readableIndex = -1;
        [SerializeField] private int originalIndex = -1;
        private UniversalAdditionalCameraData cameraData;
        private bool applied, previousMode;

        public bool UsesReadableRenderer => applied && previousMode;

        private void OnEnable()
        {
            cameraData = GetComponent<Camera>().GetUniversalAdditionalCameraData();
            Apply();
        }
        private void Update()
        {
            if (GraphicsSettings.currentRenderPipeline != pipeline) { Restore(); return; }
            if (!applied || previousMode != readable) Apply();
        }
        private void Apply()
        {
            if (cameraData == null || pipeline == null || readableIndex < 0
                || GraphicsSettings.currentRenderPipeline != pipeline) return;
            cameraData.SetRenderer(readable ? readableIndex : originalIndex);
            previousMode = readable;
            applied = true;
        }
        private void OnDisable() => Restore();
        private void Restore()
        {
            if (!applied) return;
            if (cameraData != null) cameraData.SetRenderer(originalIndex);
            applied = false;
        }
    }
}
