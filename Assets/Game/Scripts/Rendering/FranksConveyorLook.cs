using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Rendering
{
    /// <summary>Scene-owned artist controls. Never writes shared material or pipeline assets.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class FranksConveyorLook : MonoBehaviour
    {
        [Header("Scene bindings")]
        [SerializeField] ReadablePixelCanvas playerCanvas;
        [SerializeField] Volume sceneVolume;
        [Header("Ashen Night / colour retention")]
        [Tooltip("0 keeps original lit colours; 1 fully applies palette C. Suggested exploration: 0.60–0.85. Previous scene: 0.91.")]
        [Range(0,1)] public float paletteStrength = .70f;
        [Header("Magic glow")]
        [Tooltip("Local glow strength; suggested 0.08–0.30. Zero disables bloom.")]
        [Range(0,.6f)] public float bloomIntensity = .18f;
        [Tooltip("Brightness threshold for glow. Current PC pipeline is LDR: suggested 0.70–0.95; values above 1 may remove glow. Lower values affect ordinary stone.")]
        [Range(.5f,1.2f)] public float bloomThreshold = .80f;
        [Tooltip("Glow spread; suggested 0.40–0.65 at the 224-line world resolution.")]
        [Range(0,1)] public float bloomScatter = .55f;
        [Header("Frame edges")]
        [Tooltip("Subtle edge darkening. Suggested 0.06–0.18; zero disables it.")]
        [Range(0,.35f)] public float vignetteIntensity = .12f;
        [Range(.1f,1)] public float vignetteSmoothness = .55f;
        [Header("Optional colour adjustments")]
        [Tooltip("Enable to adjust exposure, contrast and saturation below. Off preserves the original profile overrides.")]
        public bool overrideColour;
        [Tooltip("Exposure in stops. Start at the original value; explore ±0.25 before larger changes.")]
        [Range(-2,2)] public float exposure;
        [Tooltip("Suggested small adjustments: -10 to +10. Zero is neutral.")]
        [Range(-30,30)] public float contrast;
        [Tooltip("URP colour saturation before the C palette. Suggested -10 to +15. Zero is neutral.")]
        [Range(-50,50)] public float saturation;
        [Tooltip("Off preserves original white balance. Positive temperature warms the scene; negative cools it.")]
        public bool overrideTemperature;
        [Range(-40,40)] public float temperature;
        [SerializeField, HideInInspector] bool colourInitialized;
        VolumeProfile runtimeProfile;
        VolumeProfile originalProfile;
        float originalPalette;
        bool applied;
        public void Configure(ReadablePixelCanvas canvas, Volume volume)
        {
            Restore(); playerCanvas=canvas;sceneVolume=volume;
            if(!colourInitialized && volume && volume.sharedProfile)
            {
                if(volume.sharedProfile.TryGet<ColorAdjustments>(out var color))
                { exposure=color.postExposure.value;contrast=color.contrast.value;saturation=color.saturation.value; }
                if(volume.sharedProfile.TryGet<WhiteBalance>(out var balance))temperature=balance.temperature.value;
                colourInitialized=true;
            }
            Apply();
        }
        void OnEnable() { Apply(); }
        void OnValidate()
        {
#if UNITY_EDITOR
            // Creating a newly enabled Volume override must happen outside serialization callbacks.
            UnityEditor.EditorApplication.delayCall -= ApplyDeferred;
            UnityEditor.EditorApplication.delayCall += ApplyDeferred;
#endif
        }
#if UNITY_EDITOR
        void ApplyDeferred() { if(this && isActiveAndEnabled && applied) Apply(); }
#endif
        void OnDisable() { Restore(); }
        void OnDestroy() { Restore(); }
        public void Apply()
        {
            if (!playerCanvas || !sceneVolume || !sceneVolume.sharedProfile) return;
            if (!applied)
            {
                originalPalette=playerCanvas.PaletteStrength; originalProfile=sceneVolume.sharedProfile;
                // Runtime-owned copy: inspector preview never changes a shared profile asset.
                runtimeProfile=ScriptableObject.CreateInstance<VolumeProfile>();runtimeProfile.name="FranksConveyor look (instance)";
                runtimeProfile.hideFlags=HideFlags.HideAndDontSave;
                foreach(var component in originalProfile.components)
                    if(component) { var copy=Instantiate(component);copy.hideFlags=HideFlags.HideAndDontSave;runtimeProfile.components.Add(copy); }
                sceneVolume.profile=runtimeProfile;applied=true;
            }
            if (!playerCanvas.UsesSharedSettings) playerCanvas.PaletteStrength=Mathf.Clamp01(paletteStrength);
            if(!runtimeProfile.TryGet<Bloom>(out var bloom)) bloom=runtimeProfile.Add<Bloom>();
            bloom.active=true;bloom.intensity.Override(Mathf.Clamp(bloomIntensity,0,.6f));bloom.threshold.Override(Mathf.Clamp(bloomThreshold,.5f,1.2f));bloom.scatter.Override(Mathf.Clamp01(bloomScatter));
            if(!runtimeProfile.TryGet<Vignette>(out var vignette)) vignette=runtimeProfile.Add<Vignette>();
            vignette.active=true;vignette.intensity.Override(Mathf.Clamp(vignetteIntensity,0,.35f));vignette.smoothness.Override(Mathf.Clamp(vignetteSmoothness,.1f,1));
            originalProfile.TryGet<ColorAdjustments>(out var originalColor);
            if(overrideColour || runtimeProfile.TryGet<ColorAdjustments>(out _))
            {
                if(!runtimeProfile.TryGet<ColorAdjustments>(out var color))color=runtimeProfile.Add<ColorAdjustments>();
                color.active=overrideColour || (originalColor && originalColor.active);
                SetParameter(color.postExposure,originalColor?originalColor.postExposure:null,overrideColour,exposure);
                SetParameter(color.contrast,originalColor?originalColor.contrast:null,overrideColour,contrast);
                SetParameter(color.saturation,originalColor?originalColor.saturation:null,overrideColour,saturation);
            }
            originalProfile.TryGet<WhiteBalance>(out var originalBalance);
            if(overrideTemperature || runtimeProfile.TryGet<WhiteBalance>(out _))
            {
                if(!runtimeProfile.TryGet<WhiteBalance>(out var balance))balance=runtimeProfile.Add<WhiteBalance>();
                balance.active=overrideTemperature || (originalBalance && originalBalance.active);
                SetParameter(balance.temperature,originalBalance?originalBalance.temperature:null,overrideTemperature,temperature);
            }
        }
        static void SetParameter(FloatParameter target,FloatParameter baseline,bool enabled,float value)
        { target.value=enabled?value:(baseline!=null?baseline.value:0);target.overrideState=enabled||(baseline!=null&&baseline.overrideState); }
        void Restore()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= ApplyDeferred;
#endif
            if(!applied)return;
            if(playerCanvas && !playerCanvas.UsesSharedSettings)playerCanvas.PaletteStrength=originalPalette;
            if(sceneVolume)sceneVolume.profile=null;
            if(runtimeProfile)
            {
                foreach(var component in runtimeProfile.components)if(component)DestroyOwned(component);
                DestroyOwned(runtimeProfile);
            }
            runtimeProfile=null;originalProfile=null;applied=false;
        }
        static void DestroyOwned(Object value) { if(Application.isPlaying)Destroy(value);else DestroyImmediate(value); }
    }
}
