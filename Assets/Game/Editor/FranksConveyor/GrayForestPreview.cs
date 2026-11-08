using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using DarkFantasy.Rendering;
namespace DarkFantasy.EditorTools
{
    /// <summary>Three temporary matched looks. Never saves a scene/profile or changes shared materials.</summary>
    public static class GrayForestPreview
    {
        static readonly FieldInfo From=typeof(FogRoute).GetField("from",BindingFlags.Instance|BindingFlags.NonPublic);
        static readonly FieldInfo To=typeof(FogRoute).GetField("to",BindingFlags.Instance|BindingFlags.NonPublic);
        public static void Preview(Action<string> capture)
        {
            if(capture==null)throw new ArgumentNullException(nameof(capture));
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("Preview requires idle FranksConveyor Edit Mode");
            var roots=scene.GetRootGameObjects();
            var look=roots.SelectMany(g=>g.GetComponentsInChildren<FranksConveyorLook>(true)).Single(c=>c.enabled);
            bool colour=look.overrideColour,temperatureOverride=look.overrideTemperature;
            float exposure=look.exposure,contrast=look.contrast,saturation=look.saturation,temperature=look.temperature;
            var lights=roots.SelectMany(g=>g.GetComponentsInChildren<Light>(true)).Where(l=>l.enabled&&l.type==LightType.Directional).ToArray();
            var lightColours=lights.Select(l=>l.color).ToArray();var intensities=lights.Select(l=>l.intensity).ToArray();
            var shadows=lights.Select(l=>l.shadows).ToArray();var strengths=lights.Select(l=>l.shadowStrength).ToArray();
            var fogs=roots.SelectMany(g=>g.GetComponentsInChildren<FogController>(true)).ToArray();var backgrounds=fogs.Select(f=>f.Background).ToArray();
            var routes=roots.SelectMany(g=>g.GetComponentsInChildren<FogRoute>(true)).ToArray();
            if(From==null||To==null)throw new InvalidOperationException("Fog route contract changed");
            var from=routes.Select(r=>(FogState)From.GetValue(r)).ToArray();var to=routes.Select(r=>(FogState)To.GetValue(r)).ToArray();
            var fogColor=RenderSettings.fogColor;float density=RenderSettings.fogDensity;
            float active=Shader.GetGlobalFloat("_DFWorldFogActive");Vector4 parameters=Shader.GetGlobalVector("_DFWorldFogParams");Color worldColor=Shader.GetGlobalColor("_DFWorldFogColor");
            try
            {
                look.Apply();capture("baseline");
                look.overrideColour=true;look.contrast=Mathf.Clamp(contrast-8,-30,30);look.saturation=Mathf.Clamp(saturation-20,-50,50);
                look.overrideTemperature=true;look.temperature=Mathf.Clamp(temperature-8,-40,40);look.Apply();capture("post");
                for(int i=0;i<lights.Length;i++)
                {lights[i].color=new Color(.86f,.90f,.95f);lights[i].intensity=intensities[i]*.8f;if(shadows[i]!=LightShadows.None)lights[i].shadows=LightShadows.Soft;lights[i].shadowStrength=strengths[i]*.8f;}
                for(int i=0;i<fogs.Length;i++)fogs[i].Background=Overcast(backgrounds[i]);
                for(int i=0;i<routes.Length;i++){From.SetValue(routes[i],Overcast(from[i]));To.SetValue(routes[i],Overcast(to[i]));}
                RenderSettings.fogColor=new Color(.31f,.34f,.36f);
                capture("overcast");
            }
            finally
            {
                look.overrideColour=colour;look.overrideTemperature=temperatureOverride;look.exposure=exposure;look.contrast=contrast;look.saturation=saturation;look.temperature=temperature;look.Apply();
                for(int i=0;i<lights.Length;i++)if(lights[i]){lights[i].color=lightColours[i];lights[i].intensity=intensities[i];lights[i].shadows=shadows[i];lights[i].shadowStrength=strengths[i];}
                for(int i=0;i<fogs.Length;i++)if(fogs[i])fogs[i].Background=backgrounds[i];
                for(int i=0;i<routes.Length;i++)if(routes[i]){From.SetValue(routes[i],from[i]);To.SetValue(routes[i],to[i]);}
                RenderSettings.fogColor=fogColor;RenderSettings.fogDensity=density;
                Shader.SetGlobalFloat("_DFWorldFogActive",active);Shader.SetGlobalVector("_DFWorldFogParams",parameters);Shader.SetGlobalColor("_DFWorldFogColor",worldColor);
            }
        }
        static FogState Overcast(FogState old)=>new FogState(Mathf.Max(old.Density,.72f),new Color(.31f,.34f,.36f),old.StartDistance,old.EndDistance,old.Softness);
    }
}
