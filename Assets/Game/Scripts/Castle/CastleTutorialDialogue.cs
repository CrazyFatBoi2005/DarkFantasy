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
        // Voting is explained BEFORE the first vote (team variant). Every answer has its own reply, and every reply is a closing line (a node
        // with no choices, so no vote follows): the necromancer answers, says where the next thing is, and the conversation completes.
        // Phase "solo" is a one-player session: no talk of arguing or of the wheel.
        public const string Closing = " You will find an item in the orb for the road. I will not let you out without it.";
        public const string Json = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"when\":{\"phase\":\"solo\"},\"node\":\"greet_solo\"},{\"node\":\"greet\"}],\"nodes\":[" +
            "{\"id\":\"greet\",\"text\":\"You are awake. Good. You answer together: everyone votes, and if you do not agree, the wheel decides. Whoever it points at speaks. So, what do you say?\",\"choices\":[" +
            "{\"id\":\"greet_obey\",\"text\":\"We are ready to serve.\",\"next\":\"reply_obey\"}," +
            "{\"id\":\"greet_ask\",\"text\":\"First explain why you raised us.\",\"next\":\"reply_ask\"}," +
            "{\"id\":\"greet_defy\",\"text\":\"We owe you nothing.\",\"next\":\"reply_defy\"}]}," +
            "{\"id\":\"greet_solo\",\"text\":\"You are awake. Good. What do you say?\",\"choices\":[" +
            "{\"id\":\"solo_obey\",\"text\":\"I am ready to serve.\",\"next\":\"reply_obey\"}," +
            "{\"id\":\"solo_ask\",\"text\":\"First explain why you raised me.\",\"next\":\"reply_ask\"}," +
            "{\"id\":\"solo_defy\",\"text\":\"I owe you nothing.\",\"next\":\"reply_defy\"}]}," +
            "{\"id\":\"reply_obey\",\"text\":\"Obedient bones. A rarity." + Closing + "\",\"choices\":[]}," +
            "{\"id\":\"reply_ask\",\"text\":\"Because the living will not get there. More questions? No." + Closing + "\",\"choices\":[]}," +
            "{\"id\":\"reply_defy\",\"text\":\"You do. Every bone. I will remember the insolence." + Closing + "\",\"choices\":[]}]}";
        // TODO(solo start): the Solo fallback is meant to begin at "greet_solo". The JSON already carries the entry rule {"when":{"phase":"solo"},"node":"greet_solo"}
        // (DialogueSource.SoloFallbackPhase). If the dialogue agent exposes a way to NAME the alternative start node instead, wire it here and keep the node.

        private DialogueSource source;

        private void Awake()
        {
            source = GetComponent<DialogueSource>();
            source.Configure(SourceId, Json, "Necromancer", CastleLayout.DialogueRadius, true);   // the one meeting radius: the same one the floor ring and the hall raven use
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
