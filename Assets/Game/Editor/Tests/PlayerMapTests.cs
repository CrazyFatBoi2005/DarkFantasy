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
        [Test] public void AtlasReferencesTheBasePanelFrameAndGameplayHud()
        {
            const string art = "Assets/Game/Art/UI/AshenEquipment/";
            var style = new SerializedObject(Resources.Load<ScriptableObject>("Map/AtlasUiAssets"));
            var frame = AssetDatabase.LoadAssetAtPath<GameObject>(art + "AshenPanel.prefab")
                .GetComponentInChildren<UnityEngine.UI.Image>(true);
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>(art + "GameplayHud.prefab")
                .GetComponent<DarkFantasy.UI.GameplayHudView>();
            Assert.That(style.FindProperty("ashenPanelFrame").objectReferenceValue, Is.EqualTo(frame));
            Assert.That(style.FindProperty("hud").objectReferenceValue, Is.EqualTo(hud));
        }
        [Test] public void ConveyorAtlasLoadsItsTerrainAndFramesEveryLandmark()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/Game/Art/Watcher/Map/FranksConveyorMap.asset");
            Assert.That(atlas.Floors[0].Terrain, Is.Not.Null);
            foreach (var floor in atlas.Floors)
            {
                Assert.That(floor.OverviewBounds.width, Is.GreaterThan(0), floor.Label);
                Assert.That(floor.OverviewBounds.height, Is.GreaterThan(0), floor.Label);
                foreach (var landmark in floor.Landmarks)
                    Assert.That(floor.OverviewBounds.Contains(landmark.Position), Is.True, landmark.Label);
            }
        }
        [Test] public void ConveyorUsesRegisteredIllustrationsOnBothFloors()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/Game/Art/Watcher/Map/FranksConveyorMap.asset");
            foreach (var floor in atlas.Floors)
            {
                var illustration = floor.Illustration;
                Assert.That(illustration, Is.Not.Null, floor.Id);
                Assert.That((float)illustration.width / illustration.height,
                    Is.EqualTo(atlas.WorldBounds.width / atlas.WorldBounds.height).Within(.0001f), floor.Id);
            }
        }
        [Test] public void ConveyorLandmarksUseActualLiftApproachesForEachFloor()
        {
            var atlas = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/Game/Art/Watcher/Map/FranksConveyorMap.asset");
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var floor in atlas.Floors)
                foreach (var marker in floor.Landmarks)
                {
                    Assert.That(marker.Id, Is.Not.Empty);
                    Assert.That(ids.Add(marker.Id), Is.True, marker.Id);
                    Assert.That(marker.Kind, Is.Not.EqualTo(MapDefinition.LandmarkKind.Legacy), marker.Id);
                    Assert.That(Resources.Load<Texture2D>("Map/Icons/" + marker.Kind.ToString().ToLowerInvariant()),
                        Is.Not.Null, marker.Kind.ToString());
                }

            var surfaceLift = System.Array.Find(atlas.Floors[0].Landmarks, marker => marker.Kind == MapDefinition.LandmarkKind.Lift);
            var lowerLift = System.Array.Find(atlas.Floors[1].Landmarks, marker => marker.Kind == MapDefinition.LandmarkKind.Lift);
            Assert.That(Vector2.Distance(surfaceLift.Position, new Vector2(2.24f, 85.95f)), Is.LessThan(.01f));
            Assert.That(Vector2.Distance(lowerLift.Position, new Vector2(1.02f, 94f)), Is.LessThan(.01f));
        }

        [Test] public void MapLandmarkVisibilityFollowsCircularFogAtTheCellEdge()
        {
            var exploration = new MapExploration(definition);
            exploration.Reveal(0, Vector2.zero, 2.2f);
            var raster = new MapFogRaster(definition.WorldBounds, 256);
            raster.Apply(exploration, 0);
            Assert.That(raster.IsRevealed(new Vector2(2.1f, .1f)), Is.True);
            Assert.That(raster.IsRevealed(new Vector2(2.4f, .1f)), Is.False);
            raster.Reset();
            raster.Apply(exploration, 1);
            Assert.That(raster.IsRevealed(new Vector2(2.1f, .1f)), Is.False);
        }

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
        [TestCase(1280, 720)]
        [TestCase(3440, 1440)]
        [TestCase(720, 1280)]
        public void OpeningScaleMakesTheFloorLargerThanTheDisplay(int width, int height)
        {
            var screen = new Vector2(width, height);
            var overview = new Vector2(260, 282);
            var size = PlayerMapView.OpeningMapSize(screen, new Vector2(264, 344), overview);
            var scaledOverview = overview * (size.x / 264f);
            Assert.Greater(scaledOverview.x, screen.x);
            Assert.Greater(scaledOverview.y, screen.y);
            Assert.That(size.x / size.y, Is.EqualTo(264f / 344f).Within(.0001f));
        }
        [TestCase(.02f, .96f)]
        [TestCase(.91f, .09f)]
        public void OpeningRectCentersThePlayerAtBothAxes(float x, float y)
        {
            var player = new Vector2(x,y);
            var center = new Vector2(556,273);
            var rect = PlayerMapView.CenteredMapRect(center, new Vector2(1450,1900), player);
            Assert.That(Vector2.Distance(PlayerMapView.UvToScreen(player, rect), center), Is.LessThan(.001f));
        }
        [Test] public void CursorAnchorUsesTheSameWorldPointAcrossZoom()
        {
            var center = new Vector2(520f,260f);
            var cursor = new Vector2(417f,361f);
            var size = new Vector2(1460f,1920f);
            var rect = PlayerMapView.CenteredMapRect(center,size,new Vector2(.35f,.42f));
            var anchor = PlayerMapView.ScreenToUv(cursor,rect);
            var zoomed = PlayerMapView.CenteredMapRect(cursor,size*2f,anchor);
            Assert.That(Vector2.Distance(zoomed.center, rect.center), Is.GreaterThan(0f));
            Assert.That(Vector2.Distance(PlayerMapView.UvToScreen(anchor,zoomed), cursor), Is.LessThan(.001f));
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
    }
}
