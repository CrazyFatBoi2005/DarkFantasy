using System.Collections.Generic;
using DarkFantasy.Knowledge;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Rendering
{
    /// <summary>
    /// Draws every object still flagged as unknown into a screen-space mask used by concealment and fog.
    /// Objects are picked by rendering layer, not by material, because the effect is fullscreen
    /// and cannot see per-object data any other way. The mask is built locally on each machine, so
    /// two players can disagree about what is known at zero network cost.
    /// </summary>
    public sealed class UnknownMaskFeature : ScriptableRendererFeature
    {
        private static readonly int MaskTextureId = Shader.PropertyToID("_UnknownMask");

        /// <summary>Diagnostics: how many times the pass was recorded and executed this session.</summary>
        public static int RecordedCount;

        public static int ExecutedCount;

        [SerializeField] private Shader maskShader;

        private Material maskMaterial;
        private UnknownMaskPass pass;

        public override void Create()
        {
            if (maskShader == null)
            {
                maskShader = Shader.Find("Hidden/DarkFantasy/UnknownMask");
            }

            if (maskShader != null)
            {
                maskMaterial = CoreUtils.CreateEngineMaterial(maskShader);
            }

            pass = new UnknownMaskPass(maskMaterial)
            {
                renderPassEvent = RenderPassEvent.AfterRenderingOpaques,
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (maskMaterial == null)
            {
                return;
            }

            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            pass?.Dispose();
            CoreUtils.Destroy(maskMaterial);
        }

        private sealed class UnknownMaskPass : ScriptableRenderPass, System.IDisposable
        {
            private RTHandle maskHandle;

            public void Dispose()
            {
                maskHandle?.Release();
                maskHandle = null;
            }

            private static readonly List<ShaderTagId> ShaderTags = new()
            {
                new ShaderTagId("UniversalForward"),
                new ShaderTagId("UniversalForwardOnly"),
                new ShaderTagId("SRPDefaultUnlit"),
            };

            private readonly Material material;

            public UnknownMaskPass(Material material)
            {
                this.material = material;
            }

            private class PassData
            {
                public RendererListHandle RendererList;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                RecordedCount++;
                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
                UniversalLightData lightData = frameData.Get<UniversalLightData>();

                RenderTextureDescriptor descriptor = cameraData.cameraTargetDescriptor;
                descriptor.depthBufferBits = 0;
                descriptor.msaaSamples = 1;
                // Carries object-space position in rgb and the unknown flag in a, so the fullscreen pass
                // can quantise '?' cells on the surface. Four times the bandwidth of the old R8,
                // acceptable for a single fullscreen target.
                descriptor.colorFormat = RenderTextureFormat.ARGBHalf;

                // A RenderGraph-owned texture published with SetGlobalTextureAfterPass never
                // reached the fullscreen pass — it sampled Unity's default white texture and
                // treated the whole screen as unknown. An imported, persistent handle survives
                // outside the graph, so the global binding is stable.
                RenderingUtils.ReAllocateHandleIfNeeded(
                    ref maskHandle, descriptor, FilterMode.Point, TextureWrapMode.Clamp, name: "_UnknownMask");
                Shader.SetGlobalTexture(MaskTextureId, maskHandle);
                TextureHandle mask = renderGraph.ImportTexture(maskHandle);

                DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(
                    ShaderTags, renderingData, cameraData, lightData, SortingCriteria.CommonOpaque);
                drawingSettings.overrideMaterial = material;
                drawingSettings.overrideMaterialPassIndex = 0;

                var filteringSettings = new FilteringSettings(
                    RenderQueueRange.opaque, ~0, UnknownMaskLayer.Bit);

                using IRasterRenderGraphBuilder builder =
                    renderGraph.AddRasterRenderPass<PassData>("Unknown Mask", out PassData passData);

                passData.RendererList = renderGraph.CreateRendererList(
                    new RendererListParams(renderingData.cullResults, drawingSettings, filteringSettings));

                builder.UseRendererList(passData.RendererList);
                builder.SetRenderAttachment(mask, 0);
                builder.SetRenderAttachmentDepth(resourceData.activeDepthTexture, AccessFlags.Read);
                builder.SetGlobalTextureAfterPass(mask, MaskTextureId);
                builder.AllowPassCulling(false);

                builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                {
                    ExecutedCount++;
                    // Color.black is (0,0,0,1) — clearing with it marked every pixel as unknown
                    // once the flag moved into alpha. Color.clear is the transparent one.
                    context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.clear, 1f, 0);
                    context.cmd.DrawRendererList(data.RendererList);
                });
            }
        }
    }
}
