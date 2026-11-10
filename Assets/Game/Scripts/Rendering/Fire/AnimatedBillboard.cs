using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.Rendering
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class AnimatedBillboard : MonoBehaviour
    {
        [SerializeField] private AnimatedBillboardProfile profile;
        [SerializeField, Min(0f)] private float intensity = 1;
        [SerializeField, Tooltip("Optional per-instance phase, in seconds; avoids a synchronised row of sources.")] private float timeOffset;
        [SerializeField] private bool overrideRenderingMode;
        [SerializeField] private BillboardRenderingMode renderingMode;
        private static readonly HashSet<AnimatedBillboard> active = new HashSet<AnimatedBillboard>();
        public static IEnumerable<AnimatedBillboard> ActiveBillboards => active;
        public BillboardRenderingMode EffectiveRenderingMode => overrideRenderingMode ? renderingMode : profile != null ? profile.RenderingMode : BillboardRenderingMode.WorldIntegrated;
        public bool CanDrawAfterPostProcessing => meshRenderer != null && meshRenderer.enabled && !previousForceRenderingOff;
        public Mesh DrawMesh => generatedMesh;
        public Material DrawMaterial => runtimeMaterial;
        public Bounds DrawBounds => meshRenderer != null ? meshRenderer.bounds : new Bounds(transform.position, Vector3.zero);
        private bool previousForceRenderingOff;
        private Material runtimeMaterial;
        private Material previousMaterial;
        private Mesh generatedMesh, previousMesh;
        private MeshRenderer meshRenderer;
        private MeshFilter meshFilter;
        private float startedAt;
        private ShadowCastingMode previousShadows;
        private bool previousReceiveShadows;
        private LightProbeUsage previousProbes;
        private static float AnimationClock => Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
        protected float Visibility { get; set; } = 1;
        protected float IntensityMultiplier { get; set; } = 1;
        public AnimatedBillboardProfile Profile => profile;
        public bool HasMaterial => runtimeMaterial != null;
        protected virtual void OnEnable() { active.Add(this); startedAt = AnimationClock; Rebuild(); }
        protected virtual void OnValidate() { if (isActiveAndEnabled) Rebuild(); }
        protected virtual void Update() { Rebuild(); }
        public void RestartAnimation() { startedAt = AnimationClock; ApplyProperties(); }
        public void RefreshVisual() { Rebuild(); }
        private void Rebuild()
        {
            if (!isActiveAndEnabled || profile == null) { ReleaseVisual(); return; }
            Shader desiredShader = profile.BillboardShader != null ? profile.BillboardShader : Shader.Find("DarkFantasy/Animated Photographic Billboard");
            if (desiredShader == null) { ReleaseVisual(); return; }
            if (runtimeMaterial != null && runtimeMaterial.shader != desiredShader) ReleaseVisual();
            meshRenderer = GetComponent<MeshRenderer>(); meshFilter = GetComponent<MeshFilter>();
            if (runtimeMaterial == null)
            {
                Shader shader = desiredShader;
                previousMaterial = meshRenderer.sharedMaterial;
                previousForceRenderingOff = meshRenderer.forceRenderingOff;
                previousShadows = meshRenderer.shadowCastingMode; previousReceiveShadows = meshRenderer.receiveShadows; previousProbes = meshRenderer.lightProbeUsage;
                runtimeMaterial = new Material(shader) { name = name + " photographic instance", hideFlags = HideFlags.HideAndDontSave };
                meshRenderer.sharedMaterial = runtimeMaterial;
                meshRenderer.shadowCastingMode = ShadowCastingMode.Off; meshRenderer.receiveShadows = false;
                meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            }
            if (generatedMesh == null)
            {
                previousMesh = meshFilter.sharedMesh;
                generatedMesh = new Mesh { name = "Animated billboard quad", hideFlags = HideFlags.HideAndDontSave };
                generatedMesh.vertices = new[] { new Vector3(-.5f,0,0),new Vector3(.5f,0,0),new Vector3(-.5f,1,0),new Vector3(.5f,1,0) };
                generatedMesh.uv = new[] { new Vector2(0,0),new Vector2(1,0),new Vector2(0,1),new Vector2(1,1) };
                generatedMesh.triangles = new[] {0,2,1,2,3,1};
                meshFilter.sharedMesh = generatedMesh;
            }
            float radius = Mathf.Max(profile.Size.x, profile.Size.y) * 2;
            generatedMesh.bounds = new Bounds(Vector3.zero, Vector3.one * radius);
            meshRenderer.forceRenderingOff = previousForceRenderingOff || EffectiveRenderingMode == BillboardRenderingMode.AfterPostProcessing;
            ApplyProperties();
        }
        protected void ApplyProperties()
        {
            if (runtimeMaterial == null || profile == null) return;
            // The real renderer is shared by ordinary scene and first-person cameras.
            runtimeMaterial.SetTexture("_BaseMap", profile.Atlas);
            runtimeMaterial.SetVector("_Grid", new Vector4(profile.Columns,profile.Rows,profile.FramesPerSecond,profile.Loop?1:0));
            runtimeMaterial.SetVector("_Shape", new Vector4(profile.Size.x,profile.Size.y,profile.BasePivot,profile.InterpolateFrames?1:0));
            runtimeMaterial.SetVector("_DistanceFog", new Vector4(profile.FogStart,profile.FogEnd,0,0));
            runtimeMaterial.SetColor("_Tint",profile.Tint);runtimeMaterial.SetFloat("_Colorization",profile.Colorization);
            runtimeMaterial.SetFloat("_AlphaThreshold",profile.AlphaThreshold);
            runtimeMaterial.SetFloat("_Intensity",Mathf.Max(0,intensity*IntensityMultiplier));
            runtimeMaterial.SetFloat("_Visibility",Visibility);
            runtimeMaterial.SetFloat("_StartedAt",startedAt-timeOffset);
        }
        public static float ResolveFrame(float elapsed, float fps, int count, bool loop)
        {
            count = Mathf.Max(1,count); float frame = Mathf.Max(0,elapsed)*Mathf.Max(.01f,fps);
            return loop ? Mathf.Repeat(frame,count) : Mathf.Min(frame,count-1);
        }
        public void SuspendGeneratedVisual() { ReleaseVisual(); }
        protected virtual void OnDisable() { active.Remove(this); ReleaseVisual(); }
        private void ReleaseVisual()
        {
            if(meshRenderer!=null && runtimeMaterial!=null && meshRenderer.sharedMaterial==runtimeMaterial)
            { meshRenderer.sharedMaterial=previousMaterial;meshRenderer.forceRenderingOff=previousForceRenderingOff;meshRenderer.shadowCastingMode=previousShadows;meshRenderer.receiveShadows=previousReceiveShadows;meshRenderer.lightProbeUsage=previousProbes; }
            if(meshFilter!=null && meshFilter.sharedMesh==generatedMesh)meshFilter.sharedMesh=previousMesh;
            Release(runtimeMaterial);Release(generatedMesh);runtimeMaterial=null;generatedMesh=null;
        }
        private static void Release(Object value) { if(value==null)return;if(Application.isPlaying)Destroy(value);else DestroyImmediate(value); }
    }
}
