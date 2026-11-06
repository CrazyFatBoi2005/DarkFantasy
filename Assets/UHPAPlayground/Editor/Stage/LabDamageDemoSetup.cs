using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UHPA.Playground.Editor
{
    public static class LabDamageDemoSetup
    {
        [MenuItem("UHPA/Playground/Prepare Damage Demo")]
        public static void Prepare()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.name != "UniversalProcedureAnimationTest")
                throw new System.InvalidOperationException("Open UniversalProcedureAnimationTest outside Play first.");
            var matrix = AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>(LabFixtureBuilder.MatrixPath);
            if (matrix == null)
                throw new System.InvalidOperationException("Build Lab Fixtures first.");
            var marker = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LabOwnedObject>(true)).FirstOrDefault(m => m.OwnerId == "uhpa.damage-demo.v1");
            var root = marker != null ? marker.gameObject : new GameObject("UHPA Damage Demo");
            if (marker == null)
                root.AddComponent<LabOwnedObject>().Initialize("uhpa.damage-demo.v1");
            var demo = root.GetComponent<LabDamageDemo>();
            if (demo == null)
                demo = root.AddComponent<LabDamageDemo>();
            demo.Configure(matrix);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[UHPA] Prepared isolated damage demo. Press Play and choose a fixture in the Game view.");
        }
    }
}
