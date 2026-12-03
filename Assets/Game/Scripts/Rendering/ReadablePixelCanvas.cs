using DarkFantasy.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using DarkFantasy.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
#endif

namespace DarkFantasy.Rendering
{
    /// <summary>Optional presentation study: genuinely render the world at low resolution, leaving overlay UI native.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ReadableRendererPreview))]
    public sealed class ReadablePixelCanvas : MonoBehaviour, IGameplayWorldTarget
    {
        [SerializeField] private ReadableRenderSettings sharedSettings;
        public bool UsesSharedSettings => sharedSettings != null;

        public enum Framing { MatchDisplay, Tutorial8By7 }
        [SerializeField, Min(64), Tooltip("World render height. The hacktic reference uses 224; widescreen keeps the display aspect.")]
        private int lines = 224;
        [SerializeField] private Framing framing = Framing.MatchDisplay;
        [SerializeField, Tooltip("Use whole screen pixels per world pixel; may add black borders. Off follows the reference's aspect-fit scaling.")]
        private bool integerScale;
        [SerializeField, Range(0,3), Tooltip("Fixed grain amplitude in display colour levels. Zero keeps the world clean.")]
        private float grain = .85f;
        [SerializeField, Range(0,1), Tooltip("Colour grading of the 224-line world. Zero shows the original B lighting.")]
        private float paletteStrength;
        [SerializeField, Range(0,1)] private float warmLightPreservation;
        private float? warmLightOverride;
        public float WarmLightPreservation
        {
            get => warmLightOverride ?? (sharedSettings ? sharedSettings.WarmLightPreservation : warmLightPreservation);
            set
            {
                if (sharedSettings) warmLightOverride = Mathf.Clamp01(value);
                else warmLightPreservation = Mathf.Clamp01(value);
            }
        }
        [Header("Dithering")]
        [SerializeField, Tooltip("Disable the default ordered dither for this camera.")]
        private bool disableDithering;
        [SerializeField, Range(0,1), Tooltip("Override the default strength of 0.85. Zero uses the default.")]
        private float ditherStrength;
        [SerializeField, Range(8,96), Tooltip("Luminance intervals. Lower values give a coarser texture.")]
        private int ditherSteps = 40;
        private static readonly int DitherId = Shader.PropertyToID("_WorldDither");
        [SerializeField] private Shader presentation;
        private Material displayMaterial;
        private Vector4 headImpact;
        public void SetHeadImpact(float intensity, float elapsed)
        {
            headImpact = isActiveAndEnabled ? new Vector4(Mathf.Clamp01(intensity), Mathf.Max(0f, elapsed), 0, 0) : Vector4.zero;
            if (displayMaterial) displayMaterial.SetVector("_HeadImpact", headImpact);
        }
        public void ClearHeadImpact() => SetHeadImpact(0f, 0f);
        private static readonly int GrainId = Shader.PropertyToID("_DFWorldPixelGrain");
        private static readonly int PaletteId = Shader.PropertyToID("_DFWallStudyPalette");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private const string ConveyorScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        private enum ConveyorPalette { Off, OliveForest, DeepShadows, RedTrail, PrintGrain }
        private static readonly int ConveyorPaletteId = Shader.PropertyToID("_DFConveyorPaletteMode");
        private static readonly int ConveyorScreenGrainId = Shader.PropertyToID("_ConveyorScreenGrain");
        private ConveyorPalette conveyorPalette;
        private static bool IsConveyorScene => SceneManager.GetActiveScene().path == ConveyorScenePath;
#endif
        private ReadableRendererPreview preview;
        private Camera world, display;
        private RenderTexture target;
        private RawImage image;
        private bool previousDynamic;
        private Vector2Int lastDisplay;
        private bool lastInteger;

        private float? paletteOverride;
        public float PaletteStrength
        {
            get => paletteOverride ?? (sharedSettings ? sharedSettings.PaletteStrength : paletteStrength);
            set
            {
                if (sharedSettings) paletteOverride = Mathf.Clamp01(value);
                else paletteStrength = Mathf.Clamp01(value);
            }
        }

