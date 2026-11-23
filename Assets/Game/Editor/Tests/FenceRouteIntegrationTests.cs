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
        public void ReversedHorizontalSpanFacesLeftAndStaysUpright()
        {
            var rotation = FenceRouteEditor.SpanRotation(Vector3.left);
            Assert.That(Vector3.Distance(rotation * Vector3.right, Vector3.left), Is.LessThan(.001f));
            Assert.That(Vector3.Distance(rotation * Vector3.up, Vector3.up), Is.LessThan(.001f));
        }

        [Test]
        public void BranchReusesItsAnchorPostAndRailEndpointsAfterMovingTheAnchor()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Path), scene);
                var route = go.GetComponent<FenceRoute>();
                route.Points[0].position = Vector3.left * 4;
                route.Points[1].position = Vector3.zero;
                route.Points[2].position = Vector3.right * 4;
                var anchor = route.Points[1];
                var branch = RoutePointEditor.StartBranch(route, route.Points, route.Branches, anchor, Vector3.right, 4, true);
                branch.position = Vector3.forward * 4;
                var settings = new SerializedObject(anchor.GetComponent<FencePoint>());
                settings.FindProperty("heightMultiplier").floatValue = 1.4f;
                settings.FindProperty("baseOffset").floatValue = .15f;
                settings.ApplyModifiedPropertiesWithoutUndo();

                FenceRouteEditor.Build(route);
                CheckSharedPost(route, anchor.position + Vector3.up * .15f);
                var previous = route.Generated;
                branch.position = anchor.position;
                Assert.Throws<System.InvalidOperationException>(() => FenceRouteEditor.Build(route));
                Assert.AreSame(previous, route.Generated);

                branch.position = Vector3.forward * 4;
                anchor.position += Vector3.right * .5f;
                FenceRouteEditor.Build(route);
                Assert.IsTrue(previous == null);
                Assert.AreSame(anchor, route.Branches.Single().Anchor);
                CheckSharedPost(route, anchor.position + Vector3.up * .15f);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void CheckSharedPost(FenceRoute route, Vector3 joint)
        {
            var posts = route.Generated.Cast<Transform>().Where(child =>
                PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) == route.Bank.Post).ToArray();
            Assert.AreEqual(1, posts.Count(post => Vector3.Distance(post.position, joint) < .001f));
            var sections = route.Generated.GetComponentsInChildren<FenceSection>();
            foreach (var height in Enumerable.Range(0, 3))
            {
                var connections = sections.SelectMany(section => new[]
                {
                    section.Rails[height].position,
                    section.Rails[height].TransformPoint(Vector3.right * route.Bank.NativeLength)
                }).Where(point => Vector2.Distance(new Vector2(point.x, point.z), new Vector2(joint.x, joint.z)) < .001f).ToArray();
                Assert.AreEqual(3, connections.Length);
                Assert.That(connections.All(point => Vector3.Distance(point, connections[0]) < .001f));
            }
        }

        [Test]
        public void SolidFenceSpansAreScopedAndRebuildAtTheNewPoint()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Path), scene);
                var route = go.GetComponent<FenceRoute>();
                var point = new SerializedObject(route.Points[0].GetComponent<FencePoint>());
                point.FindProperty("solidToNext").boolValue = true;
                point.ApplyModifiedPropertiesWithoutUndo();
                int spans = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(
                    new Vector2(route.Points[0].position.x, route.Points[0].position.z),
                    new Vector2(route.Points[1].position.x, route.Points[1].position.z)) / route.Bank.NativeLength));
                FenceRouteEditor.Build(route);
                var barriers = route.Generated.GetComponentsInChildren<BoxCollider>().Where(c => c.name == "Solid fence span").ToArray();
                Assert.AreEqual(spans, barriers.Length);
                Assert.IsTrue(barriers.All(c => !c.isTrigger && c.size.y >= route.Height));
                var first = barriers[0];
                Vector3 old = first.transform.position;
                route.Points[0].position += Vector3.up * .4f;
                FenceRouteEditor.Build(route);
                Assert.IsTrue(first == null);
                var rebuilt = route.Generated.GetComponentsInChildren<BoxCollider>().First(c => c.name == "Solid fence span");
                Assert.Greater(rebuilt.transform.position.y, old.y);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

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
