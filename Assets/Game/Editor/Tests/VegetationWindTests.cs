using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class VegetationWindTests
    {
        [Test] public void ConfigureAndDisablePreservePhysicsTransformAndExistingProperties()
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                go.transform.SetPositionAndRotation(new Vector3(7,3,-12),Quaternion.Euler(12,48,0));
                go.transform.localScale=new Vector3(2,5,.5f);
                var renderer=go.GetComponent<Renderer>(); var collider=go.GetComponent<Collider>();
                var bounds=renderer.localBounds; var physical=collider.bounds; var rotation=go.transform.rotation;
                var block=new MaterialPropertyBlock(); block.SetFloat("_TestExisting",.71f); renderer.SetPropertyBlock(block);
                var wind=go.AddComponent<VegetationWind>();
                wind.Configure(new[]{renderer},renderer.bounds,.7f,.03f);
                renderer.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_TestExisting"),Is.EqualTo(.71f));
                Assert.That(block.GetVector("_DFWindParams").w,Is.EqualTo(1));
                Assert.That(renderer.localBounds.size.x,Is.GreaterThan(bounds.size.x));
                Assert.That(collider.bounds,Is.EqualTo(physical)); Assert.That(go.transform.rotation,Is.EqualTo(rotation));
                wind.enabled=false;
                Assert.That(renderer.localBounds,Is.EqualTo(bounds)); renderer.GetPropertyBlock(block);
                Assert.That(block.GetVector("_DFWindParams"),Is.EqualTo(Vector4.zero));
                Assert.That(block.GetFloat("_TestExisting"),Is.EqualTo(.71f));
                wind.enabled=true; wind.enabled=false;
                Assert.That(renderer.localBounds,Is.EqualTo(bounds));
                Assert.That(collider.bounds,Is.EqualTo(physical));
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test] public void SharedControllerNormalizesDirectionAndRestoresPreviousOwner()
        {
            var before=Shader.GetGlobalVector("_DFWindField");
            var first=new GameObject("Wind controller A");var second=new GameObject("Wind controller B");
            try
            {
                var a=first.AddComponent<VegetationWindController>();a.direction=new Vector2(3,4);a.strength=1.4f;a.Apply();
                var aField=Shader.GetGlobalVector("_DFWindField");
                Assert.That(aField.x,Is.EqualTo(.6f).Within(.0001));Assert.That(aField.y,Is.EqualTo(.8f).Within(.0001));
                Assert.That(aField.z,Is.EqualTo(1.4f));
                var b=second.AddComponent<VegetationWindController>();b.direction=Vector2.left;b.Apply();
                Assert.That(Shader.GetGlobalVector("_DFWindField").x,Is.EqualTo(-1));
                b.enabled=false;Assert.That(Shader.GetGlobalVector("_DFWindField"),Is.EqualTo(aField));
                a.enabled=false;Assert.That(Shader.GetGlobalVector("_DFWindField"),Is.EqualTo(before));
            }
            finally { Object.DestroyImmediate(second);Object.DestroyImmediate(first); }
        }
        [Test] public void AuthoredResponseIsPerPlantAndConservativeBoundsIncludeMaximumWind()
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var r=go.GetComponent<Renderer>();var original=r.localBounds;
                var wind=go.AddComponent<VegetationWind>();wind.Configure(new[]{r},r.bounds,2,.15f,.5f,2.6f,3.8f);
                var block=new MaterialPropertyBlock();r.GetPropertyBlock(block);
                Assert.That(block.GetVector("_DFWindResponse"),Is.EqualTo(new Vector4(.5f,2.6f,3.8f,0)));
                Assert.That(r.localBounds.extents.x-original.extents.x,Is.GreaterThanOrEqualTo(.5f+2*2+.15f*2));
                wind.enabled=false;Assert.That(r.localBounds,Is.EqualTo(original));
            }
            finally { Object.DestroyImmediate(go); }
        }
        [Test] public void ReconfigureDoesNotAccumulateBoundsAndUsesWholePlantAnchor()
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var r=go.GetComponent<Renderer>(); var wind=go.AddComponent<VegetationWind>();
                var plant=new Bounds(new Vector3(1,5,3),new Vector3(4,10,4));
                wind.Configure(new[]{r},plant,.5f,.02f); var expanded=r.localBounds;
                wind.Configure(new[]{r},plant,.5f,.02f);
                Assert.That(r.localBounds,Is.EqualTo(expanded));
                var block=new MaterialPropertyBlock(); r.GetPropertyBlock(block);
                Assert.That(block.GetVector("_DFWindAnchor"),Is.EqualTo(new Vector4(1,0,3,10)));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
