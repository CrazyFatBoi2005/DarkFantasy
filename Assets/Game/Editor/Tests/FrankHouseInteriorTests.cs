using System.Linq;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class FrankHouseInteriorTests
    {
        [TestCase("DiningTable",1.80f,.76f,.90f)]
        [TestCase("LongBed",1.25f,.78f,2.52f)]
        [TestCase("SoftArmchair",1.05f,1.35f,1.00f)]
        public void ImportedFurnitureUsesWorldMetres(string id,float width,float height,float depth)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(FrankHouseFirstFloorSetup.InteriorArt+"Prefabs/"+id+".prefab");
            Assert.That(prefab,Is.Not.Null);
            var instance=Object.Instantiate(prefab);
            try
            {
                var bounds=instance.GetComponentsInChildren<MeshRenderer>().Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
                Assert.That(Vector3.Distance(bounds.size,new Vector3(width,height,depth)),Is.LessThan(.005f));
                Assert.That(Mathf.Abs(bounds.min.y),Is.LessThan(.005f));
                Assert.That(instance.GetComponentsInChildren<Light>(),Is.Empty);
            }
            finally{Object.DestroyImmediate(instance);}
        }
        [Test] public void StudyTexturesAreNative64AndPointFiltered()
        {
            var textures=AssetDatabase.FindAssets("t:Texture2D",new[]{FrankHouseFirstFloorSetup.InteriorArt+"Textures"});
            Assert.That(textures.Length,Is.GreaterThanOrEqualTo(20));
            foreach(var guid in textures)
            {
                var t=AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(t.width,Is.EqualTo(64),t.name);Assert.That(t.height,Is.EqualTo(64),t.name);
                Assert.That(t.filterMode,Is.EqualTo(FilterMode.Point),t.name);
            }
        }
    }
}
