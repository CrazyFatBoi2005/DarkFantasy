using AsciiRenderer;
using DarkFantasy.EditorTools;
using DarkFantasy.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class FogSetupTests
    {
        [Test]
        public void LegacyRendererReceivesCameraFogWithoutLosingAsciiSettings()
        {
            var root=new GameObject("Legacy renderer fixture") {hideFlags=HideFlags.DontSave};
            try
            {
                var ascii=root.AddComponent<AsciiRuntimeController>();ascii.Settings.columns=317;
                Assert.That(root.GetComponent<FogController>(),Is.Null);
                var fog=FogSetup.EnsureSceneController(ascii);
                Assert.That(fog,Is.Not.Null);Assert.That(ascii.Settings.columns,Is.EqualTo(317));
                var cameraGO=new GameObject("Fixture camera",typeof(Camera));cameraGO.transform.SetParent(root.transform);
                var camera=cameraGO.GetComponent<Camera>();
                Assert.That(FogController.ApplyForCamera(camera,true),Is.True);
                Assert.That(fog.TryGetState(camera,out var state),Is.True);
                Assert.That(state.Density,Is.EqualTo(FogState.Default.Density));
                Assert.That(FogSetup.EnsureSceneController(ascii),Is.SameAs(fog));
                Assert.That(root.GetComponents<FogController>().Length,Is.EqualTo(1));
            }
            finally {Object.DestroyImmediate(root);}
        }
        [Test]
        public void ExistingDisabledControllerKeepsItsSettingsAndToggle()
        {
            var root=new GameObject("Configured renderer fixture") {hideFlags=HideFlags.DontSave};
            try
            {
                var ascii=root.AddComponent<AsciiRuntimeController>();var fog=root.AddComponent<FogController>();
                fog.Background=new FogState(.37f,Color.gray,3,20,4);fog.enabled=false;
                Assert.That(FogSetup.EnsureSceneController(ascii),Is.SameAs(fog));
                Assert.That(fog.enabled,Is.False);Assert.That(fog.Background.Density,Is.EqualTo(.37f));
            }
            finally {Object.DestroyImmediate(root);}
        }
    }
}
