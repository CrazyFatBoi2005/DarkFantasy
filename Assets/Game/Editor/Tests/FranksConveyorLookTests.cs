using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DarkFantasy.Rendering;
namespace DarkFantasy.EditorTests
{
    public sealed class FranksConveyorLookTests
    {
        [Test] public void SceneLookPreservesSharedProfileAndRestoresPaletteOnDisable()
        {
            var go=new GameObject("Look test");var camera=new GameObject("Look camera");
            var profile=ScriptableObject.CreateInstance<VolumeProfile>();
            var color=profile.Add<ColorAdjustments>();color.postExposure.Override(.23f);
            try
            {
                camera.AddComponent<Camera>();var canvas=camera.AddComponent<ReadablePixelCanvas>();canvas.PaletteStrength=.91f;
                var volume=go.AddComponent<Volume>();volume.sharedProfile=profile;
                var look=go.AddComponent<FranksConveyorLook>();look.Configure(canvas,volume);
                Assert.That(canvas.PaletteStrength,Is.EqualTo(.70f));
                Assert.That(profile.TryGet<Bloom>(out _),Is.False);
                Assert.That(volume.profile.TryGet<Bloom>(out var bloom),Is.True);Assert.That(bloom.intensity.value,Is.EqualTo(.18f));
                Assert.That(volume.profile.TryGet<ColorAdjustments>(out var cloned),Is.True);
                Assert.That(cloned.postExposure.value,Is.EqualTo(.23f));Assert.That(cloned,Is.Not.SameAs(color));
                look.overrideColour=true;look.exposure=.5f;look.saturation=12;look.Apply();
                Assert.That(cloned.postExposure.value,Is.EqualTo(.5f));Assert.That(color.postExposure.value,Is.EqualTo(.23f));
                look.overrideColour=false;look.Apply();Assert.That(cloned.postExposure.value,Is.EqualTo(.23f));
                var instance=volume.profile;look.bloomIntensity=.25f;look.Apply();Assert.That(volume.profile,Is.SameAs(instance));
                look.enabled=false;Assert.That(canvas.PaletteStrength,Is.EqualTo(.91f));Assert.That(volume.sharedProfile,Is.SameAs(profile));
                Assert.That(volume.HasInstantiatedProfile(),Is.False);
            }
            finally { Object.DestroyImmediate(go);Object.DestroyImmediate(camera);Object.DestroyImmediate(color);Object.DestroyImmediate(profile); }
        }
    }
}
