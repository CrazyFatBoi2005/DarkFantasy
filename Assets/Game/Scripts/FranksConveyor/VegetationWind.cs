using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    /// <summary>GPU-only vegetation motion. Physics and planting transforms never move.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class VegetationWind : MonoBehaviour
    {
        [SerializeField] Renderer[] targets;
        [SerializeField] Vector3 anchor;
        [SerializeField] float height = 1;
        [SerializeField, Min(0), Tooltip("Maximum main crown displacement at wind strength 1, in metres.")] float amplitude = .2f;
        [SerializeField, Min(0)] float flutter = .025f;
        [SerializeField, Min(0), Tooltip("Authored crown lean in the shared wind direction, even during lulls.")] float baselineLean;
        [SerializeField, Range(1,4), Tooltip("Larger exponent keeps lower trunk straighter and concentrates bend in crown.")] float stiffness = 2.4f;
        [SerializeField, Range(1,8)] float flutterRate = 4.7f;
        Renderer[] appliedTargets;
        MaterialPropertyBlock[] previous;
        Bounds[] originalBounds;
        static readonly int AnchorId = Shader.PropertyToID("_DFWindAnchor");
        static readonly int ParamsId = Shader.PropertyToID("_DFWindParams");
        static readonly int ResponseId = Shader.PropertyToID("_DFWindResponse");

        public void Configure(Renderer[] renderers, Bounds plantBounds, float bend, float leafFlutter, float authoredLean = 0, float bendExponent = 2.4f, float leafRate = 4.7f)
        {
            Restore();
            targets = renderers;
            anchor = new Vector3(plantBounds.center.x, plantBounds.min.y, plantBounds.center.z);
            height = Mathf.Max(.05f, plantBounds.size.y);
            amplitude = Mathf.Max(0, bend);
            flutter = Mathf.Max(0, leafFlutter);
            baselineLean = Mathf.Max(0,authoredLean);stiffness=Mathf.Clamp(bendExponent,1,4);flutterRate=Mathf.Clamp(leafRate,1,8);
            if (isActiveAndEnabled) Apply();
        }
        public void ConfigureFrom(VegetationWind source, Renderer[] renderers, Bounds plantBounds)
        {
            Configure(renderers, plantBounds, source.amplitude, source.flutter, source.baselineLean,
                source.stiffness, source.flutterRate);
        }

        void OnEnable() { Apply(); }
        void OnValidate()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= RefreshPreview;
            UnityEditor.EditorApplication.delayCall += RefreshPreview;
#endif
        }
#if UNITY_EDITOR
        void RefreshPreview(){if(this && isActiveAndEnabled){Restore();Apply();}}
#endif
        void OnDisable() { Restore(); }
        void OnDestroy() { Restore(); }
        void Apply()
        {
            if (targets == null || previous != null) return;
            appliedTargets = (Renderer[])targets.Clone();
            previous = new MaterialPropertyBlock[targets.Length];
            originalBounds = new Bounds[targets.Length];
            float phase = Mathf.Repeat(anchor.x * 1.719f + anchor.z * .927f, Mathf.PI * 2);
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < targets.Length; ++i)
            {
                var r = targets[i]; if (!r) continue;
                previous[i] = new MaterialPropertyBlock(); r.GetPropertyBlock(previous[i]);
                r.GetPropertyBlock(block);
                block.SetVector(AnchorId, new Vector4(anchor.x, anchor.y, anchor.z, height));
                block.SetVector(ParamsId, new Vector4(amplitude, flutter, phase, 1));
                block.SetVector(ResponseId,new Vector4(baselineLean,stiffness,flutterRate,0));
                r.SetPropertyBlock(block);
                originalBounds[i] = r.localBounds;
                var bounds = r.localBounds;
                // Conservative local expansion including arbitrarily rotated/nonuniformly scaled FBXs.
                var inverse = r.transform.worldToLocalMatrix;
                float reach = baselineLean + amplitude * 2.17f + flutter * 2;
                Vector3 x = inverse.MultiplyVector(Vector3.right * reach);
                Vector3 y = inverse.MultiplyVector(Vector3.up * reach);
                Vector3 z = inverse.MultiplyVector(Vector3.forward * reach);
                bounds.Expand(new Vector3(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),
                    Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y), Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z))*2);
                r.localBounds = bounds;
            }
        }
        void Restore()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= RefreshPreview;
#endif
            if (previous == null) return;
            for (int i = 0; i < previous.Length; ++i)
                if (appliedTargets[i] && previous[i] != null)
                { appliedTargets[i].SetPropertyBlock(previous[i]); appliedTargets[i].localBounds = originalBounds[i]; }
            previous = null; originalBounds = null; appliedTargets = null;
        }
    }
}
