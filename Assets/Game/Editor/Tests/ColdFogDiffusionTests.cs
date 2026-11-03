using System.Linq;
using AsciiRenderer;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace DarkFantasy.EditorTests
{
    public sealed class AsciiColdFogDiffusionTests
    {
        [Test]
        public void Diffusion_RunsAfterAsciiWithColorAndDepth()
        {
            var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/SourceFiles/Settings/PC_Renderer.asset");
            int ascii=data.rendererFeatures.FindIndex(f=>f.name=="ASCII Renderer B1");
            int fog=data.rendererFeatures.FindIndex(f=>f.name==ColdFogDiffusionSetup.Name);
            Assert.That(fog,Is.GreaterThan(ascii));
            var feature=(FullScreenPassRendererFeature)data.rendererFeatures[fog];
            Assert.That(feature.passMaterial.shader.name,Is.EqualTo("Hidden/AsciiRenderer/ColdFogDiffusion"));
            Assert.That(feature.fetchColorBuffer,Is.True);
            Assert.That((feature.requirements & ScriptableRenderPassInput.Depth)!=0,Is.True);
        }
        [Test]
        public void DisableCallback_ClearsDiffusionGlobals()
        {
            var before=Shader.GetGlobalVector("_DFColdFogParams");
            var go=new GameObject("Fog global cleanup test");
            try
            {
                var controller=go.AddComponent<AsciiRuntimeController>();
                Shader.SetGlobalVector("_DFColdFogParams",Vector4.one);
                controller.enabled=false;
                // EditMode does not invoke a non-ExecuteAlways MonoBehaviour lifecycle here.
                typeof(AsciiRuntimeController).GetMethod("OnDisable",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(controller,null);
                Assert.That(Shader.GetGlobalVector("_DFColdFogParams"),Is.EqualTo(Vector4.zero));
            }
            finally {Object.DestroyImmediate(go);Shader.SetGlobalVector("_DFColdFogParams",before);}
        }
    }
}
