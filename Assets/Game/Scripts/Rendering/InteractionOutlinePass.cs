using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Rendering
{
    public enum InteractionOutlineStyle { Inner, Double }
    public enum InteractionOutlineLook { Bone, Ember, Frost, Silver }

    /// <summary>Composites one outline from the visible surfaces of the local player's interaction target.</summary>
    public sealed class InteractionOutlinePass : ScriptableRenderPass, IDisposable
    {
        private const string ShaderResource = "InteractionOutline";
        private static readonly int MaskId = Shader.PropertyToID("_DFInteractionOutlineMask");
        private static readonly int OptionsId = Shader.PropertyToID("_OutlineOptions");
        private static readonly int SizeId = Shader.PropertyToID("_OutlineSize");
        private static readonly int HeightId = Shader.PropertyToID("_OutlineHeight");
        private readonly List<Renderer> renderers = new();
        private readonly List<(Renderer renderer, int submeshes)> parts = new();
        private readonly Material material;
        private readonly MaterialPropertyBlock parameters = new();
        private Camera camera;
        private Transform target;
        private Vector4 options;
        private bool registered;

        public int RenderedFrames { get; private set; }
        public static Shader LoadShader() => Resources.Load<Shader>(ShaderResource);

        public InteractionOutlinePass()
        {
            var shader = LoadShader();
            if (shader && shader.isSupported) material = CoreUtils.CreateEngineMaterial(shader);
            // The ink on a prop is drawn with the other transparents, over the solid contour.
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            requiresIntermediateTexture = true;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public void Show(Camera view, Transform root, InteractionOutlineStyle style, InteractionOutlineLook look, float secondsSinceFocus)
        {
            if (!material || !view || !root)
            {
                Hide();
                return;
            }

            camera = view;
            options = new Vector4((int)style, (int)look, Mathf.Max(0f, secondsSinceFocus), 0f);
            if (!ReferenceEquals(target, root))
            {
                target = root;
                renderers.Clear();
                parts.Clear();
                root.GetComponentsInChildren(false, renderers);
                foreach (var renderer in renderers)
                {
                    // An animated flame's billboard is a rectangular mesh with transparent pixels.
                    if (!CanMask(renderer)) continue;
                    Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh :
                        renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                    if (mesh) parts.Add((renderer, mesh.subMeshCount));
                }
            }

            if (!registered && parts.Count > 0)
            {
                RenderPipelineManager.beginCameraRendering += Enqueue;
                registered = true;
            }
        }

        public void Hide()
        {
            if (registered)
            {
                RenderPipelineManager.beginCameraRendering -= Enqueue;
                registered = false;
            }
            camera = null;
            target = null;
            renderers.Clear();
            parts.Clear();
        }

        public void Dispose()
        {
            Hide();
            CoreUtils.Destroy(material);
        }

        private void Enqueue(ScriptableRenderContext context, Camera current)
        {
            if (current == camera && target)
                current.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        private sealed class MaskData
        {
            public InteractionOutlinePass pass;
            public int cullingMask;
        }

        private sealed class CompositeData
        {
            public InteractionOutlinePass pass;
            public TextureHandle mask;
            public Vector4 size, options, height;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            if (!target || parts.Count == 0) return;
            var resources = frame.Get<UniversalResourceData>();
            var color = resources.activeColorTexture;
            var depth = resources.activeDepthTexture;
            var sceneDepth = resources.cameraDepthTexture;
            if (resources.isActiveTargetBackBuffer || !depth.IsValid() || !sceneDepth.IsValid()) return;

            var desc = graph.GetTextureDesc(color);
            desc.name = "Interaction silhouette";
            desc.colorFormat = GraphicsFormat.R16G16B16A16_SFloat;
            desc.msaaSamples = graph.GetTextureDesc(depth).msaaSamples;
            desc.bindTextureMS = false;
            desc.clearBuffer = true;
            desc.clearColor = Color.clear;
            var mask = graph.CreateTexture(desc);
            int cullingMask = frame.Get<UniversalCameraData>().camera.cullingMask;

            float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            foreach (var (renderer, _) in parts)
            {
                if (!IsVisible(renderer, cullingMask)) continue;
                var bounds = renderer.bounds;
                bottom = Mathf.Min(bottom, bounds.min.y);
                top = Mathf.Max(top, bounds.max.y);
            }
            if (float.IsPositiveInfinity(bottom)) return;

            using (var builder = graph.AddRasterRenderPass<MaskData>("Draw visible interaction surfaces", out var data))
            {
                data.pass = this;
                data.cullingMask = cullingMask;
                builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
                builder.SetRenderFunc(static (MaskData d, RasterGraphContext context) =>
                {
                    foreach (var (renderer, submeshes) in d.pass.parts)
                    {
                        if (!IsVisible(renderer, d.cullingMask)) continue;
                        for (int submesh = 0; submesh < submeshes; submesh++)
                            context.cmd.DrawRenderer(renderer, d.pass.material, submesh, 0);
                    }
                });
            }

            using (var builder = graph.AddRasterRenderPass<CompositeData>("Composite interaction outline", out var data))
            {
                data.pass = this;
                data.mask = mask;
                data.size = new Vector4(desc.width, desc.height, 0f, 0f);
                data.options = options;
                data.height = new Vector4(bottom, 1f / Mathf.Max(.01f, top - bottom), 0f, 0f);
                builder.UseTexture(mask);
                builder.UseTexture(sceneDepth);
                builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (CompositeData d, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalTexture(MaskId, d.mask);
                    var properties = d.pass.parameters;
                    properties.SetVector(SizeId, d.size);
                    properties.SetVector(OptionsId, d.options);
                    properties.SetVector(HeightId, d.height);
                    context.cmd.DrawProcedural(Matrix4x4.identity, d.pass.material, 1,
                        MeshTopology.Triangles, 3, 1, properties);
                    d.pass.RenderedFrames++;
                });
            }
        }

        internal static bool CanMask(Renderer renderer) =>
            !renderer.TryGetComponent<AnimatedBillboard>(out _) &&
            !renderer.TryGetComponent<TextMesh>(out _) &&
            !renderer.TryGetComponent<TextMeshPro>(out _) &&
            !renderer.TryGetComponent<TMP_SubMesh>(out _);

        private static bool IsVisible(Renderer renderer, int layers) =>
            renderer && renderer.enabled && !renderer.forceRenderingOff && renderer.gameObject.activeInHierarchy
            && (layers & (1 << renderer.gameObject.layer)) != 0;
    }
}
