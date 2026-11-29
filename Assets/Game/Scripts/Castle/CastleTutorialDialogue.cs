using DarkFantasy.Dialogue;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Glue between the castle tutorial and the dialogue system: the meeting-hall conversation is a Group
    /// dialogue (Solo fallback for a one-player session); finishing it completes the tutorial's dialogue stage.
    /// Placeholder text — the conversation content is not approved design.
    /// </summary>
    [RequireComponent(typeof(DialogueSource))]
    public sealed class CastleTutorialDialogue : MonoBehaviour
    {
        public const string SourceId = "castle.tutorial.necromancer";
        private DialogueSource source;

        private void Awake()
        {
            source = GetComponent<DialogueSource>();
            source.Configure(SourceId, CastleLocale.HallDialogue, CastleLocale.Text("speaker.necromancer"),
                CastleLayout.DialogueRadius, true, promptText: CastleLocale.Text("hall.interact"));
        }
        private void OnEnable() { if (source != null) source.Completed += OnCompleted; }
        private void OnDisable() { if (source != null) source.Completed -= OnCompleted; }

        private void OnCompleted(DialogueCompletion completion)
        {
            if (completion.Reason != DialogueEndReason.Completed) return;
            var controller = CastleTutorialController.Instance;
            if (controller != null) controller.ServerCompleteGroupDialogueStage();
        }
    }
}
