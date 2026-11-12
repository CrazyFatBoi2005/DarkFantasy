using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>One-shot install for batch mode: tutorial + group dialogue into PortalFloor (saved), then the dialogue lab.</summary>
    public static class CastleHubInstall
    {
        private const string HubPath = "Assets/Game/Scenes/Game/PortalFloor.unity";

        [MenuItem("Dark Fantasy/Castle/Install Tutorial And Dialogue Into Hub (saves scene)")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
            if (GameObject.Find(CastleTutorialBuilder.RootName) == null) CastleTutorialBuilder.Add();
            if (GameObject.Find(CastleTutorialBuilder.RootName) == null) throw new System.InvalidOperationException("Castle tutorial was not added to the hub.");
            CastleDialogueWiring.Wire();
            if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("PortalFloor was not saved.");
            Debug.Log("[DarkFantasy] PortalFloor saved with castle tutorial and group dialogue.");
        }

        public static void RunWithLab()
        {
            Run();
            GroupDialogueLabSetup.Build();
        }
    }
}
