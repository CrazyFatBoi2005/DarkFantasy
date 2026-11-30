using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.FranksConveyor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTests
{
    public sealed class LowerDockEnclosureTests
    {
        private Scene scene;
        private bool openedScene;
        private Transform lower;
        private Collider[] enclosure;

        [OneTimeSetUp]
        public void LoadAuthoredScene()
        {
            scene = SceneManager.GetSceneByPath(FranksConveyorBuilder.ScenePath);
            openedScene = !scene.IsValid() || !scene.isLoaded;
            if (openedScene) scene = EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath, OpenSceneMode.Additive);
            lower = scene.GetRootGameObjects().Single(go => go.name == LowerBunkerPass.RootName).transform;
            var shell = lower.Find(LowerBunkerStraightDock.RootName + "/" + LowerBunkerStraightDock.EnclosureName);
            Assert.That(shell, Is.Not.Null, "Bake the lower enclosure into the shipping scene.");
            enclosure = shell.GetComponentsInChildren<MeshCollider>().Cast<Collider>().ToArray();
            Assert.That(enclosure.Length, Is.EqualTo(3));
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void UnloadAuthoredScene()
        {
            if (openedScene && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }

        [TestCase(-6.769f,-24.270f,133.848f,-.801f,.382f,-.460f)]
        [TestCase(-7.834f,-24.301f,133.434f,.885f,.182f,.429f)]
        [TestCase(6.080f,-24.293f,138.401f,.796f,.236f,-.558f)]
        public void ReportedCameraRaysTerminateInsideTheMine(float x,float y,float z,float dx,float dy,float dz)
        {
            // A small fan also catches daylight leaking through a seam beside the original centre pixel.
            Vector3 forward = new(dx,dy,dz);
            foreach (float yaw in new[]{-7f,0f,7f})
            {
                var ray = new Ray(new Vector3(x,y,z), Quaternion.AngleAxis(yaw,Vector3.up)*forward);
                Assert.That(enclosure.Any(c => c.Raycast(ray,out _,100)), Is.True, $"World ray {ray}");
            }
        }

        [TestCase(0,4)]
        [TestCase(6,8)]
        [TestCase(23,20)]
        [TestCase(34,29)]
        [TestCase(-15,40)]
        [TestCase(-9,44)]
        [TestCase(21,48)]
        [TestCase(19,56)]
        public void TravelAndObservationSpacesHaveOverheadCover(float x,float z)
        {
            var ray = new Ray(lower.TransformPoint(x,1.75f,z),lower.up);
            Assert.That(enclosure.Any(c => c.Raycast(ray,out _,9)),Is.True,$"Open ceiling above {x}, {z}");
        }

        [TestCase(0,0)]
        [TestCase(-2.7f,-2.7f)]
        [TestCase(2.7f,2.7f)]
        public void PlayerLiftCanTravelTheFullHeightOfItsShaft(float x,float z)
        {
            var ray = new Ray(lower.TransformPoint(x,.10f,z),lower.up);
            Assert.That(enclosure.Any(c => c.Raycast(ray,out _,28)),Is.False,
                "The new structures must leave the moving platform and its passengers a clear vertical shaft.");
        }

        [Test]
        public void ActualCageShieldIsOpaqueAcrossTheFullInspectionSide()
        {
            var sorting = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<ConveyorSorting>(true)).Single();
            var shutter = (Transform)new SerializedObject(sorting).FindProperty("inspectionShutter").objectReferenceValue;
            var mesh = shutter.GetComponentInChildren<MeshFilter>(true).sharedMesh;
            var proxy = new GameObject("Inspection shutter mesh probe");
            try
            {
                var face = proxy.AddComponent<MeshCollider>();
                face.sharedMesh = mesh;
                foreach (float z in new[]{-1.475f,-.71f,0f,.71f,1.475f})
                    foreach (float y in new[]{.20f,.46f,.80f,1.34f,1.78f,2.20f})
                    {
                        var ray = new Ray(new Vector3(-.42f,y-shutter.localPosition.y,z), Vector3.right);
                        Assert.That(face.Raycast(ray,out _,.9f),Is.True,$"Daylight through closed shutter at {y}, {z}");
                    }
            }
            finally { Object.DestroyImmediate(proxy); }
        }

        [Test]
        public void InspectorCanEnterTheBoothAndSeeThroughItsMatedWindow()
        {
            var booth = lower.Find(LowerBunkerStraightDock.RootName + "/Inspection booth");
            var portal = booth.Find("Enclosed booth and entry portal").GetComponents<BoxCollider>();
            var collar = booth.Find("Inspection docking collar").GetComponents<BoxCollider>();
            bool Hits(Collider[] blocking, float x, float y, float z, Vector3 direction, float metres) =>
                blocking.Any(c => c.Raycast(new Ray(booth.TransformPoint(x,y,z),
                    booth.TransformDirection(direction)),out _,metres));
            foreach (float y in new[]{.25f,1.1f,2.05f})
                foreach (float x in new[]{26.70f,27.25f,27.8f})
                    Assert.That(Hits(portal,x,y,43.20f,Vector3.back,2.1f), Is.False, "Entry passage obstructed.");
            Assert.That(Hits(portal,29.1f,1.5f,40.0f,Vector3.left,1.4f), Is.True, "Rear booth wall is missing.");
            Assert.That(Hits(collar,24.3f,1.55f,39.90f,Vector3.left,1.4f), Is.False, "Inspection face obscured.");
            Assert.That(Hits(collar,24.3f,1.55f,41.60f,Vector3.left,1.4f), Is.True, "Docking collar has a side gap.");
        }
    }
}
