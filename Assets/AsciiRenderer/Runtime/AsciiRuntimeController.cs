using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace AsciiRenderer
{
    public sealed class AsciiRuntimeController : MonoBehaviour
    {
        public static bool FogManagedExternally { get; set; }

        private const string MainTextureKeyword = "_SOURCE_MAIN_TEX";
        private const string LocalContrastKeyword = "_ASCII_LOCAL_CONTRAST";
        private const string MissingDependencyMessage =
            "ASCII Renderer is bypassed: assign the Full Screen Pass Renderer Feature, B1 material template, and glyph atlas.";

        private static readonly int HeadImpactId = Shader.PropertyToID("_HeadImpact");
        private Camera headImpactCamera;
        private Vector4 headImpact;
        private bool renderingSubscribed;

        private static readonly int GlyphAtlasId = Shader.PropertyToID("_GlyphAtlas");
        private static readonly int EffectEnabledId = Shader.PropertyToID("_EffectEnabled");
        private static readonly int ColumnsId = Shader.PropertyToID("_Columns");
        private static readonly int GlyphAspectRatioId = Shader.PropertyToID("_GlyphAspectRatio");
        private static readonly int GammaId = Shader.PropertyToID("_Gamma");
        private static readonly int LumaExposureId = Shader.PropertyToID("_LumaExposure");
        private static readonly int CharacterOffsetId = Shader.PropertyToID("_CharacterOffset");
        private static readonly int MinimumGlyphIndexId = Shader.PropertyToID("_MinimumGlyphIndex");
        private static readonly int LocalContrastStrengthId = Shader.PropertyToID("_LocalContrastStrength");
        private static readonly int ColorGainId = Shader.PropertyToID("_ColorGain");
        private static readonly int ColorLiftId = Shader.PropertyToID("_ColorLift");
        private static readonly int BackgroundColorId = Shader.PropertyToID("_BackgroundColor");
        private static readonly int PreserveSourceColorId = Shader.PropertyToID("_PreserveSourceColor");
        private static readonly int GlyphColorId = Shader.PropertyToID("_GlyphColor");
        private static readonly int GlyphAlphaId = Shader.PropertyToID("_GlyphAlpha");
        private static readonly int BackgroundOpacityId = Shader.PropertyToID("_BackgroundOpacity");
        private static readonly int BlackPointId = Shader.PropertyToID("_BlackPoint");
        private static readonly int BlackKneeId = Shader.PropertyToID("_BlackKnee");
        private static readonly int GlyphCountId = Shader.PropertyToID("_GlyphCount");
        private static readonly int RampCountId = Shader.PropertyToID("_RampCount");
        private static readonly int EdgeSensitivityId = Shader.PropertyToID("_EdgeSensitivity");
        private static readonly int DepthFadeDistanceId = Shader.PropertyToID("_DepthFadeDistance");
        private static readonly int DitherStrengthId = Shader.PropertyToID("_DitherStrength");
        private static readonly int QuestionBaseId = Shader.PropertyToID("_QuestionBase");
        private static readonly int QuestionCountId = Shader.PropertyToID("_QuestionCount");
        private static readonly int UnknownCellSizeId = Shader.PropertyToID("_UnknownCellSizeOS");
        private static readonly int UnknownPatternId = Shader.PropertyToID("_UnknownPattern");
        private static readonly int UnknownColorId = Shader.PropertyToID("_UnknownColor");
        private static readonly int UnknownDensityId = Shader.PropertyToID("_UnknownDensity");
        private static readonly int GlyphGutterId = Shader.PropertyToID("_GlyphGutter");

        [SerializeField] private FullScreenPassRendererFeature rendererFeature;
        [SerializeField] private Material materialTemplate;
        [SerializeField] private Texture2D glyphAtlas;
        [SerializeField] private AsciiSettings settings = new();

        private AsciiFixedCanvas fixedCanvas;
        private Material ownedMaterial;
        private Material ownedMaterialTemplate;
        private FullScreenPassRendererFeature assignedRendererFeature;
        private bool loggedMissingDependency;
#if UNITY_EDITOR
        private bool applyScheduled;
#endif

        public Material Material => ownedMaterial;
        public AsciiSettings Settings => settings;

        /// <summary>Transient effect is bound to one camera, never to the material template.</summary>
        public void SetHeadImpact(Camera camera, float intensity, float elapsed)
        {
            if (!isActiveAndEnabled) return;
            headImpactCamera = camera;
            headImpact = new Vector4(Mathf.Clamp01(intensity), Mathf.Max(0f, elapsed), 0f, 0f);
            SubscribeRendering();
        }

        public void ClearHeadImpact(Camera camera)
        {
            if (headImpactCamera != camera) return;
            headImpactCamera = null;
            headImpact = Vector4.zero;
            if (ownedMaterial != null) ownedMaterial.SetVector(HeadImpactId, Vector4.zero);
        }

        private void SubscribeRendering()
        {
            if (renderingSubscribed) return;
            RenderPipelineManager.beginCameraRendering += BeginCameraRendering;
            RenderPipelineManager.endCameraRendering += EndCameraRendering;
            renderingSubscribed = true;
        }

        private void BeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (ownedMaterial != null)
            {
                bool presentation = fixedCanvas != null && fixedCanvas.IsPresentation(camera);
                Shader.SetGlobalVector("_DFColdFogParams",new Vector4(
                    settings.enabled && !presentation && !FogManagedExternally ? settings.coldFogStrength : 0f,
                    settings.coldFogStart,settings.coldFogEnd,settings.coldFogSoftness));
                Shader.SetGlobalVector("_DFColdFogImpact",camera==headImpactCamera ? headImpact : Vector4.zero);
                ownedMaterial.SetFloat("_ColdFogStrength", FogManagedExternally ? 0f : settings.coldFogStrength);
                ownedMaterial.SetFloat(EffectEnabledId, settings.enabled && !presentation ? 1f : 0f);
                ownedMaterial.SetFloat(ColumnsId, fixedCanvas != null && fixedCanvas.IsWorld(camera)
                    ? settings.columns * (fixedCanvas.Texture.width / (settings.canvasHeight * (16f / 9f)))
                    : settings.columns);
                ownedMaterial.SetVector(HeadImpactId, camera == headImpactCamera ? headImpact : Vector4.zero);
            }
        }

        private void EndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (ownedMaterial != null) ownedMaterial.SetVector(HeadImpactId, Vector4.zero);
        }

        private void OnEnable()
        {
            SubscribeRendering();
            // Auto-apply only when fully wired. A half-configured component (fresh AddComponent,
            // tests) must stay silent here; the explicit Apply() still reports what is missing.
            if (rendererFeature == null || materialTemplate == null || glyphAtlas == null)
            {
                return;
            }

            Apply();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (settings.fixedCanvas && ownedMaterial != null)
            {
                if (fixedCanvas == null) fixedCanvas = gameObject.AddComponent<AsciiFixedCanvas>();
                fixedCanvas.Configure(this);
                fixedCanvas.Tick();
            }
            else if (fixedCanvas != null) fixedCanvas.Release();
        }

        private void OnValidate()
        {
            settings?.Validate();
#if UNITY_EDITOR
            ScheduleApply();
#endif
        }

        private void OnDisable()
        {
            Shader.SetGlobalVector("_DFColdFogParams",Vector4.zero);
            Shader.SetGlobalVector("_DFColdFogImpact",Vector4.zero);
            if (fixedCanvas != null) fixedCanvas.Release();
            RenderPipelineManager.beginCameraRendering -= BeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= EndCameraRendering;
            renderingSubscribed = false;
            headImpactCamera = null;
            headImpact = Vector4.zero;
#if UNITY_EDITOR
            CancelScheduledApply();
#endif
            ReleaseOwnedMaterial();
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= EndCameraRendering;
            renderingSubscribed = false;
#if UNITY_EDITOR
            CancelScheduledApply();
#endif
            ReleaseOwnedMaterial();
        }

        public bool Apply()
        {
            if (rendererFeature == null || materialTemplate == null || glyphAtlas == null)
            {
                BypassMissingDependencies();
                return false;
            }

            loggedMissingDependency = false;
            settings.Validate();

            if (ownedMaterial != null && ownedMaterialTemplate != materialTemplate)
            {
                ReleaseOwnedMaterial();
            }

            if (ownedMaterial == null)
            {
                ownedMaterial = new Material(materialTemplate)
                {
                    name = materialTemplate.name + " (ASCII Runtime)",
                    hideFlags = HideFlags.DontSave
                };
                ownedMaterialTemplate = materialTemplate;
            }

            // Runtime URP fullscreen passes source from _BlitTexture. The alternate keyword is
            // reserved for one-shot Graphics.Blit processing and must not leak into scene use.
            ownedMaterial.DisableKeyword(MainTextureKeyword);
            ownedMaterial.SetVector(HeadImpactId, Vector4.zero);
            ownedMaterial.SetFloat(EffectEnabledId, settings.enabled ? 1f : 0f);
            ownedMaterial.SetTexture(GlyphAtlasId, glyphAtlas);
            ownedMaterial.SetFloat("_StyleStrength", settings.styleStrength);
            ownedMaterial.SetFloat("_ColdFogStrength", FogManagedExternally ? 0f : settings.coldFogStrength);
            ownedMaterial.SetFloat("_ColdFogStart", settings.coldFogStart);
            ownedMaterial.SetFloat("_ColdFogEnd", settings.coldFogEnd);
            // Unity handles Color properties; an extra .linear would darken fog twice.
            ownedMaterial.SetColor("_ColdFogColor", settings.coldFogColor);
            ownedMaterial.SetFloat(ColumnsId, settings.columns);
            ownedMaterial.SetFloat(GlyphAspectRatioId, settings.glyphAspectRatio);
            ownedMaterial.SetFloat(GammaId, settings.gamma);
            ownedMaterial.SetFloat(LumaExposureId, settings.lumaExposure);
            ownedMaterial.SetFloat(CharacterOffsetId, settings.characterOffset);
            ownedMaterial.SetFloat(MinimumGlyphIndexId, settings.minimumGlyphIndex);
            ownedMaterial.SetFloat(LocalContrastStrengthId, settings.localContrastStrength);
            if (settings.localContrastStrength > 0f)
            {
                ownedMaterial.EnableKeyword(LocalContrastKeyword);
            }
            else
            {
                ownedMaterial.DisableKeyword(LocalContrastKeyword);
            }
            ownedMaterial.SetFloat(ColorGainId, settings.colorGain);
            ownedMaterial.SetFloat(ColorLiftId, settings.colorLift);
            ownedMaterial.SetColor(BackgroundColorId, settings.backgroundColor);
            ownedMaterial.SetFloat(PreserveSourceColorId, settings.preserveSourceColor ? 1f : 0f);
            ownedMaterial.SetColor(GlyphColorId, settings.glyphColor);
            ownedMaterial.SetFloat(GlyphAlphaId, settings.glyphAlpha);
            ownedMaterial.SetFloat(BackgroundOpacityId, settings.backgroundOpacity);
            ownedMaterial.SetFloat(BlackPointId, settings.blackPoint);
            ownedMaterial.SetFloat(BlackKneeId, settings.blackKnee);
            ownedMaterial.SetFloat(GlyphCountId, settings.glyphCount);
            ownedMaterial.SetFloat(RampCountId, settings.rampCount);
            ownedMaterial.SetFloat(EdgeSensitivityId, settings.edgeSensitivity);
            ownedMaterial.SetFloat(DepthFadeDistanceId, settings.depthFadeDistance);
            ownedMaterial.SetFloat(DitherStrengthId, settings.ditherStrength);
            ownedMaterial.SetFloat(QuestionBaseId, settings.questionBase);
            ownedMaterial.SetFloat(QuestionCountId, settings.questionCount);
            ownedMaterial.SetFloat(UnknownCellSizeId, settings.unknownCellSizeOS);
            if (settings.unknownPattern != null)
            {
                ownedMaterial.SetTexture(UnknownPatternId, settings.unknownPattern);
            }
            ownedMaterial.SetColor(UnknownColorId, settings.unknownColor);
            ownedMaterial.SetFloat(UnknownDensityId, settings.unknownDensity);
            ownedMaterial.SetFloat(GlyphGutterId, settings.glyphGutter);
            if (assignedRendererFeature != null
                && assignedRendererFeature != rendererFeature
                && assignedRendererFeature.passMaterial == ownedMaterial)
            {
                assignedRendererFeature.passMaterial = null;
            }

            rendererFeature.passMaterial = ownedMaterial;
            assignedRendererFeature = rendererFeature;
            return true;
        }

        private void BypassMissingDependencies()
        {
            if (assignedRendererFeature != null
                && assignedRendererFeature.passMaterial == ownedMaterial)
            {
                assignedRendererFeature.passMaterial = null;
            }

            if (rendererFeature != null && rendererFeature.passMaterial == ownedMaterial)
            {
                rendererFeature.passMaterial = null;
            }

            assignedRendererFeature = null;

            if (ownedMaterial != null)
            {
                ownedMaterial.SetFloat(EffectEnabledId, 0f);
            }

            if (loggedMissingDependency)
            {
                return;
            }

            Debug.LogError(MissingDependencyMessage, this);
            loggedMissingDependency = true;
        }

        private void ReleaseOwnedMaterial()
        {
            if (ownedMaterial == null)
            {
                return;
            }

            if (assignedRendererFeature != null
                && assignedRendererFeature.passMaterial == ownedMaterial)
            {
                assignedRendererFeature.passMaterial = null;
            }

            if (rendererFeature != null && rendererFeature.passMaterial == ownedMaterial)
            {
                rendererFeature.passMaterial = null;
            }

            assignedRendererFeature = null;

            ownedMaterial.SetFloat(EffectEnabledId, 0f);
            var materialToDestroy = ownedMaterial;
            ownedMaterial = null;
            ownedMaterialTemplate = null;

            if (Application.isPlaying)
            {
                Destroy(materialToDestroy);
            }
            else
            {
                DestroyImmediate(materialToDestroy);
            }
        }

#if UNITY_EDITOR
        private void ScheduleApply()
        {
            if (applyScheduled)
            {
                return;
            }

            applyScheduled = true;
            EditorApplication.delayCall += ApplyScheduled;
        }

        private void ApplyScheduled()
        {
            applyScheduled = false;
            if (this == null || !isActiveAndEnabled)
            {
                return;
            }

            Apply();
        }

        private void CancelScheduledApply()
        {
            if (!applyScheduled)
            {
                return;
            }

            EditorApplication.delayCall -= ApplyScheduled;
            applyScheduled = false;
        }
#endif
    }
}
