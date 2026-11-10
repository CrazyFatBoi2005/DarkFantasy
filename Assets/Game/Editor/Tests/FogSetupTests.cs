using DarkFantasy.Rendering;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class FogSetupTests
    {
        [Test]
        public void SceneHostReceivesCameraFogWithoutDuplicateController()
        {
            var root=new GameObject("Atmosphere fixture") {hideFlags=HideFlags.DontSave};
            try
            {
                Assert.That(root.GetComponent<FogController>(),Is.Null);
                var fog=FogSetup.EnsureSceneController(root);
                Assert.That(fog,Is.Not.Null);
                var cameraGO=new GameObject("Fixture camera",typeof(Camera));cameraGO.transform.SetParent(root.transform);
                var camera=cameraGO.GetComponent<Camera>();
                Assert.That(FogController.ApplyForCamera(camera,true),Is.True);
                Assert.That(fog.TryGetState(camera,out var state),Is.True);
                Assert.That(state.Density,Is.EqualTo(FogState.Default.Density));
                Assert.That(FogSetup.EnsureSceneController(root),Is.SameAs(fog));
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
                var fog=root.AddComponent<FogController>();
                fog.Background=new FogState(.37f,Color.gray,3,20,4);fog.enabled=false;
                Assert.That(FogSetup.EnsureSceneController(root),Is.SameAs(fog));
                Assert.That(fog.enabled,Is.False);Assert.That(fog.Background.Density,Is.EqualTo(.37f));
            }
            finally {Object.DestroyImmediate(root);}
        }
    }
}
