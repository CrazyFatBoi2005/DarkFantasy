using System.Collections.Generic;
using DarkFantasy.Knowledge;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Rendering
{
    /// <summary>Conceals unknown opaque surfaces independently of ASCII, before world fog.</summary>
    public sealed class ReadableUnknownFeature : ScriptableRendererFeature
    {
        [SerializeField] private Material surfaceMaterial;
        private ConcealPass pass;
        public override void Create() => pass = new ConcealPass
        { renderPassEvent = (RenderPassEvent)((int)RenderPassEvent.AfterRenderingOpaques + 1) };
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (surfaceMaterial == null || data.cameraData.cameraType == CameraType.Preview) return;
            pass.Material = surfaceMaterial;
            renderer.EnqueuePass(pass);
        }

        private sealed class ConcealPass : ScriptableRenderPass
        {
            public Material Material;
            private static readonly List<ShaderTagId> Tags = new()
            { new("UniversalForward"), new("UniversalForwardOnly"), new("SRPDefaultUnlit") };
            private sealed class PassData { public RendererListHandle renderers; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var rendering = frame.Get<UniversalRenderingData>();
                var drawing = RenderingUtils.CreateDrawingSettings(Tags, rendering,
                    frame.Get<UniversalCameraData>(), frame.Get<UniversalLightData>(), SortingCriteria.CommonOpaque);
                drawing.overrideMaterial = Material;
                drawing.overrideMaterialPassIndex = 0;
                var filtering = new FilteringSettings(RenderQueueRange.opaque, ~0, UnknownMaskLayer.Bit);
                using var builder = graph.AddRasterRenderPass<PassData>("Readable: conceal unknown surfaces", out var data);
                data.renderers = graph.CreateRendererList(new RendererListParams(rendering.cullResults, drawing, filtering));
                builder.UseRendererList(data.renderers);
                if(resources.mainShadowsTexture.IsValid()) builder.UseTexture(resources.mainShadowsTexture, AccessFlags.Read);
                if(resources.additionalShadowsTexture.IsValid()) builder.UseTexture(resources.additionalShadowsTexture, AccessFlags.Read);
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                builder.SetRenderFunc((PassData d, RasterGraphContext context) => context.cmd.DrawRendererList(d.renderers));
            }
        }
    }
}