        public int RenderLines => Mathf.Clamp(sharedSettings ? sharedSettings.Lines : lines, 64, 1080);
        public float Grain => sharedSettings ? sharedSettings.Grain : grain;
        public Shader Presentation => sharedSettings ? sharedSettings.Presentation : presentation;
        public Vector4 Dither => sharedSettings ? sharedSettings.Dither : ResolveDither(disableDithering, ditherStrength, ditherSteps);
        internal static Vector4 ResolveDither(bool disabled, float strength, int steps) =>
            new Vector4(disabled ? 0f : strength > 0f ? strength : .85f, steps > 0 ? steps : 40, 0, 0);
        public RenderTexture WorldTarget => target;
        public bool OwnsGameplayTarget(RenderTexture current) => current != null && current == target && isActiveAndEnabled;

        private void Awake() { world = GetComponent<Camera>(); preview = GetComponent<ReadableRendererPreview>(); }
        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += SetWorldGrade;
            RenderPipelineManager.endCameraRendering += ClearWorldGrade;
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void Update()
        {
            // The player camera can survive scene transitions in a network session.
            if (!IsConveyorScene)
            {
                conveyorPalette = ConveyorPalette.Off;
                return;
            }
            if (!OwnsGameplayTarget(world.targetTexture) || Keyboard.current is not { } keyboard) return;

            if (ControlBindings.UnboundShortcutPressed(keyboard.f5Key))
                conveyorPalette = keyboard.shiftKey.isPressed ? ConveyorPalette.Off : ConveyorPalette.OliveForest;
            else if (ControlBindings.UnboundShortcutPressed(keyboard.f6Key))
                conveyorPalette = ConveyorPalette.DeepShadows;
            else if (ControlBindings.UnboundShortcutPressed(keyboard.f7Key))
                conveyorPalette = ConveyorPalette.RedTrail;
            else if (ControlBindings.UnboundShortcutPressed(keyboard.f8Key))
                conveyorPalette = ConveyorPalette.PrintGrain;
        }
#endif
        private void SetWorldGrade(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam != world) return;
            bool active = target && cam.targetTexture == target;
            Shader.SetGlobalFloat(GrainId, active ? Grain : 0f);
            Shader.SetGlobalFloat(PaletteId, active ? PaletteStrength : 0f);
            Shader.SetGlobalFloat("_DFWarmLightPreservation",active?WarmLightPreservation:0f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Shader.SetGlobalFloat(ConveyorPaletteId, active && IsConveyorScene ? (float)conveyorPalette : 0f);
#endif
        }
        private void ClearWorldGrade(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam != world) return;
            Shader.SetGlobalFloat(GrainId, 0f);
            Shader.SetGlobalFloat(PaletteId, 0f);
            Shader.SetGlobalFloat("_DFWarmLightPreservation",0f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Shader.SetGlobalFloat(ConveyorPaletteId, 0f);
#endif
        }
        public bool TryGetDisplayRect(out Rect rect)
        {
            rect = default;
            if (!world || !image || !OwnsGameplayTarget(world.targetTexture)) return false;
            Vector2 size = image.rectTransform.rect.size;
            if (size.x <= 0 || size.y <= 0) return false;
            rect = new Rect((new Vector2(Screen.width, Screen.height) - size) * .5f, size);
            return true;
        }

