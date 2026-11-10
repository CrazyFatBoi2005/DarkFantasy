using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Rendering
{
    /// <summary>Experimental B: billboards after postprocessing (event 600), with world depth.</summary>
    public sealed class PostProcessBillboardFeature : ScriptableRendererFeature
    {
        private BillboardPass pass;
        public static int ExecutedCount { get; private set; }
        public override void Create() => pass = new BillboardPass { renderPassEvent = (RenderPassEvent)601 };
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (data.cameraData.cameraType != CameraType.Preview) renderer.EnqueuePass(pass);
        }
        private sealed class BillboardPass : ScriptableRenderPass
        {
            private struct Draw { public Mesh mesh; public Material material; public Matrix4x4 matrix; }
            private sealed class PassData { public List<Draw> draws; }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var camera = frameData.Get<UniversalCameraData>().camera;
                // Default A must not allocate plane/draw arrays on every camera.
                bool hasCandidate = false;
                foreach (var source in AnimatedBillboard.ActiveBillboards)
                {
                    if (source != null && source.isActiveAndEnabled && source.CanDrawAfterPostProcessing
                        && source.EffectiveRenderingMode == BillboardRenderingMode.AfterPostProcessing
                        && (camera.cullingMask & (1 << source.gameObject.layer)) != 0)
                    { hasCandidate = true; break; }
                }
                if (!hasCandidate) return;
                var planes = GeometryUtility.CalculateFrustumPlanes(camera);
                var draws = new List<Draw>();
                foreach (var source in AnimatedBillboard.ActiveBillboards)
                {
                    if (source == null || !source.isActiveAndEnabled || !source.CanDrawAfterPostProcessing || source.EffectiveRenderingMode != BillboardRenderingMode.AfterPostProcessing
                        || source.DrawMesh == null || source.DrawMaterial == null
                        || (camera.cullingMask & (1 << source.gameObject.layer)) == 0
                        || !GeometryUtility.TestPlanesAABB(planes, source.DrawBounds)) continue;
                    draws.Add(new Draw { mesh = source.DrawMesh, material = source.DrawMaterial, matrix = source.transform.localToWorldMatrix });
                }
                if (draws.Count == 0) return;
                var resources = frameData.Get<UniversalResourceData>();
                // Both are the same world-camera attachments; final display scaling occurs later.
                using var builder = graph.AddRasterRenderPass<PassData>("Billboards after postprocessing", out var data);
                data.draws = draws;
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((PassData d, RasterGraphContext context) =>
                {
                    ExecutedCount++;
                    foreach (var draw in d.draws) context.cmd.DrawMesh(draw.mesh, draw.matrix, draw.material, 0, 0);
                });
            }
        }
    }
}
