using UnityEditor;
using UnityEditor.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class LowerConveyorPlaytestMenu
    {
        private const string Entry = "Dark Fantasy/Franks Conveyor/Play Lower Conveyor/";
        private const string Profile = "DarkFantasy.FranksConveyor.LowerProfile";

        [MenuItem(Entry + "Day - Before Bell")]
        public static void Day() => Open("day");

        [MenuItem(Entry + "Night - Target Sheep")]
        public static void Night() => Open("night");

        [MenuItem(Entry + "Day - Before Bell", true)]
        [MenuItem(Entry + "Night - Target Sheep", true)]
        private static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

        private static void Open(string profile)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath)
                EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath);
            SessionState.SetString(Profile, profile);
            EditorApplication.EnterPlaymode();
        }
    }
}
