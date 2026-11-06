using System.Collections.Generic;
using System.IO;
using UHPA.Anatomy;
using UHPA.Editor.Tools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace UHPA.Playground.Editor
{
    public static class LabFixtureBuilder
    {
        public const string MatrixPath = "Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset";
        [MenuItem("UHPA/Playground/Build Lab Fixtures")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("Stop Play first.");
            var catalog = AssetDatabase.LoadAssetAtPath<RigFixtureCatalog>("Assets/UHPAPlayground/Data/RigFixtures.asset");
            var fixtures = new List<LabRigFixture>();
            EnsureFolder("Assets/UHPAPlayground/Fixtures/LabBodies");
            EnsureFolder("Assets/UHPAPlayground/Data/Scenarios");
            foreach (var source in catalog.Fixtures)
            {
                var scene = EditorSceneManager.NewPreviewScene();
                try
                {
                    string name = Path.GetFileNameWithoutExtension(source.AssetPath);
                    var actor = new GameObject("UHPA " + name);
                    SceneManager.MoveGameObjectToScene(actor, scene);
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(source.AssetPath), scene);
                    model.name = "Visual";
                    model.transform.SetParent(actor.transform, false);
                    foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true))
                        Object.DestroyImmediate(script);
                    foreach (var joint in model.GetComponentsInChildren<Joint>(true))
                        Object.DestroyImmediate(joint);
                    foreach (var collider in model.GetComponentsInChildren<Collider>(true))
                        Object.DestroyImmediate(collider);
                    foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
                        Object.DestroyImmediate(body);
                    var profile = AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/UHPAPlayground/Data/Profiles/" + name + "-candidate.asset");
                    UHPAAuthoring.ApplyReferencePose(model.transform, profile);
                    if (!UHPA.Diagnostics.RigGeometry.TryMeasureWorldBounds(model.transform, out var measured))
                        throw new System.InvalidOperationException("Fixture geometry could not be measured.");
                    model.transform.position += Vector3.up * (-measured.min.y + .002f);
                    var prefab = PrefabUtility.SaveAsPrefabAsset(actor, "Assets/UHPAPlayground/Fixtures/LabBodies/" + name + "-lab.prefab");
                    fixtures.Add(new LabRigFixture(name, source.AssetPath, prefab, profile));
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            var matrix = AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>(MatrixPath);
            if (matrix == null)
            {
                matrix = ScriptableObject.CreateInstance<DamageRiskMatrix>();
                AssetDatabase.CreateAsset(matrix, MatrixPath);
            }
            matrix.Configure(fixtures, AssetDatabase.LoadAssetAtPath<UHPA.Diagnostics.RigQualityLimits>("Assets/UHPAPlayground/Data/Profiles/QualityLimits-v1.asset"));
            EditorUtility.SetDirty(matrix);
            AssetDatabase.SaveAssetIfDirty(matrix);
            Debug.Log("[UHPA] Prepared " + fixtures.Count + " isolated lab body prefabs; source models unchanged.");
        }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}
