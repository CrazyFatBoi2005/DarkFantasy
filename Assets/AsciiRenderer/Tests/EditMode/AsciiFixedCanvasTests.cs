using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AsciiRenderer.Tests
{
    public sealed class AsciiFixedCanvasTests
    {
        [TestCase(1280,720,1920,1080)]
        [TestCase(1920,1080,1920,1080)]
        [TestCase(2560,1440,1920,1080)]
        [TestCase(3840,2160,1920,1080)]
        [TestCase(2560,1080,2560,1080)]
        public void CanvasSize_IsIndependentOfDisplayResolution(int w,int h,int expectedW,int expectedH)
        {
            Assert.That(AsciiFixedCanvas.CalculateSize(1080,w,h),Is.EqualTo(new Vector2Int(expectedW,expectedH)));
        }

        [Test]
        public void Release_RestoresCameraAndPreservesExternalTargets()
        {
            var existing=Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            var states=new bool[existing.Length];
            for(int i=0;i<existing.Length;i++) { states[i]=existing[i].enabled; existing[i].enabled=false; }
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/AsciiRendererB1.prefab");
            var owner=Object.Instantiate(prefab);
            var cameraObject=new GameObject("Fixed canvas test camera");
            cameraObject.tag="MainCamera";
            var camera=cameraObject.AddComponent<Camera>();
            var external=new RenderTexture(64,64,0);
            try
            {
                camera.allowDynamicResolution=true;
                var controller=owner.GetComponent<AsciiRuntimeController>();
                var canvas=owner.AddComponent<AsciiFixedCanvas>(); canvas.Configure(controller);
                canvas.Tick();
                Assert.That(canvas.Texture,Is.Not.Null);
                Assert.That(camera.targetTexture,Is.SameAs(canvas.Texture));
                Assert.That(camera.allowDynamicResolution,Is.False);
                canvas.Release();
                Assert.That(camera.targetTexture,Is.Null);
                Assert.That(camera.allowDynamicResolution,Is.True);
                camera.targetTexture=external;
                canvas.Tick();
                Assert.That(camera.targetTexture,Is.SameAs(external));
                Assert.That(canvas.Texture,Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(owner); Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(external);
                for(int i=0;i<existing.Length;i++) if(existing[i]!=null) existing[i].enabled=states[i];
            }
        }
    }
}
