using System.Collections.Generic;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    internal static class ConveyorTreeScenePreview
    {
        private static readonly List<ConveyorTreeDressing> visible = new();

        static ConveyorTreeScenePreview()
        {
            EditorApplication.delayCall += Refresh;
            EditorApplication.projectChanged += QueueRefresh;
            Undo.undoRedoPerformed += QueueRefresh;
            EditorSceneManager.sceneOpened += (_, _) => QueueRefresh();
            EditorSceneManager.sceneClosing += (_, _) => Clear();
            EditorSceneManager.sceneClosed += _ => QueueRefresh();
            EditorSceneManager.sceneSaving += (_, _) =>
            {
                Clear();
                QueueRefresh();
            };
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Clear();
                else if (state == PlayModeStateChange.EnteredEditMode) QueueRefresh();
            };
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            EditorApplication.quitting += Clear;
        }

        private static void QueueRefresh()
        {
            EditorApplication.delayCall -= Refresh;
            EditorApplication.delayCall += Refresh;
        }

        private static void Refresh()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Clear();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
                foreach (var root in scene.GetRootGameObjects())
                foreach (var dressing in root.GetComponentsInChildren<ConveyorTreeDressing>())
                {
                    dressing.ShowEditorPreview();
                    visible.Add(dressing);
                }
            }
            SceneView.RepaintAll();
        }

        private static void Clear()
        {
            foreach (var dressing in visible)
                if (dressing) dressing.ClearEditorPreview();
            visible.Clear();
        }
    }
}
