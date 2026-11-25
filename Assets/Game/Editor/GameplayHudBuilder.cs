using DarkFantasy.UI;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class GameplayHudBuilder
    {
        private const string Art="Assets/Game/Art/UI/AshenEquipment/";
        public const string PrefabPath=Art+"GameplayHud.prefab";
        [MenuItem("Dark Fantasy/UI/Gameplay HUD/Build")]
        public static void Build()
        {
            var hand = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "hud-palm.png");
            if (hand == null)
                throw new System.InvalidOperationException("The gameplay HUD pickup sprite is missing.");

            var go=new GameObject("Gameplay HUD");go.SetActive(false);
            try
            {
                var view=go.AddComponent<GameplayHudView>();var data=new SerializedObject(view);
                data.FindProperty("font").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf");
                data.FindProperty("panel").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"panel.png");
                data.FindProperty("hand").objectReferenceValue=hand;
                data.FindProperty("keycap").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"Resources/UI/HudKeycap.png");
                data.ApplyModifiedPropertiesWithoutUndo();go.AddComponent<GameplayHudPresenter>();go.SetActive(true);
                PrefabUtility.SaveAsPrefabAsset(go,PrefabPath);
            }
            finally{Object.DestroyImmediate(go);}
            AssetDatabase.SaveAssets();Debug.Log("[DarkFantasy] Built the gameplay HUD prefab.");
        }
        [MenuItem("Dark Fantasy/UI/Gameplay HUD/Add to Current Scene")]
        public static void Add()
        {
            if(Object.FindFirstObjectByType<GameplayHudPresenter>()!=null)return;
            Build();var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            Undo.RegisterCreatedObjectUndo(go,"Add gameplay HUD");Selection.activeGameObject=go;
        }
        [MenuItem("Dark Fantasy/UI/Gameplay HUD/Install on Shared Player")]
        public static void InstallOnPlayer()
        {
            const string playerPath="Assets/Game/Prefabs/Player.prefab";
            Build();
            var player=PrefabUtility.LoadPrefabContents(playerPath);
            try
            {
                var presenter=player.GetComponentInChildren<GameplayHudPresenter>(true);
                if(presenter==null)
                {
                    var hud=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath),player.transform);
                    presenter=hud.GetComponent<GameplayHudPresenter>();
                }
                var data=new SerializedObject(presenter);
                data.FindProperty("player").objectReferenceValue=player.GetComponent<DarkFantasy.Items.ItemHands>();
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(player,playerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            Debug.Log("[DarkFantasy] Installed 1 owner-bound gameplay HUD on the shared Player prefab.");
        }
    }
}
