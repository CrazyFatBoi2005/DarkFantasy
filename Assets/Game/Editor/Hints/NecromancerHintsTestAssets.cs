using System.IO;
using DarkFantasy.EventFocus;
using DarkFantasy.Hints;
using DarkFantasy.Net;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Light network prefabs for the in-process hint tests: a "player" with exactly what hints touch (NetPlayer, CharacterController,
    /// owner-authoritative NetworkTransform, a camera, the Event Focus components) and the director. They are created on demand and kept
    /// under Assets/Game/Data/Hints/Tests so the tests do not depend on the full NetPlayer art.
    /// </summary>
    public static class NecromancerHintsTestAssets
    {
        public const string Folder = NecromancerHintsLabSetup.DataFolder + "/Tests";
        public const string PlayerPath = Folder + "/HintsTestPlayer.prefab";
        public const string DirectorPath = Folder + "/HintsTestDirector.prefab";

        public static void Ensure()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath) != null && AssetDatabase.LoadAssetAtPath<GameObject>(DirectorPath) != null) return;
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath) == null)
                {
                    var go = new GameObject("HintsTestPlayer"); SceneManager.MoveGameObjectToScene(go, preview);
                    go.AddComponent<NetworkObject>();
                    var controller = go.AddComponent<CharacterController>(); controller.height = 1.8f; controller.radius = .3f; controller.center = new Vector3(0, .9f, 0);
                    var sync = go.AddComponent<NetworkTransform>();
                    sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
                    sync.SyncRotAngleX = false; sync.SyncRotAngleZ = false; sync.Interpolate = false;
                    go.AddComponent<PlayerActionLocks>();
                    go.AddComponent<EventFocusPlayer>();
                    go.AddComponent<NetPlayer>();
                    var cameraGo = new GameObject("Camera"); cameraGo.transform.SetParent(go.transform, false); cameraGo.transform.localPosition = new Vector3(0, 1.6f, 0);
                    cameraGo.AddComponent<Camera>();
                    PrefabUtility.SaveAsPrefabAsset(go, PlayerPath);
                }
                if (AssetDatabase.LoadAssetAtPath<GameObject>(DirectorPath) == null)
                {
                    var go = new GameObject("HintsTestDirector"); SceneManager.MoveGameObjectToScene(go, preview);
                    go.AddComponent<NetworkObject>(); go.AddComponent<HintDirector>();
                    PrefabUtility.SaveAsPrefabAsset(go, DirectorPath);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            AssetDatabase.SaveAssets();
        }
    }
}
