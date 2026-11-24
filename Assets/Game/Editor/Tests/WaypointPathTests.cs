using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class WaypointPathTests
    {
        [Test]
        public void InsertedJunctionKeepsExistingCurvesAndCanCloseAnArm()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var owner = new GameObject("Path");
                SceneManager.MoveGameObjectToScene(owner, scene);
                var path = owner.AddComponent<WaypointPath>();
                for (int i = 0; i < 3; i++) WaypointPathEditor.AddPoint(path);
                path.Points[0].position = Vector3.left * 8;
                path.Points[1].position = Vector3.zero;
                path.Points[2].position = Vector3.forward * 8;
                Assert.IsTrue(WaypointPathEditor.TrySampleRoutes(path, out var original, out _, out var error), error);

                var start = path.Points[0];
                var end = path.Points[2];
                var joinedPoint = new GameObject("Inserted junction").transform;
                SceneManager.MoveGameObjectToScene(joinedPoint.gameObject, scene);
                joinedPoint.SetParent(path.transform, false);
                joinedPoint.position = original[0][original[0].Count / 2];
                var serialized = new SerializedObject(path);
                var points = serialized.FindProperty("points");
                points.InsertArrayElementAtIndex(1);
                points.GetArrayElementAtIndex(1).objectReferenceValue = joinedPoint;
                var junctions = serialized.FindProperty("curveJunctions");
                junctions.arraySize = 1;
                junctions.GetArrayElementAtIndex(0).objectReferenceValue = joinedPoint;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var first = RoutePointEditor.StartBranch(path, path.Points, path.Branches, joinedPoint, Vector3.forward, 3, false);
                first.position = start.position + Vector3.back * 5;
                var second = RoutePointEditor.Append(path, path.Points, path.Branches[0], 0, Vector3.forward, 3, false);
                second.position = new Vector3(4, 0, 5);
                serialized.Update();
                var branch = serialized.FindProperty("branches").GetArrayElementAtIndex(0);
                branch.FindPropertyRelative("preserveSourceCurve").boolValue = true;
                branch.FindPropertyRelative("endAnchor").objectReferenceValue = end;
                branch.FindPropertyRelative("width").floatValue = 1.3f;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.IsTrue(WaypointPathEditor.TrySampleRoutes(path, out var sampled, out _, out error), error);
                CollectionAssert.AreEqual(original[0], sampled[0]);
                Assert.AreEqual(joinedPoint.position, sampled[1][0]);
                Assert.AreEqual(first.position, sampled[1][1]);
                Assert.AreEqual(end.position, sampled[1].Last());
                Assert.That(path.Branches[0].Width(path), Is.EqualTo(1.3f));
                joinedPoint.position += Vector3.left * 3;
                Assert.IsTrue(WaypointPathEditor.TrySampleRoutes(path, out sampled, out _, out error), error);
                Assert.Contains(joinedPoint.position, sampled[0]);
                Assert.AreEqual(joinedPoint.position, sampled[1][0]);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void StartingABranchUndoesAndRedoesThePointAndItsAnchorTogether()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var owner = new GameObject("Path");
                SceneManager.MoveGameObjectToScene(owner, scene);
                var path = owner.AddComponent<WaypointPath>();
                WaypointPathEditor.AddPoint(path);
                WaypointPathEditor.AddPoint(path);
                var anchor = path.Points[0];
                RoutePointEditor.StartBranch(path, path.Points, path.Branches, anchor, Vector3.forward, 3, false);

                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.IsEmpty(path.Branches);
                Assert.AreEqual(2, owner.transform.childCount);

                Undo.PerformRedo();
                Assert.AreEqual(1, path.Branches.Count);
                Assert.AreSame(anchor, path.Branches[0].Anchor);
                Assert.AreEqual(3, owner.transform.childCount);
                Assert.That(path.Branches[0].Points[0].position.magnitude, Is.EqualTo(3).Within(.001f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void NestedBranchesBakeTogetherAndTrackMovedJunctionsAfterReload()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string folder = "Assets/__PathBranchTest_" + System.Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder.Substring(7));
            string scenePath = folder + "/Path.unity";
            string maskFolder = null;
            try
            {
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.transform.localScale = new Vector3(30, .1f, 30);
                ground.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/Game/Art/GroundRoadR1/TravelledGround.mat");
                var path = new GameObject("Route").AddComponent<WaypointPath>();
                for (int i = 0; i < 3; i++) WaypointPathEditor.AddPoint(path);
                path.Points[0].position = Vector3.left * 8;
                path.Points[1].position = Vector3.zero;
                path.Points[2].position = Vector3.forward * 8;
                var anchor = path.Points[1];
                var branch = RoutePointEditor.StartBranch(path, path.Points, path.Branches, anchor, Vector3.forward, 3, false);
                branch.position = Vector3.right * 5;
                var tip = RoutePointEditor.Append(path, path.Points, path.Branches[0], 0, Vector3.forward, 3, false);
                tip.position = Vector3.right * 9;
                var nested = RoutePointEditor.StartBranch(path, path.Points, path.Branches, branch, Vector3.forward, 3, false);
                nested.position = new Vector3(5, 0, -7);

                WaypointPathEditor.RemovePoint(path, 1);
                Assert.AreSame(anchor, path.Points[1]);
                var settings = new SerializedObject(path);
                var receivers = settings.FindProperty("groundColliders");
                receivers.arraySize = 1;
                receivers.GetArrayElementAtIndex(0).objectReferenceValue = ground.GetComponent<Collider>();
                settings.FindProperty("smoothness").floatValue = 1;
                settings.ApplyModifiedProperties();
                Assert.IsTrue(EditorSceneManager.SaveScene(scene, scenePath));
                maskFolder = "Assets/Game/Art/PathMasks/" + AssetDatabase.AssetPathToGUID(scenePath);

                Assert.IsTrue(WaypointPathEditor.TrySampleRoutes(path, out var curves, out var junctions, out var error), error);
                Assert.AreEqual(3, curves.Count);
                Assert.Contains(anchor.position, curves[0]);
                Assert.AreEqual(anchor.position, curves[1][0]);
                Assert.Contains(branch.position, curves[1]);
                Assert.AreEqual(branch.position, curves[2][0]);
                Assert.AreEqual(2, junctions.Count);

                Assert.IsTrue(WaypointPathMaskBaker.Bake(scene, out error), error);
                Assert.IsTrue(EditorSceneManager.SaveScene(scene));
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                path = scene.GetRootGameObjects().Select(root => root.GetComponent<WaypointPath>()).Single(route => route);
                Assert.AreSame(path.Points[1], path.Branches[0].Anchor);
                Assert.AreSame(path.Branches[0].Points[0], path.Branches[1].Anchor);
                var mask = path.GroundColliders[0].GetComponent<GroundPathMask>();
                Assert.IsNull(path.GetComponent<MeshFilter>());
                Assert.That(PixelAt(mask, Vector3.zero).b, Is.LessThan(-.95f));
                Assert.That(PixelAt(mask, Vector3.zero).a, Is.GreaterThan(.95f));
                Assert.That(PixelAt(mask, new Vector3(5, 0, -5)).a, Is.GreaterThan(.95f));
                Assert.That(PixelAt(mask, new Vector3(5, 0, -5)).b, Is.Zero);
                Assert.That(PixelAt(mask, Vector3.left * 1.9f).b, Is.InRange(-.95f, -.05f));

                var originalTexture = mask.Mask;
                path.Points[1].position = new Vector3(0, 0, 3);
                Assert.IsTrue(WaypointPathMaskBaker.Bake(scene, out error), error);
                Assert.AreSame(originalTexture, mask.Mask);
                var block = new MaterialPropertyBlock();
                mask.GetComponent<Renderer>().GetPropertyBlock(block);
                Assert.That(block.GetTexture("_PathMask") == originalTexture, Is.True);
                Assert.That(PixelAt(mask, path.Points[1].position).b, Is.LessThan(-.95f));
                Assert.That(PixelAt(mask, Vector3.zero).a, Is.LessThan(.05f));

                RoutePointEditor.Remove(path, 1, 0);
                RoutePointEditor.Remove(path, 0, 0);
                Assert.AreEqual(1, path.Branches[0].Points.Count);
                Assert.AreEqual(1, path.Branches.Count);
                Assert.IsTrue(WaypointPathMaskBaker.Bake(scene, out error), error);
                Assert.That(PixelAt(mask, new Vector3(5, 0, -5)).a, Is.LessThan(.05f));
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (maskFolder != null) AssetDatabase.DeleteAsset(maskFolder);
                AssetDatabase.DeleteAsset(folder);
            }
        }

        private static Color PixelAt(GroundPathMask mask, Vector3 position)
        {
            var bounds = mask.WorldBounds;
            return mask.Mask.GetPixelBilinear((position.x - bounds.x) / bounds.z, (position.z - bounds.y) / bounds.w);
        }

        [Test]
        public void SmoothnessRoundsCornerAndKeepsEndpoints()
        {
            var points=new[]{Vector3.zero,new Vector3(8,0,0),new Vector3(8,0,8)};
            Assert.IsTrue(WaypointPathEditor.TrySampleCenterline(points,float.MaxValue,.25f,out var sharp,out var error,0),error);
            Assert.IsTrue(WaypointPathEditor.TrySampleCenterline(points,float.MaxValue,.25f,out var rounded,out error,1),error);
            Assert.Contains(points[1],sharp);
            Assert.IsFalse(rounded.Contains(points[1]));
            Assert.IsTrue(rounded.Exists(p=>p.x<7.95f && p.z>.05f));
            Assert.AreEqual(points[0],rounded[0]);
            Assert.AreEqual(points[2],rounded[rounded.Count-1]);
        }

        [Test]
        public void RebakeMovesCoverageAndRetainsSoftEdge()
        {
            var data=new Color[400];
            var bounds=new Vector4(0,0,20,20);
            WaypointPathMaskBaker.Rasterize(data,20,20,bounds,new[]{new Vector3(2,0,4.5f),new Vector3(16,0,4.5f)},1,2);
            Assert.AreEqual(1,data[4*20+8].a);
            Assert.That(data[6*20+8].a,Is.InRange(.1f,.9f));
            System.Array.Clear(data,0,data.Length);
            WaypointPathMaskBaker.Rasterize(data,20,20,bounds,new[]{new Vector3(2,0,12.5f),new Vector3(16,0,12.5f)},1,2);
            Assert.AreEqual(0,data[4*20+8].a);
            Assert.AreEqual(1,data[12*20+8].a);
        }
    }
}
