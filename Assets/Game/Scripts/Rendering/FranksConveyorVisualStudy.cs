using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace DarkFantasy.Rendering
{
    /// <summary>Scene-local look experiments and manual day/night testing. No automatic clock.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class FranksConveyorVisualStudy : MonoBehaviour
    {
        public enum Study { Original, AshenOvercast, LavenderMist, DeepStorm, ReferenceGray }
        public enum TimeOfDay { Day, Night }
        public Study study = Study.AshenOvercast;
        public TimeOfDay timeOfDay;
        public bool enableTestKeys = true;
        public bool showTestHint;
        [Header("Sky reflection lighting")]
        [Tooltip("Keep sky reflections consistent with the scene's day/night lighting.")]
        public bool balanceSkyReflections=true;
        [Range(0,1)] public float daySkyReflection=.35f;
        [Range(0,1)] public float nightSkyReflection=.04f;
        [SerializeField] bool reflectionCaptured;
        [SerializeField] float baseReflectionIntensity;
        [Header("Forest lighting balance")]
        [Tooltip("Full canopy shadows and reduced indirect fill. Does not change the palette or exposure.")]
        public bool balanceForestLighting;
        [SerializeField, Range(0,1), Tooltip("Daytime directional multiplier when forest lighting balance is enabled.")]
        float daySunMultiplier=1f;
        [Range(0,1)] public float canopyShadowStrength=1f;
        [Range(0,1)] public float skyFillMultiplier=.70f;
        [Range(0,1)] public float sideFillMultiplier=.45f;
        [Range(0,1)] public float groundFillMultiplier=.25f;
        [SerializeField] FranksConveyorLook look;
        [SerializeField] Light sun;
        [SerializeField] FogController fog;
        [SerializeField] Light[] accentLights;
        [SerializeField] bool captured;
        [SerializeField] float baseSunIntensity, baseShadowStrength, baseAmbientIntensity;
        [SerializeField] Color baseSunColor, baseSky, baseEquator, baseGround, baseAmbient;
        [SerializeField] AmbientMode baseAmbientMode;
        [SerializeField] LightShadows baseShadows;
        [SerializeField] bool baseColourOverride, baseTemperatureOverride;
        [SerializeField] float baseExposure, baseContrast, baseSaturation, baseTemperature;
        [SerializeField] FogState baseFog;
        [SerializeField] bool baseFogExterior;
        bool applied;
        public void Configure(FranksConveyorLook sceneLook, Light directional, FogController sceneFog, Light[] accents)
        {
            if (applied) Restore();
            look=sceneLook;sun=directional;fog=sceneFog;accentLights=accents;
            if (!captured && look && sun && fog)
            {
                baseSunIntensity=sun.intensity;baseSunColor=sun.color;baseShadows=sun.shadows;baseShadowStrength=sun.shadowStrength;
                baseAmbientMode=RenderSettings.ambientMode;baseAmbientIntensity=RenderSettings.ambientIntensity;
                baseAmbient=RenderSettings.ambientLight;baseSky=RenderSettings.ambientSkyColor;baseEquator=RenderSettings.ambientEquatorColor;baseGround=RenderSettings.ambientGroundColor;
                baseColourOverride=look.overrideColour;baseTemperatureOverride=look.overrideTemperature;
                baseExposure=look.exposure;baseContrast=look.contrast;baseSaturation=look.saturation;baseTemperature=look.temperature;
                baseFog=fog.Background;baseFogExterior=fog.ExteriorLighting;captured=true;
            }
            Apply();
        }
        void OnEnable(){Apply();}
        void OnDisable(){Restore();}
        void OnDestroy(){Restore();}
        void OnValidate()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall-=Deferred;
            UnityEditor.EditorApplication.delayCall+=Deferred;
#endif
        }
#if UNITY_EDITOR
        void Deferred(){if(this&&isActiveAndEnabled)Apply();}
#endif
        void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(!Application.isPlaying || !enableTestKeys || Keyboard.current==null)return;
            if(Keyboard.current.f9Key.wasPressedThisFrame){timeOfDay=timeOfDay==TimeOfDay.Day?TimeOfDay.Night:TimeOfDay.Day;Apply();}
            if(Keyboard.current.f10Key.wasPressedThisFrame){study=(Study)(((int)study+1)%System.Enum.GetValues(typeof(Study)).Length);Apply();}
#endif
        }
        [ContextMenu("Preview day")] public void PreviewDay(){timeOfDay=TimeOfDay.Day;Apply();}
        [ContextMenu("Preview night")] public void PreviewNight(){timeOfDay=TimeOfDay.Night;Apply();}
        public void Apply()
        {
            if(!captured||!look||!sun||!fog)return;
            if(!reflectionCaptured){baseReflectionIntensity=RenderSettings.reflectionIntensity;reflectionCaptured=true;}
            RestoreValues();applied=true;
            bool night=timeOfDay==TimeOfDay.Night;
            if(study==Study.Original && !night){SetAccents(0);return;}
            if(balanceSkyReflections)RenderSettings.reflectionIntensity=baseReflectionIntensity*Mathf.Clamp01(night?nightSkyReflection:daySkyReflection);
            float density=.68f,start=18,end=125,sunScale=.55f,saturation=-18,contrast=6,temp=-6;
            Color haze=new Color(.36f,.355f,.39f);
            if(study==Study.Original){saturation=0;contrast=0;temp=0;}
            if(study==Study.LavenderMist){density=.82f;start=14;end=100;sunScale=.42f;saturation=-28;contrast=1;temp=-3;haze=new Color(.38f,.36f,.40f);}
            if(study==Study.DeepStorm){density=.66f;start=12;end=95;sunScale=.36f;saturation=-22;contrast=12;temp=-10;haze=new Color(.27f,.29f,.34f);}
            if(study==Study.ReferenceGray){density=.50f;start=25;end=160;sunScale=.50f;saturation=-36;contrast=8;temp=2;haze=new Color(.35f,.335f,.375f);}
            look.overrideColour=true;look.overrideTemperature=true;
            look.exposure=baseExposure+(night?-.20f:0);look.contrast=Mathf.Clamp(baseContrast+contrast,-30,30);
            look.saturation=Mathf.Clamp(baseSaturation+saturation,-50,50);look.temperature=Mathf.Clamp(baseTemperature+temp,-40,40);if(look.isActiveAndEnabled)look.Apply();
            sun.color=night?new Color(.48f,.56f,.70f):new Color(.86f,.88f,.94f);
            if(!night&&study==Study.ReferenceGray)sun.color=new Color(.84f,.82f,.86f);
            sun.intensity=baseSunIntensity*(night?.08f:sunScale);sun.shadows=LightShadows.Soft;sun.shadowStrength=baseShadowStrength*.55f;
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientIntensity=1;
            RenderSettings.ambientSkyColor=night?new Color(.08f,.09f,.12f):new Color(.30f,.30f,.34f);
            RenderSettings.ambientEquatorColor=night?new Color(.035f,.04f,.055f):new Color(.13f,.135f,.16f);
            RenderSettings.ambientGroundColor=night?new Color(.018f,.02f,.028f):new Color(.065f,.065f,.075f);
            if(!night&&study==Study.ReferenceGray){RenderSettings.ambientSkyColor=new Color(.28f,.27f,.30f);RenderSettings.ambientEquatorColor=new Color(.16f,.145f,.155f);RenderSettings.ambientGroundColor=new Color(.075f,.07f,.075f);}
            if(balanceForestLighting)
            {
                if(!night)sun.intensity*=daySunMultiplier;
                sun.shadowStrength=Mathf.Clamp01(canopyShadowStrength);
                RenderSettings.ambientSkyColor=ScaleFill(RenderSettings.ambientSkyColor,skyFillMultiplier);
                RenderSettings.ambientEquatorColor=ScaleFill(RenderSettings.ambientEquatorColor,sideFillMultiplier);
                RenderSettings.ambientGroundColor=ScaleFill(RenderSettings.ambientGroundColor,groundFillMultiplier);
            }
            fog.ExteriorLighting=true;fog.Background=new FogState(night?.87f:density,night?new Color(.09f,.10f,.14f):haze,start,end, .6f);
            SetAccents(study==Study.ReferenceGray?(night?8f:6f):(night?6f:4f));
        }
        static Color ScaleFill(Color color,float multiplier)
        {
            float alpha=color.a;color*=Mathf.Clamp01(multiplier);color.a=alpha;return color;
        }
        void SetAccents(float intensity){if(accentLights!=null)foreach(var l in accentLights)if(l)l.intensity=intensity;}
        void RestoreValues()
        {
            if(!captured)return;
            if(reflectionCaptured)RenderSettings.reflectionIntensity=baseReflectionIntensity;
            if(look){look.overrideColour=baseColourOverride;look.overrideTemperature=baseTemperatureOverride;look.exposure=baseExposure;look.contrast=baseContrast;look.saturation=baseSaturation;look.temperature=baseTemperature;if(look.isActiveAndEnabled)look.Apply();}
            if(sun){sun.intensity=baseSunIntensity;sun.color=baseSunColor;sun.shadows=baseShadows;sun.shadowStrength=baseShadowStrength;}
            RenderSettings.ambientMode=baseAmbientMode;RenderSettings.ambientIntensity=baseAmbientIntensity;RenderSettings.ambientLight=baseAmbient;
            RenderSettings.ambientSkyColor=baseSky;RenderSettings.ambientEquatorColor=baseEquator;RenderSettings.ambientGroundColor=baseGround;
            if(fog){fog.Background=baseFog;fog.ExteriorLighting=baseFogExterior;}
        }
        void Restore()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall-=Deferred;
#endif
            if(!applied)return;RestoreValues();SetAccents(0);applied=false;
        }
        void OnGUI()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(showTestHint&&Application.isPlaying)GUI.Label(new Rect(12,Screen.height-30,560,25),"F9 — день / ночь    F10 — вариант изображения: "+study+" / "+timeOfDay);
#endif
        }
    }
}
