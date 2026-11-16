using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// One-shot install for batch mode: the tutorial plus the group dialogue go into PortalFloor (saved). An older tutorial root (a previous
    /// layout) is removed and rebuilt; a current one is kept.
    /// </summary>
    public static class CastleHubInstall
    {
        private const string HubPath = "Assets/Game/Scenes/Game/PortalFloor.unity";

        [MenuItem("Dark Fantasy/Castle/Install Tutorial And Dialogue Into Hub (saves scene)")]
        public static void Run() => Run(false);

        private static void Run(bool rebuild)
        {
            var scene = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
            bool present = GameObject.Find(CastleTutorialBuilder.RootName) != null;
            if (present && rebuild)
            {
                CastleTutorialBuilder.Remove();
                present = false;
            }
            if (present && !CastleTutorialBuilder.HasCurrentLayout(scene))
            {
                Debug.Log("[DarkFantasy] Castle tutorial in PortalFloor has an older layout: removing it and rebuilding.");
                CastleTutorialBuilder.Remove();
                present = false;
            }
            if (!present) CastleTutorialBuilder.Add();
            if (GameObject.Find(CastleTutorialBuilder.RootName) == null) throw new System.InvalidOperationException("Castle tutorial was not added to the hub.");
            CastleDialogueWiring.Wire();
            if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("PortalFloor was not saved.");
            // Unique NetworkObject hashes need the saved scene: regenerate, verify, save once more.
            string idProblem = CastleTutorialBuilder.FinalizeNetworkIds(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("PortalFloor was not saved after regenerating network ids.");
            if (idProblem != null) throw new System.InvalidOperationException("PortalFloor network ids are not unique: " + idProblem);
            Debug.Log("[DarkFantasy] PortalFloor saved with castle tutorial and group dialogue.");
        }

        /// <summary>Rebuilds the hub's tutorial from scratch (sizes follow the current player, the current watcher tuning), then saves.</summary>
        [MenuItem("Dark Fantasy/Castle/Rebuild Tutorial In Hub (saves scene)")]
        public static void Rebuild() => Run(true);

        public static void RunWithLab()
        {
            Run();
            GroupDialogueLabSetup.Build();
            CastleTutorialBuilder.BuildLab();
        }
    }
}