        private void LateUpdate()
        {
            if (!preview.UsesReadableRenderer || !world.isActiveAndEnabled || world.targetDisplay != 0
                || (world.targetTexture && world.targetTexture != target)) { Release(); return; }

            var size = new Vector2Int(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            int h = RenderLines;
            var framing = sharedSettings ? sharedSettings.Framing : this.framing;
            bool integerScale = sharedSettings ? sharedSettings.IntegerScale : this.integerScale;
            int w = Mathf.Max(1, Mathf.RoundToInt(h * (framing == Framing.Tutorial8By7 ? 8f / 7f : (float)size.x / size.y)));
            if (!target || target.width != w || target.height != h)
            {
                Release();
                target = new RenderTexture(w, h, 24, SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32) {
                    name = "Readable low-resolution world", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false, autoGenerateMips = false, antiAliasing = 1, useDynamicScale = false,
                    hideFlags = HideFlags.DontSave
                };
                if (!target.Create()) { Destroy(target); target = null; return; }
                previousDynamic = world.allowDynamicResolution;
                world.allowDynamicResolution = false; world.targetTexture = target;
                var presenter = new GameObject("Pixel world display") { hideFlags = HideFlags.DontSave };
                presenter.transform.SetParent(transform, false);
                display = presenter.AddComponent<Camera>();
                display.cullingMask = 0; display.clearFlags = CameraClearFlags.SolidColor; display.backgroundColor = Color.black;
                display.allowHDR = false; display.allowMSAA = false; display.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                var overlay = new GameObject("Pixel world backdrop", typeof(RectTransform), typeof(Canvas)) { hideFlags = HideFlags.DontSave };
                overlay.transform.SetParent(presenter.transform, false);
                var canvas = overlay.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = short.MinValue;
                var screen = new GameObject("World pixels", typeof(RectTransform), typeof(RawImage)) { hideFlags = HideFlags.DontSave };
                screen.transform.SetParent(overlay.transform, false);
                image = screen.GetComponent<RawImage>(); image.texture = target; image.raycastTarget = false;
                if (Presentation) { displayMaterial = new Material(Presentation) { hideFlags = HideFlags.DontSave }; displayMaterial.SetVector("_HeadImpact", headImpact); image.material = displayMaterial; }
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(.5f,.5f);
                image.rectTransform.anchoredPosition = Vector2.zero;
                lastDisplay = Vector2Int.zero;
            }
            if (size != lastDisplay || integerScale != lastInteger)
            {
                float scale = Mathf.Min((float)size.x / w, (float)size.y / h);
                if (integerScale && scale >= 1) scale = Mathf.Floor(scale);
                image.rectTransform.sizeDelta = new Vector2(w * scale, h * scale);
                lastDisplay = size; lastInteger = integerScale;
            }
            var dither = Dither;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // The study has its own stochastic pattern. Combining it with the ordered grid obscures the grain comparison.
            bool conveyorLookActive = conveyorPalette != ConveyorPalette.Off && IsConveyorScene;
            if (conveyorLookActive) dither = Vector4.zero;
            if (displayMaterial && displayMaterial.HasProperty(ConveyorScreenGrainId))
                displayMaterial.SetFloat(ConveyorScreenGrainId,
                    conveyorLookActive && conveyorPalette == ConveyorPalette.DeepShadows ? .028f : 0f);
#endif
            if (displayMaterial) displayMaterial.SetVector(DitherId, dither);
            display.depth = world.depth + 100;
        }
        private void OnDisable()
        {
            ClearHeadImpact();
            RenderPipelineManager.beginCameraRendering -= SetWorldGrade;
            RenderPipelineManager.endCameraRendering -= ClearWorldGrade;
            Shader.SetGlobalFloat(GrainId, 0f);
            Shader.SetGlobalFloat(PaletteId, 0f);
            Shader.SetGlobalFloat("_DFWarmLightPreservation",0f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            conveyorPalette = ConveyorPalette.Off;
            Shader.SetGlobalFloat(ConveyorPaletteId, 0f);
#endif
            Release();
        }
        private void Release()
        {
            if (!target) return;
            if (world)
            {
                if (world.targetTexture == target) world.targetTexture = null;
                world.allowDynamicResolution = previousDynamic;
            }
            if (display) { display.gameObject.SetActive(false); Destroy(display.gameObject); }
            if (displayMaterial) { Destroy(displayMaterial); displayMaterial = null; }
            target.Release(); Destroy(target); target = null; display = null; image = null;
        }
    }
}
