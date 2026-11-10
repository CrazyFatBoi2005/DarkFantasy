using NUnit.Framework;
using UnityEngine;
namespace DarkFantasy.EditorTests
{
    public sealed class MagicalWayfindingSignTests
    {
        [TestCase("Frank's Farm",true)] [TestCase("Frank’s Farm",true)] [TestCase("Frank's Forge",false)]
        public void SpecialLetteringMatchesOnlyFarm(string label,bool expected)
        {Assert.AreEqual(expected,MagicalSignInscription.IsFarmLabel(label));}
        [Test] public void ChangingLabelUpdatesBothActualMeshInscriptions()
        {
            var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Wayfinding/MagicalWayfindingSign.prefab");
            var root=Object.Instantiate(prefab);
            try {
                var sign=root.GetComponent<MagicalWayfindingSign>();
                Assert.IsEmpty(root.GetComponentsInChildren<MagicalSignLabelFacing>());
                Assert.IsEmpty(root.GetComponentsInChildren<TMPro.TMP_Text>());
                var glyphs=root.GetComponentsInChildren<MagicalGlyphLabel>();Assert.AreEqual(2,glyphs.Length);
                sign.Label="Gate 12";
                foreach(var label in glyphs){Assert.AreEqual("Gate 12",label.Text);Assert.AreEqual(6,label.transform.childCount);Assert.IsEmpty(label.UnsupportedCharacters);}
                sign.Label="Farm ☃";
                foreach(var label in glyphs){Assert.AreEqual("☃",label.UnsupportedCharacters);Assert.AreEqual(5,label.transform.childCount);Assert.AreEqual("Glyph ?",label.transform.GetChild(4).name);}
                sign.Label="Frank's Farm";
                foreach(var label in glyphs){Assert.AreEqual(11,label.transform.childCount);Assert.IsEmpty(label.UnsupportedCharacters);}
            }finally{Object.DestroyImmediate(root);}
        }
        [TestCase(1,0,0)] [TestCase(-1,0,0)] [TestCase(0,0,1)] [TestCase(0,0,-1)] [TestCase(2,8,-3)]
        public void ArrowPointsToHorizontalDestination(float x,float y,float z)
        {
            var origin=new Vector3(31,7,-12);var delta=new Vector3(x,y,z);
            Assert.IsTrue(MagicalWayfindingSign.TryResolveHeading(origin,origin+delta,out var rotation));
            delta.y=0;Assert.Greater(Vector3.Dot(rotation*Vector3.right,delta.normalized),.9999f);
            Assert.Greater(Vector3.Dot(rotation*Vector3.up,Vector3.up),.9999f);
        }
        [Test] public void CoincidentHorizontalTargetDoesNotResolveArbitraryHeading()
        { Assert.IsFalse(MagicalWayfindingSign.TryResolveHeading(Vector3.zero,Vector3.up*10,out _)); }
        [Test] public void MovingTargetAndRotatedParentUseWorldDirection()
        {
            var root=new GameObject("test");var target=new GameObject("target");
            try {
                root.transform.rotation=Quaternion.Euler(0,43,0);
                var pivot=new GameObject("pivot").transform;pivot.SetParent(root.transform,false);
                var sign=root.AddComponent<MagicalWayfindingSign>();sign.Configure(pivot,new TMPro.TMP_Text[0]);sign.Target=target.transform;
                target.transform.position=Vector3.back*10;sign.Tick(0,true);Assert.Greater(Vector3.Dot(pivot.right,Vector3.back),.9999f);
                target.transform.position=Vector3.left*10;sign.Tick(10);Assert.Greater(Vector3.Dot(pivot.right,Vector3.left),.9999f);
            } finally {Object.DestroyImmediate(root);Object.DestroyImmediate(target);}
        }
    }
}
