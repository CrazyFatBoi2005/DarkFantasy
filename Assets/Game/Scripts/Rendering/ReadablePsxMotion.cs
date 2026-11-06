using DarkFantasy.Knowledge;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.Rendering
{
    [DisallowMultipleComponent, RequireComponent(typeof(ReadableRendererPreview))]
    public sealed class ReadablePsxMotion : MonoBehaviour
    {
        [Tooltip("Height of the virtual vertex grid. Does not change image or UI resolution.")]
        [SerializeField,Range(120,720)] private int gridHeight = 240;
        [SerializeField,Range(0,1)] private float vertexSnap = .75f;
        [Tooltip("Blend towards screen-linear mapping; very large triangles have a bounded displacement.")]
        [SerializeField,Range(0,1)] private float affineTextures = .45f;
        [Tooltip("Extra movement while standing still, in virtual pixels. Zero gives camera/object motion only.")]
        [SerializeField,Range(0,.8f)] private float idlePixels = .32f;
        private static readonly int Params = Shader.PropertyToID("_DFPsxParams");
        private static readonly int Clock = Shader.PropertyToID("_DFPsxTime");
        private static readonly int Unknown = Shader.PropertyToID("_DFPsxUnknownBit");
        private Camera target;
        private ReadableRendererPreview preview;
        private void OnEnable()
        {
            target=GetComponent<Camera>(); preview=GetComponent<ReadableRendererPreview>();
            RenderPipelineManager.beginCameraRendering+=Begin;
            RenderPipelineManager.endCameraRendering+=End;
        }
        private void Begin(ScriptableRenderContext context, Camera camera)
        {
            if (camera!=target || !preview.UsesReadableRenderer) return;
            Shader.SetGlobalInteger(Unknown,(int)UnknownMaskLayer.Bit);
            Shader.SetGlobalFloat(Clock,Time.time);
            Shader.SetGlobalVector(Params,new Vector4(gridHeight,vertexSnap,affineTextures,idlePixels));
        }
        private void End(ScriptableRenderContext context, Camera camera)
        {
            if(camera==target) Shader.SetGlobalVector(Params,Vector4.zero);
        }
        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=Begin;
            RenderPipelineManager.endCameraRendering-=End;
            Shader.SetGlobalVector(Params,Vector4.zero);
        }
    }
}
