using DarkFantasy.Map;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class PlayerMapTests
    {
        private MapDefinition definition;
        [SetUp] public void SetUp()
        {
            definition = ScriptableObject.CreateInstance<MapDefinition>();
            var so = new SerializedObject(definition);
            so.FindProperty("worldBounds").rectValue = new Rect(-8,-8,16,16);
            var floors = so.FindProperty("floors"); floors.arraySize = 2;
            for (int i = 0; i < 2; i++)
            {
                var f = floors.GetArrayElementAtIndex(i);
                f.FindPropertyRelative("id").stringValue = "f" + i;
                f.FindPropertyRelative("minHeight").floatValue = i * 4;
                f.FindPropertyRelative("maxHeight").floatValue = (i+1)*4;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        [TearDown] public void TearDown() => Object.DestroyImmediate(definition);
        [Test] public void TwoPlayersRevealUnionOnSameFloor()
        {
            var map = new MapExploration(definition);
            map.Reveal(0,new Vector2(-4,-4),2); map.Reveal(0,new Vector2(4,4),2);
            Assert.IsTrue(map.IsRevealed(0,new Vector2(-4,-4)));
            Assert.IsTrue(map.IsRevealed(0,new Vector2(4,4)));
            Assert.IsFalse(map.IsRevealed(0,Vector2.zero));
        }
        [Test] public void RevealDoesNotLeakToOtherFloor()
        {
            var map = new MapExploration(definition); map.Reveal(0,Vector2.zero,4);
            Assert.IsTrue(map.IsRevealed(0,Vector2.zero)); Assert.IsFalse(map.IsRevealed(1,Vector2.zero));
        }
        [Test] public void RepeatedRevealIsIdempotent()
        {
            var map = new MapExploration(definition);
            Assert.IsTrue(map.Reveal(0,Vector2.zero,4)); int revision = map.Revision;
            Assert.IsFalse(map.Reveal(0,Vector2.zero,4)); Assert.AreEqual(revision,map.Revision);
        }
        [Test] public void RadiusIsCircularRatherThanSquare()
        {
            Assert.IsTrue(MapExploration.InCircle(new Vector2(3,0),Vector2.zero,3));
            Assert.IsFalse(MapExploration.InCircle(new Vector2(3,3),Vector2.zero,3));
        }
        [Test] public void InvalidInputsCannotRevealMap()
        {
            var map = new MapExploration(definition);
            Assert.IsFalse(map.Reveal(-1,Vector2.zero,4));
            Assert.IsFalse(map.Reveal(0,new Vector2(float.NaN,0),4));
            Assert.IsFalse(map.Reveal(0,Vector2.zero,float.PositiveInfinity));
            Assert.AreEqual(0,map.Revision);
        }
        [Test] public void FloorHeightBoundaryBelongsToUpperFloor()
        { Assert.AreEqual(0,definition.FloorAt(3.99f)); Assert.AreEqual(1,definition.FloorAt(4)); Assert.AreEqual(-1,definition.FloorAt(9)); }
        [Test] public void SaveRestoresSharedExplorationOnAllFloors()
        {
            var map = new MapExploration(definition); map.Reveal(0,Vector2.zero,3); map.Reveal(1,new Vector2(5,5),2);
            var restored = new MapExploration(definition);
            Assert.IsTrue(restored.TryLoad(map.ToJson())); CollectionAssert.AreEqual(map.Words,restored.Words);
        }
        [Test] public void IncompatibleLayoutDoesNotOverwriteCurrentMask()
        {
            var map = new MapExploration(definition); string json = map.ToJson();
            var so = new SerializedObject(definition); so.FindProperty("layoutVersion").intValue = 2; so.ApplyModifiedPropertiesWithoutUndo();
            map.Reveal(0,Vector2.zero,2);
            Assert.IsFalse(map.TryLoad(json)); Assert.IsTrue(map.IsRevealed(0,Vector2.zero));
        }
        [Test] public void CorruptSaveDoesNotDestroyExploration()
        {
            var map = new MapExploration(definition); map.Reveal(0,Vector2.zero,2);
            Assert.IsFalse(map.TryLoad("{}")); Assert.IsFalse(map.TryLoad("not json"));
            Assert.IsTrue(map.IsRevealed(0,Vector2.zero));
        }
        [Test] public void MapCoordinateRoundTripPreservesWorldPosition()
        {
            Vector2 world = new Vector2(-3,5);
            Assert.That(Vector2.Distance(world,definition.UvToWorld(definition.WorldToUv(world))),Is.LessThan(.0001f));
        }
        [Test] public void ScreenConversionKeepsNorthUpAfterZoomAndPan()
        {
            var rect = new Rect(-140,80,900,500); var uv = new Vector2(.25f,.8f);
            Assert.That(Vector2.Distance(uv,PlayerMapView.ScreenToUv(PlayerMapView.UvToScreen(uv,rect),rect)),Is.LessThan(.0001f));
            Assert.Less(PlayerMapView.UvToScreen(Vector2.up,rect).y,PlayerMapView.UvToScreen(Vector2.zero,rect).y);
        }
        [Test] public void CircleRasterHasEqualBoundaryAtCardinalAndDiagonalAngles()
        {
            var centre = new Vector2(.23f, -.17f);
            for (int i = 0; i < 32; i++)
            {
                float angle = i * Mathf.PI / 16;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Assert.That(MapFogRaster.FogAlpha(centre + direction * 3, centre, 3, .02f), Is.InRange(127,128));
                Assert.AreEqual(0, MapFogRaster.FogAlpha(centre + direction * 2.98f, centre, 3, .02f));
                Assert.AreEqual(255, MapFogRaster.FogAlpha(centre + direction * 3.02f, centre, 3, .02f));
            }
        }
        [Test] public void CircleHistorySurvivesSaveAndNetworkBatching()
        {
            var map = new MapExploration(definition);
            for (int i = 0; i < 6; i++) map.Reveal(i % 2,new Vector2(i-3, i-3),1);
            var restored = new MapExploration(definition);
            Assert.IsTrue(restored.TryLoad(map.ToJson()));
            CollectionAssert.AreEqual(map.Circles, restored.Circles);
            var received = new System.Collections.Generic.List<Vector4>();
            for (int i = 0; i < map.Circles.Count; i += 4)
            {
                var batch = MapRevealBatch.From(map.Circles,i);
                for (int j = 0; j < batch.Count; j++) received.Add(batch.Get(j));
            }
            CollectionAssert.AreEqual(map.Circles, received);
        }
        [Test] public void RasterKeepsHistoryAndIsolatesFloors()
        {
            var map = new MapExploration(definition); map.Reveal(0,new Vector2(-4,-4),2);
            var raster = new MapFogRaster(definition.WorldBounds,256); raster.Apply(map,0);
            Assert.AreEqual(0,raster.Pixels[64 * 256 + 64].a);
            map.Reveal(0,new Vector2(4,4),2); raster.Apply(map,0);
            Assert.AreEqual(0,raster.Pixels[64 * 256 + 64].a);
            Assert.AreEqual(0,raster.Pixels[192 * 256 + 192].a);
            Assert.AreEqual(255,raster.Pixels[128 * 256 + 128].a);
            raster.Reset(); raster.Apply(map,1);
            Assert.AreEqual(255,raster.Pixels[64 * 256 + 64].a);
        }
        [Test] public void NetworkWordsReconstructSameMask()
        {
            var source = new MapExploration(definition); source.Reveal(1,new Vector2(2,3),3);
            var remote = new MapExploration(definition);
            for (int i = 0; i < source.Words.Length; i++) remote.SetWord(i,source.Words[i]);
            CollectionAssert.AreEqual(source.Words,remote.Words);
        }

        [Test]
        public void ReadingState_ReopeningDoesNotInheritImmediateCancellation()
        {
            var cancelled = new MapReadingState(2, false, true);
            var reopened = new MapReadingState(2, true, true);
            Assert.IsTrue(cancelled.Immediate); Assert.IsFalse(cancelled.IsReading);
            Assert.IsTrue(reopened.IsReading); Assert.IsFalse(reopened.Immediate);
            Assert.IsFalse(reopened.Equals(cancelled));
            Assert.IsFalse(reopened.Equals(new MapReadingState(3, true, false)));
            Assert.IsFalse(new MapReadingState(2, true, false, 0, 1).Equals(new MapReadingState(2, true, false, 0, 2)), "A later open action must survive coalescing close/open in one network tick.");
            Assert.IsFalse(reopened.Equals(new MapReadingState(2, true, false, 1)), "The physical sheet must follow the selected floor on observers.");
        }

        [Test]
        public void SheetGrip_ClampsToMeasuredReachWithoutMovingReachableTargets()
        {
            var wrist = new Vector3(0, 0, 2);
            var correction = MapReadingPresentation.ReachCorrection(Vector3.zero, wrist, 1f);
            Assert.That((wrist + correction).magnitude, Is.EqualTo(1f).Within(.00001f));
            Assert.AreEqual(Vector3.zero, MapReadingPresentation.ReachCorrection(Vector3.zero, Vector3.forward * .5f, 1f));
        }

        [Test]
        public void ReadingPalm_AlignsFingersAndPalmDespiteImportedWristRoll()
        {
            var importedBasis = Quaternion.Euler(17f, 83f, -26f);
            var sheet = Quaternion.Euler(62f, 28f, 11f);
            Vector3 alongPaper = sheet * new Vector3(1f, .2f, 0).normalized;
            Vector3 abovePaper = sheet * Vector3.forward;
            var rotation = MapReadingPresentation.PalmRotation(importedBasis, alongPaper, abovePaper);
            Assert.That(Vector3.Angle(rotation * (importedBasis * Vector3.forward), alongPaper), Is.LessThan(.1f));
            Assert.That(Vector3.Angle(rotation * (importedBasis * Vector3.up), abovePaper), Is.LessThan(.1f),
                "Matching finger direction must also keep the supporting palm flat under the sheet.");
        }
        [Test]
        public void ReadingPaper_KeepsHandednessWhenPlayerTurns()
        {
            foreach (float yaw in new[] { 0f, 90f, 214f })
            {
                var player = Quaternion.Euler(0, yaw, 0);
                Vector3 forward = player * Vector3.forward;
                Vector3 normal = (Vector3.up * .88f - forward * .48f).normalized;
                var paper = MapReadingPresentation.PaperRotation(normal, forward);
                Assert.That(Vector3.Dot(paper * Vector3.right, player * Vector3.right), Is.GreaterThan(.9999f),
                    "Left/right grips must stay on the character's corresponding side, without crossing arms.");
                Assert.That(Vector3.Angle(paper * Vector3.forward, normal), Is.LessThan(.1f));
            }
        }
        [Test]
        public void ReadingCamera_RestoresFramingWithoutUndoingStepSmoothing()
        {
            var baseline = new Vector3(0, 1.62f, .32f);
            var written = new Vector3(0, 1.5f, 0);
            var movedHeight = written + Vector3.up * .04f;
            var restored = MapReadingPresentation.RestoreCameraPosition(movedHeight, baseline, written);
            Assert.That(restored.y, Is.EqualTo(movedHeight.y).Within(.00001f));
            Assert.That(restored.z, Is.EqualTo(baseline.z).Within(.00001f));
            var replacement = new Vector3(.4f, 2, .7f);
            Assert.AreEqual(replacement, MapReadingPresentation.RestoreCameraPosition(replacement, baseline, written));
        }
    }
}
