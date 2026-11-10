using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using DarkFantasy.EditorTools;
namespace DarkFantasy.EditorTests
{
    public sealed class FenceRouteIntegrationTests
    {
        const string Path="Assets/Game/Art/FarmFences/FarmFenceRoute.prefab";
        [Test]
        public void BankIsCompleteAndChangingHeightsKeepsRailEndpointsJoinedAfterPrefabReload()
        {
            var bank=AssetDatabase.LoadAssetAtPath<FenceBank>("Assets/Game/Art/FarmFences/FarmFenceBank.asset");
            Assert.NotNull(bank); Assert.AreEqual(8,bank.Sections.Distinct().Count());
            foreach(var section in bank.Sections){Assert.NotNull(section.GetComponent<FenceSection>());Assert.AreEqual(3,section.GetComponent<FenceSection>().Rails.Length);}
            var scene=EditorSceneManager.NewPreviewScene();GameObject go=null;
            try
            {
                go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Path),scene);
                var route=go.GetComponent<FenceRoute>();var point=new SerializedObject(route.Points[1].GetComponent<FencePoint>());
                point.FindProperty("heightMultiplier").floatValue=1.5f;point.FindProperty("baseOffset").floatValue=.1f;point.ApplyModifiedPropertiesWithoutUndo();
                FenceRouteEditor.Build(route);
                var rails=route.Generated.GetComponentsInChildren<FenceSection>();Assert.AreEqual(4,rails.Length);
                for(int i=1;i<rails.Length;i++)for(int r=0;r<3;r++)
                {
                    var end=rails[i-1].Rails[r].TransformPoint(Vector3.right*bank.NativeLength);
                    Assert.Less(Vector3.Distance(end,rails[i].Rails[r].position),.001f);
                }
                var positions=rails.Select(r=>r.transform.position).ToArray();FenceRouteEditor.Build(route);
                CollectionAssert.AreEqual(positions,route.Generated.GetComponentsInChildren<FenceSection>().Select(r=>r.transform.position).ToArray());
                Assert.AreEqual(1,go.GetComponentsInChildren<FenceRoute>().Length);
                const string temp="Assets/Game/Art/FarmFences/FenceTestRoundtrip.prefab";
                try
                {
                    PrefabUtility.SaveAsPrefabAsset(go,temp);
                    var loaded=PrefabUtility.LoadPrefabContents(temp);
                    try {var sections=loaded.GetComponent<FenceRoute>().Generated.GetComponentsInChildren<FenceSection>();
                        Assert.AreEqual(4,sections.Length);
                        for(int i=1;i<sections.Length;i++)for(int r=0;r<3;r++)
                            Assert.Less(Vector3.Distance(sections[i-1].Rails[r].TransformPoint(Vector3.right*bank.NativeLength),sections[i].Rails[r].position),.001f);
                    } finally {PrefabUtility.UnloadPrefabContents(loaded);}
                } finally {AssetDatabase.DeleteAsset(temp);}
            }
            finally {EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
