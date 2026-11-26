using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.EditorTools
{
    public static class UiPrefabGalleryBuilder
    {
        public const string ScenePath="Assets/Game/Scenes/Tests/UiPrefabLibrary.unity";
        [MenuItem("Dark Fantasy/UI/Open Prefab Library Example")]
        public static void Open()=>EditorSceneManager.OpenScene(ScenePath);
        [MenuItem("Dark Fantasy/UI/Rebuild Prefab Library Example")]
        public static void Build()
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var camera=new GameObject("Gallery camera").AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.025f,.022f,.03f);
            var canvas=MenuUi.Canvas("Shared UI example",null,100);
            UiLayout.Text("Heading",canvas.transform,"Heading","SHARED UI · ОБЩИЕ ПРЕФАБЫ",new Vector2(1480,40),new Vector2(60,-30));
            UiLayout.Text("Meta",canvas.transform,"Source","Edit a library source to update its instances. Play for keyboard, focus and remapped keycaps.",new Vector2(1480,32),new Vector2(60,-80));
            string[] roles={"Hud","HudMeta","Body","Meta","Heading","Dialogue","Answer","Speaker","Equipment","Terminal"};
            for(int i=0;i<roles.Length;i++)
            {
                var text=UiLayout.Text(roles[i],canvas.transform,roles[i],roles[i]+" · АБВ абв ABC abc 0123456789 ↑↓←→ × …",new Vector2(1450,40),new Vector2(60,-130-i*44));
            }
            var caption=UiLayout.At("Dialogue/Caption",canvas.transform,"Caption example",new Vector2(700,130),new Vector2(60,-594));
            UiPrefabLibrary.Require<Text>(caption,"Content/Speaker").text="СТАРЫЙ ПРИВРАТНИК";
            UiPrefabLibrary.Require<Text>(caption,"Content/Text").text="Холодная ночь. Что тебе нужно?";
            var row=UiLayout.At("Dialogue/ChoiceRow",canvas.transform,"Choice example",new Vector2(700,64),new Vector2(60,-742));
            UiPrefabLibrary.Require<Text>(row,"Text").text="1. Расскажи про замок.";
            UiPrefabLibrary.Require<Text>(row,"Voters").text="You ×2";row.GetComponent<UiWidgetStates>().Apply(UiWidgetState.Selected);
            for(int i=0;i<6;i++)
            {
                var state=(UiWidgetState)i;var button=UiLayout.At<Button>("Button",canvas.transform,state.ToString(),new Vector2(300,48),new Vector2(900,-594-i*46));
                UiPrefabLibrary.Require<Text>(button.transform,"Label").text=state.ToString();button.GetComponent<UiWidgetStates>().Apply(state);button.interactable=state!=UiWidgetState.Disabled;
            }
            var key=UiLayout.At<UiKeycap>("Keycap",canvas.transform,"Live binding",new Vector2(100,36),new Vector2(1250,-600));
            key.Bind(ControlBindings.Action.MenuConfirm,UnityEngine.InputSystem.Key.Enter);
            var fallback=UiLayout.Text("Equipment",canvas.transform,"Fallback proof","Fallback: ✓ ↑↓←→",new Vector2(280,60),new Vector2(1250,-660));
            MenuUi.EnsureEventSystem();
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.SaveAssets();
        }
    }
}
