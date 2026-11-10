using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DarkFantasy.Rendering;
using DarkFantasy.FranksConveyor;
namespace DarkFantasy.EditorTests
{
    public sealed class OvernightVisualTests
    {
        [Test] public void EditingWindTargetsRestoresAppliedRenderersInsteadOfNewSelection()
        {
            var a=GameObject.CreatePrimitive(PrimitiveType.Cube);var b=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var ra=a.GetComponent<Renderer>();var rb=b.GetComponent<Renderer>();var ba=ra.localBounds;var bb=rb.localBounds;
                var wind=a.AddComponent<VegetationWind>();wind.Configure(new[]{ra},ra.bounds,2,.1f);
                typeof(VegetationWind).GetField("targets",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(wind,Array.Empty<Renderer>());
                Assert.DoesNotThrow(()=>wind.enabled=false);Assert.That(ra.localBounds,Is.EqualTo(ba));Assert.That(rb.localBounds,Is.EqualTo(bb));
                wind.Configure(new[]{ra},ra.bounds,2,.1f);wind.enabled=true;
                typeof(VegetationWind).GetField("targets",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(wind,new[]{rb});
                wind.enabled=false;Assert.That(ra.localBounds,Is.EqualTo(ba));Assert.That(rb.localBounds,Is.EqualTo(bb));
            }
            finally{UnityEngine.Object.DestroyImmediate(a);UnityEngine.Object.DestroyImmediate(b);}
        }
        [Test] public void ExteriorFogIsPerCameraAndClearsWhenControllerDisables()
        {
            var go=new GameObject("Exterior test");var cameraGo=new GameObject("Exterior camera");
            try
            {
                var fog=go.AddComponent<FogController>();fog.ExteriorLighting=true;
                var camera=cameraGo.AddComponent<Camera>();cameraGo.AddComponent<UniversalAdditionalCameraData>();
                FogController.ApplyForCamera(camera,true);Assert.That(Shader.GetGlobalFloat("_DFWorldFogExterior"),Is.EqualTo(1));
                camera.cullingMask=0;FogController.ApplyForCamera(camera,true);Assert.That(Shader.GetGlobalFloat("_DFWorldFogExterior"),Is.Zero);
                camera.cullingMask=-1;FogController.ApplyForCamera(camera,true);fog.enabled=false;
                Assert.That(Shader.GetGlobalFloat("_DFWorldFogExterior"),Is.Zero);
            }
            finally{UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(cameraGo);}
        }
        [Test] public void DayNightDoesNotAccumulateOrModifyPaletteAndRestoresBaseline()
        {
            var root=new GameObject("Study");var cameraGo=new GameObject("Study camera");var sunGo=new GameObject("Study sun");
            var profile=ScriptableObject.CreateInstance<VolumeProfile>();
            var originalReflection=RenderSettings.reflectionIntensity;var originalMode=RenderSettings.ambientMode;var originalSky=RenderSettings.ambientSkyColor;var originalEq=RenderSettings.ambientEquatorColor;var originalGround=RenderSettings.ambientGroundColor;
            try
            {
                cameraGo.AddComponent<Camera>();var canvas=cameraGo.AddComponent<ReadablePixelCanvas>();
                var volume=root.AddComponent<Volume>();volume.sharedProfile=profile;
                var look=root.AddComponent<FranksConveyorLook>();look.paletteStrength=.7f;look.Configure(canvas,volume);
                var sun=sunGo.AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.3f;var color=sun.color;
                var fog=root.AddComponent<FogController>();fog.Background=new FogState(0,Color.gray,20,100,0);
                var study=root.AddComponent<FranksConveyorVisualStudy>();study.Configure(look,sun,fog,Array.Empty<Light>());
                var dayReflection=RenderSettings.reflectionIntensity;
                Assert.That(dayReflection,Is.EqualTo(originalReflection*study.daySkyReflection).Within(.00001f));
                study.PreviewNight();Assert.That(RenderSettings.reflectionIntensity,Is.EqualTo(originalReflection*study.nightSkyReflection).Within(.00001f));
                study.PreviewDay();study.Apply();Assert.That(RenderSettings.reflectionIntensity,Is.EqualTo(dayReflection).Within(.00001f));
                var day=sun.intensity;study.PreviewNight();Assert.That(sun.intensity,Is.LessThan(day));
                study.PreviewDay();Assert.That(sun.intensity,Is.EqualTo(day));study.PreviewDay();Assert.That(sun.intensity,Is.EqualTo(day));
                var unbalancedSky=RenderSettings.ambientSkyColor;var unbalancedShadow=sun.shadowStrength;
                study.balanceForestLighting=true;study.Apply();var balancedSky=RenderSettings.ambientSkyColor;
                Assert.That(balancedSky.maxColorComponent,Is.LessThan(unbalancedSky.maxColorComponent));
                Assert.That(sun.shadowStrength,Is.EqualTo(1f));
                study.Apply();Assert.That(RenderSettings.ambientSkyColor,Is.EqualTo(balancedSky));
                study.PreviewNight();study.PreviewDay();Assert.That(RenderSettings.ambientSkyColor,Is.EqualTo(balancedSky));
                Assert.That(sun.intensity,Is.EqualTo(day));
                study.balanceForestLighting=false;study.Apply();
                Assert.That(RenderSettings.ambientSkyColor,Is.EqualTo(unbalancedSky));Assert.That(sun.shadowStrength,Is.EqualTo(unbalancedShadow));
                Assert.That(canvas.PaletteStrength,Is.EqualTo(.7f));Assert.That(fog.ExteriorLighting,Is.True);
                study.enabled=false;Assert.That(RenderSettings.reflectionIntensity,Is.EqualTo(originalReflection));Assert.That(sun.intensity,Is.EqualTo(1.3f));Assert.That(sun.color,Is.EqualTo(color));Assert.That(fog.Background.Density,Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);UnityEngine.Object.DestroyImmediate(cameraGo);UnityEngine.Object.DestroyImmediate(sunGo);UnityEngine.Object.DestroyImmediate(profile);
                RenderSettings.reflectionIntensity=originalReflection;RenderSettings.ambientMode=originalMode;RenderSettings.ambientSkyColor=originalSky;RenderSettings.ambientEquatorColor=originalEq;RenderSettings.ambientGroundColor=originalGround;
            }
        }
    }
}
