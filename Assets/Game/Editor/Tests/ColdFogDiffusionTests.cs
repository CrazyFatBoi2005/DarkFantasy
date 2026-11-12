using System.Linq;
using DarkFantasy.Rendering;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace DarkFantasy.EditorTests
{
    public sealed class ColdFogDiffusionTests
    {
        [Test]
        public void DiffusionRetainsColorAndDepthInputs()
        {
            var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/SourceFiles/Settings/PC_Renderer.asset");
            int fog=data.rendererFeatures.FindIndex(f=>f.name==ColdFogDiffusionSetup.Name);
            Assert.That(fog,Is.GreaterThanOrEqualTo(0));
            var feature=(FullScreenPassRendererFeature)data.rendererFeatures[fog];
            Assert.That(feature.passMaterial.shader.name,Is.EqualTo("Hidden/DarkFantasy/ColdFogDiffusion"));
            Assert.That(feature.fetchColorBuffer,Is.True);
            Assert.That((feature.requirements & ScriptableRenderPassInput.Depth)!=0,Is.True);
        }
    }
}
