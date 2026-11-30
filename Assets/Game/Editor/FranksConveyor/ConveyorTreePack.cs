using System;
using System.IO;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    internal sealed class ConveyorTreePack : BuildPlayerProcessor
    {
        const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        const string ModelFolder = "Assets/Game/Art/FranksConveyorCatalog/Resources/"
            + ConveyorTreePrefab.LocalResourceFolder;
        const string SharedCacheFolder = "darkfantasy-local-assets";

        static readonly string[] Models =
        {
            ConveyorTreePrefab.LiveModelName + ".glb",
            ConveyorTreePrefab.DeadModelName + ".glb",
        };

        static ConveyorTreePack()
        {
            EditorApplication.delayCall += Restore;
            EditorApplication.playModeStateChanged += CheckPlayModePack;
        }

        static void CheckPlayModePack(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SceneManager.GetSceneByPath(ScenePath).isLoaded)
                return;

            if (Array.Exists(Models, name => !AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + name)))
                Debug.LogWarning(ConveyorTreePrefab.MissingPackMessage + " Using the original tree visuals for this session.");
        }

        static void Restore()
        {
            try
            {
                string project = Path.GetDirectoryName(Application.dataPath);
                string gitDirectory = ResolveCommonGitDirectory(project);
                if (gitDirectory == null) return;

                string cache = Path.Combine(gitDirectory, SharedCacheFolder, ConveyorTreePrefab.LocalResourceFolder);
                if (!RestoreIfMissing(cache, Path.Combine(project, ModelFolder))) return;

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("[DarkFantasy] Restored both Pizza Doggy tree models from the local Git worktree cache.");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                Debug.LogWarning(ConveyorTreePrefab.MissingPackMessage + " Could not read the local cache: " + error.Message);
            }
        }

        internal static string ResolveCommonGitDirectory(string project)
        {
            string gitEntry = Path.Combine(project, ".git");
            if (Directory.Exists(gitEntry)) return gitEntry;
            if (!File.Exists(gitEntry)) return null;

            const string prefix = "gitdir: ";
            string pointer = File.ReadAllText(gitEntry).Trim();
            if (!pointer.StartsWith(prefix, StringComparison.Ordinal) || pointer.Length == prefix.Length) return null;
            string worktreeGit = Path.GetFullPath(Path.Combine(project, pointer.Substring(prefix.Length)));
            string commonPointer = Path.Combine(worktreeGit, "commondir");
            return File.Exists(commonPointer)
                ? Path.GetFullPath(Path.Combine(worktreeGit, File.ReadAllText(commonPointer).Trim()))
                : worktreeGit;
        }

        internal static bool RestoreIfMissing(string cache, string destination)
        {
            if (HasModelFiles(destination) || !HasModelFiles(cache)) return false;

            // Repair the pair together so variants from different installs cannot be mixed.
            Directory.CreateDirectory(destination);
            foreach (string name in Models)
                File.Copy(Path.Combine(cache, name), Path.Combine(destination, name), true);
            return true;
        }

        static bool HasModelFiles(string folder)
        {
            foreach (string name in Models)
                if (!File.Exists(Path.Combine(folder, name))) return false;
            return true;
        }

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            ValidateBuild(context.BuildPlayerOptions.scenes, SceneManager.GetActiveScene().path,
                path => AssetDatabase.LoadAssetAtPath<GameObject>(path) != null);
        }

        internal static void ValidateBuild(string[] scenes, string activeScene, Func<string, bool> isImported)
        {
            bool includesConveyor = scenes == null || scenes.Length == 0
                ? activeScene == ScenePath
                : Array.IndexOf(scenes, ScenePath) >= 0;
            if (!includesConveyor) return;

            foreach (string name in Models)
                if (!isImported(ModelFolder + "/" + name))
                    throw new BuildFailedException(ConveyorTreePrefab.MissingPackMessage);
        }
    }
}
