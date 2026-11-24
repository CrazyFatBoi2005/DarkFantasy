using System;
using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.Paths;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class EnvironmentBrushTests
    {
        private const string PrefabPath = "Assets/Game/Art/FarmFences/FencePost.prefab";
        private static readonly Vector4 MaskBounds = new Vector4(-10, -10, 20, 20);

        [Test]
        public void DiskSamplesUseTheSquareRootOfTheAreaFraction()
        {
            Vector2 offset = EnvironmentBrushEditor.SampleDisk(8f, .25, .25);
            Assert.That(offset.x, Is.EqualTo(0).Within(.0001f));
            Assert.That(offset.y, Is.EqualTo(4f).Within(.0001f));
        }

        [Test]
        public void RebuildUsesOneSurfaceAndPreservesRoadsVolumesAndManualObjects()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var texture = RoadTexture();
            try
            {
                var surface = Cube(scene, "Selected ground", new Vector3(0, -.5f, 0), new Vector3(20, 1, 20));
                var road = surface.AddComponent<GroundPathMask>();
                road.Configure(texture, MaskBounds);
                Cube(scene, "Unselected platform", new Vector3(0, 3, 0), new Vector3(20, 1, 20));
                var entrance = Cube(scene, "Reserved entrance", new Vector3(3, .25f, 0),
                    new Vector3(2, .75f, 3)).GetComponent<BoxCollider>();
                var brush = Owner(scene).AddComponent<EnvironmentBrush>();
                SetUp(brush, surface.GetComponent<Collider>(), entrance);
                var manual = new GameObject("Manual sibling");
                SceneManager.MoveGameObjectToScene(manual, scene);
                manual.transform.SetParent(brush.transform, false);

                int first = EnvironmentBrushEditor.Rebuild(brush);
                Assert.Greater(first, 20);
                var initial = brush.Generated;
                var positions = Points(initial);
                var rotations = Rotations(initial);
                Assert.IsTrue(positions.All(p => Mathf.Abs(p.y) < .001f));
                Assert.IsTrue(positions.All(p => !MeadowRouteExclusionBuilder.Covered(road, p)));
                Assert.IsTrue(positions.All(p => (entrance.ClosestPoint(p) - p).sqrMagnitude > .25f * .25f));
                Assert.IsTrue(initial.Cast<Transform>().All(child => PrefabUtility.IsPartOfPrefabInstance(child.gameObject)));

                Assert.AreEqual(first, EnvironmentBrushEditor.Rebuild(brush));
                Assert.That(initial == null, Is.True);
                CollectionAssert.AreEqual(positions, Points(brush.Generated));
                CollectionAssert.AreEqual(rotations, Rotations(brush.Generated));
                Assert.AreSame(brush.transform, manual.transform.parent);

                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(brush.Generated, Is.Not.Null);
                CollectionAssert.AreEqual(positions, Points(brush.Generated));
                CollectionAssert.AreEqual(rotations, Rotations(brush.Generated));
                Assert.AreSame(brush.transform, manual.transform.parent);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void InvalidSettingsKeepTheCurrentLayer()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var surface = Cube(scene, "Ground", Vector3.down * .5f, new Vector3(20, 1, 20));
                var brush = Owner(scene).AddComponent<EnvironmentBrush>();
                SetUp(brush, surface.GetComponent<Collider>());
                EnvironmentBrushEditor.Rebuild(brush);
                var generated = brush.Generated;

                var settings = new SerializedObject(brush);
                settings.FindProperty("surfaces").arraySize = 0;
                settings.ApplyModifiedPropertiesWithoutUndo();
                Assert.Throws<InvalidOperationException>(() => EnvironmentBrushEditor.Rebuild(brush));
                Assert.AreSame(generated, brush.Generated);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static Texture2D RoadTexture()
        {
            const int width = 32;
            var texture = new Texture2D(width, width, TextureFormat.RGBA32, false, true);
            var pixels = new Color[width * width];
            for (int row = 0; row < width; row++)
                for (int column = 14; column <= 17; column++)
                    pixels[row * width + column] = Color.white;
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static GameObject Cube(Scene scene, string name, Vector3 position, Vector3 scale)
        {
            var root = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.name = name;
            root.transform.position = position;
            root.transform.localScale = scale;
            return root;
        }

        private static GameObject Owner(Scene scene)
        {
            var owner = new GameObject("Test brush");
            SceneManager.MoveGameObjectToScene(owner, scene);
            return owner;
        }

        private static void SetUp(EnvironmentBrush brush, Collider surface, BoxCollider zone = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null);
            var settings = new SerializedObject(brush);
            settings.FindProperty("radius").floatValue = 8f;
            settings.FindProperty("density").floatValue = .8f;
            SetReference(settings.FindProperty("prefabs"), prefab);
            SetReference(settings.FindProperty("surfaces"), surface);
            if (zone) SetReference(settings.FindProperty("exclusions"), zone);
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReference(SerializedProperty array, Object value)
        {
            array.arraySize = 1;
            array.GetArrayElementAtIndex(0).objectReferenceValue = value;
        }

        private static Vector3[] Points(Transform layer) => layer.Cast<Transform>().Select(child => child.position).ToArray();
        private static Quaternion[] Rotations(Transform layer) => layer.Cast<Transform>().Select(child => child.rotation).ToArray();
    }
}
