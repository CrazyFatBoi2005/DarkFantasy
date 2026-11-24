using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class FrankHuntSceneSetup
    {
        [MenuItem("Dark Fantasy/Frank/Bind Hunt in Conveyor")]
        public static void Bind()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksConveyor.unity", OpenSceneMode.Single);
            var level = Object.FindAnyObjectByType<ConveyorLevel>();
            var settings = new SerializedObject(level);
            settings.FindProperty("chaseSpeed").floatValue = 3.4f;
            settings.FindProperty("escapeSheepBleat").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Game/Art/FranksConveyor/SheepBleat.ogg");
            settings.ApplyModifiedPropertiesWithoutUndo();
            var navigation = level.BakeFrankNavigation();
            if (!navigation) throw new System.InvalidOperationException("Frank hunt NavMesh bake failed.");
            const string navPath = "Assets/Game/Art/FranksConveyor/FrankHuntNavigation.asset";
            var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(navPath);
            if (existing)
            {
                EditorUtility.CopySerialized(navigation, existing);
                Object.DestroyImmediate(navigation);
                EditorUtility.SetDirty(existing);
                navigation = existing;
            }
            else AssetDatabase.CreateAsset(navigation, navPath);
            var hunt = new SerializedObject(level.GetComponent<FrankHunt>());
            hunt.FindProperty("navigation").objectReferenceValue = navigation;
            hunt.FindProperty("hearingRange").floatValue = 34f;
            hunt.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[DarkFantasy] Bound Frank hunt and the shared sheep bleat in Conveyor.");
        }
    }
}
