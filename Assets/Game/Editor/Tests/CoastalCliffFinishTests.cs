using System.Linq;
using System.Collections.Generic;
using DarkFantasy.EditorTools;
using DarkFantasy.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class CoastalCliffFinishTests
    {
        [Test]
        public void BuildPreservesEveryOriginalVertexAndShaftHoleAndIsDeterministic()
        {
            var source = new Mesh(); var v = new List<Vector3>(); var t = new List<int>();
            const int width = 8, length = 24;
            for (int z = 0; z <= length; z++) for (int x = 0; x <= width; x++) v.Add(new Vector3(x * 5 - 20, x * .1f, z * 5 - 60));
            for (int z = 0; z < length; z++) for (int x = 0; x < width; x++)
            {
                if (x == 3 && z == 12) continue; // Deliberate lift shaft; must not become the coastline.
                int a = z * (width + 1) + x, b = a + 1, c = a + width + 1, d = c + 1;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
            source.SetVertices(v); source.subMeshCount = 2; source.SetTriangles(t, 0); source.SetTriangles(new int[0], 1); source.RecalculateNormals();
            CoastalCliffFinishPass.Result aResult = null, bResult = null;
            try
            {
                aResult = CoastalCliffFinishPass.Build(source); bResult = CoastalCliffFinishPass.Build(source);
                Assert.IsTrue(CoastalCliffFinishPass.PreservesTop(source, aResult.Terrain));
                Assert.AreEqual(2 * (width + length), aResult.RimVertices);
                CollectionAssert.AreEqual(aResult.Terrain.vertices, bResult.Terrain.vertices);
                CollectionAssert.AreEqual(aResult.FootSamples, bResult.FootSamples);
                Assert.Greater(aResult.Boulders, 0);
                Assert.Greater(aResult.FootSamples.Max(p => p.y) - aResult.FootSamples.Where(p => Mathf.Abs(p.x) < 50).Min(p => p.y), 2);
                Assert.IsTrue(aResult.FootSamples.All(p => !float.IsNaN(p.y) && !float.IsInfinity(p.y)));
            }
            finally
            {
                foreach (var r in new[] { aResult, bResult }) if (r != null) { Object.DestroyImmediate(r.Terrain); Object.DestroyImmediate(r.Talus); }
                Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void ProfileInterpolatesAndClampsBakedWaterline()
        {
            var profile = ScriptableObject.CreateInstance<CoastalCliffProfile>();
            try
            {
                var so = new SerializedObject(profile); var samples = so.FindProperty("samples"); samples.arraySize = 3;
                samples.GetArrayElementAtIndex(0).vector2Value = new Vector2(-1, 10);
                samples.GetArrayElementAtIndex(1).vector2Value = new Vector2(0, 14);
                samples.GetArrayElementAtIndex(2).vector2Value = new Vector2(1, 12);
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreEqual(12, profile.EvaluateFootX(-.5f)); Assert.AreEqual(13, profile.EvaluateFootX(.5f));
                Assert.AreEqual(10, profile.EvaluateFootX(-100)); Assert.AreEqual(12, profile.EvaluateFootX(100));
            }
            finally { Object.DestroyImmediate(profile); }
        }
    }
}
