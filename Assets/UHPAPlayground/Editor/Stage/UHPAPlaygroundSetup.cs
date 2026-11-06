using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;
namespace UHPA.Playground.Editor
{
    [Serializable]
    public sealed class LabLayoutSettings
    {
        public float PlatformCycleSeconds = 8;
        public float PlatformYawDegrees = 35;
        public float StepHeight = .10f;
        public float SlopeDegrees = 15;
    }
    public sealed class LabBuildReport
    {
        public int OwnedObjects;
        public string[] SurfaceIds;
    }
    public static class UHPAPlaygroundSetup
    {
        private const string Owner = "uhpa.stage.v1";
        [MenuItem("UHPA/Playground/Prepare Test Zones")]
        public static void PrepareActive()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "UniversalProcedureAnimationTest")
                throw new InvalidOperationException("Open the UHPA test scene first.");
            Prepare(scene, null);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        }
        public static LabBuildReport Prepare(Scene scene, LabLayoutSettings settings)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Loaded scene required.");
            settings = settings ?? new LabLayoutSettings();
            var root = scene.GetRootGameObjects().FirstOrDefault(g => { var owned = g.GetComponent<LabOwnedObject>(); return owned != null && owned.OwnerId == Owner; });
            if (root == null)
            {
                root = new GameObject("UHPALab");
                SceneManager.MoveGameObjectToScene(root, scene);
                root.AddComponent<LabOwnedObject>().Initialize(Owner);
                Undo.RegisterCreatedObjectUndo(root, "Create UHPA lab");
            }
            var floor = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/UniversalProcedureAnimationTest/StageFloor.mat");
            var marker = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/UniversalProcedureAnimationTest/StageAccent.mat");
            var defaultMaterial = floor != null ? floor : UnityEngine.ProBuilder.BuiltinMaterials.defaultMaterial;
            GameObject Box(string id, Vector3 p, Vector3 size, Quaternion rotation)
            {
                var owned = root.GetComponentsInChildren<LabOwnedObject>(true).FirstOrDefault(o => o.OwnerId == Owner + "/" + id);
                GameObject go;
                if (owned == null)
                {
                    go = ShapeGenerator.GenerateCube(PivotLocation.Center, Vector3.one).gameObject;
                    go.name = id;
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<LabOwnedObject>().Initialize(Owner + "/" + id);
                    Undo.RegisterCreatedObjectUndo(go, "Build UHPA surface");
                }
                else
                    go = owned.gameObject;
                go.transform.localPosition = p;
                go.transform.localRotation = rotation;
                go.transform.localScale = size;
                go.GetComponent<MeshRenderer>().sharedMaterial = defaultMaterial;
                var meshCollider = go.GetComponent<MeshCollider>();
                if (meshCollider != null)
                    Undo.DestroyObjectImmediate(meshCollider);
                var box = go.GetComponent<BoxCollider>();
                if (box == null)
                    box = go.AddComponent<BoxCollider>();
                box.size = Vector3.one;
                box.center = Vector3.zero;
                var identity = go.GetComponent<LabSurfaceIdentity>();
                if (identity == null)
                    identity = go.AddComponent<LabSurfaceIdentity>();
                identity.Initialize(id);
                return go;
            }
            Box("FlatLane", new Vector3(-6, .015f, 0), new Vector3(3, .03f, 12), Quaternion.identity);
            for (int i = 0; i < 4; i++)
            {
                float height = settings.StepHeight * (i + 1);
                Box("Step_" + i, new Vector3(5, height * .5f, -2 + i), new Vector3(2, height, 1), Quaternion.identity);
            }
            Box("Slope", new Vector3(0, .55f, 5), new Vector3(2, .2f, 4), Quaternion.Euler(-settings.SlopeDegrees, 0, 0));
            Box("LowObstacle", new Vector3(5, 1.15f, 5), new Vector3(2, .2f, 2), Quaternion.identity);
            var platform = Box("MovingPlatform", new Vector3(-5, .3f, 5), new Vector3(2, .3f, 2), Quaternion.identity);
            var motion = platform.GetComponent<LabPlatformMotion>();
            if (motion == null)
                motion = platform.AddComponent<LabPlatformMotion>();
            motion.Configure(new Vector3(-5, .3f, 5), new Vector3(1.5f, 0, 0), settings.PlatformCycleSeconds, settings.PlatformYawDegrees);
            if (marker != null)
                platform.GetComponent<MeshRenderer>().sharedMaterial = marker;
            UnityEngine.Physics.SyncTransforms();
            var report = new LabBuildReport { OwnedObjects = root.GetComponentsInChildren<LabOwnedObject>(true).Length, SurfaceIds = root.GetComponentsInChildren<LabSurfaceIdentity>().Select(s => s.Id).ToArray() };
            Debug.Log("[UHPA] Prepared owned test zones: " + report.OwnedObjects + " objects; preserved unowned scene contents.");
            return report;
        }
    }
}
