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
            var source = new SerializedObject(anchor.GetComponent<DialogueSource>());
            source.FindProperty("speakerName").stringValue = CastleLocale.Text("speaker.necromancer");
            source.FindProperty("prompt").stringValue = CastleLocale.Text("hall.interact");
            // The necromancer's figure at the table is where the lines come from (the source otherwise speaks from the empty anchor).
            var figure = anchor.transform.parent != null ? anchor.transform.parent.Find("Dialogue Table/Necromancer Figure") : null;
            if (figure != null)
            {
                source.FindProperty("speakerAnchor").objectReferenceValue = figure;
                source.FindProperty("speakerHeight").floatValue = 2.8f;
            }
            source.ApplyModifiedProperties();
            GroupDialogueLabSetup.EnsureDirector(scene);
            var so = new SerializedObject(controller);
            so.FindProperty("requireGroupDialogue").boolValue = true;
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[DarkFantasy] Tutorial group dialogue wired: source on GroupDialogueAnchor, director present, exit gate now waits for the dialogue. Scene NOT saved.");
        }
    }
}
