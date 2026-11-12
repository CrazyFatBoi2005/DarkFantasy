using DarkFantasy.Castle;
using DarkFantasy.Dialogue;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>Connects the tutorial's GroupDialogueAnchor to the dialogue system. Idempotent, undoable, does not save.</summary>
    public static class CastleDialogueWiring
    {
        [MenuItem("Dark Fantasy/Castle/Wire Tutorial Group Dialogue")]
        public static void Wire()
        {
            var scene = SceneManager.GetActiveScene();
            var controller = Object.FindFirstObjectByType<CastleTutorialController>(FindObjectsInactive.Include);
            var anchor = GameObject.Find("GroupDialogueAnchor");
            if (controller == null || anchor == null) { Debug.LogError("[DarkFantasy] Add the castle tutorial to the hub first."); return; }
            Undo.SetCurrentGroupName("Wire tutorial group dialogue");
            if (anchor.GetComponent<DialogueSource>() == null) Undo.AddComponent<DialogueSource>(anchor);
            if (anchor.GetComponent<CastleTutorialDialogue>() == null) Undo.AddComponent<CastleTutorialDialogue>(anchor);
            GroupDialogueLabSetup.EnsureDirector(scene);
            var so = new SerializedObject(controller);
            so.FindProperty("requireGroupDialogue").boolValue = true;
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[DarkFantasy] Tutorial group dialogue wired: source on GroupDialogueAnchor, director present, exit gate now waits for the dialogue. Scene NOT saved.");
        }
    }
}
