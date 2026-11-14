using DarkFantasy.Castle;
using DarkFantasy.Equipment;
using DarkFantasy.Net;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Small prefabs and helpers for the in-process network tests: a player with the real <c>NetPlayer</c> and <c>NetworkEquipment</c> (no
    /// locomotion, no camera) and a prefab of the castle controller. Created on demand under <c>Assets/Game/Data/Castle/Tests</c>.
    /// </summary>
    public static class CastleTestAssets
    {
        public const string Folder = CastleTutorialBuilder.TuningFolder + "/Tests";
        public const string PlayerPath = Folder + "/CastleTestPlayer.prefab";
        public const string ControllerPath = Folder + "/CastleTestController.prefab";

        public static void Ensure()
        {
            if (!AssetDatabase.IsValidFolder(CastleTutorialBuilder.TuningFolder)) AssetDatabase.CreateFolder("Assets/Game/Data", "Castle");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(CastleTutorialBuilder.TuningFolder, "Tests");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath) == null) MakePlayer();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ControllerPath) == null) MakeController();
        }

        private static void MakePlayer()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>(NetworkEquipmentSetup.CatalogPath);
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = new GameObject("CastleTestPlayer");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, preview);
                var controller = go.AddComponent<CharacterController>();
                controller.height = 1.8f; controller.radius = .3f; controller.center = new Vector3(0f, .9f, 0f);
                go.AddComponent<NetworkObject>();
                go.AddComponent<PlayerEquipment>(); go.AddComponent<PlayerCharacteristics>();
                var network = go.AddComponent<NetworkEquipment>();
                var so = new SerializedObject(network);
                so.FindProperty("catalog").objectReferenceValue = catalog;
                so.ApplyModifiedPropertiesWithoutUndo();
                go.AddComponent<NetPlayer>();
                PrefabUtility.SaveAsPrefabAsset(go, PlayerPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void MakeController()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var go = new GameObject("CastleTestController");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, preview);
                go.AddComponent<NetworkObject>();
                go.AddComponent<CastleTutorialController>();
                PrefabUtility.SaveAsPrefabAsset(go, ControllerPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        /// <summary>Test helper: a server-side obstacle of any kind with its volumes, configured through serialized properties like the builder does.</summary>
        public static T Obstacle<T>(string name, TutorialStep step, int corridor, Vector3 start, params (string field, Object value)[] references) where T : TutorialObstacle
        {
            var go = new GameObject(name);
            var startAnchor = new GameObject(name + " Start").transform;
            startAnchor.SetParent(go.transform, false); startAnchor.position = start;
            var obstacle = go.AddComponent<T>();
            var so = new SerializedObject(obstacle);
            so.FindProperty("step").enumValueIndex = (int)step;
            so.FindProperty("corridor").intValue = corridor;
            so.FindProperty("start").objectReferenceValue = startAnchor;
            foreach (var (field, value) in references) so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            return obstacle;
        }

        public static TutorialVolume Volume(string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.position = center;
            var volume = go.AddComponent<TutorialVolume>();
            var so = new SerializedObject(volume);
            so.FindProperty("size").vector3Value = size;
            so.ApplyModifiedPropertiesWithoutUndo();
            return volume;
        }
    }
}
