using DarkFantasy.FranksConveyor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Rendering
{
    public sealed class RavenAuraFeature : ScriptableRendererFeature
    {
        [SerializeField] Shader shader;
        [SerializeField] Texture2D cracks;
        [SerializeField] Mesh sphere, quad;
        const float ModelRadius = .80f;
        const float ModelCenterHeight = .44f;

        // The imported model is uniformly scaled inside the arrival prefab.
        public static (Vector3 center, float radius) GetEnvelope(Transform origin, Transform swivel)
        {
            float scale = Mathf.Abs(swivel.lossyScale.x);
            return (origin.position + origin.up * (ModelCenterHeight * scale), ModelRadius * scale);
        }

        Material material;
        Mesh strip;
        AuraPass pass;

        public override void Create()
        {
            Dispose(true);
            if (!shader || !cracks || !sphere || !quad) return;
            material = CoreUtils.CreateEngineMaterial(shader);
            material.SetTexture("_CrackMap", cracks);
            strip = MakeStrip();
            pass = new AuraPass(material, sphere, quad, strip)
            {
                // The colour copy must include the Readable grading and post-process billboards.
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing + 5,
                requiresIntermediateTexture = true,
            };
        }

        // The portrait camera renders synchronously and binds only its own cloned feathers.
        internal static (Camera camera, Transform visual, Transform head, Renderer[] feathers, float opacity) Portrait;

        static (Transform visual, Transform head, Renderer[] feathers) Source(Camera camera)
        {
            if (Portrait.camera == camera) return (Portrait.visual, Portrait.head, Portrait.feathers);
            var raven = RavenArrivalLook.VisibleRaven;
            return raven && raven.VisualRoot && raven.VisualRoot.gameObject.activeInHierarchy &&
                camera.cameraType == CameraType.Game &&
                (camera.cullingMask & (1 << raven.gameObject.layer)) != 0
                ? (raven.VisualRoot, raven.Head, null) : default;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var camera = data.cameraData.camera;
            var (visual, head, _) = Source(camera);
            if (pass == null || !visual || !head) return;
            if (Portrait.camera == camera)
            {
                var (center, radius) = GetEnvelope(visual, head);
                // A camera inside the shell should not see a full-screen inversion.
                if ((camera.transform.position - center).sqrMagnitude <= radius * radius) return;
            }
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            CoreUtils.Destroy(strip);
            material = null;
            strip = null;
            pass = null;
        }

        static Mesh MakeStrip()
        {
            const int segments = 7;
            var vertices = new Vector3[(segments + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var indices = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                int v = i * 2;
                uv[v] = new Vector2((float)i / segments, 0);
                uv[v + 1] = new Vector2((float)i / segments, 1);
                if (i == segments) break;
                int j = i * 6;
                indices[j] = v; indices[j + 1] = v + 1; indices[j + 2] = v + 2;
                indices[j + 3] = v + 2; indices[j + 4] = v + 1; indices[j + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Raven eye thread", hideFlags = HideFlags.HideAndDontSave, vertices = vertices, uv = uv, triangles = indices };
            mesh.UploadMeshData(true);
            return mesh;
        }

        sealed class AuraPass : ScriptableRenderPass
        {
            static readonly int Scene = Shader.PropertyToID("_RavenAuraScene");
            static readonly int Mask = Shader.PropertyToID("_RavenAuraMask");
            static readonly int EyeStart = Shader.PropertyToID("_EyeStart");
            static readonly int EyeSide = Shader.PropertyToID("_EyeSide");
            static readonly int EyeForward = Shader.PropertyToID("_EyeForward");
            static readonly int EnvelopeOpacity = Shader.PropertyToID("_EnvelopeOpacity");
            static readonly int Thread = Shader.PropertyToID("_Thread");
            readonly Material material;
            readonly Mesh sphere, quad, strip;
            readonly MaterialPropertyBlock properties = new();
            readonly MaterialPropertyBlock envelope = new();
            readonly Plane[] planes = new Plane[6];

            public AuraPass(Material material, Mesh sphere, Mesh quad, Mesh strip)
            {
                this.material = material;
                this.sphere = sphere;
                this.quad = quad;
                this.strip = strip;
            }

            sealed class Data
            {
                public AuraPass pass;
                public Transform visual, head;
                public Renderer[] feathers;
                public Camera camera;
                public bool portrait;
                public Vector3 center;
                public float radius, opacity;
                public TextureHandle scene, mask;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var camera = frame.Get<UniversalCameraData>().camera;
                var (visual, head, feathers) = Source(camera);
                if (!visual || !head) return;
                var (center, radius) = GetEnvelope(visual, head);
                GeometryUtility.CalculateFrustumPlanes(camera, planes);
                if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(center, Vector3.one * (2 * radius)))) return;
                var resources = frame.Get<UniversalResourceData>();
                var color = resources.activeColorTexture;
                var depth = resources.activeDepthTexture;
                if (resources.isActiveTargetBackBuffer || !depth.IsValid()) return;

                bool portrait = Portrait.camera == camera;
                TextureHandle scene = default, mask = default;
                if (portrait)
                {
                    var desc = graph.GetTextureDesc(color);
                    desc.name = "Raven aura scene colour";
                    scene = graph.CreateTexture(desc);
                    graph.AddCopyPass(color, scene, "Copy scene colour for raven aura");

                    desc.name = "Raven feather matte";
                    desc.colorFormat = GraphicsFormat.R8_UNorm;
                    desc.clearBuffer = true;
                    desc.clearColor = Color.clear;
                    mask = graph.CreateTexture(desc);
                    using (var builder = graph.AddRasterRenderPass<Data>("Mask visible raven feathers", out var data))
                    {
                        data.pass = this;
                        data.feathers = feathers;
                        builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                        builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
                        builder.SetRenderFunc(static (Data d, RasterGraphContext ctx) =>
                        {
                            foreach (var mesh in d.feathers)
                                if (mesh && mesh.enabled && mesh.gameObject.activeInHierarchy)
                                    ctx.cmd.DrawRenderer(mesh, d.pass.material, 0, 0);
                        });
                    }
                }

                string passName = portrait ? "Raven inversion and eye magic" : "Raven eye glints and sparks";
                using (var builder = graph.AddRasterRenderPass<Data>(passName, out var data))
                {
                    data.pass = this;
                    data.visual = visual;
                    data.head = head;
                    data.camera = camera;
                    data.portrait = portrait;
                    data.center = center;
                    data.radius = radius;
                    if (portrait)
                    {
                        data.opacity = Portrait.opacity;
                        data.scene = scene;
                        data.mask = mask;
                        builder.UseTexture(scene);
                        builder.UseTexture(mask);
                        builder.AllowGlobalStateModification(true);
                    }
                    builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
                    builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
                    builder.SetRenderFunc(static (Data d, RasterGraphContext ctx) => d.pass.Draw(d, ctx.cmd));
                }
            }

            void Draw(Data data, RasterCommandBuffer cmd)
            {
                var head = data.head;
                var camera = data.camera.transform;
                if (data.portrait)
                {
                    cmd.SetGlobalTexture(Scene, data.scene);
                    cmd.SetGlobalTexture(Mask, data.mask);
                    envelope.SetFloat(EnvelopeOpacity, data.opacity);
                    cmd.DrawMesh(sphere, Matrix4x4.TRS(data.center, data.visual.rotation, Vector3.one * (2 * data.radius)), material, 0, 1, envelope);
                }
                float frame = Mathf.Floor(Time.unscaledTime * 8);
                for (int i = 0; i < RavenArrivalLook.EyePositions.Length; i++)
                {
                    var eye = head.TransformPoint(RavenArrivalLook.EyePositions[i]);
                    var front = (camera.position - eye).normalized * .006f;
                    cmd.DrawMesh(quad, Matrix4x4.TRS(eye + front, camera.rotation, Vector3.one * (i == 2 ? .041f : .034f)), material, 0, 2);
                    var side = head.right * (i == 0 ? 1 : -1);
                    for (int j = 0; j < 2; j++)
                    {
                        float phase = Mathf.Repeat(frame * (.145f + i * .013f) + j * .47f + i * .37f, 1);
                        var spark = eye + front + side * (.075f * phase) - head.forward * (.09f * phase) - Vector3.up * (.075f * phase * phase);
                        cmd.DrawMesh(quad, Matrix4x4.TRS(spark, camera.rotation, Vector3.one * Mathf.Lerp(.013f, .003f, phase)), material, 0, 2);
                        if (data.portrait)
                        {
                            properties.SetVector(EyeStart, eye + front);
                            properties.SetVector(EyeSide, side);
                            properties.SetVector(EyeForward, head.forward);
                            properties.SetVector(Thread, new Vector4(j == 0 ? .0031f : .0024f, i * 13 + j * 3, j, frame));
                            cmd.DrawMesh(strip, Matrix4x4.identity, material, 0, 3, properties);
                        }
                    }
                }
            }
        }
    }
}
