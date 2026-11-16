using System.IO;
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
            var texture=new Texture2D(16,16,TextureFormat.RGBA32,false);
            var pixels=new Color[256];
            for(int y=0;y<16;y++)for(int x=0;x<16;x++)
            {
                bool palm=x>=5&&x<=11&&y>=4&&y<=9;
                bool wrist=x>=6&&x<=10&&y>=1&&y<=4;
                bool fingers=(x==5&&y>=8&&y<=12)||(x==7&&y>=8&&y<=15)||(x==9&&y>=8&&y<=14)||(x==11&&y>=8&&y<=12);
                bool thumb=(x==3&&y>=6&&y<=9)||(x==4&&y>=5&&y<=8);
                if(palm||wrist||fingers||thumb)pixels[y*16+x]=new Color32(241,230,204,255);
            }
            texture.SetPixels(pixels);texture.Apply();File.WriteAllBytes(Art+"hud-palm.png",texture.EncodeToPNG());Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(Art+"hud-palm.png",ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(Art+"hud-palm.png");
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.filterMode=FilterMode.Point;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled=false;importer.alphaIsTransparency=true;importer.SaveAndReimport();
            var go=new GameObject("Gameplay HUD");go.SetActive(false);
            try
            {
                var view=go.AddComponent<GameplayHudView>();var data=new SerializedObject(view);
                data.FindProperty("font").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf");
                data.FindProperty("panel").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"panel.png");
                data.FindProperty("hand").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Sprite>(Art+"hud-palm.png");
                data.ApplyModifiedPropertiesWithoutUndo();go.AddComponent<GameplayHudPresenter>();go.SetActive(true);
                PrefabUtility.SaveAsPrefabAsset(go,PrefabPath);
            }
            finally{Object.DestroyImmediate(go);}
            AssetDatabase.SaveAssets();Debug.Log("[DarkFantasy] Built 1 gameplay HUD prefab and 1 pixel palm sprite.");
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
