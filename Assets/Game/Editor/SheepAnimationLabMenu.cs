using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class SheepAnimationLabMenu
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/SheepAnimationLab.unity";
        [MenuItem("Dark Fantasy/Sheep/Open Animation Lab")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { Debug.LogWarning("[DarkFantasy] Stop Play before opening the sheep animation lab."); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
