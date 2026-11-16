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
        public const string Closing = " В шаре найдётся вещь в дорогу. Без неё не выпущу.";
        public const string Json = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"when\":{\"phase\":\"solo\"},\"node\":\"greet_solo\"},{\"node\":\"greet\"}],\"nodes\":[" +
            "{\"id\":\"greet\",\"text\":\"Очнулись. Хорошо. Отвечать будете вместе: каждый голосует, а если не сойдётесь, решит колесо. Ответит тот, на кого оно укажет. Ну, что скажете?\",\"choices\":[" +
            "{\"id\":\"greet_obey\",\"text\":\"Мы готовы служить.\",\"next\":\"reply_obey\"}," +
            "{\"id\":\"greet_ask\",\"text\":\"Сначала объясни, зачем поднял нас.\",\"next\":\"reply_ask\"}," +
            "{\"id\":\"greet_defy\",\"text\":\"Мы тебе ничего не должны.\",\"next\":\"reply_defy\"}]}," +
            "{\"id\":\"greet_solo\",\"text\":\"Очнулся. Хорошо. Что скажешь?\",\"choices\":[" +
            "{\"id\":\"solo_obey\",\"text\":\"Я готов служить.\",\"next\":\"reply_obey\"}," +
            "{\"id\":\"solo_ask\",\"text\":\"Сначала объясни, зачем ты поднял меня.\",\"next\":\"reply_ask\"}," +
            "{\"id\":\"solo_defy\",\"text\":\"Я тебе ничего не должен.\",\"next\":\"reply_defy\"}]}," +
            "{\"id\":\"reply_obey\",\"text\":\"Послушные кости. Редкость." + Closing + "\",\"choices\":[]}," +
            "{\"id\":\"reply_ask\",\"text\":\"Затем, что живые туда не дойдут. Ещё вопросы? Нет." + Closing + "\",\"choices\":[]}," +
            "{\"id\":\"reply_defy\",\"text\":\"Должны. Каждую косточку. Дерзость я запомню." + Closing + "\",\"choices\":[]}]}";
        // TODO(solo start): the Solo fallback is meant to begin at "greet_solo". The JSON already carries the entry rule {"when":{"phase":"solo"},"node":"greet_solo"}
        // (DialogueSource.SoloFallbackPhase). If the dialogue agent exposes a way to NAME the alternative start node instead, wire it here and keep the node.

        private DialogueSource source;

        private void Awake()
        {
            source = GetComponent<DialogueSource>();
            source.Configure(SourceId, Json, "Некромант", CastleLayout.DialogueRadius, true);   // the one meeting radius: the same one the floor ring and the hall raven use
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
