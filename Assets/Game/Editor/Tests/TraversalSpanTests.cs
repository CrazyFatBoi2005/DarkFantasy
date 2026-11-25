using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTests
{
    public sealed class TraversalSpanTests
    {
        [Test]
        public void StairLayoutSortsLandingsAndRespectsRiserLimit()
        {
            var lower = new Vector3(2f, 2f, -4f);
            var upper = new Vector3(5f, 3f, -4f);

            Assert.IsTrue(TraversalSpanLayout.TryMeasure(upper, lower, 1.5f, false, .16f, out var layout, out _));
            Assert.That(layout.LowerLanding, Is.EqualTo(lower));
            Assert.That(layout.UpperLanding, Is.EqualTo(upper));
            Assert.That(layout.Direction, Is.EqualTo(Vector3.right));
            Assert.That(layout.Steps, Is.EqualTo(7));
            Assert.That(layout.Riser, Is.LessThanOrEqualTo(.16f));
            Assert.That(layout.Tread * layout.Steps, Is.EqualTo(3f).Within(.001f));
        }

        [Test]
        public void InvalidOrUnboundedStairLayoutsAreRejected()
        {
            var upper = new Vector3(0f, 1f, 3f);
            Assert.IsFalse(TraversalSpanLayout.TryMeasure(Vector3.zero, Vector3.up, 1f, false, .16f, out _, out _));
            Assert.IsFalse(TraversalSpanLayout.TryMeasure(Vector3.zero, upper, 0f, false, .16f, out _, out _));
            Assert.IsFalse(TraversalSpanLayout.TryMeasure(Vector3.zero, upper, 1f, false, float.NaN, out _, out _));
            Assert.IsFalse(TraversalSpanLayout.TryMeasure(Vector3.zero, upper * 500f, 1f, false, .16f, out _, out _));
        }

        [Test]
        public void RampWalkingSurfaceMatchesBothLandings()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var span = CreateIn(scene);
                span.transform.SetPositionAndRotation(new Vector3(3f, 4f, 6f), Quaternion.Euler(0f, 37f, 0f));
                SetShape(span, TraversalSpanShape.Ramp);
                Assert.IsTrue(TraversalSpanEditor.TryRebuild(span, out string error), error);
                Assert.That(span.Generated.childCount, Is.EqualTo(1));

                var deck = span.Generated.GetChild(0);
                Assert.IsNotNull(deck.GetComponent<BoxCollider>());
                var lower = deck.TransformPoint(new Vector3(0f, .5f, -.5f));
                var upper = deck.TransformPoint(new Vector3(0f, .5f, .5f));
                Assert.That(Vector3.Distance(lower, span.FirstLanding), Is.LessThan(.001f));
                Assert.That(Vector3.Distance(upper, span.SecondLanding), Is.LessThan(.001f));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void RebuildSupportsUndoAndRedoWithoutDuplicatingColliders()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var span = CreateIn(scene);
                Assert.IsTrue(TraversalSpanEditor.TryRebuild(span, out string error), error);
                int steps = span.Generated.childCount;
                Assert.That(steps, Is.GreaterThan(1));

                SetShape(span, TraversalSpanShape.Ramp);
                Assert.IsTrue(TraversalSpanEditor.TryRebuild(span, out error), error);
                Assert.That(span.transform.childCount, Is.EqualTo(1));
                Assert.That(span.GetComponentsInChildren<BoxCollider>().Length, Is.EqualTo(1));

                Undo.PerformUndo();
                Assert.That(span.transform.childCount, Is.EqualTo(1));
                Assert.That(span.Generated.childCount, Is.EqualTo(steps));
                Assert.That(span.GetComponentsInChildren<BoxCollider>().Length, Is.EqualTo(steps));

                Undo.PerformRedo();
                Assert.That(span.transform.childCount, Is.EqualTo(1));
                Assert.That(span.Generated.childCount, Is.EqualTo(1));
                Assert.That(span.GetComponentsInChildren<BoxCollider>().Length, Is.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void InvalidRebuildKeepsThePreviousFlight()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var span = CreateIn(scene);
                Assert.IsTrue(TraversalSpanEditor.TryRebuild(span, out string error), error);
                var firstBuild = span.Generated;
                var serializedSpan = new SerializedObject(span);
                serializedSpan.FindProperty("secondLanding").vector3Value = Vector3.zero;
                serializedSpan.ApplyModifiedPropertiesWithoutUndo();

                Assert.IsFalse(TraversalSpanEditor.TryRebuild(span, out _));
                Assert.AreEqual(firstBuild, span.Generated);
                Assert.That(span.transform.childCount, Is.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static TraversalSpan CreateIn(Scene scene)
        {
            var root = new GameObject("Traversal test");
            SceneManager.MoveGameObjectToScene(root, scene);
            return root.AddComponent<TraversalSpan>();
        }

        private static void SetShape(TraversalSpan span, TraversalSpanShape shape)
        {
            var serializedSpan = new SerializedObject(span);
            serializedSpan.FindProperty("shape").intValue = (int)shape;
            serializedSpan.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
