using AsciiRenderer;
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
        [SerializeField] private AsciiRuntimeController[] legacyControllers;
        private bool[] enabledBefore;
        private UniversalAdditionalCameraData cameraData;
        private bool applied, previousMode;

        public bool UsesReadableRenderer => applied && previousMode;

        private void OnEnable()
        {
            cameraData = GetComponent<Camera>().GetUniversalAdditionalCameraData();
            enabledBefore = new bool[legacyControllers != null ? legacyControllers.Length : 0];
            for (int i = 0; i < enabledBefore.Length; i++)
                enabledBefore[i] = legacyControllers[i] != null && legacyControllers[i].enabled;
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
            for (int i = 0; i < enabledBefore.Length; i++)
                if (legacyControllers[i] != null) legacyControllers[i].enabled = !readable && enabledBefore[i];
            cameraData.SetRenderer(readable ? readableIndex : originalIndex);
            previousMode = readable;
            applied = true;
        }
        private void OnDisable() => Restore();
        private void Restore()
        {
            if (!applied) return;
            if (cameraData != null) cameraData.SetRenderer(originalIndex);
            for (int i = 0; i < enabledBefore.Length; i++)
                if (legacyControllers[i] != null) legacyControllers[i].enabled = enabledBefore[i];
            applied = false;
        }
    }
}
