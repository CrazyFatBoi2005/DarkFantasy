using UnityEditor;
using UnityEditor.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class HeadImpactGameplaySetup
    {
        [MenuItem("Dark Fantasy/Build Head Impact Gameplay Test")]
        public static void Build()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            StoneItemSetup.Build();
            PlayerRecoverySetup.ConfigureRecoveryForTests();
            StoneCannonSetup.Build();
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
        }
    }
}
