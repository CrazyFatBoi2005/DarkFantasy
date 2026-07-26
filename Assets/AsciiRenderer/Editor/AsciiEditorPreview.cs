using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AsciiRenderer.Editor
{
    /// <summary>
    /// Keeps the effect visible outside play mode. <see cref="AsciiRuntimeController"/> builds its
    /// owned material in OnEnable, which the editor never calls for a plain MonoBehaviour — so
    /// without this the full screen pass would render with a null material until you press Play.
    /// Marking the controller ExecuteAlways would do it too, but that changes the component
    /// lifecycle the package tests rely on, so the nudge lives on the editor side instead.
    /// </summary>
    [InitializeOnLoad]
    internal static class AsciiEditorPreview
    {
        static AsciiEditorPreview()
        {
            EditorApplication.delayCall += ApplyControllers;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            ApplyControllers();
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.delayCall += ApplyControllers;
            }
        }

        private static void ApplyControllers()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            foreach (AsciiRuntimeController controller
                in Object.FindObjectsByType<AsciiRuntimeController>(FindObjectsSortMode.None))
            {
                if (controller.isActiveAndEnabled)
                {
                    controller.Apply();
                }
            }
        }
    }
}
